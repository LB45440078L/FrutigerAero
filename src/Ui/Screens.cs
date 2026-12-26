using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FrutigerAero.Ui
{
    /// <summary>
    /// The main display in the units WPF uses, at the scale it has now. SystemParameters keeps the scale from the moment a program
    /// started, which is wrong after a notebook is connected to another screen.
    /// </summary>
    public static class Screens
    {
        [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size; public RECT All, Work; public uint Flags; } [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(PT p, uint f); [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref INFO i); [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        static INFO Main(out double k) { var m = MonitorFromPoint(new PT(), 1); var i = new INFO { Size = Marshal.SizeOf(typeof(INFO)) }; GetMonitorInfoW(m, ref i); k = GetDpiForMonitor(m, 0, out var x, out _) == 0 && x > 0 ? x / 96.0 : 1; return i; }
        static Rect Of(RECT r, double k) => new Rect(r.Left / k, r.Top / k, r.Width / k, r.Height / k);
        public static double Scale { get { Main(out var k); return k; } }
        public static Rect Work { get { var i = Main(out var k); return Of(i.Work, k); } }
        public static Rect All { get { var i = Main(out var k); return Of(i.All, k); } }
        public static Rect Virtual { get { var k = Scale; return new Rect(Native.GetSystemMetrics(76) / k, Native.GetSystemMetrics(77) / k, Native.GetSystemMetrics(78) / k, Native.GetSystemMetrics(79) / k); } }
        /// <summary>Puts a window on the main display. In real pixels, so that the scale WPF assumes for a window that was never shown does not matter.</summary>
        public static void Place(Window w, Rect r)
        {
            var h = new WindowInteropHelper(w).EnsureHandle(); var k = Scale; void Go() => SetWindowPos(h, IntPtr.Zero, (int)Math.Round(r.X * k), (int)Math.Round(r.Y * k), (int)Math.Round(r.Width * k), (int)Math.Round(r.Height * k), 0x14);
            Go(); if (Native.GetWindowRect(h, out var now) && (now.Left != (int)Math.Round(r.X * k) || now.Width != (int)Math.Round(r.Width * k))) Go(); // crossing to a display of another scale resizes the window once
        }
    }
}
