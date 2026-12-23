using System;
using System.Linq;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroSearch
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args) => AeroApp.Run(Companion.Search, "Aero Search", args, c =>
        {
            var w = new SearchWindow(c); c.ExitWhenIdle(w, TimeSpan.FromMinutes(10));
            int shot = Array.IndexOf(args, "/render");
            if (shot >= 0) { w.RenderTo(args[shot + 1], args.Length > shot + 2 ? args[shot + 2] : ""); return a => { }; } // documentation picture, no window
            return a =>
            {
                int i = Array.IndexOf(a, "/in"), t = Array.IndexOf(a, "/find");
                w.Open(i >= 0 && i + 1 < a.Length ? a[i + 1] : null, t >= 0 && t + 1 < a.Length ? a[t + 1] : null);
            };
        });
    }
}
