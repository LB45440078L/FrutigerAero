using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static AssetForge.Draw;
using D = System.Windows.Media.DrawingContext;

namespace AssetForge
{
    static class Icons
    {
        public static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        public static Dictionary<string, Action<D>> All = new Dictionary<string, Action<D>>
        {
            ["app"] = d => AppOrb(d, 128, 126, 112), ["folder"] = d => Folder(d, null), ["folder_open"] = d => Folder(d, null), ["folder_network"] = d => Folder(d, x => Globe(x, 164, 158, 58)),
            ["user"] = d => Person(d, 128, 138, 1.5), ["cloud"] = Cloud, ["pin"] = Pin,
            ["documents"] = d => Folder(d, x => Sheet(x, 128, 96, 78, 98)), ["downloads"] = d => Folder(d, DownArrow), ["music"] = d => Folder(d, x => Note(x, 150, 134, 1.02)),
            ["pictures"] = d => Folder(d, x => Photo(x, 106, 108, 106, 78)), ["videos"] = d => Folder(d, x => Film(x, 108, 104, 100, 84)), ["desktop"] = d => Folder(d, x => Monitor(x, 100, 98, 116, 78, true)),
            ["user_folder"] = d => Folder(d, x => Person(x, 158, 140, .86)),
            ["computer"] = Computer, ["network"] = Network, ["recycle_empty"] = d => Bin(d, false), ["recycle_full"] = d => Bin(d, true), ["control_panel"] = ControlPanel, ["settings"] = SettingsGear,
            ["drive"] = d => Drive(d, null), ["drive_system"] = d => Drive(d, x => AppOrb(x, 92, 92, 47)), ["drive_network"] = d => Drive(d, x => Globe(x, 92, 90, 48)), ["drive_usb"] = Usb, ["drive_disc"] = Disc,
            ["file"] = d => Page(d, null), ["file_text"] = d => Page(d, x => Lines(x, 78, 96, 100, 6)), ["file_config"] = d => Page(d, x => Gear(x, 128, 150, 44, "#8FA9BA", "#4C6A7E")), ["file_script"] = d => Page(d, ScriptBox),
            ["file_library"] = d => Page(d, x => { Gear(x, 112, 136, 34, "#8FD0EE", "#1F7FB4"); Gear(x, 156, 176, 25, "#A9E08A", "#3E9A3A"); }), ["file_archive"] = d => Page(d, Zip), ["file_image"] = d => Page(d, x => Photo(x, 76, 108, 104, 80)),
            ["file_audio"] = d => Page(d, x => Note(x, 128, 144, 1)), ["file_video"] = d => Page(d, x => Film(x, 78, 106, 100, 84)), ["application"] = AppWindow, ["restore"] = Restore, ["wallpaper"] = d => { d.Shadow(128, 222, 110, 18); Photo(d, 26, 46, 204, 160); }, ["search"] = Magnifier, ["gadgets"] = Gadgets, ["flip"] = Flip,
        };

        /// <summary>Two small panes and a clock: the sidebar of the period.</summary>
        static void Gadgets(D d)
        {
            d.Shadow(128, 226, 104, 16); Pane(d, 30, 30, 118, 86, "#CFF2FF", "#4FB6E3", "#1C7FB2"); Pane(d, 30, 128, 118, 86, "#E6F9C8", "#8CCB4E", "#4C8F22"); d.Line(Pn("#FFFFFF", 9, .95), G("M52,96 L78,72 L98,86 L126,56")); foreach (var y in new[] { 152, 172, 192 }) d.Line(Pn("#FFFFFF", 8, .9), G("M52," + y + " L" + (y == 192 ? 98 : 126) + "," + y));
            d.Fill(L(90, "#FFFFFF", 0, "#B9CAD4", .5, "#7F95A2", .5, "#EEF4F7", 1), El(172, 138, 66, 66)); d.Line(Pn("#3A5464", 4), El(172, 138, 66, 66)); d.Fill(L(90, "#FFFFFF", 0, "#DDEAF1", 1), El(172, 138, 53, 53)); for (int i = 0; i < 12; i++) { d.PushTransform(new RotateTransform(i * 30, 172, 138)); d.Line(Pn("#3A5464", i % 3 == 0 ? 6 : 3), G("M172,91 L172,97")); d.Pop(); }
            d.Line(Pn("#1B3242", 9), G("M172,138 L172,104")); d.Line(Pn("#1B3242", 7), G("M172,138 L198,152")); d.Fill(S("#E2562C"), El(172, 138, 7, 7)); d.Fill(L(90, "#FFFFFF@0.85", 0, "#FFFFFF@0.08", 1), And(El(172, 138, 51, 51), El(172, 98, 58, 38)));
        }
        static void Pane(D d, double x, double y, double w, double h, string a, string b, string c) { d.Fill(L(90, a, 0, b, .5, c, .5, b, 1), RR(x, y, w, h, 14)); d.Line(Pn(c, 5), RR(x, y, w, h, 14)); d.Line(Pn("#FFFFFF", 3, .7), RR(x + 5, y + 5, w - 10, h - 10, 10)); }
        /// <summary>A stack of windows seen from the side.</summary>
        static void Flip(D d)
        {
            d.Shadow(128, 222, 112, 16); for (int i = 0; i < 3; i++) { double x = 116 - i * 44, y = 26 + i * 24; var o = G(FormattableString.Invariant($"M{x},{y} L{x + 104},{y + 22} L{x + 104},{y + 128} L{x},{y + 150} Z")); d.Fill(L(90, "#E4F8FF@0.96", 0, "#8FD6F2@0.94", .3, "#3AA0D0@0.95", 1), o); d.Line(Pn("#17668F", 5), o); d.Fill(L(90, "#FFFFFF", 0, "#DCEEF6", 1), G(FormattableString.Invariant($"M{x + 9},{y + 34} L{x + 95},{y + 48} L{x + 95},{y + 118} L{x + 9},{y + 134} Z"))); d.Line(Pn("#FFFFFF", 3, .8), G(FormattableString.Invariant($"M{x + 7},{y + 10} L{x + 97},{y + 29}"))); }
        }

