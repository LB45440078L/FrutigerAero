using System;
using System.Windows;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "/guard" && int.TryParse(args[1], out var pid)) return WindowsBar.Guard(pid);
            if (args.Length == 1 && args[0] == "/show-windows-taskbar") { WindowsBar.Show(); return 0; }
            if (Array.IndexOf(args, "/panels") >= 0) { if (Array.IndexOf(args, "contrast") > 0) Access.ForceContrast = true; if (Array.IndexOf(args, "large") > 0) Access.ForceText = 1.5; } // pictures for checking by eye
            return AeroApp.Run(Companion.Taskbar, "Aero taskbar", args, c =>
            {
                int shot = Array.IndexOf(args, "/render"); if (shot >= 0) { Bar.RenderTo(c, args[shot + 1]); return a => { }; } int all = Array.IndexOf(args, "/panels"); if (all >= 0) { Bar.RenderPanels(c, args[all + 1]); return a => { }; }
                var bar = new Bar(c); Application.Current.Exit += (s, e) => bar.Leave(); AppDomain.CurrentDomain.ProcessExit += (s, e) => WindowsBar.Show(); bar.Begin(); return a => { };
            });
        }
    }
}
