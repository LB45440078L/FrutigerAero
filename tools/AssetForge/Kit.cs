using System;
using System.Windows;
using System.Windows.Media;
using static AssetForge.Draw;

namespace AssetForge
{
    /// <summary>The objects that icons are made of. Each stands in a field of 256 by 256 and is lit by <see cref="Scene"/>, so nothing here draws shine or shadow.</summary>
    static class Kit
    {
        public static string F(FormattableString s) => FormattableString.Invariant(s);
        public static Geometry Tube(string path, double w) => Tube(G(path), w);
        public static Geometry Tube(Geometry g, double w) => g.GetWidenedPathGeometry(new Pen(Brushes.Black, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, .1, ToleranceType.Absolute).GetOutlinedPathGeometry();
        /// <summary>The filled shape, its corners made round by a line of this width.</summary>
        public static Geometry Soft(Geometry g, double w) => One(Or(g, Tube(g, w)));
        public static Geometry Turn(Geometry g, double a, double x = 128, double y = 128) { var c = g.GetFlattenedPathGeometry(.05, ToleranceType.Absolute).Clone(); c.Transform = new RotateTransform(a, x, y); return c.GetFlattenedPathGeometry(.05, ToleranceType.Absolute); }
        public static Geometry One(Geometry g) => g.GetOutlinedPathGeometry();
        public static Geometry Word(string t, double size, FontWeight w, double cx = 128, double cy = 124)
        {
#pragma warning disable CS0618
            var f = new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, w, FontStretches.Normal), size, Brushes.White);
#pragma warning restore CS0618
            var g = f.BuildGeometry(new Point(0, 0)); var b = g.Bounds; var m = g.Clone(); m.Transform = new TranslateTransform(cx - b.X - b.Width / 2, cy - b.Y - b.Height / 2); return m;
        }
        /// <summary>A square whose sides swell a little, softer than one with round corners.</summary>
        public static readonly Geometry Pebble = G("M128,14 C206,14 236,42 236,122 C236,202 206,230 128,230 C50,230 20,202 20,122 C20,42 50,14 128,14 Z"), Ball = El(128, 124, 108, 108);
        public static readonly Geometry LeafShape = G("M80,184 C62,110 110,58 200,50 C206,136 160,192 96,180 L86,200 L74,194 Z"), CloudShape = G("M66,196 C28,196 12,172 14,148 C16,124 34,110 54,110 C58,72 88,50 122,52 C152,54 172,72 180,96 C214,92 242,112 242,146 C242,176 220,196 190,196 Z");
        public static Scene White(this Scene s, Geometry g, double round = 9, double lift = 1) => s.Add(g, Mat.Porcelain, "#FFFFFF", "#C3D9E6", round, lift);
        public static Scene Glass(this Scene s, Geometry g, string lit, string deep, double round = 40, double lift = 0) => s.Add(g, Mat.Glass, lit, deep, round, lift);
        public static Scene Lacquer(this Scene s, Geometry g, string lit, string deep, double round = 12, double lift = 1) => s.Add(g, Mat.Lacquer, lit, deep, round, lift);
        public static Scene Chrome(this Scene s, Geometry g, double round = 10, double lift = 1, string deep = "#3F5F76") => s.Add(g, Mat.Chrome, "#FFFFFF", deep, round, lift);
        public static Scene Paper(this Scene s, Geometry g, double lift = 1, string lit = "#FFFFFF", string deep = "#BCD5E3") => s.Add(g, Mat.Paper, lit, deep, 3, lift);
        public static Geometry Poly(params double[] p) { var t = "M"; for (int i = 0; i < p.Length; i += 2) t += F($"{(i > 0 ? " L" : "")}{p[i]},{p[i + 1]}"); return G(t + " Z"); }

