using System;
using System.Collections.Generic;
using System.Text;

namespace FrutigerAero
{
    /// <summary>One character cell of a terminal. Colours: 0 is the default, 0x01xxxxxx an entry of the palette, 0x02rrggbb a colour of its own.</summary>
    public struct Cell { public int Rune; public uint Fore, Back; public byte Style; public const byte Bold = 1, Dim = 2, Italic = 4, Underline = 8, Inverse = 16, Strike = 32, Hidden = 64; public const int Tail = -1; }

    /// <summary>The screen of a terminal: takes the text that programs print, with its control sequences, and keeps the resulting characters. Knows nothing of windows or pictures.</summary>
    public sealed class VtScreen
    {
        public int Columns { get; private set; } public int Rows { get; private set; } public int X { get; private set; } public int Y { get; private set; } public bool CursorVisible { get; private set; } = true; public int CursorShape { get; private set; }
        public bool AppKeys { get; private set; } public bool BracketedPaste { get; private set; } public bool Alternate => _main != null; public string Title { get; private set; } = ""; public int MouseMode { get; private set; } public bool MouseSgr { get; private set; }
        /// <summary>Lines that have left the top of the screen, oldest first.</summary>
        public readonly List<Cell[]> Past = new List<Cell[]>(); public int Keep = 5000; public long Dropped { get; private set; } public event Action TitleChanged, Bell; public event Action<string> Reply;
        Cell[][] _s, _main; Cell _pen; int _top, _bottom, _sx, _sy, _mx, _my; Cell _spen, _mpen; bool _wrap, _auto = true, _origin, _insert, _graphics; bool[] _tabs; int _last;

        public VtScreen(int columns, int rows) { Columns = Math.Max(2, columns); Rows = Math.Max(1, rows); _s = Blank(); _bottom = Rows - 1; Tabs(); }
        Cell Empty() => new Cell { Rune = ' ', Back = _pen.Back }; Cell[] Row() { var r = new Cell[Columns]; var e = Empty(); for (int i = 0; i < r.Length; i++) r[i] = e; return r; }
        Cell[][] Blank() { var s = new Cell[Rows][]; for (int i = 0; i < Rows; i++) s[i] = Row(); return s; } void Tabs() { _tabs = new bool[Columns]; for (int i = 8; i < Columns; i += 8) _tabs[i] = true; }
        /// <summary>A line by its number, counted from the oldest one that is kept.</summary>
        public Cell[] Line(int n) => n < Past.Count ? Past[n] : _s[n - Past.Count]; public int Lines => Past.Count + Rows;
        public static string Text(Cell[] l, int from = 0, int to = int.MaxValue) { var b = new StringBuilder(); for (int i = from; i < Math.Min(l.Length, to); i++) if (l[i].Rune > 0) b.Append(char.ConvertFromUtf32(l[i].Rune)); return b.ToString(); }

        public void Resize(int columns, int rows)
        {
            columns = Math.Max(2, columns); rows = Math.Max(1, rows); if (columns == Columns && rows == Rows) return; Columns = columns; Rows = rows;
            Cell[][] Fit(Cell[][] a, bool past, ref int y) { var l = new List<Cell[]>(a); while (l.Count > rows) { if (l.Count - 1 > y) l.RemoveAt(l.Count - 1); else { if (past) Remember(l[0]); l.RemoveAt(0); y--; } } while (l.Count < rows) l.Add(Row()); for (int i = 0; i < l.Count; i++) if (l[i].Length != columns) { var n = Row(); Array.Copy(l[i], n, Math.Min(columns, l[i].Length)); l[i] = n; } return l.ToArray(); }
            int cy = Y; _s = Fit(_s, _main == null, ref cy); Y = Math.Max(0, Math.Min(rows - 1, cy)); X = Math.Min(X, columns - 1); if (_main != null) _main = Fit(_main, true, ref _my); _top = 0; _bottom = rows - 1; _wrap = false; Tabs();
        }
        void Remember(Cell[] l) { Past.Add(l); if (Past.Count > Keep) { int n = Math.Max(1, Keep / 20); Past.RemoveRange(0, n); Dropped += n; } }

