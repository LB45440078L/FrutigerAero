using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>
    /// Connects the list of notification icons with the taskbar of Windows. AeroTray.dll listens there, then programs are asked to announce their icons once
    /// more, as they do after a restart of Explorer. Without the library, or in a test, the button opens the hidden icons of Windows instead.
    /// </summary>
    sealed class TrayLink : IDisposable
    {
        public const int CopyData = 0x4A; [StructLayout(LayoutKind.Sequential)] struct COPYDATA { public IntPtr Kind; public int Size; public IntPtr Data; }
        [DllImport("AeroTray.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern IntPtr TrayListen(IntPtr receiver); [DllImport("AeroTray.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern void TrayStop(IntPtr hook);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string n); [DllImport("user32.dll")] static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        public readonly TrayIcons Icons = new TrayIcons(); readonly AeroContext _c; IntPtr _hook, _window; bool _want; readonly DispatcherTimer _again = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        public TrayLink(AeroContext c) { _c = c; _again.Tick += (s, e) => { _again.Stop(); if (_want) Listen(); }; }
        public bool Active => _hook != IntPtr.Zero;
        public void Configure(bool on, IntPtr window) { _window = window; on &= !AeroApp.Quiet; if (on == _want && on == Active) return; _want = on; if (on) Listen(); else Stop(); }
        void Listen()
        {
            Stop(); try { _hook = TrayListen(_window); if (_hook == IntPtr.Zero) { _c.Engine.Log.Warn("Notification icons: the taskbar of Windows could not be read (" + Marshal.GetLastWin32Error() + ")."); return; } }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { _c.Engine.Log.Warn("Notification icons: " + e.Message); return; }
            SendNotifyMessageW(new IntPtr(0xFFFF), RegisterWindowMessageW("TaskbarCreated"), Native.OwnRequest, IntPtr.Zero);
        }
        /// <summary>Explorer has started again: the old connection went with it. Programs announce their icons by themselves now.</summary>
        public void Again() { if (!_want) return; _again.Stop(); _again.Start(); }
        void Stop() { if (_hook != IntPtr.Zero) TrayStop(_hook); _hook = IntPtr.Zero; }
        /// <summary>Reads a message that the library has passed on. Everything in it is checked, because any program could send one.</summary>
        public bool Take(IntPtr data) { if (data == IntPtr.Zero) return false; var d = (COPYDATA)Marshal.PtrToStructure(data, typeof(COPYDATA)); if (d.Kind != new IntPtr(1) || d.Size < 32 || d.Size > 4096 || d.Data == IntPtr.Zero) return false; var b = new byte[d.Size]; Marshal.Copy(d.Data, b, 0, b.Length); Icons.Read(b); return true; }
        public void Dispose() { _want = false; _again.Stop(); Stop(); Icons.Dispose(); }
    }
}