        public static void Leaf(Scene s) { s.Lacquer(LeafShape, "#CFF77A", "#2C9A28", 24, 1.2); if (!s.Small) s.Add(Tube("M90,180 C108,140 136,108 172,78 M114,144 L112,118 M134,120 L134,98 M114,144 L140,146 M136,120 L160,122", 4), Mat.Flat, "#F4FFE0", "#F4FFE0", 1, 0, .8); }
        /// <summary>The mark of the product: a leaf in a ball of water.</summary>
        public static void Orb(Scene s) { s.Ground(128, 238, 62, 1, "#59D2F2").Glass(El(128, 126, 111, 111), "#5CE3F5", "#07508F", 104); s.At(128, 128, s.Small ? 1.12 : 1, Leaf); }
        // The folder of the glass years: pale yellow, two leaves with tabs, paper with a blue label between them, and a front that catches the light in a curve.
        public const string Lit = "#FFFBC4", Deep = "#F0BE2E", Edge = "#D99A1C";
        public static readonly Geometry FolderFace = G("M13,112 Q12,98 26,98 L230,98 Q244,98 243,112 L236,209 Q235,223 221,223 L35,223 Q21,223 20,209 Z");
        public static void FolderBack(Scene s)
        {
            s.Ground(128, 225, 108).Add(G("M24,46 Q24,34 36,34 L90,34 Q99,34 103,42 L108,52 L208,52 Q220,52 220,64 L220,204 L24,204 Z"), Mat.Lacquer, "#FFF0A0", Edge, 7, 0);
            s.Paper(RR(36, 60, 176, 130, 4), .8); if (s.Small) s.Add(RR(120, 64, 78, 14, 2), Mat.Flat, "#3FA9E0", "#3FA9E0", 1, 0); else s.Add(RR(46, 67, 34, 9, 2), Mat.Flat, "#2E9BD8", "#2E9BD8", 1, 0).Add(RR(86, 67, 62, 9, 2), Mat.Flat, "#B9D6E6", "#B9D6E6", 1, 0);
            s.Add(G("M20,94 Q20,82 32,82 L142,82 L148,72 Q151,67 158,67 L212,67 Q224,67 224,79 L224,206 L20,206 Z"), Mat.Lacquer, Lit, Deep, 7, .9); if (!s.Small) s.Paper(RR(160, 74, 54, 16, 3), .3).Add(RR(165, 79, 24, 7, 2), Mat.Flat, "#2E9BD8", "#2E9BD8", 1, 0);
        }
        public static void FolderFront(Scene s) => s.Lacquer(FolderFace, Lit, Deep, 12, 1.4).Add(One(And(FolderFace, G("M0,90 L256,90 L256,118 C190,124 120,150 60,226 L0,226 Z"))), Mat.Flat, "#FFFFFF", "#FFFFFF", 1, 0, s.Small ? .22 : .30);
        /// <summary>A folder with something leaning against it.</summary>
        public static Action<Scene> Folder(Action<Scene> what = null, double cx = 172, double cy = 158, double k = .56) => s => { FolderBack(s); FolderFront(s); if (what != null) s.At(s.Small ? 158 : cx, s.Small ? 154 : cy, s.Small ? Math.Max(.72, k * 1.18) : k, what); };
        public static Action<Scene> Page(Action<Scene> what = null) => s => { double x = s.Small ? 34 : 46, r = s.Small ? 222 : 210; s.Ground(128, 236, 72); s.Paper(Poly(x, 14, r - 52, 14, r, 66, r, 234, x, 234), 0); what?.Invoke(s); s.Add(G(F($"M{r - 52},14 L{r},66 L{r - 44},66 Q{r - 52},66 {r - 52},58 Z")), Mat.Satin, "#FFFFFF", "#9FC2D6", 4, .8); };
        public static void Rows(Scene s, double x, double y, double step, string first, string rest, params double[] w) { for (int i = 0; i < w.Length; i++) s.Add(RR(x, y + i * step, w[i], 9, 3), Mat.Flat, i == 0 ? first : rest, i == 0 ? first : rest, 1, 0); }
        public static void Scenery(DrawingContext d, double x, double y, double w, double h)
        {
            d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(w / 100, h / 70)); d.Fill(L(90, "#0F78D6", 0, "#6FCBF5", .55, "#DDF8FF", 1), RR(-2, -2, 104, 74, 0)); d.Fill(R(.5, .5, .5, "#FFFFFF", 0, "#FFF7C0", .3, "#FFF1A0@0", 1), El(77, 17, 18, 18)); d.Fill(L(90, "#FFFFFF", 0, "#FFFFFF@.7", 1), Or(Or(El(25, 20, 13, 6), El(34, 16, 9, 7)), El(42, 21, 10, 5)));
            d.Fill(L(90, "#3FA868", 0, "#167046", 1), G("M-2,46 C10,30 20,24 28,30 C38,38 46,32 60,24 C76,16 88,36 102,44 L102,72 L-2,72 Z")); d.Fill(L(90, "#C6F56C", 0, "#3AA52E", 1), G("M-2,54 C22,40 50,62 102,44 L102,72 L-2,72 Z")); d.Pop(); d.Pop();
        }
        public static void Photo(Scene s) { s.Paper(RR(14, 44, 228, 168, 6), 1).Print(RR(28, 58, 200, 140, 2), d => Scenery(d, 28, 58, 200, 140)).Cover(RR(28, 58, 200, 140, 2), 5).Add(Poly(28, 58, 150, 58, 92, 198, 28, 198), Mat.Flat, "#FFFFFF", "#FFFFFF", 1, 0, .16); }
        public static void Film(Scene s)
        {
            s.Lacquer(RR(18, 40, 220, 172, 16), "#5C7282", "#0C161E", 10); int n = s.Small ? 4 : 6; for (int i = 0; i < n; i++) foreach (var y in new[] { 50, 186 }) { double w = 200.0 / n; s.White(RR(30 + i * w + w * .1, y, w * .62, 16, 4), 4, 0); } s.Add(RR(30, 76, 196, 100, 5), Mat.Glass, "#7BE0FF", "#0B5AA8", 12, .6).White(One(G("M100,90 L168,126 L100,162 Z")), 9);
        }
        public static void Wallpaper(DrawingContext d, double x, double y, double w, double h) { d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(w / 100, h / 62)); d.Fill(R(.6, .1, 1.1, "#D6FDFF", 0, "#4CCBF2", .35, "#0E74C4", .78, "#07407F", 1), RR(-2, -2, 104, 66, 0)); d.Fill(L(0, "#3FBE5A", 0, "#B6F08C", .6, "#4CC79A", 1), G("M-2,50 C28,30 58,58 102,30 L102,64 L-2,64 Z")); d.Fill(L(0, "#FFFFFF@.8", 0, "#FFFFFF@.1", 1), G("M-2,48 C28,28 58,56 102,28 L102,31 C58,60 28,33 -2,52 Z")); d.Pop(); d.Pop(); }
        public static Action<Scene> Monitor(Action<DrawingContext> on = null) => s =>
        {
            s.Chrome(G("M104,184 L152,184 L160,222 L96,222 Z"), 14, 0).Chrome(El(128, 224, 62, 12), 9, .5).Lacquer(RR(10, 26, 236, 166, 14), "#647C8C", "#0D1820", 9).Print(RR(24, 40, 208, 134, 4), on ?? (d => Wallpaper(d, 24, 40, 208, 134))).Cover(RR(24, 40, 208, 134, 4), 5).Add(Poly(24, 40, 158, 40, 84, 174, 24, 174), Mat.Flat, "#FFFFFF", "#FFFFFF", 1, 0, .15); if (!s.Small) s.Add(El(220, 183, 3.4, 3.4), Mat.Flat, "#8CF56B", "#8CF56B", 1, 0);
        };
        public static readonly Geometry Land = G("M44,78 C64,40 104,34 126,44 C140,56 122,68 110,72 C118,86 98,92 92,104 C84,118 66,112 58,100 C52,96 40,92 44,78 Z M106,124 C126,112 156,122 158,140 C158,160 138,172 132,196 C126,214 112,196 112,178 C112,160 96,140 106,124 Z M162,62 C184,54 212,78 226,104 C230,130 214,150 200,142 C188,130 178,122 172,106 C160,94 152,74 162,62 Z");
        public static void Globe(Scene s) => s.Glass(Ball, "#5FE0FA", "#0A4F9E", 100).Add(One(And(Land, El(128, 124, 100, 100))), Mat.Lacquer, "#C9F57A", "#2E9438", 9, .4).Cover(Ball, 100);
        public static Geometry GearShape(int teeth = 8, double hole = .34)
        {
            Geometry g = El(128, 128, 82, 82); for (int i = 0; i < teeth; i++) g = Or(g, Turn(G("M108,18 Q110,14 116,14 L140,14 Q146,14 148,18 L156,66 L100,66 Z"), i * 360.0 / teeth)); g = One(g); return hole > 0 ? Minus(g, El(128, 128, 114 * hole, 114 * hole)) : g;
        }
        public static void Gear(Scene s) => s.Chrome(GearShape(), 15);
        public static Action<Scene> Gear(string lit, string deep) => s => s.Glass(GearShape(), lit, deep, 18, 1);
        public static void Person(Scene s) => s.Glass(G("M36,232 C36,166 74,142 128,142 C182,142 220,166 220,232 Q128,250 36,232 Z"), "#A8F07A", "#17803A", 44, 0).Add(El(128, 86, 54, 60), Mat.Lacquer, "#FFE9CC", "#D8935A", 52, 1);
        public static void Note(Scene s) => s.Glass(One(Or(Or(Turn(El(74, 200, 40, 30), -20, 74, 200), Turn(El(182, 176, 40, 30), -20, 182, 176)), G("M94,62 Q94,54 102,52 L210,28 Q220,26 220,36 L220,178 L200,178 L200,82 L114,102 L114,202 L94,202 Z"))), "#6FDCFF", "#0B4FA6", 16, 1);
        public static void Lens(Scene s) => s.Lacquer(Tube("M168,168 L222,222", 34), "#FFD36B", "#B56A08", 17, 0).Add(El(104, 104, 78, 78), Mat.Glass, "#D9F8FF", "#6FB9DE", 74, .6, .82).Chrome(Minus(El(104, 104, 92, 92), El(104, 104, 73, 73)), 9.5, .7);
        public static Geometry ArrowDown => One(G("M102,20 Q102,12 110,12 L146,12 Q154,12 154,20 L154,116 L204,116 Q216,118 208,130 L138,220 Q128,230 118,220 L48,130 Q40,118 52,116 L102,116 Z"));
        public static readonly Geometry Cursor = One(G("M70,20 Q70,10 79,17 L196,130 Q204,140 192,142 L146,146 L172,204 Q174,212 167,216 L146,225 Q138,227 135,220 L110,162 L82,190 Q70,198 70,184 Z"));
        public static readonly Geometry Speaker = One(G("M22,92 Q22,84 30,84 L72,84 L122,38 Q134,30 134,46 L134,210 Q134,226 122,218 L72,172 L30,172 Q22,172 22,164 Z"));
        public static readonly Geometry Handset = One(G("M70,52 Q86,34 100,50 L116,76 Q122,88 110,98 L98,108 Q110,136 146,156 L158,144 Q168,134 180,142 L204,158 Q218,168 202,184 Q178,206 138,188 Q80,160 60,102 Q52,70 70,52 Z"));
        public static readonly Geometry Bubble = One(Or(El(132, 114, 106, 94), G("M62,150 L36,232 L118,202 Z"))), Star = Soft(G("M128,34 L153,96 L220,100 L168,142 L186,208 L128,171 L70,208 L88,142 L36,100 L103,96 Z"), 14), Shield = Soft(G("M128,30 L192,44 L216,86 L204,160 Q190,196 128,226 Q66,196 52,160 L40,86 L64,44 Z"), 14);
        public static readonly Geometry Pad = One(G("M66,68 Q128,50 190,68 Q228,82 244,176 Q246,214 210,204 Q188,194 170,162 L86,162 Q68,194 46,204 Q10,214 12,176 Q28,82 66,68 Z"));
        public static Geometry Spark(double x, double y, double r) => One(G(F($"M{x},{y - r} Q{x + r * .16},{y - r * .16} {x + r},{y} Q{x + r * .16},{y + r * .16} {x},{y + r} Q{x - r * .16},{y + r * .16} {x - r},{y} Q{x - r * .16},{y - r * .16} {x},{y - r} Z")));
        public static void Pencil(Scene s) => s.Add(RR(114, 30, 28, 150, 0), Mat.Lacquer, "#FFE680", "#E08E0C", 13, 1).Add(Poly(114, 180, 142, 180, 128, 222), Mat.Satin, "#FFF0D6", "#CFA068", 12, .4).Add(Poly(123, 207, 133, 207, 128, 222), Mat.Satin, "#4A5E6C", "#14202A", 3, 0).Chrome(RR(112, 26, 32, 14, 2), 7, .3).Add(RR(113, 6, 30, 22, 8), Mat.Lacquer, "#FFB3A6", "#C93A2C", 12, .3);
        public static void Brush(Scene s) => s.Add(G("M116,8 Q128,-6 140,8 L146,126 L110,126 Z"), Mat.Lacquer, "#FFD79A", "#A85A10", 15, 1).Chrome(RR(107, 122, 42, 32, 3), 16, .4).Add(G("M107,154 L149,154 Q156,196 128,236 Q100,196 107,154 Z"), Mat.Lacquer, "#FF8CB4", "#B0164E", 18, .4);
        public static void DriveBox(Scene s) => s.Ground(128, 214, 116).Add(Poly(50, 88, 206, 88, 246, 160, 10, 160), Mat.Satin, "#FFFFFF", "#A9C2D0", 6, 0).Chrome(G("M10,158 L246,158 L246,198 Q246,212 232,212 L24,212 Q10,212 10,198 Z"), 9, .5).Add(RR(26, 178, 116, 15, 6), Mat.Glass, "#7BE9FF", "#0A66B0", 7, 0).Glass(El(216, 185, 10, 10), "#D4FF9A", "#3CA51E", 9);
        public static Action<Scene> Drive(Action<Scene> what = null) => s => { DriveBox(s); if (what != null) s.At(88, 84, s.Small ? .74 : .6, what); };
        /// <summary>A leaf of paper with a glass ball that shows what kind of document it is. The picture on the ball stands in the usual field.</summary>
        public static Action<Scene> Doc(string lit, string deep, Action<Scene> what) => s =>
        {
            s.Ground(140, 236, 78); s.Paper(Poly(72, 12, 190, 12, 238, 60, 238, 234, 72, 234), 0); if (!s.Small) Rows(s, 156, 92, 24, deep, "#A9C6D6", 58, 58, 58, 40); s.Add(G("M190,12 L238,60 L198,60 Q190,60 190,52 Z"), Mat.Satin, "#FFFFFF", "#9FC2D6", 4, .8); double r = s.Small ? 88 : 74, x = s.Small ? 94 : 82, y = s.Small ? 142 : 140; s.Glass(El(x, y, r, r), lit, deep, r * .95, 1.2); s.At(x, y, r / 132, what);
        };
        public static void Window(Scene s, string lit, string deep) { s.Ground(128, 224, 100).Glass(RR(12, 28, 232, 190, 16), lit, deep, 15); s.Lacquer(RR(204, 38, 26, 15, 5), "#FFB09A", "#C22E12", 6, .3); }
    }
}
