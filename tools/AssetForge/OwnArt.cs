using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static AssetForge.AppArt;
using static AssetForge.Draw;
using D = System.Windows.Media.DrawingContext;

namespace AssetForge
{
    /// <summary>
    /// Icons for the programs of this theme and for programs that come with Windows. They say what a program is for (a sheet with a grid, a globe, a gamepad)
    /// and take nothing from the marks of Microsoft: no window flag, no product letters, no shapes of its logos.
    /// </summary>
    static class OwnArt
    {
        /// <summary>A leaf of paper with a glass plate that shows what the document is made of. The picture is drawn around 82, 126.</summary>
        static Action<D> Doc(string hi, string mid, string lo, Action<D> picture) => d =>
        {
            d.Shadow(136, 232, 96, 14, .45); var p = G("M74,18 L190,18 L236,64 L236,212 Q236,224 224,224 L74,224 Q62,224 62,212 L62,30 Q62,18 74,18 Z"); d.Fill(L(70, "#FFFFFF", 0, "#D3E4EE", 1), p); d.Fill(L(45, "#F4FAFD", 0, "#A9C4D2", 1), G("M190,18 L236,64 L190,64 Z")); d.Line(Pn("#7C9DB0", 3), p);
            for (int i = 0; i < 5; i++) d.Fill(S(mid, .5), RR(162, 84 + i * 26, 54, 8, 4)); var t = El(82, 128, 68, 68); d.Fill(S("#04202E", .3), El(86, 134, 68, 68)); d.Fill(L(90, hi, 0, mid, .5, lo, .52, mid, 1), t); picture(d); d.Fill(L(90, "#FFFFFF@.62", 0, "#FFFFFF@.08", 1), And(El(82, 128, 62, 62), El(82, 88, 60, 38))); d.Line(Pn(lo, 3.5), t);
        };
        static Geometry Rows(double x, double y, double step, params double[] w) { Geometry g = Geometry.Empty; for (int i = 0; i < w.Length; i++) g = Or(g, RR(x, y + i * step, w[i], 9, 4.5)); return g; }
        static Geometry Turn(Geometry g, double angle, double x, double y) { var c = g.Clone(); c.Transform = new RotateTransform(angle, x, y); return c; }
        /// <summary>The leaf of the project.</summary>
        static void Leaf(D d, double x, double y, double k, string a = "#F4FFE0", string b = "#7ED03A")
        {
            d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(k, k)); var g = G("M-52,44 Q-70,-44 58,-62 Q72,62 -28,56 Q-34,56 -40,52 L-58,72 L-66,64 Z"); d.PushTransform(new TranslateTransform(2, 5)); d.Fill(S("#04202E", .35), g); d.Pop();
            d.Fill(L(60, a, 0, b, .6, "#2E8F1E", 1), g); d.Line(Pn("#FFFFFF", 4, .75), G("M-44,50 Q-14,2 38,-40 M-16,14 L-18,-20 M-16,14 L22,16 M8,-12 L8,-38 M8,-12 L38,-12")); d.Pop(); d.Pop();
        }
        static void Pencil(D d, double x, double y, double angle, double k = 1)
        {
            d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new RotateTransform(angle)); d.PushTransform(new ScaleTransform(k, k)); d.Fill(L(0, "#FFF0A0", 0, "#F7BE2A", .5, "#C98406", 1), RR(-11, -96, 22, 78, 0)); d.Fill(L(0, "#FFC2B8", 0, "#D8483A", 1), RR(-11, -112, 22, 18, 5)); d.Fill(L(0, "#FFFFFF", 0, "#8FA6B4", 1), RR(-11, -98, 22, 8, 0));
            d.Fill(L(0, "#FFF2DC", 0, "#D9B27A", 1), G("M-11,-18 L11,-18 L0,12 Z")); d.Fill(S("#22323E"), G("M-4,1 L4,1 L0,12 Z")); d.Line(Pn("#7A5206", 2.5), G("M-11,-94 L-11,-18 L0,12 L11,-18 L11,-94 Z")); d.Pop(); d.Pop(); d.Pop();
        }
        static void Person(D d, double x, double y, double k, string a, string b) { Raise(d, Or(El(x, y, 24 * k, 26 * k), G(FormattableString.Invariant($"M{x - 46 * k},{y + 86 * k} Q{x - 46 * k},{y + 34 * k} {x},{y + 34 * k} Q{x + 46 * k},{y + 34 * k} {x + 46 * k},{y + 86 * k} Z"))), a, b); }
        static Geometry Spark(double x, double y, double r) => G(FormattableString.Invariant($"M{x},{y - r} Q{x + r * .16},{y - r * .16} {x + r},{y} Q{x + r * .16},{y + r * .16} {x},{y + r} Q{x - r * .16},{y + r * .16} {x - r},{y} Q{x - r * .16},{y - r * .16} {x},{y - r} Z"));

        public static readonly Dictionary<string, Action<D>> All = new Dictionary<string, Action<D>>
        {
            // --- the theme itself ---------------------------------------------------------------------------------------
            ["folder"] = d => Icons.All["folder"](d),
            ["start"] = Orb("#D6F6FF", "#2590D2", "#06386C", d => { d.Fill(R(.5, .95, .7, "#7FF0FF@.9", 0, "#2AA6E8@0", 1), El(128, 122, 100, 100)); Leaf(d, 128, 124, 1.02); }),
            ["store"] = d =>
            {
                d.Shadow(128, 234, 94, 14, .45); d.Line(Pn("#0F4F7C", 13), G("M92,92 L92,64 Q92,24 128,24 Q164,24 164,64 L164,92")); d.Line(new Pen(L(90, "#E6F8FF", 0, "#5FB6E2", 1), 7), G("M92,92 L92,64 Q92,24 128,24 Q164,24 164,64 L164,92"));
                var b = G("M46,78 L210,78 L224,212 Q225,226 211,226 L45,226 Q31,226 32,212 Z"); d.Fill(L(90, "#F4FCFF", 0, "#A9DDF6", .48, "#4FA9DC", .5, "#A6E3FA", 1), b); Leaf(d, 128, 156, .74); d.Fill(L(90, "#FFFFFF@.8", 0, "#FFFFFF@.1", 1), And(b, G("M0,78 L256,78 L256,122 Q128,152 0,126 Z"))); d.Line(Pn("#1B6E9E", 4), b);
            },
            ["mail"] = d =>
            {
                d.Shadow(128, 218, 110, 15, .45); d.PushTransform(new RotateTransform(-6, 128, 128)); var b = RR(18, 56, 220, 146, 12); d.Fill(L(90, "#FFFFFF", 0, "#D9EEF9", .6, "#A9D3EA", 1), b); d.Line(Pn("#7FB4D0", 5), G("M24,196 L104,126 M232,196 L152,126")); var f = G("M20,64 Q22,56 32,56 L224,56 Q234,56 236,64 L142,146 Q128,158 114,146 Z");
                d.Fill(S("#0B3E5C", .22), G("M20,70 Q22,62 32,62 L224,62 Q234,62 236,70 L142,154 Q128,166 114,154 Z")); d.Fill(L(90, "#FFFFFF", 0, "#CBE8F7", 1), f); d.Line(Pn("#5E9EC0", 3.5), f); d.Line(Pn("#3F83A8", 4), b); d.Fill(L(90, "#D8FFB0", 0, "#5DBB2C", .5, "#1E7A12", 1), El(128, 150, 21, 21)); d.Fill(S("#FFFFFF", .5), El(128, 141, 14, 8)); d.Line(Pn("#1E6A12", 3), El(128, 150, 21, 21)); d.Pop();
            },
            ["terminal"] = d =>
            {
                d.Shadow(128, 224, 108, 14, .5); var w = RR(18, 34, 220, 180, 14); d.Fill(L(90, "#D9F2FF", 0, "#6FB4D8", .5, "#2C7AA8", 1), w); d.Fill(L(90, "#FFFFFF@.85", 0, "#FFFFFF@.1", 1), RR(23, 38, 210, 16, 8)); for (int i = 0; i < 3; i++) d.Fill(L(90, "#FFFFFF", 0, new[] { "#7ED03A", "#F2C21A", "#E0563A" }[i], .6), El(178 + i * 20, 51, 7, 7));
                var s = RR(29, 68, 198, 135, 6); d.Fill(L(90, "#24455A", 0, "#0B1D29", .5, "#051018", 1), s); Stroke(d, G("M54,98 L84,126 L54,154"), 13, "#A6F27A"); Stroke(d, G("M102,158 L150,158"), 12, "#E8FAFF"); d.Fill(L(90, "#FFFFFF@.28", 0, "#FFFFFF@.03", 1), G("M29,68 L227,68 L227,104 Q120,118 29,150 Z")); d.Line(Pn("#0F3E5A", 4), w);
            },
            ["notepad"] = d =>
            {
                d.Shadow(128, 234, 92, 14, .45); d.Fill(L(90, "#CFE3EE", 0, "#8FB3C6", 1), RR(48, 34, 160, 198, 8)); var p = RR(42, 28, 160, 198, 8); d.Fill(L(70, "#FFFFFF", 0, "#E2F1F9", 1), p); d.Fill(L(90, "#A6E3FA", 0, "#2F97D3", .5, "#0F5F9E", 1), G("M42,36 Q42,28 50,28 L194,28 Q202,28 202,36 L202,62 L42,62 Z"));
                d.Fill(S("#FFFFFF", .45), RR(46, 31, 152, 13, 5)); for (int i = 0; i < 5; i++) d.Fill(S("#8FBAD0"), RR(60, 86 + i * 25, i == 4 ? 62 : 122, 6, 3)); d.Line(Pn("#4E86A4", 3.5), p); Pencil(d, 150, 206, 34, 1.05);
            },
            ["calculator"] = d =>
            {
                d.Shadow(128, 236, 84, 13, .5); var b = RR(48, 16, 160, 216, 20); d.Fill(L(90, "#F2FAFE", 0, "#B7D2E0", .5, "#8FB0C2", .52, "#C4DBE6", 1), b); d.Line(Pn("#4C7085", 4), b); d.Line(Pn("#FFFFFF", 3, .7), RR(53, 21, 150, 206, 16)); var s = RR(64, 34, 128, 44, 6); d.Fill(L(90, "#D9F5C6", 0, "#A3D68A", 1), s); d.Line(Pn("#4F7F3C", 3), s); foreach (var x in new[] { 142, 158, 174 }) d.Fill(S("#234A16"), RR(x, 46, 9, 21, 3));
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) { bool e = c == 3; var k = RR(64 + c * 33, 92 + r * 32, 28, 25, 6); d.Fill(e ? L(90, "#FFE0A6", 0, "#F09A22", .5, "#C96A06", 1) : L(90, "#FFFFFF", 0, "#DCEBF3", .5, "#B4CDDA", 1), k); d.Line(Pn(e ? "#94500A" : "#6C8FA3", 2), k); }
            },
            ["paint"] = d =>
            {
                d.Shadow(128, 226, 104, 15, .42); var s = RR(22, 40, 180, 176, 10); d.Fill(L(80, "#FFFFFF", 0, "#E6F2F9", 1), s); d.PushClip(RR(30, 48, 164, 160, 4)); d.Fill(L(90, "#9BE0FF", 0, "#E8FAFF", 1), RR(30, 48, 164, 160, 0)); d.Fill(R(.5, .5, .5, "#FFFBD0", 0, "#FFC928", 1), El(66, 84, 19, 19)); d.Fill(L(90, "#BDF28A", 0, "#2E9A2A", 1), G("M30,164 Q80,118 134,156 Q166,136 194,150 L194,208 L30,208 Z")); d.Pop(); d.Line(Pn("#5E92AE", 3.5), s);
                d.Line(Pn("#D8325A", 15), G("M70,186 Q104,150 132,182")); d.PushTransform(new RotateTransform(40, 140, 178)); d.Fill(L(0, "#FFE2B0", 0, "#D08A2E", .6, "#8A5210", 1), G("M131,42 Q140,20 149,42 L153,116 L127,116 Z")); d.Fill(L(0, "#FFFFFF", 0, "#9DB4C2", .6, "#5F7988", 1), RR(125, 112, 30, 26, 3)); d.Fill(L(0, "#FF9AB2", 0, "#D8325A", .5, "#8E1236", 1), G("M125,138 L155,138 Q160,164 140,188 Q120,164 125,138 Z")); d.Line(Pn("#5A3408", 2.5), G("M131,42 Q140,20 149,42 L153,116 L127,116 Z")); d.Pop();
            },
            // --- things that come with Windows ----------------------------------------------------------------------------
            ["edge"] = d => { d.Shadow(128, 234, 88, 14, .5); Icons.Globe(d, 128, 120, 102); var a = G("M136,118 L136,216 L160,194 L178,232 L197,223 L180,186 L212,184 Z"); d.PushTransform(new TranslateTransform(3, 6)); d.Fill(S("#04202E", .4), a); d.Pop(); d.Fill(L(90, "#FFFFFF", 0, "#D5E8F2", 1), a); d.Line(Pn("#17455F", 5), a); },
            ["copilot"] = Tile("#E3FAFF", "#46B9DC", "#12709C", d => { Raise(d, Spark(112, 132, 62)); Raise(d, Spark(178, 78, 30), "#FFFCE0", "#FFE07A"); }),
            ["xbox"] = Orb("#D8FFB0", "#5DBB2C", "#1E7A12", d => { d.PushTransform(new TranslateTransform(0, 4)); Raise(d, G("M84,90 Q128,78 172,90 Q196,98 204,152 Q204,176 184,170 Q168,164 156,144 L100,144 Q88,164 72,170 Q52,176 52,152 Q60,98 84,90 Z")); Stroke(d, G("M92,102 L92,126 M80,114 L104,114"), 9, "#2E8A1C"); d.Fill(S("#2E8A1C"), El(160, 124, 8, 8)); d.Fill(S("#2E8A1C"), El(174, 104, 8, 8)); d.Pop(); }),
            ["mediaplayer"] = d => { d.Shadow(128, 222, 108, 14, .5); var b = RR(20, 44, 216, 164, 16); d.Fill(L(90, "#7C98A8", 0, "#22323E", .5, "#0B141B", 1), b); for (int i = 0; i < 7; i++) foreach (var y in new[] { 54, 182 }) d.Fill(L(90, "#FFFFFF", 0, "#B9CFDB", 1), RR(33 + i * 29, y, 17, 15, 4)); var s = RR(32, 78, 192, 96, 6); d.Fill(L(90, "#BDF0FF", 0, "#3AA9E2", .5, "#0F6BB5", 1), s); Raise(d, G("M104,92 L166,126 L104,160 Z")); d.Fill(L(90, "#FFFFFF@.5", 0, "#FFFFFF@.05", 1), RR(32, 78, 192, 38, 6)); d.Line(Pn("#0A1116", 3.5), b); },
            ["visualstudio"] = Tile("#EBDCFF", "#8E5ACB", "#4B2590", d => { Stroke(d, G("M88,86 L54,122 L88,158 M168,86 L202,122 L168,158"), 17); Stroke(d, G("M144,72 L112,172"), 14); }),
            ["vscode"] = Tile("#D3F1FF", "#2F97D3", "#0B558F", d => Stroke(d, G("M106,66 Q84,66 86,90 Q88,120 66,122 Q88,124 86,154 Q84,178 106,178 M150,66 Q172,66 170,90 Q168,120 190,122 Q168,124 170,154 Q172,178 150,178"), 15)),
            ["word"] = Doc("#CFE8FF", "#3F8FD8", "#0F4F9E", d => { Raise(d, Rows(50, 98, 19, 62, 50, 58, 34)); Pencil(d, 100, 164, 42, .62); }),
            ["excel"] = Doc("#D6FFC8", "#4DAE3A", "#176A1C", d => { Raise(d, RR(48, 96, 68, 66, 6)); d.Line(Pn("#2E8A2A", 4), G("M48,118 L116,118 M48,140 L116,140 M71,96 L71,162 M94,96 L94,162")); }),
            ["powerpoint"] = Doc("#FFE0B8", "#EE8A2C", "#B04E08", d => { Raise(d, Or(Or(RR(50, 132, 17, 30, 3), RR(74, 112, 17, 50, 3)), RR(98, 92, 17, 70, 3))); Raise(d, RR(44, 166, 78, 8, 4)); }),
            ["access"] = Doc("#FFD0D8", "#CC4A62", "#8A1830", d => { Raise(d, Or(Or(El(82, 104, 33, 13), RR(49, 104, 66, 52, 0)), El(82, 156, 33, 13)).GetOutlinedPathGeometry()); d.Line(Pn("#A82E46", 4), G("M49,104 A33,13 0 0 0 115,104 M49,122 A33,13 0 0 0 115,122 M49,140 A33,13 0 0 0 115,140")); }),
            ["onenote"] = Doc("#F0D6FF", "#A05AC8", "#5E2288", d => { Raise(d, RR(56, 90, 60, 76, 6)); for (int i = 0; i < 4; i++) d.Line(Pn("#5E2288", 5), G(FormattableString.Invariant($"M48,{102 + i * 17} L64,{102 + i * 17}"))); d.Line(Pn("#A05AC8", 5), G("M76,108 L104,108 M76,126 L104,126 M76,144 L94,144")); }),
            ["publisher"] = Doc("#B8F5EA", "#23A08C", "#075C4C", d => { Raise(d, RR(48, 92, 68, 20, 4)); Raise(d, RR(48, 120, 30, 44, 4)); Raise(d, Rows(86, 120, 17, 30, 30, 20)); }),
            ["visio"] = Doc("#C8D6FF", "#4A6ECC", "#1C3A8E", d => { Stroke(d, G("M82,108 L82,128 M60,152 L60,134 L104,134 L104,152"), 6); Raise(d, RR(64, 86, 36, 24, 4)); Raise(d, El(60, 158, 16, 14)); Raise(d, G("M104,140 L122,158 L104,176 L86,158 Z")); }),
            ["teams"] = Tile("#DCE4FF", "#5C78D0", "#26408F", d => { Person(d, 172, 88, .86, "#D5E2FF", "#9DB4EE"); Person(d, 104, 92, 1.06, "#FFFFFF", "#DCEBF4"); }),
            ["onedrive"] = d => { CloudIcon("#D6F5FF", "#4DAFE8", "#125C9E")(d); Raise(d, G("M128,84 L160,120 L140,120 L140,154 L116,154 L116,120 L96,120 Z")); },
            ["skype"] = Orb("#D6F6FF", "#35AEE0", "#0B6596", d => { Bubble(d, null); d.PushTransform(new ScaleTransform(.56, .56, 128, 122)); d.Fill(S("#0F78AC"), Handset(1.1)); d.Pop(); }),
            ["libreoffice"] = Doc("#D8FFC4", "#48A838", "#14661A", d => Raise(d, Or(RR(48, 94, 30, 30, 4), Or(Rows(86, 96, 19, 30, 30), Rows(48, 134, 17, 68, 50))))),
        };
    }
}
