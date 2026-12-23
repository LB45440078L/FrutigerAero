using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Gadgets;
using FrutigerAero.Ui;

namespace AeroGadgets
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args) => AeroApp.Run(Companion.Gadgets, "Aero Gadgets", args, c =>
        {
            int shot = Array.IndexOf(args, "/render"); if (shot >= 0) { Render(c, args[shot + 1]); return a => { }; }
            var host = new GadgetHost(c); bool first = true; return a => { if (a.Contains("/gallery") || !first) { host.TurnOn(); host.Gallery(); } first = false; };
        });

        /// <summary>Draws every gadget and the gallery to pictures, with sample data and without the network.</summary>
        static void Render(AeroContext c, string dir)
        {
            var all = new WrapPanel { Margin = new Thickness(16) }; var made = new List<Gadget>();
            foreach (var t in GadgetType.All) foreach (var face in t.Id == "clock" ? new[] { "0", "1", "2", "3" } : t.Id == "calendar" ? new[] { "0", "1" } : new[] { "" }) { var g = t.Make(); g.Data = new GadgetData { Kind = t.Id }; g.Data["sample"] = "1"; if (face != "") g.Data[t.Id == "clock" ? "face" : "month"] = face; g.Paths = c.Paths; g.Look = c.Settings; var e = g.Build(); e.Margin = new Thickness(10); g.Tick(); made.Add(g); all.Children.Add(e); }
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) }; wait.Tick += (s, e) =>
            {
                wait.Stop(); foreach (var g in made) g.Tick(); var wall = Path.Combine(c.Paths.Wallpapers, "Clear Skies.jpg"); AeroApp.Render(all, 880, 560, Path.Combine(dir, "gadgets.png"), File.Exists(wall) ? (Brush)new ImageBrush(Art.Thumb(wall, 1800)) { Stretch = Stretch.UniformToFill } : Brushes.SteelBlue);
                var gallery = new GalleryWindow(new GadgetHost(c, true)); var body = (FrameworkElement)gallery.Content; gallery.Content = null; AeroApp.Render(body, 800, 640, Path.Combine(dir, "gallery.png"), (Brush)Application.Current.Resources["Solid"]); Application.Current.Shutdown();
            }; wait.Start();
        }
    }
}
