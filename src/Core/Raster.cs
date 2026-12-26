using System;
using System.Collections.Generic;

namespace FrutigerAero
{
    /// <summary>A picture as plain numbers (0xAARRGGBB) with the operations of Aero Paint that work on pixels.</summary>
    public sealed class Raster
    {
        public readonly int W, H; public readonly int[] P; public Raster(int w, int h, int fill = -1) { W = w; H = h; P = new int[checked(w * h)]; if (fill != 0) for (int i = 0; i < P.Length; i++) P[i] = fill; } public Raster(int w, int h, int[] p) { if (p.Length != w * h) throw new ArgumentException("Size"); W = w; H = h; P = p; }
        public int this[int x, int y] { get => P[y * W + x]; set => P[y * W + x] = value; }
        public Raster Copy() => new Raster(W, H, (int[])P.Clone());
        /// <summary>Fills the area of one colour around a point, line by line. Returns what changed as x, y, width, height, or null.</summary>
        public int[] Fill(int x, int y, int colour, int tolerance = 0)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return null; int old = P[y * W + x]; if (old == colour) return null; bool Same(int c) { if (c == old) return true; if (tolerance == 0) return false; for (int s = 0; s < 32; s += 8) if (Math.Abs((c >> s & 255) - (old >> s & 255)) > tolerance) return false; return true; }
            var done = new bool[P.Length]; var q = new Stack<int>(); q.Push(y * W + x); int l = x, r = x, t = y, b = y; while (q.Count > 0)
            {
                int i = q.Pop(); if (done[i] || !Same(P[i])) continue; int row = i / W, a = i, z = i, from = row * W, to = from + W - 1; while (a > from && !done[a - 1] && Same(P[a - 1])) a--; while (z < to && !done[z + 1] && Same(P[z + 1])) z++; l = Math.Min(l, a - from); r = Math.Max(r, z - from); t = Math.Min(t, row); b = Math.Max(b, row);
                bool up = false, down = false; for (int k = a; k <= z; k++) { P[k] = colour; done[k] = true; if (row > 0) { bool s = !done[k - W] && Same(P[k - W]); if (s && !up) q.Push(k - W); up = s; } if (row < H - 1) { bool s = !done[k + W] && Same(P[k + W]); if (s && !down) q.Push(k + W); down = s; } }
            }
            return new[] { l, t, r - l + 1, b - t + 1 };
        }
        public Raster Cut(int x, int y, int w, int h) { var r = new Raster(w, h, 0); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) if (x + i >= 0 && x + i < W && y + j >= 0 && y + j < H) r.P[j * w + i] = P[(y + j) * W + x + i]; return r; }
        public void Put(Raster s, int x, int y) { for (int j = Math.Max(0, -y); j < s.H && y + j < H; j++) for (int i = Math.Max(0, -x); i < s.W && x + i < W; i++) P[(y + j) * W + x + i] = s.P[j * s.W + i]; }
        public void Clear(int x, int y, int w, int h, int colour) { for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++) for (int i = Math.Max(0, x); i < Math.Min(W, x + w); i++) P[j * W + i] = colour; }
        /// <summary>A sheet of another size; new parts take the background colour.</summary>
        public Raster Sheet(int w, int h, int colour) { var r = new Raster(w, h, colour); r.Put(this, 0, 0); return r; }
        public Raster Turn(int quarters) { quarters = (quarters % 4 + 4) % 4; if (quarters == 0) return Copy(); var r = quarters == 2 ? new Raster(W, H, 0) : new Raster(H, W, 0); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int c = P[y * W + x]; if (quarters == 1) r.P[x * r.W + H - 1 - y] = c; else if (quarters == 2) r.P[(H - 1 - y) * W + W - 1 - x] = c; else r.P[(W - 1 - x) * r.W + y] = c; } return r; }
        public Raster Flip(bool across) { var r = new Raster(W, H, 0); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) r.P[y * W + x] = across ? P[y * W + W - 1 - x] : P[(H - 1 - y) * W + x]; return r; }
        public void Invert(int x, int y, int w, int h) { for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++) for (int i = Math.Max(0, x); i < Math.Min(W, x + w); i++) P[j * W + i] ^= 0xFFFFFF; }
    }

    /// <summary>Undo and redo with only the changed part of the picture kept, and a limit on the memory this may take.</summary>
    public sealed class RasterHistory
    {
        sealed class Step { public int X, Y; public Raster Before, After; public bool Whole; public long Size => 4L * (Before.P.Length + After.P.Length); }
        readonly List<Step> _undo = new List<Step>(), _redo = new List<Step>(); public long Limit = 300L << 20; public bool CanUndo => _undo.Count > 0; public bool CanRedo => _redo.Count > 0; public int Count => _undo.Count;
        /// <summary>Notes the difference between two states. Returns false when nothing changed.</summary>
        public bool Note(Raster before, Raster after)
        {
            Step s; if (before.W != after.W || before.H != after.H) s = new Step { Whole = true, Before = before, After = after.Copy() };
            else { int w = after.W, h = after.H, t = 0, b = h - 1, l = w, r = -1; bool Row(int y) { for (int i = y * w; i < (y + 1) * w; i++) if (before.P[i] != after.P[i]) return true; return false; } while (t < h && !Row(t)) t++; if (t == h) return false; while (!Row(b)) b--; for (int y = t; y <= b; y++) { int o = y * w; for (int x = 0; x < l; x++) if (before.P[o + x] != after.P[o + x]) { l = x; break; } for (int x = w - 1; x > r; x--) if (before.P[o + x] != after.P[o + x]) { r = x; break; } } s = new Step { X = l, Y = t, Before = before.Cut(l, t, r - l + 1, b - t + 1), After = after.Cut(l, t, r - l + 1, b - t + 1) }; }
            _undo.Add(s); _redo.Clear(); long sum = 0; for (int i = _undo.Count - 1; i >= 0; i--) { sum += _undo[i].Size; if (sum > Limit && i < _undo.Count - 1) { _undo.RemoveRange(0, i + 1); break; } } return true;
        }
        public Raster Undo(Raster now) => Move(_undo, _redo, now, true); public Raster Redo(Raster now) => Move(_redo, _undo, now, false); public void Clear() { _undo.Clear(); _redo.Clear(); }
        static Raster Move(List<Step> from, List<Step> to, Raster now, bool back) { if (from.Count == 0) return now; var s = from[from.Count - 1]; from.RemoveAt(from.Count - 1); to.Add(s); var p = back ? s.Before : s.After; if (s.Whole) return p.Copy(); now.Put(p, s.X, s.Y); return now; }
    }
}
