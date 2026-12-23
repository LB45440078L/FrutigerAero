using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FrutigerAero.Agent
{
    /// <summary>
    /// Lets the Windows key, pressed on its own, open Aero Start. There is no keyboard hook: Windows reports the key as an ordinary
    /// hotkey. A meaningless key press sent at that moment tells Windows that this is a combination, so its own menu stays closed,
    /// while Windows+E and all other combinations work as always.
    /// </summary>
    sealed class WinKey
    {
        public const int FirstId = 100; const uint ModWin = 8, NoRepeat = 0x4000; const byte Mask = 0xE8; // a key code that no keyboard has
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern void keybd_event(byte k, byte scan, uint flags, UIntPtr extra);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t);
        readonly IntPtr _h; readonly Action _open; bool _on, _busy;
        public WinKey(IntPtr window, Action open) { _h = window; _open = open; }

        public bool Enable(bool on)
        {
            if (_on) { Win.UnregisterHotKey(_h, FirstId); Win.UnregisterHotKey(_h, FirstId + 1); _on = false; } if (!on) return true;
            bool l = Win.RegisterHotKey(_h, FirstId, ModWin | NoRepeat, 0x5B), r = Win.RegisterHotKey(_h, FirstId + 1, ModWin | NoRepeat, 0x5C); _on = l || r; return l;
        }
        static bool Down(int k) => (GetAsyncKeyState(k) & 0x8000) != 0;

        public async void Pressed()
        {
            // Key presses cannot be sent to a program that runs as administrator, so there the Windows menu opens as usual.
            if (_busy || ForegroundIsElevated()) return; _busy = true;
            try
            {
                keybd_event(Mask, 0, 0, UIntPtr.Zero); keybd_event(Mask, 0, 2, UIntPtr.Zero); var t = Stopwatch.StartNew(); bool alone = true, first = true;
                while (Down(0x5B) || Down(0x5C)) // only while the key is held down
                {
                    for (int k = 1; k < 255 && alone; k++) if (k != 0x5B && k != 0x5C && k != Mask && (Down(k) || !first && (GetAsyncKeyState(k) & 1) != 0)) alone = false; first = false;
                    if (t.ElapsedMilliseconds > 900) alone = false; if (t.ElapsedMilliseconds > 20000) return; await Task.Delay(alone ? 8 : 40);
                }
                if (alone) _open();
            }
            finally { _busy = false; }
        }

        static bool ForegroundIsElevated()
        {
            var h = Win.GetForegroundWindow(); if (h == IntPtr.Zero) return false; Native.GetWindowThreadProcessId(h, out var pid); var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return true;
            try { if (!OpenProcessToken(p, 10, out var t)) return true; try { using (var id = new WindowsIdentity(t)) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); } finally { CloseHandle(t); } }
            catch (Exception e) when (e is ArgumentException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { return true; } finally { CloseHandle(p); }
        }
    }

    /// <summary>Programs installed later get their glossy icon too, a few seconds after their shortcut appears.</summary>
    sealed class ShortcutWatcher
    {
        readonly ThemeEngine _e; readonly Log _log; readonly List<FileSystemWatcher> _w = new List<FileSystemWatcher>(); readonly Timer _settle = new Timer { Interval = 4000 }; readonly System.Threading.SynchronizationContext _ui = System.Threading.SynchronizationContext.Current;
        public ShortcutWatcher(ThemeEngine e, Log log) { _e = e; _log = log; _settle.Tick += (s, a) => { _settle.Stop(); Task.Run(() => { try { if (_e.State.Phase == EngineState.Applied) new ShortcutIcons(_e.Paths, _log).Apply(); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { _log.Error("Shortcut icons", x); } }); }; }
        public void Enable(bool on)
        {
            if (on == _w.Count > 0) return; foreach (var w in _w) w.Dispose(); _w.Clear(); _settle.Stop(); if (!on) return;
            foreach (var r in ShortcutIcons.Roots())
            {
                if (!Directory.Exists(r)) continue; var w = new FileSystemWatcher(r, "*.lnk") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                void Later(object s, FileSystemEventArgs a) => _ui.Post(_ => { if (_w.Count == 0) return; _settle.Stop(); _settle.Start(); }, null); w.Created += Later; w.Renamed += (s, a) => Later(s, a); w.Changed += Later; w.EnableRaisingEvents = true; _w.Add(w);
            }
        }
    }
}