        // --- reading -------------------------------------------------------------------------------------------------
        enum S { Text, Escape, Csi, Osc, OscEnd, Skip, SkipEnd, Charset } S _state; readonly StringBuilder _arg = new StringBuilder(); char _high;
        public void Write(string t)
        {
            foreach (var c in t) switch (_state)
                {
                    case S.Text:
                        if (c < ' ' || c == 0x7F) Control(c); else if (char.IsHighSurrogate(c)) _high = c; else if (char.IsLowSurrogate(c)) { if (_high != 0) Put(char.ConvertToUtf32(_high, c)); _high = '\0'; } else Put(c); break;
                    case S.Escape: _state = S.Text; Escape(c); break;
                    case S.Csi: if (c >= 0x40 && c <= 0x7E) { _state = S.Text; Csi(c, _arg.ToString()); } else if (c == 0x1B) _state = S.Escape; else if (c < ' ') Control(c); else if (_arg.Length < 256) _arg.Append(c); break;
                    case S.Osc: if (c == 7) { _state = S.Text; Osc(_arg.ToString()); } else if (c == 0x1B) _state = S.OscEnd; else if (_arg.Length < 4096) _arg.Append(c); break;
                    case S.OscEnd: _state = S.Text; Osc(_arg.ToString()); if (c != '\\') { Escape(c); } break;
                    case S.Skip: if (c == 0x1B) _state = S.SkipEnd; else if (c == 7) _state = S.Text; break;
                    case S.SkipEnd: _state = c == '\\' ? S.Text : S.Skip; break;
                    case S.Charset: _graphics = c == '0'; _state = S.Text; break;
                }
        }
        void Control(char c)
        {
            switch (c) { case '\r': X = 0; _wrap = false; break; case '\n': case '\v': case '\f': Down(); break; case '\b': if (X > 0) X--; _wrap = false; break; case '\t': do X++; while (X < Columns - 1 && !_tabs[Math.Min(X, Columns - 1)]); X = Math.Min(X, Columns - 1); break; case '\a': Bell?.Invoke(); break; case (char)0x1B: _state = S.Escape; break; }
        }
        void Escape(char c)
        {
            switch (c)
            {
                case '[': _arg.Clear(); _state = S.Csi; break; case ']': _arg.Clear(); _state = S.Osc; break; case 'P': case 'X': case '^': case '_': _state = S.Skip; break; case '(': _state = S.Charset; break; case ')': case '*': case '+': _state = S.Charset; break;
                case '7': _sx = X; _sy = Y; _spen = _pen; break; case '8': X = Math.Min(_sx, Columns - 1); Y = Math.Min(_sy, Rows - 1); _pen = _spen; _wrap = false; break; case 'D': Down(); break; case 'E': X = 0; Down(); break; case 'M': if (Y == _top) ScrollDown(1); else if (Y > 0) Y--; break;
                case 'H': _tabs[X] = true; break; case 'c': Reset(); break; case '=': case '>': break;
            }
        }
        void Reset() { if (_main != null) { _s = _main; _main = null; } _pen = new Cell(); _s = Blank(); X = Y = 0; _top = 0; _bottom = Rows - 1; _wrap = _origin = _insert = _graphics = false; _auto = CursorVisible = true; AppKeys = BracketedPaste = MouseSgr = false; MouseMode = 0; CursorShape = 0; Tabs(); }
        void Osc(string t) { int i = t.IndexOf(';'); if (i < 0) return; var k = t.Substring(0, i); if (k == "0" || k == "2") { Title = t.Substring(i + 1); TitleChanged?.Invoke(); } }

        void Put(int r)
        {
            if (_graphics && r >= 0x60 && r <= 0x7E) r = "◆▒␉␌␍␊°±␤␋┘┐┌└┼⎺⎻─⎼⎽├┤┴┬│≤≥π≠£·"[r - 0x60]; int w = Width(r); if (w == 0) return; if (_wrap && _auto) { X = 0; Down(); } _wrap = false; if (w == 2 && X == Columns - 1) { if (!_auto) return; X = 0; Down(); }
            var l = _s[Y]; if (_insert) { Array.Copy(l, X, l, Math.Min(Columns, X + w), Math.Max(0, Columns - X - w)); } if (l[X].Rune == Cell.Tail && X > 0) l[X - 1].Rune = ' '; if (X + w < Columns && l[X + w].Rune == Cell.Tail) l[X + w].Rune = ' '; var c = _pen; c.Rune = r; l[X] = c; if (w == 2) { c.Rune = Cell.Tail; l[X + 1] = c; } _last = r; X += w; if (X >= Columns) { X = Columns - 1; _wrap = true; }
        }
        public static int Width(int r)
        {
            if (r < 0x300) return 1; if (r <= 0x36F || r >= 0x200B && r <= 0x200F || r >= 0xFE00 && r <= 0xFE0F || r >= 0x20D0 && r <= 0x20FF || r == 0xFEFF) return 0; if (r < 0x10000) return WingetTable.Wide((char)r) ? 2 : 1; return r >= 0x1F300 && r <= 0x1FAFF || r >= 0x20000 && r <= 0x3FFFD ? 2 : 1;
        }
        void Down() { _wrap = false; if (Y == _bottom) ScrollUp(1); else if (Y < Rows - 1) Y++; }
        void ScrollUp(int n) { for (n = Math.Min(n, _bottom - _top + 1); n > 0; n--) { if (_top == 0 && _main == null) Remember(_s[0]); Array.Copy(_s, _top + 1, _s, _top, _bottom - _top); _s[_bottom] = Row(); } }
        void ScrollDown(int n) { for (n = Math.Min(n, _bottom - _top + 1); n > 0; n--) { Array.Copy(_s, _top, _s, _top + 1, _bottom - _top); _s[_top] = Row(); } }
        void Wipe(int y, int from, int to) { var e = Empty(); var l = _s[y]; for (int i = Math.Max(0, from); i < Math.Min(Columns, to); i++) l[i] = e; }

