using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>
    /// The shortcuts of Windows that open something the Aero taskbar has a panel for, such as Windows+A. AeroTray.dll hands them over; this happens inside Explorer and
    /// ShellHost and ends with this program. The volume keys are reserved like any other hotkey. Without either, everything stays as Windows made it.
    /// </summary>
    sealed class Shortcuts : IDisposable
    {
        public const int Pressed = 0x8000 + 0x41, HotKey = 0x312; const int First = 700; static readonly uint[] Volume = { 0xAD, 0xAE, 0xAF }; // mute, down, up
        [DllImport("AeroTray.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern int KeysTake(IntPtr receiver, int[] keys, [Out] IntPtr[] hooks, int room); [DllImport("AeroTray.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern void KeysStop(IntPtr[] hooks, int n);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint k); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        readonly AeroContext _c; readonly IntPtr[] _hooks = new IntPtr[12]; int _n, _volume; IntPtr _h; string _now = ""; readonly DispatcherTimer _again = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        public Shortcuts(AeroContext c) { _c = c; _again.Tick += (s, e) => { _again.Stop(); var k = _now; _now = ""; Release(); Take(k); }; }
        /// <summary>The keys that go together with the Windows key, for these settings. Everything else is not touched.</summary>
        public static string Wanted(Settings s)
        {
            if (!s.AeroKeys || !s.AeroTaskbar) return ""; var k = "XI1234567890"; if (s.AeroPanels) k += "ANP"; if (s.AeroSearch) k += "SQ"; if (s.Gadgets) k += "W"; if (s.AeroExplorer) k += "E"; return k;
        }
        public static int[] Bits(string keys) { var b = new int[8]; foreach (var c in keys) b[c / 32] |= 1 << c % 32; return b; }
        public void Configure(IntPtr window)
        {
            _h = window; if (AeroApp.Quiet) return; var want = Wanted(_c.Settings); if (want != _now) { Release(); Take(want); }
            bool v = _c.Settings.AeroKeys; if (v == _volume > 0) return; if (v) { for (int i = 0; i < Volume.Length; i++) if (RegisterHotKey(_h, First + i, 0, Volume[i])) _volume++; if (_volume == 0) _c.Engine.Log.Info("The volume keys belong to another program, so its display is shown."); } else Quiet();
        }
        void Take(string keys)
        {
            _now = keys; if (keys.Length == 0) return; try { _n = KeysTake(_h, Bits(keys), _hooks, _hooks.Length); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { _c.Engine.Log.Warn("Shortcuts of Windows: " + e.Message); }
            _c.Engine.Log.Info(_n > 0 ? "Shortcuts of Windows open the Aero panels (" + _n + " places)" : "Shortcuts of Windows could not be taken over; they open the panels of Windows.");
        }
        void Release() { if (_n > 0) KeysStop(_hooks, _n); _n = 0; Array.Clear(_hooks, 0, _hooks.Length); _now = ""; } void Quiet() { for (int i = 0; i < Volume.Length; i++) UnregisterHotKey(_h, First + i); _volume = 0; }
        /// <summary>Explorer has started again.</summary>
        public void Again() { if (_now.Length > 0) { _again.Stop(); _again.Start(); } }
        /// <summary>-1 quieter, 1 louder, 0 mute, or null when this was another hotkey.</summary>
        public static int? Step(IntPtr id) { int i = id.ToInt32() - First; return i == 0 ? 0 : i == 1 ? -1 : i == 2 ? 1 : (int?)null; }
        public void Dispose() { _again.Stop(); Release(); if (_h != IntPtr.Zero) Quiet(); }
    }
}