        // --- shared parts ---------------------------------------------------------------------------------------
        /// <summary>The product mark: a glass drop of water and sky holding a leaf.</summary>
        public static void AppOrb(D d, double cx, double cy, double r)
        {
            d.PushTransform(new TranslateTransform(cx - 128, cy - 126)); d.PushTransform(new ScaleTransform(r / 112, r / 112, 128, 126));
            d.Shadow(128, 236, 92, 14, .5); var c = El(128, 126, 112, 112);
            d.Fill(R(.5, .98, .95, "#B6F7EC", 0, "#35C3DC", .32, "#0F7CC2", .68, "#08457F", 1), c);
            d.PushClip(c);
            d.Fill(L(90, "#8BE36B", 0, "#2E9E3E", .55, "#0C5A3A", 1), G("M0,176 C54,138 112,196 168,166 C206,146 236,158 260,170 L260,260 L0,260 Z"));
            d.Fill(L(90, "#D9FF9E@.8", 0, "#6FD25A@0", 1), G("M0,176 C54,138 112,196 168,166 C206,146 236,158 260,170 L260,182 C214,168 190,178 168,186 C112,212 54,156 0,192 Z"));
            d.Pop();
            d.Fill(L(60, "#F4FFD9", 0, "#A8EA5A", .4, "#3DA935", 1), G("M84,176 C70,112 112,70 190,62 C194,134 156,182 98,172 L88,190 L78,186 Z"));
            d.Line(Pn("#FFFFFF", 5, .75), G("M90,176 C108,136 136,108 172,82")); d.Line(Pn("#FFFFFF", 3, .5), G("M113,142 L112,116 M133,120 L134,96 M112,143 L138,146 M134,120 L160,122"));
            d.Fill(L(90, "#FFFFFF@.92", 0, "#FFFFFF@.18", 1), G("M128,20 C186,20 222,60 226,104 C196,124 160,112 128,112 C96,112 60,124 30,104 C34,60 70,20 128,20 Z"));
            d.Line(new Pen(L(90, "#0A4C82", 0, "#07375F", 1), 5), El(128, 126, 111, 111)); d.Line(new Pen(L(90, "#FFFFFF@.9", 0, "#BFF6FF@.25", .6, "#E8FFFF@.85", 1), 4), El(128, 126, 106, 106));
            d.Pop(); d.Pop();
        }
        /// <summary>The glass folder of the program icon sheet, so that every folder in the theme is the same one.</summary>
        public static ImageSource GlassFolder;
        public static void LoadFolder(string ico) { if (!System.IO.File.Exists(ico)) return; using (var f = System.IO.File.OpenRead(ico)) foreach (var x in new System.Windows.Media.Imaging.IconBitmapDecoder(f, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames) if (GlassFolder == null || x.PixelWidth > ((System.Windows.Media.Imaging.BitmapSource)GlassFolder).PixelWidth) GlassFolder = x; }
        static void Folder(D d, Action<D> emblem)
        {
            if (GlassFolder == null) DrawnFolder(d); else d.DrawImage(GlassFolder, new Rect(0, 0, 256, 256));
            if (emblem == null) return; d.PushTransform(new ScaleTransform(.92, .92, 236, 226)); emblem(d); d.Pop();
        }
        static void DrawnFolder(D d)
        {
            d.Shadow(128, 224, 116, 17, .5);
            d.Fill(L(90, "#F6C95B", 0, "#D58F1D", 1), G("M22,58 Q22,44 36,44 L92,44 Q101,44 106,52 L114,64 L212,64 Q226,64 226,78 L226,200 L22,200 Z"));
            d.Line(new Pen(L(90, "#FFF0B8", 0, "#B87412", 1), 3), G("M24,198 L24,58 Q24,46 36,46 L92,46 Q100,46 104,53 L112,66 L212,66 Q224,66 224,78 L224,198"));
            d.Fill(L(90, "#FFFFFF", 0, "#CFE6F2", 1), G("M38,78 L210,78 L210,170 L38,170 Z")); d.Fill(L(90, "#F3FBFF", 0, "#B5D8EA", 1), G("M34,88 L214,88 L214,170 L34,170 Z"));
            var f = G("M10,112 Q9,98 23,98 L233,98 Q247,98 246,112 L238,206 Q236,220 222,220 L34,220 Q20,220 18,206 Z");
            d.Fill(L(90, "#FFEFA6", 0, "#FFD35A", .42, "#F5B22C", .68, "#FFCF58", 1), f);
            d.Fill(L(90, "#FFFFFF@.85", 0, "#FFFFFF@.12", 1), And(f, G("M0,96 L256,96 L256,138 C176,164 80,140 0,170 Z")));
            d.Line(new Pen(L(90, "#FFFDEB", 0, "#FFE28A", 1), 3), G("M13,112 Q12,101 23,101 L233,101 Q244,101 243,112 L235,205 Q233,217 222,217 L34,217 Q23,217 21,205 Z")); d.Line(Pn("#A9670A", 2.5, .8), f);
        }
        static void Cloud(D d)
        {
            d.Shadow(128, 214, 100, 14); var c = G("M66,196 C28,196 12,172 14,148 C16,124 34,110 54,110 C58,72 88,50 122,52 C152,54 172,72 180,96 C214,92 242,112 242,146 C242,176 220,196 190,196 Z");
            d.Fill(L(90, "#EAF9FF", 0, "#8FD6F5", .5, "#3FA9DE", .5, "#8ADCF7", 1), c); d.Fill(L(90, "#FFFFFF@.9", 0, "#FFFFFF@.15", 1), And(c, G("M0,40 L256,40 L256,122 C180,150 90,104 0,142 Z"))); d.Line(Pn("#1B6E9E", 5), c);
        }
        static void Pin(D d)
        {
            d.PushTransform(new RotateTransform(38, 128, 128)); d.Fill(L(0, "#F4F8FA", 0, "#8FA3AF", 1), G("M117,160 L139,160 L131,246 L125,246 Z")); var h = G("M70,10 L186,10 L176,36 L170,94 L212,134 L212,164 L44,164 L44,134 L86,94 L80,36 Z");
            d.Fill(L(0, "#BDEBFF", 0, "#3FA9E0", .45, "#1A78B4", .55, "#5FC4EE", 1), h); d.Line(Pn("#0F4F7C", 5), h); d.Pop();
        }
        static void Sheet(D d, double x, double y, double w, double h)
        {
            d.Fill(S("#5A3A00", .28), G($"M{x + 6},{y + 8} h{w} v{h} h{-w} Z").Clone()); d.Fill(L(70, "#FFFFFF", 0, "#D8ECF7", 1), RR(x, y, w, h, 4)); d.Line(Pn("#5E92AE", 2.5), RR(x, y, w, h, 4));
            for (int i = 0; i < 6; i++) d.Fill(S(i == 0 ? "#1B86C4" : "#8DB9CF"), RR(x + 11, y + 14 + i * 13.5, i == 0 ? w * .45 : i == 5 ? w * .5 : w - 22, 5.5, 2));
        }
        static void DownArrow(D d)
        {
            var a = G("M134,96 h44 v46 h28 L156,200 L106,142 h28 Z"); d.PushTransform(new TranslateTransform(3, 6)); d.Fill(S("#4A3000", .35), a); d.Pop();
            d.Fill(L(90, "#BDF28A", 0, "#52C13C", .5, "#1E8B2B", 1), a); d.Fill(L(90, "#FFFFFF@.85", 0, "#FFFFFF@.1", 1), G("M140,102 h16 v90 L118,148 h22 Z")); d.Line(Pn("#0F5E1C", 3.5), a);
        }
        static void Note(D d, double cx, double cy, double k)
        {
            d.PushTransform(new TranslateTransform(cx - 128, cy - 128)); d.PushTransform(new ScaleTransform(k, k, 128, 128));
            var n = Or(Or(new EllipseGeometry(new Point(102, 172), 25, 18, new RotateTransform(-20, 102, 172)), new EllipseGeometry(new Point(168, 156), 25, 18, new RotateTransform(-20, 168, 156))), G("M114,84 L192,66 L192,156 L180,156 L180,96 L126,108 L126,172 L114,172 Z"));
            d.PushTransform(new TranslateTransform(4, 6)); d.Fill(S("#062A40", .35), n); d.Pop(); d.Fill(L(80, "#8FE3FF", 0, "#1C9BE0", .45, "#0A4F9E", 1), n); d.Fill(L(90, "#FFFFFF@.8", 0, "#FFFFFF@0", 1), G("M118,88 L188,72 L188,84 L118,100 Z")); d.Fill(S("#FFFFFF", .55), new EllipseGeometry(new Point(96, 164), 11, 5, new RotateTransform(-20, 96, 164))); d.Fill(S("#FFFFFF", .55), new EllipseGeometry(new Point(162, 148), 11, 5, new RotateTransform(-20, 162, 148))); d.Line(Pn("#073A73", 3), n); d.Pop(); d.Pop();
        }
        public static void Photo(D d, double x, double y, double w, double h)
        {
            d.Fill(S("#04273A", .3), RR(x + 4, y + 6, w, h, w * .04)); d.Fill(L(90, "#FFFFFF", 0, "#DDEDF6", 1), RR(x, y, w, h, w * .035)); d.Line(Pn("#6B95AC", Math.Max(2, w * .015)), RR(x, y, w, h, w * .035));
            double m = w * .06, iw = w - 2 * m, ih = h - 2 * m, ix = x + m, iy = y + m; var r = new RectangleGeometry(new Rect(ix, iy, iw, ih)); d.PushClip(r); d.PushTransform(new TranslateTransform(ix, iy)); d.PushTransform(new ScaleTransform(iw / 100, ih / 70));
            d.Fill(L(90, "#1B7FD4", 0, "#7FD6F7", .6, "#D9F7FF", 1), RR(0, 0, 100, 70, 0)); d.Fill(R(.5, .5, .5, "#FFFFFF", 0, "#FFF6B0", .35, "#FFF1A0@0", 1), El(78, 16, 17, 17)); d.Fill(S("#FFFFFF", .85), Or(Or(El(26, 20, 13, 6), El(35, 16, 9, 7)), El(43, 21, 10, 5)));
            d.Fill(L(90, "#4DB06A", 0, "#1F7A4C", 1), G("M0,44 L22,26 L40,42 L62,22 L100,48 L100,70 L0,70 Z")); d.Fill(L(90, "#B7EF63", 0, "#4CAF35", 1), G("M0,52 C24,40 52,62 100,44 L100,70 L0,70 Z")); d.Fill(L(90, "#FFFFFF@.55", 0, "#FFFFFF@.05", 1), G("M0,0 H100 V20 C60,40 30,22 0,36 Z")); d.Pop(); d.Pop(); d.Pop();
        }
        static void Film(D d, double x, double y, double w, double h)
        {
            d.Fill(S("#04273A", .35), RR(x + 4, y + 6, w, h, 7)); d.Fill(L(90, "#5B7282", 0, "#22323E", .5, "#111B23", 1), RR(x, y, w, h, 7));
            for (int i = 0; i < 5; i++) { double yy = y + h * (.075 + i * .18); d.Fill(S("#E8F6FC"), RR(x + w * .05, yy, w * .1, h * .1, 2)); d.Fill(S("#E8F6FC"), RR(x + w * .85, yy, w * .1, h * .1, 2)); }
            d.Fill(L(90, "#9BE8FF", 0, "#1D8FD0", .6, "#0A4F8F", 1), RR(x + w * .2, y + h * .08, w * .6, h * .84, 3)); d.Fill(L(90, "#FFFFFF", 0, "#CFF1FF", 1), G(FormattableString.Invariant($"M{x + w * .4},{y + h * .28} L{x + w * .66},{y + h * .5} L{x + w * .4},{y + h * .72} Z")));
            d.Fill(L(90, "#FFFFFF@.5", 0, "#FFFFFF@.03", 1), RR(x + 2, y + 2, w - 4, h * .42, 5)); d.Line(Pn("#0A141B", 2.5), RR(x, y, w, h, 7));
        }
        static void Person(D d, double cx, double cy, double k)
        {
            d.PushTransform(new TranslateTransform(cx - 128, cy - 128)); d.PushTransform(new ScaleTransform(k, k, 128, 128)); d.Fill(S("#4A3000", .3), El(132, 200, 66, 12));
            var b = G("M66,196 C66,150 96,134 128,134 C160,134 190,150 190,196 Q128,214 66,196 Z"); d.Fill(L(90, "#A6EE8A", 0, "#43B649", .5, "#167A38", 1), b); d.Fill(L(90, "#FFFFFF@.7", 0, "#FFFFFF@0", 1), G("M78,176 C84,148 106,140 128,140 C150,140 172,148 178,176 C150,160 106,160 78,176 Z")); d.Line(Pn("#0E5427", 3.5), b);
            d.Fill(R(.38, .3, .8, "#FFF4E2", 0, "#F8CF9F", .55, "#D59A5E", 1), El(128, 96, 37, 41)); d.Fill(L(90, "#FFFFFF@.75", 0, "#FFFFFF@0", 1), El(124, 78, 25, 17)); d.Line(Pn("#94602C", 3), El(128, 96, 37, 41)); d.Pop(); d.Pop();
        }
        static void Monitor(D d, double x, double y, double w, double h, bool small)
        {
            double b = w * .05, cx = x + w / 2, by = y + h;
            d.Fill(L(0, "#8FA6B4", 0, "#EAF4F9", .5, "#7E97A6", 1), G(FormattableString.Invariant($"M{cx - w * .09},{by - 2} L{cx + w * .09},{by - 2} L{cx + w * .13},{by + h * .16} L{cx - w * .13},{by + h * .16} Z")));
            d.Fill(L(90, "#FFFFFF", 0, "#A9BECB", 1), El(cx, by + h * .17, w * .27, h * .065)); d.Line(Pn("#5F7988", 2), El(cx, by + h * .17, w * .27, h * .065));
            if (small) d.Fill(S("#04273A", .3), RR(x + 3, y + 5, w, h, w * .05)); d.Fill(L(90, "#5D7180", 0, "#26343F", .5, "#0F1A22", 1), RR(x, y, w, h, w * .05));
            var s = RR(x + b, y + b, w - 2 * b, h - 2 * b, w * .02); d.PushClip(s); d.PushTransform(new TranslateTransform(x + b, y + b)); d.PushTransform(new ScaleTransform((w - 2 * b) / 100, (h - 2 * b) / 62));
            d.Fill(R(.6, .15, 1.1, "#C9FBFF", 0, "#46C4EC", .35, "#0E74C4", .75, "#07407F", 1), RR(0, 0, 100, 62, 0)); d.Fill(L(0, "#3FBE5A@.95", 0, "#B6F08C@.9", .6, "#4CC79A@.4", 1), G("M0,50 C28,30 58,58 100,30 L100,62 L0,62 Z")); d.Fill(L(0, "#FFFFFF@.7", 0, "#FFFFFF@0", 1), G("M0,48 C28,28 58,56 100,28 L100,31 C58,60 28,33 0,52 Z")); d.Fill(L(90, "#FFFFFF@.6", 0, "#FFFFFF@.08", 1), G("M0,0 H100 L100,10 C64,34 30,26 0,34 Z")); d.Pop(); d.Pop(); d.Pop();
            d.Line(new Pen(L(90, "#FFFFFF@.85", 0, "#FFFFFF@.1", .5, "#FFFFFF@.3", 1), Math.Max(1.5, w * .012)), RR(x + 2.5, y + 2.5, w - 5, h - 5, w * .042)); d.Line(Pn("#0B151C", 2), RR(x, y, w, h, w * .05));
        }
        static void Computer(D d) { d.Shadow(128, 222, 108, 18, .5); Monitor(d, 18, 34, 220, 150, false); }
        public static void Globe(D d, double cx, double cy, double r)
        {
            d.PushTransform(new TranslateTransform(cx - 128, cy - 128)); d.PushTransform(new ScaleTransform(r / 100, r / 100, 128, 128)); var c = El(128, 128, 100, 100); d.Fill(R(.42, .36, .72, "#D4FBFF", 0, "#4CC4EE", .38, "#1274C2", .78, "#083F7C", 1), c); d.PushClip(c);
            d.Fill(L(80, "#C9F58C", 0, "#4FB545", .5, "#1D7C3C", 1), G("M44,78 C64,40 104,34 126,44 C140,56 122,68 110,72 C118,86 98,92 92,104 C84,118 66,112 58,100 C52,96 40,92 44,78 Z M106,124 C126,112 156,122 158,140 C158,160 138,172 132,196 C126,214 112,196 112,178 C112,160 96,140 106,124 Z M162,62 C184,54 212,78 226,104 C230,130 214,150 200,142 C188,130 178,122 172,106 C160,94 152,74 162,62 Z"));
            d.Line(Pn("#FFFFFF", 2.5, .3), G("M28,128 H228 M128,28 V228 M128,28 C66,72 66,184 128,228 M128,28 C190,72 190,184 128,228 M44,78 C96,100 160,100 212,78 M44,178 C96,156 160,156 212,178")); d.Pop();
            d.Fill(L(90, "#FFFFFF@.88", 0, "#FFFFFF@.1", 1), G("M128,34 C178,34 210,66 216,100 C186,120 158,104 128,106 C98,104 70,120 40,100 C46,66 78,34 128,34 Z")); d.Line(Pn("#07335F", 4), c); d.Line(new Pen(L(90, "#FFFFFF@.6", 0, "#FFFFFF@0", .5, "#C9FAFF@.8", 1), 4), El(128, 128, 95, 95)); d.Pop(); d.Pop();
        }
        static void Network(D d) { d.Shadow(128, 224, 110, 17, .5); Globe(d, 160, 90, 74); Monitor(d, 14, 92, 142, 96, true); }
        static void Bin(D d, bool full)
        {
            d.Shadow(128, 228, 84, 15, .5); d.Fill(L(90, "#3B6E8C@.75", 0, "#9BD2EA@.55", 1), El(128, 62, 80, 19));
            if (full)
            {
                void Paper(string p, string a, string b) { var g = G(p); d.Fill(L(60, a, 0, b, 1), g); d.Line(Pn("#6F9BB3", 2), g); }
                Paper("M66,72 L58,38 L88,22 L112,36 L108,74 Z", "#FFFFFF", "#C9DFEC"); Paper("M100,74 L98,30 L128,14 L156,30 L150,76 Z", "#F6FCFF", "#B8D6E6"); Paper("M144,74 L152,34 L184,30 L196,58 L186,76 Z", "#FFFFFF", "#CFE4EF"); d.Line(Pn("#8FB4C8", 2), G("M72,40 L88,56 L104,44 M112,26 L126,46 L146,34 M160,42 L170,58 L188,48"));
            }
            var body = G("M48,62 C60,84 196,84 208,62 L188,216 C176,232 80,232 68,216 Z"); d.Fill(L(0, "#5FAECF@.82", 0, "#E8FAFF@.62", .22, "#8FD3EC@.55", .5, "#D7F5FF@.6", .78, "#4B9CC0@.85", 1), body);
            d.Fill(L(90, "#FFFFFF@.5", 0, "#FFFFFF@0", .5, "#BDF3FF@.45", 1), body); d.Fill(L(90, "#FFFFFF@.9", 0, "#FFFFFF@.12", 1), G("M62,86 C70,90 78,92 88,93 L98,214 C88,212 82,210 78,206 Z"));
            d.PushTransform(new TranslateTransform(134, 154)); for (int i = 0; i < 3; i++) { d.PushTransform(new RotateTransform(i * 120)); var a = G("M-14,-42 L10,-42 L24,-18 L34,-24 L26,8 L-6,-1 L5,-7 L-3,-22 L-15,-3 L-33,-13 Z"); d.Fill(L(90, "#C7F58A", 0, "#46B236", .6, "#187A2B", 1), a); d.Line(Pn("#0F5E22", 2.2), a); d.Pop(); } d.Pop();
            d.Line(Pn("#2D6F90", 3), body); d.Line(new Pen(L(0, "#4C8FAF", 0, "#FFFFFF", .3, "#A9DDF1", .6, "#3F83A5", 1), 9), G("M48,62 C48,38 208,38 208,62 C208,86 48,86 48,62 Z")); d.Line(Pn("#2D6F90", 2), El(128, 62, 85, 22)); if (full) { d.PushClip(new RectangleGeometry(new Rect(0, 62, 256, 40))); d.Line(new Pen(L(0, "#4C8FAF", 0, "#FFFFFF", .3, "#A9DDF1", .6, "#3F83A5", 1), 9), El(128, 62, 80, 19)); d.Pop(); }
        }
        public static void Gear(D d, double cx, double cy, double r, string hi, string lo)
        {
            Geometry g = El(cx, cy, r * .78, r * .78); for (int i = 0; i < 8; i++) { var t = G(FormattableString.Invariant($"M{cx - r * .2},{cy - r} L{cx + r * .2},{cy - r} L{cx + r * .28},{cy - r * .6} L{cx - r * .28},{cy - r * .6} Z")).Clone(); t.Transform = new RotateTransform(i * 45, cx, cy); g = Or(g, t); } g = Minus(g, El(cx, cy, r * .33, r * .33));
            d.PushTransform(new TranslateTransform(r * .05, r * .09)); d.Fill(S("#04273A", .3), g); d.Pop(); d.Fill(L(90, "#FFFFFF", 0, hi, .35, lo, 1), g); d.Fill(L(90, "#FFFFFF@.75", 0, "#FFFFFF@.05", 1), And(g, El(cx, cy - r * .62, r * 1.1, r * .62))); d.Line(new Pen(S(lo), Math.Max(2, r * .045)), g);
        }
        static void SettingsGear(D d) { d.Shadow(128, 228, 96, 15, .45); Gear(d, 112, 116, 100, "#A9C9DA", "#4E7489"); Gear(d, 186, 184, 58, "#8FE0F4", "#1580B8"); }
        static void ControlPanel(D d)
        {
            d.Shadow(128, 226, 108, 16, .5); d.Fill(L(90, "#D9F6FF", 0, "#6FC5EA", .5, "#1B7DB8", 1), RR(16, 32, 224, 184, 14)); d.Fill(L(90, "#FFFFFF@.85", 0, "#FFFFFF@.1", 1), RR(20, 36, 216, 26, 10)); d.Fill(L(90, "#FFFFFF", 0, "#E4F1F8", 1), RR(28, 64, 200, 140, 6)); d.Line(Pn("#0C4C78", 3), RR(16, 32, 224, 184, 14)); d.Line(Pn("#FFFFFF", 2.5, .8), RR(19.5, 35.5, 217, 177, 11)); d.Line(Pn("#7FA9BF", 2), RR(28, 64, 200, 140, 6));
            d.Fill(R(.4, .3, .8, "#C9F7FF", 0, "#2FA3DF", .6, "#0B5A9E", 1), El(82, 116, 36, 36)); d.Fill(L(90, "#E9FFB5", 0, "#58B934", 1), G("M82,116 L82,80 A36,36 0 0 1 116,128 Z")); d.Line(Pn("#FFFFFF", 3), G("M82,116 L82,80 M82,116 L116,128")); d.Line(Pn("#0A4878", 2.5), El(82, 116, 36, 36));
            string[] col = { "#FFB52E", "#37B4E6", "#58B934" }; double[] pos = { .3, .72, .48 }; for (int i = 0; i < 3; i++) { double y = 90 + i * 30; d.Fill(L(90, "#9DB8C6", 0, "#E7F2F7", 1), RR(134, y - 4, 80, 8, 4)); d.Fill(L(90, "#FFFFFF", 0, col[i], .55, col[i], 1), El(134 + 80 * pos[i], y, 11, 11)); d.Line(Pn("#3E5F70", 2), El(134 + 80 * pos[i], y, 11, 11)); } d.Fill(S("#9FBFCE"), G("M44,174 h100 v7 h-100 Z M44,187 h66 v6 h-66 Z")); d.Fill(L(90, "#C7F58A", 0, "#46B236", 1), RR(172, 172, 42, 22, 6)); d.Line(Pn("#1C6E24", 2), RR(172, 172, 42, 22, 6));
        }
        static void Drive(D d, Action<D> emblem)
        {
            d.Shadow(128, 220, 118, 18, .5); var top = G("M52,96 L204,96 L244,164 L12,164 Z"); var front = G("M12,164 L244,164 L244,196 Q244,208 232,208 L24,208 Q12,208 12,196 Z");
            d.Fill(L(90, "#FFFFFF", 0, "#CBDDE7", .6, "#9DB6C4", 1), top); d.Fill(L(30, "#FFFFFF@.9", 0, "#FFFFFF@0", .55), top); d.Fill(L(90, "#F2F9FC", 0, "#A9C0CD", .2, "#6E8A9A", .6, "#8DA7B5", 1), front); d.Line(Pn("#4A6574", 3), top); d.Line(Pn("#4A6574", 3), front); d.Line(Pn("#FFFFFF", 2.5, .9), G("M16,167 L240,167"));
            d.Fill(S("#1F3644"), RR(26, 181, 118, 13, 4)); d.Fill(L(0, "#5FE3F7", 0, "#2AA7E0", 1), RR(28, 183, 72, 9, 3)); d.Fill(R(.5, .5, .5, "#F2FFE0", 0, "#7BE04A", .4, "#54C12A@0", 1), El(216, 187, 17, 17)); d.Fill(S("#A9F56B"), El(216, 187, 6, 6)); emblem?.Invoke(d);
        }
        static void Usb(D d)
        {
            d.Shadow(128, 222, 100, 16, .45); d.PushTransform(new RotateTransform(-32, 128, 128)); d.Fill(L(90, "#FFFFFF", 0, "#B4C8D3", .5, "#7C95A3", 1), RR(188, 98, 56, 60, 4)); d.Fill(S("#3E5564"), G("M208,110 h14 v12 h-14 Z M208,134 h14 v12 h-14 Z")); d.Line(Pn("#4A6574", 3), RR(188, 98, 56, 60, 4)); d.Fill(L(90, "#B9F3FF", 0, "#35B4E8", .45, "#0C66AE", .55, "#2E9AD6", 1), RR(14, 84, 178, 88, 22)); d.Fill(L(90, "#FFFFFF@.9", 0, "#FFFFFF@.15", 1), RR(24, 90, 158, 34, 15)); d.Line(Pn("#07406F", 3.5), RR(14, 84, 178, 88, 22)); d.Fill(R(.5, .5, .5, "#F2FFE0", 0, "#7BE04A", .5, "#54C12A@0", 1), El(44, 142, 13, 13)); d.Pop();
        }
        static void Disc(D d)
        {
            d.Shadow(128, 230, 96, 14, .45); var ring = Minus(El(128, 124, 104, 104), El(128, 124, 15, 15)); d.Fill(L(45, "#F7FCFF", 0, "#B9CBD6", .5, "#E8F3F8", 1), ring); string[] h = { "#FF9FC0", "#FFE08A", "#A5F2A0", "#7FE3F7", "#A9A7F5" };
            for (int s = 0; s < 2; s++) for (int i = 0; i < 5; i++) { double a0 = (s * 180 + 200 + i * 15) * Math.PI / 180, a1 = a0 + 17 * Math.PI / 180; d.Fill(S(h[i], .5), And(ring, G(FormattableString.Invariant($"M128,124 L{128 + 150 * Math.Cos(a0)},{124 + 150 * Math.Sin(a0)} L{128 + 150 * Math.Cos(a1)},{124 + 150 * Math.Sin(a1)} Z")))); }
            d.Fill(L(90, "#FFFFFF@.6", 0, "#FFFFFF@0", 1), And(ring, El(128, 74, 92, 52))); d.Line(Pn("#5C7888", 3), ring); d.Fill(S("#DDEBF2", .9), Minus(El(128, 124, 36, 36), El(128, 124, 15, 15))); d.Line(Pn("#8AA5B3", 2), El(128, 124, 36, 36));
        }
        static void Page(D d, Action<D> content)
        {
            d.Shadow(128, 236, 84, 13, .45); var p = G("M46,14 L160,14 L210,64 L210,232 L46,232 Z"); d.Fill(L(70, "#FFFFFF", 0, "#F4FAFD", .5, "#CFE3EE", 1), p); content?.Invoke(d); d.Line(Pn("#6A93A9", 3), p); var f = G("M160,14 L210,64 L160,64 Z"); d.Fill(L(45, "#8FB4C7", 0, "#F4FBFF", 1), f); d.Line(Pn("#6A93A9", 3), f); d.Line(Pn("#FFFFFF", 2.5, .9), G("M50,228 L50,18 L156,18"));
        }
        static void Lines(D d, double x, double y, double w, int n) { for (int i = 0; i < n; i++) d.Fill(S(i == 0 ? "#1B86C4" : "#93B9CC"), RR(x, y + i * 20, i == 0 ? w * .6 : i == n - 1 ? w * .55 : w, 8, 3)); }
        static void ScriptBox(D d) { d.Fill(L(90, "#3E5868", 0, "#142430", .5, "#0A151D", 1), RR(68, 100, 120, 92, 8)); d.Fill(L(90, "#FFFFFF@.45", 0, "#FFFFFF@.04", 1), RR(71, 103, 114, 38, 6)); d.Line(Pn("#7DF0A2", 9), G("M86,128 L104,144 L86,160 M116,164 L148,164")); d.Line(Pn("#0A151D", 2.5), RR(68, 100, 120, 92, 8)); }
        static void Zip(D d) { for (int i = 0; i < 7; i++) { d.Fill(L(90, "#B9CCD6", 0, "#6D8B9B", 1), RR(i % 2 == 0 ? 112 : 128, 18 + i * 17, 18, 11, 2)); } var b = RR(104, 138, 50, 66, 10); d.Fill(L(90, "#FFF0B0", 0, "#F5B22C", .5, "#C9850F", 1), b); d.Fill(S("#7A4A00", .75), RR(118, 170, 22, 24, 5)); d.Fill(L(90, "#FFFFFF@.8", 0, "#FFFFFF@.1", 1), RR(108, 142, 42, 20, 7)); d.Line(Pn("#8E5A06", 3), b); }
        static void AppWindow(D d) { d.Shadow(128, 224, 108, 16, .5); d.Fill(L(90, "#D9F6FF", 0, "#6FC5EA", .4, "#1B7DB8", 1), RR(18, 38, 220, 176, 13)); d.Fill(L(90, "#FFFFFF@.9", 0, "#FFFFFF@.1", 1), RR(22, 42, 212, 22, 9)); d.Fill(L(90, "#FFB59A", 0, "#D9401F", 1), RR(202, 44, 26, 16, 4)); d.Fill(L(90, "#FFFFFF", 0, "#E1F0F8", 1), RR(30, 70, 196, 132, 5)); AppOrb(d, 128, 136, 46); d.Line(Pn("#0C4C78", 3), RR(18, 38, 220, 176, 13)); }
        static void Restore(D d) { d.Shadow(128, 228, 92, 14, .45); d.Fill(R(.42, .3, .85, "#E8FFD0", 0, "#74CF4B", .45, "#1F8A34", .85, "#0E5C26", 1), El(128, 124, 104, 104)); d.Line(new Pen(S("#FFFFFF"), 19) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Flat }, G("M178,150 A54,54 0 1 1 164,84")); d.Fill(S("#FFFFFF"), G("M184,58 L188,116 L132,104 Z")); d.Fill(L(90, "#FFFFFF@.7", 0, "#FFFFFF@.05", 1), G("M128,26 C180,26 214,60 220,98 C190,116 160,104 128,104 C96,104 66,116 36,98 C42,60 76,26 128,26 Z")); d.Line(Pn("#0A4A1D", 4), El(128, 124, 104, 104)); }
        static void Magnifier(D d) { d.Shadow(120, 226, 80, 12, .35); d.Line(new Pen(L(0, "#F7C04A", 0, "#A9670A", 1), 30) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, G("M158,162 L214,218")); d.Fill(R(.4, .3, .8, "#FFFFFF@.85", 0, "#9BE4FA@.6", .6, "#2E9AD6@.65", 1), El(104, 104, 74, 74)); d.Line(new Pen(L(90, "#FFFFFF", 0, "#7C95A3", 1), 15), El(104, 104, 76, 76)); d.Line(Pn("#3E5564", 3), El(104, 104, 84, 84)); d.Fill(L(90, "#FFFFFF@.9", 0, "#FFFFFF@0", 1), El(92, 76, 40, 26)); }
    }
}