        void Csi(char f, string a)
        {
            char mark = a.Length > 0 && a[0] >= '<' && a[0] <= '?' ? a[0] : '\0'; if (mark != 0) a = a.Substring(1); char mid = a.Length > 0 && a[a.Length - 1] >= ' ' && a[a.Length - 1] <= '/' ? a[a.Length - 1] : '\0'; if (mid != 0) a = a.Substring(0, a.Length - 1);
            var p = Array.ConvertAll(a.Split(';'), x => { var q = x.IndexOf(':'); return int.TryParse(q >= 0 && f != 'm' ? x.Substring(0, q) : x, out var v) ? Math.Min(v, 99999) : x.Length == 0 ? 0 : -1; }); int N(int i = 0) => i < p.Length && p[i] > 0 ? p[i] : 1; int Z(int i = 0) => i < p.Length ? Math.Max(0, p[i]) : 0;
            if (mark == '?') { if (f == 'h' || f == 'l') foreach (var m in p) Mode(m, f == 'h'); return; } if (mark != 0) return; if (mid == ' ' && f == 'q') { CursorShape = Z(); return; } if (mid == '!' && f == 'p') { _pen = new Cell(); _origin = _insert = false; CursorVisible = _auto = true; _top = 0; _bottom = Rows - 1; return; } if (mid != 0) return; if (f != 'm') _wrap = false; var l = _s[Y];
            switch (f)
            {
                case 'A': Y = Math.Max(Y >= _top ? _top : 0, Y - N()); break; case 'B': case 'e': Y = Math.Min(Y <= _bottom ? _bottom : Rows - 1, Y + N()); break; case 'C': case 'a': X = Math.Min(Columns - 1, X + N()); break; case 'D': X = Math.Max(0, X - N()); break; case 'E': X = 0; Y = Math.Min(Rows - 1, Y + N()); break; case 'F': X = 0; Y = Math.Max(0, Y - N()); break;
                case 'G': case '`': X = Math.Min(Columns, N()) - 1; break; case 'd': Y = Math.Min(Rows, N()) - 1; break; case 'H': case 'f': Y = Math.Min(Rows - 1, N() - 1 + (_origin ? _top : 0)); X = Math.Min(Columns, N(1)) - 1; break;
                case 'J': { int m = Z(); if (m == 3) { Dropped += Past.Count; Past.Clear(); break; } if (m == 0) Wipe(Y, X, Columns); if (m == 1) Wipe(Y, 0, X + 1); for (int y = m == 0 ? Y + 1 : 0; y < (m == 1 ? Y : Rows); y++) Wipe(y, 0, Columns); break; }
                case 'K': { int m = Z(); Wipe(Y, m == 0 ? X : 0, m == 1 ? X + 1 : Columns); break; } case 'X': Wipe(Y, X, X + N()); break;
                case 'P': { int n = Math.Min(N(), Columns - X); Array.Copy(l, X + n, l, X, Columns - X - n); Wipe(Y, Columns - n, Columns); break; } case '@': { int n = Math.Min(N(), Columns - X); Array.Copy(l, X, l, X + n, Columns - X - n); Wipe(Y, X, X + n); break; }
                case 'L': if (Y >= _top && Y <= _bottom) { int t = _top; _top = Y; ScrollDown(N()); _top = t; } break; case 'M': if (Y >= _top && Y <= _bottom) { int t = _top, n = Math.Min(N(), _bottom - Y + 1); for (; n > 0; n--) { Array.Copy(_s, Y + 1, _s, Y, _bottom - Y); _s[_bottom] = Row(); } _top = t; } break;
                case 'S': ScrollUp(N()); break; case 'T': ScrollDown(N()); break; case 'b': for (int n = Math.Min(N(), Columns); n > 0 && _last > 0; n--) Put(_last); break;
                case 'r': { int t = N() - 1, b = p.Length > 1 && p[1] > 0 ? Math.Min(p[1], Rows) - 1 : Rows - 1; if (t < b) { _top = t; _bottom = b; X = 0; Y = _origin ? _top : 0; } break; }
                case 's': _sx = X; _sy = Y; _spen = _pen; break; case 'u': X = Math.Min(_sx, Columns - 1); Y = Math.Min(_sy, Rows - 1); break; case 'h': case 'l': if (Z() == 4) _insert = f == 'h'; break; case 'g': if (Z() == 3) Array.Clear(_tabs, 0, _tabs.Length); else if (Z() == 0) _tabs[X] = false; break;
                case 'n': if (Z() == 6) Reply?.Invoke("\x1b[" + (Y + 1) + ";" + (X + 1) + "R"); else if (Z() == 5) Reply?.Invoke("\x1b[0n"); break; case 'c': if (Z() == 0) Reply?.Invoke("\x1b[?1;2c"); break;
                case 'm': Pen(a); break;
            }
        }
        void Mode(int m, bool on)
        {
            switch (m)
            {
                case 1: AppKeys = on; break; case 6: _origin = on; X = 0; Y = on ? _top : 0; break; case 7: _auto = on; break; case 25: CursorVisible = on; break; case 2004: BracketedPaste = on; break; case 1000: case 1002: case 1003: MouseMode = on ? m : 0; break; case 1006: MouseSgr = on; break;
                case 47: case 1047: case 1049:
                    if (on && _main == null) { _main = _s; _mx = X; _my = Y; _mpen = _pen; _pen = new Cell(); _s = Blank(); X = Y = 0; } else if (!on && _main != null) { _s = _main; _main = null; X = Math.Min(_mx, Columns - 1); Y = Math.Min(_my, Rows - 1); _pen = _mpen; } _top = 0; _bottom = Rows - 1; _wrap = false; break;
            }
        }
        void Pen(string a)
        {
            var q = a.Replace(':', ';').Split(';'); int V(int i) => i < q.Length && int.TryParse(q[i], out var v) ? v : 0; const uint Pal = 0x01000000, Rgb = 0x02000000;
            for (int i = 0; i < q.Length; i++)
            {
                int c = V(i); void Set(byte s) => _pen.Style |= s; void Off(int s) => _pen.Style &= (byte)~s;
                if (c == 0) { _pen.Fore = _pen.Back = 0; _pen.Style = 0; } else if (c == 1) Set(Cell.Bold); else if (c == 2) Set(Cell.Dim); else if (c == 3) Set(Cell.Italic); else if (c == 4 || c == 21) { if (a.Contains("4:") && V(i + 1) == 0) { Off(Cell.Underline); i++; } else { Set(Cell.Underline); if (a.Contains("4:")) i++; } } else if (c == 7) Set(Cell.Inverse); else if (c == 8) Set(Cell.Hidden); else if (c == 9) Set(Cell.Strike);
                else if (c == 22) Off(Cell.Bold | Cell.Dim); else if (c == 23) Off(Cell.Italic); else if (c == 24) Off(Cell.Underline); else if (c == 27) Off(Cell.Inverse); else if (c == 28) Off(Cell.Hidden); else if (c == 29) Off(Cell.Strike);
                else if (c >= 30 && c <= 37) _pen.Fore = Pal | (uint)(c - 30); else if (c >= 90 && c <= 97) _pen.Fore = Pal | (uint)(c - 82); else if (c == 39) _pen.Fore = 0; else if (c >= 40 && c <= 47) _pen.Back = Pal | (uint)(c - 40); else if (c >= 100 && c <= 107) _pen.Back = Pal | (uint)(c - 92); else if (c == 49) _pen.Back = 0;
                else if (c == 38 || c == 48) { uint v = 0; if (V(i + 1) == 5) { v = Pal | (uint)(V(i + 2) & 255); i += 2; } else if (V(i + 1) == 2) { int o = a.Contains(c + ":2::") ? 1 : 0; v = Rgb | (uint)((V(i + 2 + o) & 255) << 16 | (V(i + 3 + o) & 255) << 8 | V(i + 4 + o) & 255); i += 4 + o; } if (c == 38) _pen.Fore = v; else _pen.Back = v; }
            }
        }
        /// <summary>The 256 colours that programs can ask for by number. The first sixteen are those of the theme.</summary>
        public static int Palette(int n, int[] first) { if (n < 16) return first[n]; if (n >= 232) { int g = 8 + (n - 232) * 10; return g << 16 | g << 8 | g; } n -= 16; int L(int v) => v == 0 ? 0 : 55 + v * 40; return L(n / 36) << 16 | L(n / 6 % 6) << 8 | L(n % 6); }
    }
}
