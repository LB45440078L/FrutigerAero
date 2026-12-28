using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AssetForge
{
    /// <summary>Procedural wallpapers. Every pixel is computed from code; no photographs or third-party art.</summary>
    static class Walls
    {
        delegate Vector3 Scene(float x, float y); // x: -aspect..aspect, y: -1..1 (up)

        public static readonly string[] Names = { "Tropical Lagoon", "Clear Skies", "Emerald Hills", "Aurora Bay", "Sunlit Reef", "Glass Garden", "Aero Flow", "Midnight Lagoon" };

        public static void Render(string name, int w, int h, string file)
        {
            Scene s; int aa = 1;
            switch (name)
            {
                case "Tropical Lagoon": s = Lagoon; aa = 2; break;
                case "Clear Skies": s = Skies; break;
                case "Emerald Hills": s = Hills; aa = 2; break;
                case "Aurora Bay": s = Aurora; aa = 2; break;
                case "Sunlit Reef": InitReef(); s = Reef; break;
                case "Glass Garden": InitGarden(); s = Garden; aa = 2; break;
                case "Aero Flow": s = Flow; break;
                case "Midnight Lagoon": InitNight(); s = Midnight; aa = 2; break;
                default: throw new ArgumentException(name);
            }
            var px = new byte[w * h * 3]; float asp = (float)w / h;
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var c = Vector3.Zero;
                    for (int j = 0; j < aa; j++) for (int i = 0; i < aa; i++)
                    {
                        float u = ((x + (i + .5f) / aa) / w * 2 - 1) * asp, v = 1 - (y + (j + .5f) / aa) / h * 2;
                        c += Tone(s(u, v));
                    }
                    c /= aa * aa;
                    float vx = (x + .5f) / w - .5f, vy = (y + .5f) / h - .5f; c *= 1 - .28f * (vx * vx + vy * vy);
                    float d = (Hash(x, y, 77) - .5f) / 255f; int o = (y * w + x) * 3; // dithering prevents banding in skies
                    px[o] = B(c.X + d); px[o + 1] = B(c.Y + d); px[o + 2] = B(c.Z + d);
                }
            });
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Rgb24, null, px, w * 3);
            var enc = new JpegBitmapEncoder { QualityLevel = 93 }; enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(file)) enc.Save(fs);
        }
        static byte B(float v) => (byte)Math.Max(0, Math.Min(255, v * 255 + .5f));
        static Vector3 Tone(Vector3 c)
        {
            // Filmic curve, then sRGB gamma, then a little extra saturation: optimistic, never neon.
            c = Vector3.Max(c, Vector3.Zero) * .8f; c = c * (2.51f * c + V(.03f)) / (c * (2.43f * c + V(.59f)) + V(.14f));
            c = new Vector3(P(c.X, 1 / 2.2f), P(c.Y, 1 / 2.2f), P(c.Z, 1 / 2.2f));
            float l = Vector3.Dot(c, new Vector3(.3f, .59f, .11f)); return Vector3.Clamp(V(l) + (c - V(l)) * 1.2f, Vector3.Zero, Vector3.One);
        }

        // --- maths ------------------------------------------------------------------------------------------------
        static Vector3 V(float a) => new Vector3(a);
        static Vector3 V(float a, float b, float c) => new Vector3(a, b, c);
        static float P(float a, float b) => a <= 0 ? 0 : (float)Math.Pow(a, b);
        static float Exp(float a) => (float)Math.Exp(a);
        static float Sin(float a) => (float)Math.Sin(a);
        static float Cos(float a) => (float)Math.Cos(a);
        static float Abs(float a) => Math.Abs(a);
        static float Sat(float a) => a < 0 ? 0 : a > 1 ? 1 : a;
        static float Mix(float a, float b, float k) => a + (b - a) * k;
        static Vector3 Mix(Vector3 a, Vector3 b, float k) => a + (b - a) * k;
        static float Step(float a, float b, float x) { x = Sat((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Hash(int x, int y, int z)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; h *= 2654435769; return (h >> 8) / 16777216f; }
        }
        static int Fl(float a) { int i = (int)a; return a < i ? i - 1 : i; }
        static float N2(float x, float y, int s = 0)
        {
            int i = Fl(x), j = Fl(y); float fx = x - i, fy = y - j; fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10); fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            return Mix(Mix(Hash(i, j, s), Hash(i + 1, j, s), fx), Mix(Hash(i, j + 1, s), Hash(i + 1, j + 1, s), fx), fy);
        }
        static float N3(Vector3 p)
        {
            int i = Fl(p.X), j = Fl(p.Y), k = Fl(p.Z); float x = p.X - i, y = p.Y - j, z = p.Z - k; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y); z = z * z * (3 - 2 * z);
            float a = Mix(Mix(Hash(i, j, k), Hash(i + 1, j, k), x), Mix(Hash(i, j + 1, k), Hash(i + 1, j + 1, k), x), y);
            float b = Mix(Mix(Hash(i, j, k + 1), Hash(i + 1, j, k + 1), x), Mix(Hash(i, j + 1, k + 1), Hash(i + 1, j + 1, k + 1), x), y);
            return Mix(a, b, z);
        }
        static float F2(float x, float y, int oct, int s = 0) { float a = .5f, r = 0; for (int i = 0; i < oct; i++) { r += a * N2(x, y, s + i); float t = x * 1.6f + y * 1.2f; y = y * 1.6f - x * 1.2f; x = t; a *= .5f; } return r; }
        static float F3(Vector3 p, int oct) { float a = .5f, r = 0; for (int i = 0; i < oct; i++) { r += a * N3(p); p = p * 2.03f + V(17.1f, 3.7f, 9.2f); a *= .5f; } return r; }

        // --- sky and clouds ---------------------------------------------------------------------------------------
        static Vector3 SkyBase(Vector3 d, Vector3 sun)
        {
            float t = P(Sat(d.Y), .5f); var c = Mix(V(.42f, .8f, 1.12f), V(.012f, .16f, .66f), t);
            float s = Sat(Vector3.Dot(d, sun)); return c + V(1, .86f, .62f) * (P(s, 8) * .12f + P(s, 90) * .35f + P(s, 2500) * 14);
        }
        static float CloudD(Vector3 p, float cover, int oct)
        {
            float h = (p.Y - 1.6f) / 1.5f; if (h < 0 || h > 1) return 0;
            float big = F3(V(p.X * .34f, p.Y * .22f, p.Z * .34f), 3) / .875f;
            float shape = Step(0, .12f, h) * (1 - Step(.35f, 1f, h));
            float d = F3(V(p.X * 1.25f, p.Y * 1.45f, p.Z * 1.25f), oct);
            return Sat((big * .74f + d * .5f) * (.6f + .4f * shape) + shape * .14f - (1 - cover)) * 6.5f;
        }
        static Vector3 Sky(Vector3 ro, Vector3 d, Vector3 sun, float cover, float jitter, int steps = 56, int oct = 5)
        {
            var bg = SkyBase(d, sun); if (d.Y < .02f || cover <= 0) return bg;
            float t0 = (1.6f - ro.Y) / d.Y, t1 = Math.Min((3.1f - ro.Y) / d.Y, t0 + 14); if (t0 > 60) return bg;
            float dt = (t1 - t0) / steps, T = 1; var acc = Vector3.Zero; float mu = Vector3.Dot(d, sun), ph = .75f + .9f * P(Sat(mu), 6);
            for (int i = 0; i < steps && T > .02f; i++)
            {
                var p = ro + d * (t0 + dt * (i + jitter)); float den = CloudD(p, cover, oct); if (den <= .003f) continue;
                float sh = 0; for (int k = 1; k <= 4; k++) sh += CloudD(p + sun * (.13f * k * k * .6f), cover, 3) * .17f * k;
                float light = Exp(-sh * 2.1f) * .82f + Exp(-sh * .45f) * .18f, h = Sat((p.Y - 1.6f) / 1.5f);
                var c = V(1.28f, 1.2f, 1.08f) * light * ph + Mix(V(.4f, .56f, .76f), V(.62f, .8f, 1f), h) * .62f;
                float a = 1 - Exp(-den * dt * 5.2f); acc += c * a * T; T *= 1 - a;
            }
            float fade = Exp(-Math.Max(0, t0 - 5) * .055f); return Mix(bg, bg * T + acc, fade);
        }
        static Vector3 Cam(float x, float y, Vector3 fwd, float zoom)
        {
            fwd = Vector3.Normalize(fwd); var r = Vector3.Normalize(Vector3.Cross(V(0, 1, 0), fwd)); var u = Vector3.Cross(fwd, r);
            return Vector3.Normalize(fwd * zoom + r * x + u * y);
        }

        static Vector3 Skies(float x, float y)
        {
            var sun = Vector3.Normalize(V(.55f, .62f, .42f)); var d = Cam(x, y, V(0, .66f, 1), 1.35f); var ro = V(3.2f, 0, 1.4f);
            float j = Hash((int)(x * 4000), (int)(y * 4000), 3);
            var c = Sky(ro, d, sun, .205f, j, 80, 6);
            float haze = Exp(-Math.Max(0, d.Y) * 9); return Mix(c, V(.55f, .9f, 1.15f), haze * .7f);
        }

        // --- hills ------------------------------------------------------------------------------------------------
        static float HillH(float x, float z)
        {
            float h = 1.25f * Sin(x * .115f + 1.1f) * Cos(z * .1f - .5f) + 2.5f * (F2(x * .06f, z * .06f, 3, 40) - .44f);
            return h + Step(30, 90, z) * 5.4f * F2(x * .028f + 5, z * .028f, 4, 60) - .3f;
        }
        static Vector3 Hills(float x, float y)
        {
            var sun = Vector3.Normalize(V(-.62f, .52f, .3f)); var d = Cam(x, y, V(.05f, .045f, 1), 1.55f); var ro = V(0, HillH(0, -3) + 1.35f, -3);
            float t = .2f; bool hit = false; for (int i = 0; i < 700 && t < 260; i++) { var p = ro + d * t; float g = p.Y - HillH(p.X, p.Z); if (g < .0009f * t) { hit = true; break; } t += Math.Max(.01f * t * .3f, g * .5f); }
            var sky = Sky(V(8, 0, 6), d, sun, .2f, Hash((int)(x * 4000), (int)(y * 4000), 5), 48, 5); if (!hit) return Mix(sky, V(.6f, .92f, 1.15f), Exp(-Math.Max(0, d.Y) * 13) * .6f);
            var q = ro + d * t; float e = .02f + t * .002f;
            var n = Vector3.Normalize(V(HillH(q.X - e, q.Z) - HillH(q.X + e, q.Z), 2 * e, HillH(q.X, q.Z - e) - HillH(q.X, q.Z + e)));
            float near = Exp(-t * .05f);
            // Grass: thin blades leaning with the slope near the camera, soft patches further out.
            float bl = N2(q.X * 46 + q.Z * 3, q.Z * 9, 7) * .55f + N2(q.X * 95, q.Z * 21 + q.X * 7, 8) * .45f, patch = F2(q.X * .55f, q.Z * .55f, 4, 9), far = F2(q.X * .12f, q.Z * .12f, 3, 12);
            var g1 = Mix(V(.022f, .125f, .03f), V(.085f, .27f, .04f), Sat(patch * 1.15f)); g1 = Mix(g1, V(.2f, .37f, .055f), Sat(far * 1.5f - .55f) * .55f);
            g1 *= Mix(1, .52f + bl * .98f, near * .95f + .05f);
            int cx = Fl(q.X * 5), cz = Fl(q.Z * 5); if (Hash(cx, cz, 22) > .93f && t < 34) { float ox = q.X * 5 - cx - .3f - .4f * Hash(cx, cz, 23), oz = q.Z * 5 - cz - .3f - .4f * Hash(cx, cz, 24), rr = (float)Math.Sqrt(ox * ox + oz * oz); g1 = Mix(g1, rr < .05f ? V(1f, .72f, .1f) : V(.85f, .85f, .78f), Step(.17f, .13f, rr) * Exp(-t * .05f)); }
            float dif = Sat(Vector3.Dot(n, sun)), sh = 1, st = .25f; for (int i = 0; i < 24 && st < 26; i++) { var p = q + n * .05f + sun * st; float g = p.Y - HillH(p.X, p.Z); sh = Math.Min(sh, 6 * g / st); if (sh < 0) break; st += Math.Max(.12f, g * .7f); }
            float cl = .62f + .38f * Step(.36f, .55f, F2(q.X * .045f + 3, q.Z * .045f, 3, 90)); sh = Step(0, 1, Sat(sh)) * cl;
            var col = g1 * (V(1.75f, 1.58f, 1.18f) * dif * sh * 1.55f + V(.33f, .52f, .72f) * (.55f + .45f * n.Y)); col += g1 * V(.8f, 1f, .3f) * P(Sat(Vector3.Dot(d, sun) * .5f + .5f), 5) * sh * .5f;
            return Mix(V(.42f, .76f, 1.02f), col, Exp(-P(t * .0062f, 1.4f)));
        }

        // --- lagoon -----------------------------------------------------------------------------------------------
        static float IsleH(float x, float z)
        {
            float a = Exp(-(P(Abs(x + 34), 2) / 420 + P(Abs(z - 118), 2) / 260)) * 15, b = Exp(-(P(Abs(x - 58), 2) / 700 + P(Abs(z - 165), 2) / 380)) * 21, c = Exp(-(P(Abs(x - 8), 2) / 60 + P(Abs(z - 190), 2) / 90)) * 7;
            float r = F2(x * .1f, z * .1f, 5, 130); return (a + b + c) * (.42f + 1.1f * r) - 1.6f;
        }
        static float Caustic(float x, float y)
        {
            float wx = x + F2(x * .6f, y * .6f, 2, 200) * 1.6f, wy = y + F2(x * .6f + 9, y * .6f, 2, 210) * 1.6f;
            float a = 1 - Abs(N2(wx * 1.3f, wy * 1.3f, 220) * 2 - 1), b = 1 - Abs(N2(wx * 2.1f + 7, wy * 2.1f, 230) * 2 - 1); return P(a, 7) * .75f + P(b, 8) * .55f;
        }
        static Vector3 LagoonFar(Vector3 ro, Vector3 d, Vector3 sun, float j, int steps)
        {
            float t = 70; for (int i = 0; i < 90 && t < 260; i++) { var p = ro + d * t; float g = p.Y - IsleH(p.X, p.Z); if (g < .02f)
                {
                    float e = .35f; var n = Vector3.Normalize(V(IsleH(p.X - e, p.Z) - IsleH(p.X + e, p.Z), 2 * e, IsleH(p.X, p.Z - e) - IsleH(p.X, p.Z + e)));
                    float tr = F2(p.X * .9f, p.Z * .9f + p.Y, 4, 140); var g1 = Mix(V(.03f, .14f, .035f), V(.17f, .4f, .06f), Sat(tr * 1.3f)); g1 = Mix(V(.92f, .84f, .66f), g1, Step(.25f, .9f, p.Y + tr * .5f - .2f));
                    var c = g1 * (V(1.7f, 1.55f, 1.25f) * Sat(Vector3.Dot(n, sun)) * 1.4f + V(.36f, .52f, .7f) * .8f); return Mix(V(.4f, .76f, 1.02f), c, Exp(-t * .0032f)); }
                t += Math.Max(.4f, g * .5f); }
            return Mix(Sky(V(5.5f, 0, 2), d, sun, .185f, j, steps, 5), V(.56f, .92f, 1.15f), Exp(-Math.Max(0, d.Y) * 14) * .65f);
        }
        static Vector3 Lagoon(float x, float y)
        {
            var sun = Vector3.Normalize(V(.42f, .6f, .55f)); var ro = V(0, 2.3f, 0); var d = Cam(x, y, V(0, -.07f, 1), 1.5f); float j = Hash((int)(x * 4000), (int)(y * 4000), 9);
            if (d.Y > -.0015f) return LagoonFar(ro, d, sun, j, 44);
            float t = Math.Min(-ro.Y / d.Y, 900); var p = ro + d * t; float X = p.X, Z = p.Z;
            float amp = .2f / (1 + t * .035f), e = .03f + t * .004f;
            float W(float a, float b) => F2(a * .55f, b * .95f, 3, 160) * 1.4f + F2(a * 2.3f + 3, b * 3.1f, 3, 170) * .42f + (t < 24 ? N2(a * 8, b * 10, 175) * .05f : 0);
            float w0 = W(X, Z); var n = Vector3.Normalize(V(-(W(X + e, Z) - w0) / e * amp, 1, -(W(X, Z + e) - w0) / e * amp));
            float f = .02f + .98f * P(1 - Sat(-Vector3.Dot(d, n)), 5); var r = Vector3.Reflect(d, n); r.Y = Abs(r.Y) + .004f; r = Vector3.Normalize(r);
            var refl = LagoonFar(p, r, sun, .5f, 12);
            // Seabed: sand bar on the left, deepening to the right and towards the horizon, with darker reef patches.
            float bar = Step(-9, 16, X + Z * .16f + (F2(X * .07f, Z * .07f, 3, 180) - .45f) * 26);
            float depth = .42f + bar * 2.7f + Step(20, 85, Z) * 6; var q = p + Vector3.Normalize(V(d.X, d.Y * 1.33f - .5f, d.Z)) * depth * .75f;
            float reef = Step(.52f, .66f, F2(q.X * .17f, q.Z * .17f, 4, 190)) * Step(.8f, 1.7f, depth);
            var bed = Mix(V(.88f, .74f, .5f), V(.76f, .62f, .4f), F2(q.X * 2.2f, q.Z * 6.5f, 3, 195)); bed = Mix(bed, V(.1f, .22f, .15f) * (.6f + F2(q.X * 2, q.Z * 2, 3, 196)), reef * .8f);
            bed *= .78f + Caustic(q.X * .95f, q.Z * .95f) * Exp(-depth * .28f) * .95f * Exp(-t * .02f);
            float path = depth * 2.3f; var abs = V(Exp(-path * .72f), Exp(-path * .1f), Exp(-path * .06f)); var body = V(.0f, .34f, .42f);
            var under = bed * abs * 1.12f + body * (V(1) - abs) * 1.05f;
            float gl = P(Sat(Vector3.Dot(r, sun)), 420) * 9; var col = Mix(under, refl, f * .9f) + V(1, .93f, .8f) * gl * (.35f + Hash(Fl(X * 16), Fl(Z * 16), 5));
            float foam = Step(.0f, .1f, depth - .42f) < .5f ? Step(.5f, .62f, F2(X * .9f, Z * 1.5f, 4, 199)) * .35f : 0; col = Mix(col, V(.95f, 1f, 1f), foam);
            return Mix(V(.3f, .75f, 1f), col, Exp(-t * .001f));
        }

        // --- aurora -----------------------------------------------------------------------------------------------
        static float MtnH(float a) => .035f + .125f * F2(a * 2.6f + 20, 4, 6, 300) * (.45f + Step(-.25f, .9f, Abs(a + .1f))) + .012f * F2(a * 22, 1, 3, 310);
        static Vector3 NightSky(Vector3 d, float jit)
        {
            float up = Sat(d.Y); var c = Mix(V(.03f, .15f, .2f), V(.004f, .016f, .06f), P(up, .5f));
            float sx = d.X / (Abs(d.Z) + .3f) * 210, sy = d.Y * 230; int ix = Fl(sx), iy = Fl(sy); float hs = Hash(ix, iy, 320);
            if (hs > .984f) { float ox = sx - ix - .5f, oy = sy - iy - .5f; c += V(.85f, .95f, 1f) * Exp(-(ox * ox + oy * oy) * 22) * (hs - .984f) * 75 * Step(.05f, .3f, up); }
            var a = Vector3.Zero; const int N = 56;
            for (int i = 0; i < N; i++)
            {
                float k = (i + jit) / N, hgt = 1 + k * .95f, s = hgt / (up + .2f); float px = d.X * s, pz = d.Z * s;
                float wx = px + F2(px * .55f, pz * .55f, 3, 330) * 2.2f, wz = pz + F2(px * .5f + 7, pz * .5f, 3, 340) * 2.2f;
                float rid = 1 - Abs(N2(wx * .62f, wz * .95f, 350) * 2 - 1), cur = P(rid, 11) * (.45f + .95f * N2(wx * 5.5f, wz * 5.5f, 360));
                float env = Step(.18f, .75f, N2(px * .3f + 4, pz * .3f, 370)); var hue = k < .35f ? Mix(V(.1f, 1f, .45f), V(.05f, .85f, .8f), k / .35f) : Mix(V(.05f, .85f, .8f), V(.42f, .3f, .95f), (k - .35f) / .65f);
                a += hue * cur * env * Exp(-k * 2.6f) * Step(0, .07f, k);
            }
            return c + a * (3.4f / N * 2.6f) * Step(.015f, .22f, up);
        }
        static Vector3 AurFar(Vector3 d, float j)
        {
            float a = (float)Math.Atan2(d.X, d.Z), m = MtnH(a); var s = NightSky(d, j); if (d.Y > m) return s;
            float snow = Step(.3f, .95f, F2(a * 60 + d.Y * 40, d.Y * 42, 5, 380) + (d.Y - .06f) * 3.2f); var rock = Mix(V(.008f, .024f, .036f), V(.05f, .17f, .19f), snow * .75f); return Mix(rock, V(.03f, .16f, .19f), Exp(-Sat(d.Y) * 34) * .75f);
        }
        static Vector3 Aurora(float x, float y)
        {
            float j = Hash((int)(x * 5000), (int)(y * 5000), 11); var d = Cam(x, y, V(0, .2f, 1), 1.3f); if (d.Y > 0) return AurFar(d, j);
            float t = 1.4f / Math.Max(-d.Y, .002f), X = d.X * t, Z = d.Z * t, amp = .05f / (1 + t * .05f), e = .04f + t * .004f;
            float W(float a, float b) => F2(a * .7f, b * 1.7f, 4, 390); float w0 = W(X, Z);
            var n = Vector3.Normalize(V(-(W(X + e, Z) - w0) / e * amp, 1, -(W(X, Z + e) - w0) / e * amp * 1.6f)); var r = Vector3.Reflect(d, n); r.Y = Abs(r.Y);
            float f = .06f + .94f * P(1 - Sat(-Vector3.Dot(d, n)), 4); return Mix(V(.003f, .045f, .06f), AurFar(Vector3.Normalize(r), j) * .92f, Sat(f + .32f));
        }

        // --- midnight lagoon: the first picture again, at night, for dark mode ---------------------------------------
        static readonly Vector3 Moon = Vector3.Normalize(V(-.34f, .235f, 1)); static Vector3[] _lamps; static Ball[] _drops;
        static void InitNight()
        {
            var r = new Random(23); _lamps = new Vector3[17]; for (int i = 0; i < _lamps.Length; i++) { float a = i < 9 ? .245f + i * .021f + (float)r.NextDouble() * .012f : -.36f + (i - 9) * .024f + (float)r.NextDouble() * .012f; _lamps[i] = Vector3.Normalize(V((float)Math.Sin(a), .003f + (float)r.NextDouble() * .012f, (float)Math.Cos(a))); }
            _drops = new Ball[26]; for (int i = 0; i < _drops.Length; i++) { float k = (float)r.NextDouble(), side = i % 5 == 0 ? .1f : i % 2 == 0 ? 1.12f : -1.2f; _drops[i] = new Ball { X = side + ((float)r.NextDouble() - .5f) * .75f, Y = -.92f + (float)r.NextDouble() * 1.45f, R = .010f + .085f * k * k * k }; }
        }
        static Vector3 MoonSky(Vector3 ro, Vector3 d, float jit, int steps)
        {
            float up = Sat(d.Y), mu = Vector3.Dot(d, Moon); var c = Mix(V(.022f, .15f, .21f), V(.004f, .017f, .07f), P(up, .42f)); c += V(.10f, .30f, .38f) * P(Sat(mu), 22) * .42f + V(.35f, .6f, .7f) * P(Sat(mu), 260) * .55f;
            float sx = d.X / (Abs(d.Z) + .3f) * 230, sy = d.Y * 250; int ix = Fl(sx), iy = Fl(sy); float hs = Hash(ix, iy, 720); if (hs > .985f) { float ox = sx - ix - .5f, oy = sy - iy - .5f; c += V(.85f, .95f, 1f) * Exp(-(ox * ox + oy * oy) * 24) * (hs - .985f) * 70 * Step(.04f, .28f, up); }
            float ang = (float)Math.Acos(Math.Min(1, mu)), disc = Step(.0455f, .0440f, ang); if (disc > 0) { var q = (d - Moon) * 34; c = Mix(c, V(2.1f, 2.1f, 1.85f) * (.34f + 1.05f * Step(.22f, .72f, F2(q.X * 1.7f + 4, q.Y * 1.7f, 4, 730))), disc); }
            if (d.Y < .02f) return c; float t0 = (1.6f - ro.Y) / d.Y, t1 = Math.Min((3.1f - ro.Y) / d.Y, t0 + 14); if (t0 > 60) return c; float dt = (t1 - t0) / steps, T = 1; var acc = Vector3.Zero;
            for (int i = 0; i < steps && T > .02f; i++)
            {
                var p = ro + d * (t0 + dt * (i + jit)); float den = CloudD(p, .165f, 5); if (den <= .003f) continue; float sh = 0; for (int k = 1; k <= 3; k++) sh += CloudD(p + Moon * (.16f * k * k * .6f), .165f, 3) * .2f * k;
                var col = V(.05f, .115f, .19f) + V(.42f, .62f, .74f) * Exp(-sh * 1.5f) * (.10f + .95f * P(Sat(mu), 18)); float a = 1 - Exp(-den * dt * 3.6f); acc += col * a * T; T *= 1 - a;
            }
            return Mix(c, c * T + acc, Exp(-Math.Max(0, t0 - 5) * .055f));
        }
        static Vector3 NightFar(Vector3 ro, Vector3 d, float j, int steps)
        {
            var c = Vector3.Zero; bool land = false; float t = 70; for (int i = 0; i < 90 && t < 260; i++)
            {
                var p = ro + d * t; float g = p.Y - IsleH(p.X, p.Z); if (g < .02f)
                {
                    float e = .35f; var n = Vector3.Normalize(V(IsleH(p.X - e, p.Z) - IsleH(p.X + e, p.Z), 2 * e, IsleH(p.X, p.Z - e) - IsleH(p.X, p.Z + e))); float tr = F2(p.X * .9f, p.Z * .9f + p.Y, 4, 140);
                    c = Mix(V(.006f, .035f, .04f), V(.03f, .11f, .10f), Sat(tr * 1.3f)) * (.55f + 2.1f * P(1 - Sat(-Vector3.Dot(n, d)), 2)); c = Mix(V(.03f, .16f, .21f), c, Exp(-t * .0045f)); land = true; break;
                }
                t += Math.Max(.4f, g * .5f);
            }
            if (!land) c = Mix(MoonSky(V(5.5f, 0, 2), d, j, steps), V(.05f, .26f, .32f), Exp(-Math.Max(0, d.Y) * 16) * .55f);
            foreach (var l in _lamps) { float a = 1 - Vector3.Dot(d, l); c += V(1f, .62f, .22f) * (Exp(-a * 900000) * 1.6f + Exp(-a * 60000) * .30f + Exp(-a * 5000) * .035f); } return c;
        }
        static Vector3 NightBay(float x, float y, bool quick)
        {
            var ro = V(0, 2.3f, 0); var d = Cam(x, y, V(0, -.07f, 1), 1.5f); float j = Hash((int)(x * 4000), (int)(y * 4000), 19); if (d.Y > -.0015f) return NightFar(ro, d, j, quick ? 14 : 40);
            float t = Math.Min(-ro.Y / d.Y, 900); var p = ro + d * t; float X = p.X, Z = p.Z, amp = .17f / (1 + t * .035f), e = .03f + t * .004f;
            float W(float a, float b) => F2(a * .55f, b * .95f, 3, 160) * 1.4f + F2(a * 2.3f + 3, b * 3.1f, 3, 170) * .42f; float w0 = W(X, Z); var n = Vector3.Normalize(V(-(W(X + e, Z) - w0) / e * amp, 1, -(W(X, Z + e) - w0) / e * amp));
            float f = .03f + .97f * P(1 - Sat(-Vector3.Dot(d, n)), 5); var r = Vector3.Reflect(d, n); r.Y = Abs(r.Y) + .004f; r = Vector3.Normalize(r); var refl = NightFar(p, r, .5f, 10);
            float bar = Step(-9, 16, X + Z * .16f + (F2(X * .07f, Z * .07f, 3, 180) - .45f) * 26), depth = .42f + bar * 2.7f + Step(20, 85, Z) * 6; var q = p + Vector3.Normalize(V(d.X, d.Y * 1.33f - .5f, d.Z)) * depth * .75f;
            // The sea glows by itself where it is shallow, the way plankton does when small waves stir it.
            float net = Caustic(q.X * .8f, q.Z * .8f), stir = Step(.34f, .7f, F2(X * .22f + 5, Z * .16f, 4, 740)); var glow = Mix(V(.02f, .78f, .62f), V(.05f, .50f, .95f), Sat(depth * .32f)) * (net * .85f + .10f) * Exp(-depth * .42f) * (.30f + 1.15f * stir) * Exp(-t * .022f);
            var under = Mix(V(.006f, .085f, .105f), V(.002f, .028f, .06f), Sat(depth * .3f)) + glow; float gl = P(Sat(Vector3.Dot(r, Moon)), 260) * 2.1f; int hx = Fl(X * 9), hz = Fl(Z * 9); float spark = Hash(hx, hz, 750) > .986f && t < 26 ? Exp(-(P(Abs(X * 9 - hx - .5f), 2) + P(Abs(Z * 9 - hz - .5f), 2)) * 16) * stir : 0;
            return Mix(under, refl, Sat(f * .95f + .10f)) + V(.75f, .92f, 1f) * gl * (.4f + Hash(Fl(X * 16), Fl(Z * 16), 5) * .8f) + V(.35f, 1f, .85f) * spark * .9f;
        }
        static Vector3 Midnight(float x, float y)
        {
            var c = NightBay(x, y, false);
            foreach (var b in _drops)
            {
                float dx = (x - b.X) / b.R, dy = (y - b.Y) / b.R, r2 = dx * dx + dy * dy; if (r2 > 5) continue; float r = (float)Math.Sqrt(r2); if (r > 1) { c += V(.08f, .42f, .46f) * Exp(-(r - 1) * 3.4f) * .13f; if (r > 1.04f) continue; }
                float rim = P(Math.Min(r, 1), 5), a = Step(1.04f, .96f, r); var ins = NightBay(b.X - dx * b.R * 1.5f, b.Y - dy * b.R * 1.5f, true) * 1.12f + V(.01f, .05f, .06f); var bc = Mix(ins, V(.22f, .72f, .78f), rim * .62f);
                bc += V(.9f, 1f, 1f) * Exp(-(P(Abs(dx + .38f), 2) + P(Abs(dy - .46f), 2)) * 22) * .95f + V(.3f, 1f, .7f) * Exp(-(P(Abs(dx - .36f), 2) + P(Abs(dy + .52f), 2)) * 9) * .34f; c = Mix(c, bc, a * .94f);
            }
            return c * V(.50f, .52f, .58f) * (1 - .22f * Sat(y)); // dark enough that white windows and light text stand out
        }

        // --- reef: under the surface ------------------------------------------------------------------------------
        struct Ball { public float X, Y, R; } static Ball[] _bub; static float[][] _fish;
        static void InitReef()
        {
            var rnd = new Random(41); _bub = new Ball[74]; for (int i = 0; i < _bub.Length; i++) { float k = (float)rnd.NextDouble(); float col = i % 3 == 0 ? -1.02f : i % 3 == 1 ? 1.12f : .46f; float yy = (float)rnd.NextDouble() * 2.1f - 1.05f; _bub[i] = new Ball { X = col + (float)(rnd.NextDouble() - .5) * (.22f + .3f * (yy + 1)), Y = yy, R = .006f + .062f * k * k * k * k + .006f * (yy + 1) }; }
            _fish = new float[46][]; for (int i = 0; i < 46; i++) { double a = rnd.NextDouble() * 6.28, q = Math.Sqrt(rnd.NextDouble()); _fish[i] = new[] { (float)(-.28 + Math.Cos(a) * q * .42), (float)(.02 + Math.Sin(a) * q * .15), (float)(.013 + rnd.NextDouble() * .013), (float)(rnd.NextDouble() * .3 - .1) }; }
        }
        static Vector3 ReefBg(float x, float y)
        {
            const float sx = .38f, sy = 1.32f; float g = Sat((y + 1) * .5f); var c = Mix(V(.003f, .075f, .2f), V(.02f, .46f, .68f), P(g, 1.25f)); c = Mix(c, V(.34f, .9f, .92f), P(g, 5) * .75f);
            float dx = x - sx, dy = y - sy, dist = (float)Math.Sqrt(dx * dx + dy * dy); c += V(.55f, .95f, .85f) * Exp(-dist * 1.75f) * .95f;
            float ang = (float)Math.Atan2(dx, -dy), ray = P(N2(ang * 9, 2.2f, 400), 2.2f) * .75f + P(N2(ang * 23 + 5, 7.1f, 410), 3) * .55f + P(N2(ang * 47, 3.7f, 415), 4) * .3f; c += V(.36f, .85f, .85f) * ray * Exp(-dist * 1.12f) * .85f * Step(-1.25f, .5f, y);
            if (y > .5f) { float pz = .32f / Math.Max(.03f, 1.12f - y), k = Step(.5f, .92f, y); c += V(.75f, 1f, .95f) * Caustic(x * pz * 3.1f, pz * 5.2f) * k * .85f; }
            float bed = -.77f + .11f * F2(x * 1.3f + 3, 2, 4, 420) + .05f * Sin(x * 2.1f); if (y < bed)
            {
                float z = (bed - y), q = 1 / (z + .16f); float ca = Caustic(x * q * 1.5f, q * 3.6f); var sand = Mix(V(.05f, .32f, .4f), V(.42f, .66f, .56f), Sat(z * 3.4f)) * (.62f + ca * 1.1f + .22f * F2(x * q * 3, q * 9, 3, 430)); c = Mix(c, sand, Step(0, .045f, z) * .92f);
            }
            // Coral and sea fans, as soft layered silhouettes rising from the bed.
            for (int l = 0; l < 3; l++)
            {
                float side = Step(.35f, 1.5f, Abs(x + .12f * l)), h = -1.02f + .16f * l * -.35f + side * (.30f + .5f * F2(x * 3.4f + l * 11, l, 5, 440)) + side * .075f * P(1 - Abs(Sin(x * (21 + l * 8) + F2(x * 9, y * 9, 3, 450) * 6)), 2);
                float m = Step(0, .012f, h - y); var cc = l == 0 ? V(.012f, .2f, .29f) : l == 1 ? V(.01f, .13f, .17f) : V(.005f, .06f, .1f); c = Mix(c, cc * (.45f + 1.15f * F2(x * 26, y * 26, 4, 460 + l)) * (1 + Sat((y + 1) * 1.2f)), m * (.72f + .12f * l));
            }
            return c;
        }
        static Vector3 Reef(float x, float y)
        {
            var c = ReefBg(x, y);
            foreach (var f in _fish) { float u = (x - f[0]) / f[2], v = (y - f[1] - f[3] * (x - f[0])) / f[2]; if (Abs(u) > 2.2f || Abs(v) > 1.4f) continue; float body = u * u / 1.7f + v * v * 5.2f, tail = u < -1 && u > -1.85f ? Abs(v) - (-u - 1) * .62f : 1; float m = Math.Max(Step(1.05f, .9f, body), Step(.06f, -.02f, tail)); c = Mix(c, Mix(V(1f, .72f, .16f), V(.06f, .3f, .42f), Sat(.45f - v * 1.7f)), m * .9f); }
            foreach (var b in _bub)
            {
                float dx = (x - b.X) / b.R, dy = (y - b.Y) / b.R, r2 = dx * dx + dy * dy; if (r2 > 1.04f) continue; float r = (float)Math.Sqrt(Math.Min(r2, 1)), rim = P(r, 5), a = Step(1.04f, .97f, (float)Math.Sqrt(r2));
                var ins = ReefBg(b.X - dx * b.R * 1.6f, Math.Min(1, b.Y - dy * b.R * 1.6f + .06f)) * 1.05f; var bc = Mix(ins, V(.72f, 1f, 1f), rim * .62f); bc += V(1) * (Exp(-(P(Abs(dx + .38f), 2) + P(Abs(dy - .46f), 2)) * 20) * 1.5f + Exp(-(P(Abs(dx - .4f), 2) + P(Abs(dy + .5f), 2)) * 14) * .35f); c = Mix(c, bc, a * .92f);
            }
            return c;
        }

        // --- glass garden -----------------------------------------------------------------------------------------
        struct Orb { public Vector3 C; public float R; public bool Shell; } static Orb[] _orbs; static float[][] _bok;
        static void InitGarden()
        {
            _orbs = new[] { O(-.98f, -.2f, 4.0f, .66f, false), O(.72f, .16f, 4.7f, .92f, true), O(1.62f, -.52f, 3.8f, .36f, false), O(-.12f, -.62f, 3.5f, .25f, false), O(-1.72f, .62f, 5.2f, .42f, true), O(.02f, .82f, 5.6f, .34f, true), O(.42f, -.86f, 3.2f, .13f, false), O(-.36f, .22f, 4.4f, .15f, false), O(1.86f, .86f, 5.6f, .3f, true), O(-1.56f, -.82f, 3.3f, .19f, false), O(1.12f, -.93f, 3.4f, .1f, true) };
            var r = new Random(8); _bok = new float[90][]; for (int i = 0; i < 90; i++) _bok[i] = new[] { (float)r.NextDouble() * 4.6f - 2.3f, (float)r.NextDouble() * 2.6f - 1.45f, .035f + (float)(r.NextDouble() * r.NextDouble()) * .24f, (float)r.NextDouble(), .15f + .5f * (float)r.NextDouble() };
            Orb O(float x, float y, float z, float rad, bool s) => new Orb { C = V(x * z / 2.6f * 1.02f, y * z / 2.6f, z), R = rad * z / 5.2f * 1.15f, Shell = s };
        }
        static Vector3 GEnv(Vector3 d)
        {
            float z = Math.Max(.25f, Abs(d.Z)), x = d.X / z * 2f, y = d.Y / z * 2f; if (d.Z < 0) { x = -x; }
            float g = Step(-1.25f, 1.05f, y + .16f * Sin(x * 1.3f + .4f)); var c = Mix(V(.05f, .3f, .035f), V(.35f, .66f, .1f), Step(0, .42f, g)); c = Mix(c, V(.3f, .82f, .82f), Step(.36f, .62f, g)); c = Mix(c, V(.05f, .4f, .85f), Step(.62f, 1f, g));
            c += V(1f, .95f, .7f) * Exp(-((x + 1.1f) * (x + 1.1f) + (y - .95f) * (y - .95f)) * 1.15f) * 1.15f;
            foreach (var b in _bok) { float dx = x - b[0], dy = y - b[1], r = (float)Math.Sqrt(dx * dx + dy * dy) / b[2]; if (r > 1.08f) continue; float m = Step(1.08f, .93f, r) * (.5f + .5f * P(Math.Min(r, 1), 4)) * b[4]; c += (b[1] < -.12f ? Mix(V(.55f, .85f, .16f), V(.95f, .95f, .45f), b[3]) : Mix(V(.4f, .85f, 1f), V(.9f, 1f, 1f), b[3])) * m * .5f; }
            return c;
        }
        static bool HitOrb(Vector3 ro, Vector3 rd, Orb o, out float t) { var oc = ro - o.C; float b = Vector3.Dot(oc, rd), c = oc.LengthSquared() - o.R * o.R, h = b * b - c; t = 0; if (h < 0) return false; t = -b - (float)Math.Sqrt(h); return t > .001f; }
        static Vector3 Refr(Vector3 i, Vector3 n, float eta) { float c = -Vector3.Dot(n, i), k = 1 - eta * eta * (1 - c * c); return k < 0 ? Vector3.Reflect(i, n) : Vector3.Normalize(i * eta + n * (eta * c - (float)Math.Sqrt(k))); }
        static Vector3 Studio(Vector3 r) // reflections: open sky plus a soft window, the signature gloss
        {
            var c = Mix(V(.16f, .4f, .12f), V(.55f, .9f, 1.1f), Step(-.3f, .5f, r.Y)); var l = Vector3.Normalize(V(-.5f, .72f, -.5f)); float s = Vector3.Dot(r, l);
            float wx = Vector3.Dot(r, Vector3.Normalize(Vector3.Cross(l, V(0, 1, 0)))), wy = Vector3.Dot(r, Vector3.Normalize(Vector3.Cross(Vector3.Cross(l, V(0, 1, 0)), l))); if (s > 0) c += V(5.4f, 5.6f, 5.7f) * Step(.3f, .24f, Abs(wx)) * Step(.27f, .21f, Abs(wy)); return c;
        }
        static Vector3 Trace(Vector3 ro, Vector3 rd, int depth)
        {
            float best = 1e9f; Orb hit = default; foreach (var o in _orbs) if (HitOrb(ro, rd, o, out var t) && t < best) { best = t; hit = o; } if (best > 1e8f || depth == 0) return GEnv(rd);
            var p = ro + rd * best; var n = Vector3.Normalize(p - hit.C); float f = .04f + .96f * P(1 - Sat(-Vector3.Dot(rd, n)), 5); var refl = Studio(Vector3.Reflect(rd, n));
            if (hit.Shell)
            {
                float th = -Vector3.Dot(rd, n), ph = (1 - th) * 9 + F2(n.X * 2 + 3, n.Y * 3, 3, 500) * 5; var iri = V(.5f + .5f * Sin(ph), .5f + .5f * Sin(ph + 2.1f), .5f + .5f * Sin(ph + 4.2f)); float edge = P(1 - Sat(th), 2.2f);
                var bn = Vector3.Normalize(n * V(1, 1, -1)); var back = Studio(Vector3.Reflect(rd, -bn)) * .05f; return Trace(p + rd * hit.R * 2.05f, rd, depth - 1) * (1 - edge * .35f) + refl * (f * .85f + .045f) + iri * edge * .42f + back;
            }
            var ri = Refr(rd, n, 1 / 1.42f); float tl = -2 * Vector3.Dot(ri, n) * hit.R; var p2 = p + ri * tl; var n2 = -Vector3.Normalize(p2 - hit.C); var ro2 = Refr(ri, n2, 1.42f); var thru = Trace(p2 + ro2 * .01f, ro2, depth - 1) * V(.9f, 1f, .98f);
            float glow = P(Sat(Vector3.Dot(ri, Vector3.Normalize(V(.45f, -.7f, .5f)))), 5) * .55f; return thru * (1 - f) + refl * (f + .02f) + V(.75f, 1f, .75f) * glow;
        }
        static Vector3 Garden(float x, float y) => Trace(Vector3.Zero, Vector3.Normalize(V(x, y, 2.6f * .98f)), 5);

        // --- flow: ribbons of light -------------------------------------------------------------------------------
        static Vector3 Flow(float x, float y)
        {
            float g = Sat((y + 1) * .5f + x * .1f); var c = Mix(V(.0f, .13f, .2f), V(.02f, .37f, .58f), g); c = Mix(c, V(.06f, .5f, .3f), Exp(-((x + 1.1f) * (x + 1.1f) * .8f + (y + .75f) * (y + .75f) * 1.6f)) * .85f);
            c += V(.45f, .95f, 1f) * Exp(-((x - .85f) * (x - .85f) * .9f + (y - .55f) * (y - .55f) * 2.6f)) * .55f;
            for (int i = 0; i < 9; i++)
            {
                float k = i / 8f, yy = -.12f + .62f * (k - .5f) * Cos(x * .85f + .5f) + .36f * Sin(x * (1.05f + k * .35f) + k * 1.5f - .5f) + .1f * Sin(x * 2.4f + k * 3.3f), d = y - yy;
                var hue = Mix(Mix(V(.1f, .8f, .45f), V(.1f, .75f, .95f), Sat(k * 1.6f)), V(.75f, 1f, .9f), Sat(k * 1.6f - .8f) * .7f); float fade = .35f + .65f * Exp(-(x - .5f + k) * (x - .5f + k) * .55f);
                if (d < 0) c += hue * Exp(d * (5.2f + 3 * k)) * .105f * fade; c += hue * Exp(-d * d * 60000) * .5f * fade + hue * Exp(-Abs(d) * 85) * .16f * fade;
            }
            for (int i = 0; i < 46; i++)
            {
                float bx = Hash(i, 1, 600) * 3.6f - 1.8f, by = -.15f + .36f * Sin(bx * 1.2f - .2f) + (Hash(i, 2, 600) - .5f) * .75f, r = .004f + .05f * P(Hash(i, 3, 600), 3), dd = (float)Math.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by)) / r;
                if (dd < 1.1f) c += V(.6f, 1f, 1f) * Step(1.1f, .95f, dd) * (.07f + .34f * P(Math.Min(dd, 1), 6)) + V(1) * Exp(-(P(Abs((x - bx) / r + .35f), 2) + P(Abs((y - by) / r - .4f), 2)) * 22) * .5f; else if (dd < 5) c += V(.3f, .8f, .9f) * Exp(-dd * 1.6f) * .1f;
            }
            return c;
        }
    }
}
