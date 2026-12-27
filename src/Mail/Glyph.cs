using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace FrutigerAero.MailApp
{
    /// <summary>The small pictures of the mail program, drawn with the gloss of the period on a field of 24 by 24.</summary>
    static class Glyph
    {
        static readonly Dictionary<string, ImageSource> Made = new Dictionary<string, ImageSource>();
        static Color C(string s) => (Color)ColorConverter.ConvertFromString(s); static Brush V(params string[] c) { var g = new GradientStopCollection(); for (int i = 0; i < c.Length; i++) g.Add(new GradientStop(C(c[i]), c.Length == 1 ? 0 : i / (c.Length - 1.0))); return new LinearGradientBrush(g, 90); }
        /// <summary>Light above, darker from the middle on: the glass of Windows Vista.</summary>
        static Brush Gloss(string top, string upper, string lower, string bottom) => new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(top), 0), new GradientStop(C(upper), .5), new GradientStop(C(lower), .5), new GradientStop(C(bottom), 1) }, 90);
        static Drawing D(string path, Brush fill, string line = null, double width = 1) => new GeometryDrawing(fill, line == null ? null : new Pen(new SolidColorBrush(C(line)), width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse(path));
        static Drawing At(double x, double y, double k, params Drawing[] d) { var g = new DrawingGroup { Transform = new TransformGroup { Children = { new ScaleTransform(k, k), new TranslateTransform(x, y) } } }; foreach (var i in d) g.Children.Add(i); return g; }

        static readonly Brush Paper = V("#FFFFFF", "#F4F9FE", "#D3E5F5"), Shade = V("#FFFFFF", "#C9DFF2"); const string Line = "#5B86AE";
        static Drawing[] Closed(string line = Line, Brush paper = null) => new[] { D("M2.5,5.5 H21.5 V18.5 H2.5 Z", paper ?? Paper, line), D("M2.8,18.2 L10,11.6 M21.2,18.2 L14,11.6", null, "#9DBBD6", .9), D("M2.7,5.7 L12,13.6 L21.3,5.7 Z", Shade, line, .95) };
        static Drawing[] Open() => new[] { D("M2.5,9.5 L12,2.6 L21.5,9.5 V20.5 H2.5 Z", V("#C2D8EB", "#A9C6DF"), Line), D("M5,5.6 H19 V15 H5 Z", V("#FFFFFF", "#EEF5FB"), "#A8C2DA", .8), D("M7,8 H17 M7,10.2 H17 M7,12.4 H13", null, "#8FB2D1", .9), D("M2.5,9.8 L12,16.2 L21.5,9.8 V20.5 H2.5 Z", Paper, Line), D("M2.8,20.2 L10,14.9 M21.2,20.2 L14,14.9", null, "#9DBBD6", .9) };
        static Drawing Left(string a, string b, string c, string d, string line) => D("M9.5,3 L1.5,10 L9.5,17 V13 C15,12.6 19,14.4 21.8,19.5 C21.6,11.5 16.8,7.3 9.5,7 Z", Gloss(a, b, c, d), line);
        static Drawing Arrow(string path) => D(path, Gloss("#D5F5B8", "#7CCB4E", "#4DAA28", "#9BE06A"), "#2F7A17");
        static readonly Drawing Cross = D("M4,7 L7,4 L12,9 L17,4 L20,7 L15,12 L20,17 L17,20 L12,15 L7,20 L4,17 L9,12 Z", Gloss("#FFC2B8", "#F0634E", "#D8301C", "#F47A62"), "#9A1B0C");
        static Drawing Tray(string line = "#4F7EA8") => D("M2.5,12.5 L5.2,5 H18.8 L21.5,12.5 V20 H2.5 Z", V("#E8F3FC", "#B9D6EE"), line); static Drawing Lip() => D("M2.5,12.5 H8 L9.6,15.3 H14.4 L16,12.5 H21.5 V20 H2.5 Z", Gloss("#FFFFFF", "#DCECF8", "#BFDAF0", "#E1F0FB"), "#4F7EA8");

        public static ImageSource Get(string name)
        {
            if (Made.TryGetValue(name, out var i)) return i; var g = new DrawingGroup(); g.Children.Add(D("M0,0 H24 V24 H0 Z", Brushes.Transparent)); foreach (var d in Make(name)) g.Children.Add(d); g.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 24, 24)); i = new DrawingImage(g); i.Freeze(); return Made[name] = i;
        }
        static IEnumerable<Drawing> Make(string n)
        {
            switch (n)
            {
                case "unread": return Closed("#B07A12", V("#FFFDF0", "#FFF0BE", "#FBD878"));
                case "read": return Open();
                case "answered": return new[] { At(0, 0, 1, Open()), At(11, 11, .56, Left("#E6D6FF", "#A884E8", "#7F55CF", "#B99CF0", "#4F2E91")) };
                case "new": return new[] { At(0, 2.5, .9, Closed()), At(10.5, 0, .58, D("M12,0 L14.8,8 L23,8.4 L16.6,13.6 L18.8,21.8 L12,17 L5.2,21.8 L7.4,13.6 L1,8.4 L9.2,8 Z", V("#FFF7BF", "#FFC21F"), "#B87800")) };
                case "reply": return new[] { Left("#E6D6FF", "#A884E8", "#7F55CF", "#B99CF0", "#4F2E91") };
                case "all": return new[] { At(4.6, -1.2, .82, Left("#D6E9FF", "#84B4E8", "#5586CF", "#9CC4F0", "#2E5791")), At(-.6, 3.6, .9, Left("#E6D6FF", "#A884E8", "#7F55CF", "#B99CF0", "#4F2E91")) };
                case "forward": return new[] { new DrawingGroup { Transform = new ScaleTransform(-1, 1, 12, 0), Children = { Left("#CDEBFF", "#5FB2EC", "#2B86D0", "#7CC6F4", "#15568F") } } };
                case "delete": return new[] { Cross };
                case "junk": return new[] { At(0, 0, .92, Closed()), At(10.5, 10.5, .56, D("M12,1 A11,11 0 1 0 12.01,1 Z M12,5.2 A6.8,6.8 0 1 1 11.99,5.2 Z", Gloss("#FFC2B8", "#F0634E", "#D8301C", "#F47A62"), "#9A1B0C"), D("M7,7 L17,17", null, "#D8301C", 3.4)) };
                case "sync": return new[] { At(0, 1.5, .86, Closed()), At(12, 0, .5, Arrow("M12,1 L22,12 H16 V22 H8 V12 H2 Z")), At(12, 12, .5, D("M12,23 L2,12 H8 V2 H16 V12 H22 Z", Gloss("#CDEBFF", "#5FB2EC", "#2B86D0", "#7CC6F4"), "#15568F")) };
                case "send": return new[] { At(0, 5, .8, Closed()), At(10.4, 0, .58, Arrow("M12,1 L22,12 H16 V22 H8 V12 H2 Z")) };
                case "move": return new[] { D("M2,6 H9 L11,8 H20 V19 H2 Z", Gloss("#FFF6CF", "#FBE08A", "#F3CB57", "#FBE59B"), "#B08A24"), At(11, 9.5, .56, D("M12,2 L23,12 L12,22 V16 H1 V8 H12 Z", Gloss("#CDEBFF", "#5FB2EC", "#2B86D0", "#7CC6F4"), "#15568F")) };
                case "folder": return new[] { D("M2,5.5 H9 L11,7.5 H21.5 V19 H2 Z", V("#F7D877", "#E9BE4A"), "#B08A24"), D("M2,9 H22 L21.5,19 H2.5 Z", Gloss("#FFF9DC", "#FBE59B", "#F6D568", "#FCEBAF"), "#B08A24") };
                case "picture": return new[] { D("M2,4 H22 V20 H2 Z", Paper, Line), D("M4,6 H20 V18 H4 Z", V("#8FD0F5", "#D8F1FC", "#F4FBEA")), D("M4,15 C8,10 11,11 14,14 C16,12 18,12 20,14 V18 H4 Z", Gloss("#B4E58E", "#7CCB4E", "#4DAA28", "#7CCB4E")), D("M16,7.6 A1.9,1.9 0 1 0 16.01,7.6 Z", V("#FFF7BF", "#FFC21F")) };
                case "inbox": return new[] { Tray(), Lip(), At(6, 0, .5, D("M12,23 L2,12 H8 V2 H16 V12 H22 Z", Gloss("#CDEBFF", "#5FB2EC", "#2B86D0", "#7CC6F4"), "#15568F")) };
                case "outbox": return new[] { Tray(), Lip(), At(6, 0, .5, Arrow("M12,1 L22,12 H16 V22 H8 V12 H2 Z")) };
                case "sent": return new[] { At(1.5, 0, .88, Closed()), At(9.5, 10.5, .58, D("M12,2 L23,12 L12,22 V16 H1 V8 H12 Z", Gloss("#D5F5B8", "#7CCB4E", "#4DAA28", "#9BE06A"), "#2F7A17")) };
                case "drafts": return new[] { D("M4.5,2.5 H15 L19.5,7 V21.5 H4.5 Z", Paper, Line), D("M15,2.5 V7 H19.5 Z", Shade, Line, .8), D("M7.5,10 H16.5 M7.5,12.6 H16.5 M7.5,15.2 H12", null, "#8FB2D1", .9), D("M20.5,9.5 L22.8,11.8 L14.2,20.4 L11,21.2 L11.8,18 Z", V("#FFE79A", "#F2A71B"), "#A06A00", .9) };
                case "archive": return new[] { D("M3.5,8.5 H20.5 V20.5 H3.5 Z", Gloss("#F2FAFF", "#CBE2F4", "#AFD0EA", "#D3E8F8"), Line), D("M2,4 H22 V8.5 H2 Z", V("#FFFFFF", "#BCD8EE"), Line), D("M9,11.5 H15 V13.5 H9 Z", V("#8FB2D1", "#6E97BC")) };
                case "flag": return new[] { D("M6,2.5 V21.5", null, "#6A5236", 1.8), D("M6.8,3.5 C11,1.5 13,6 19.5,3.6 V12.4 C13,14.8 11,10.4 6.8,12.4 Z", Gloss("#FFC2B8", "#F0634E", "#D8301C", "#F47A62"), "#9A1B0C") };
                case "noflag": return new[] { D("M6,2.5 V21.5", null, "#608095A5", 1.6), D("M6.8,3.5 C11,1.5 13,6 19.5,3.6 V12.4 C13,14.8 11,10.4 6.8,12.4 Z", null, "#608095A5") };
                case "clip": return new[] { D("M16.5,6.5 L9,14 A2.4,2.4 0 0 0 12.4,17.4 L20,9.8 A4.4,4.4 0 0 0 13.8,3.6 L5.8,11.6 A6.3,6.3 0 0 0 14.7,20.5 L20.2,15", null, "#4C6A84", 1.7) };
                case "print": return new[] { D("M6.5,2.5 H17.5 V9 H6.5 Z", Paper, Line), D("M2.5,9 H21.5 V17.5 H2.5 Z", Gloss("#F4F8FB", "#CFDCE6", "#B4C6D4", "#D6E3EC"), "#5A7488"), D("M6.5,14 H17.5 V21.5 H6.5 Z", Paper, Line), D("M8.5,16.5 H15.5 M8.5,18.8 H13", null, "#8FB2D1", .9), D("M18.2,11 h1.4 v1.4 h-1.4 Z", V("#8BE05A")) };
                case "people": return new[] { D("M12,3 A4.4,4.8 0 1 0 12.01,3 Z", V("#FFE9D0", "#F0BE8C"), "#A87442"), D("M3.5,21 C3.5,15 7,13.4 12,13.4 C17,13.4 20.5,15 20.5,21 Z", Gloss("#CDEBFF", "#5FB2EC", "#2B86D0", "#7CC6F4"), "#15568F") };
                case "web": return new[] { D("M12,2 A10,10 0 1 0 12.01,2 Z", Gloss("#D8F1FF", "#6DBDF0", "#2F8AD2", "#8CD0F6"), "#15568F"), D("M2.4,12 H21.6 M4,7 H20 M4,17 H20 M12,2.2 C6.5,7 6.5,17 12,21.8 C17.5,17 17.5,7 12,2.2", null, "#B0FFFFFF", .9) };
                case "info": return new[] { D("M12,2 A10,10 0 1 0 12.01,2 Z", Gloss("#D8F1FF", "#6DBDF0", "#2F8AD2", "#8CD0F6"), "#15568F"), D("M12,6 h.01", null, "#FFFFFF", 3), D("M12,10.8 V17.5", null, "#FFFFFF", 2.6) };
                case "warn": return new[] { D("M12,2.5 L22.5,21 H1.5 Z", Gloss("#FFF6BF", "#FFDD55", "#F7BE1E", "#FFE27A"), "#A87400"), D("M12,9 V14.6 M12,17.8 h.01", null, "#4A3400", 2.2) };
                default: throw new ArgumentException(n);
            }
        }
    }
}
