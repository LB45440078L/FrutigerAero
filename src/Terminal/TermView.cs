using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.TerminalApp
{
    /// <summary>Draws one terminal and passes on what is typed. Output is collected and drawn at most once per frame.</summary>
    sealed class TermView : FrameworkElement
    {
        public readonly VtScreen Screen = new VtScreen(100, 30); public Action<string> Send; public Action<int, int> Resized; public Func<string, bool> MayPaste; public readonly ScrollBar Bar = new ScrollBar { Orientation = Orientation.Vertical, SmallChange = 1 };
        static readonly int[] First = { 0x10222E, 0xE8604C, 0x6CCB3F, 0xF4C542, 0x3FA4E8, 0xC07BE0, 0x3CC8C8, 0xD5E4EC, 0x5F7D8E, 0xFF8A78, 0x9BEA6A, 0xFFE07A, 0x7CC8FF, 0xDDA6F5, 0x7DEBE8, 0xFFFFFF };
        GlyphTypeface _face, _bold; double _size = 14, _w, _h, _base; int _top; bool _follow = true, _on = true; readonly DispatcherTimer _blink = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(530) }; readonly StringBuilder _in = new StringBuilder(); bool _posted;
        int _ax = -1, _ay, _bx, _by; bool _drag; long _dropped;

        public TermView()
        {
            Focusable = true; Cursor = Cursors.IBeam; ClipToBounds = true; FocusVisualStyle = null; UseLayoutRounding = true; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); InputMethod.SetIsInputMethodEnabled(this, true); FontSize = 14; Bar.Scroll += (s, e) => ScrollTo((int)Math.Round(Bar.Value));
            _blink.Tick += (s, e) => { _on = !_on; if (IsKeyboardFocused) Redraw(); }; GotKeyboardFocus += (s, e) => { _on = true; _blink.Start(); Redraw(); }; LostKeyboardFocus += (s, e) => { _blink.Stop(); _on = true; Redraw(); }; Screen.Reply += t => Send?.Invoke(t); IsVisibleChanged += (s, e) => { if (IsVisible) Refresh(); };
        }
        public double FontSize
        {
            get => _size; set
            {
                _size = Math.Max(8, Math.Min(40, value)); GlyphTypeface G(FontWeight w) { foreach (var n in new[] { "Cascadia Mono", "Consolas", "Courier New" }) if (new Typeface(new FontFamily(n), FontStyles.Normal, w, FontStretches.Normal).TryGetGlyphTypeface(out var g) && g.FamilyNames.Values.Any(x => x.StartsWith(n))) return g; return null; }
                _face = _face ?? G(FontWeights.Normal); _bold = _bold ?? G(FontWeights.Bold); _w = Math.Round(_face.AdvanceWidths[_face.CharacterToGlyphMap['0']] * _size * 4) / 4; _h = Math.Ceiling(_face.Height * _size) + 1; _base = Math.Round(_face.Baseline * _size); Fit(); Redraw();
            }
        }
        protected override Size MeasureOverride(Size s) => new Size(double.IsInfinity(s.Width) ? 100 * _w : 0, double.IsInfinity(s.Height) ? 30 * _h : 0);
        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); Fit(); }
        public void Fit() { if (ActualWidth < 20 || ActualHeight < 20) return; int c = Math.Max(10, (int)((ActualWidth - 10) / _w)), r = Math.Max(2, (int)((ActualHeight - 6) / _h)); if (c == Screen.Columns && r == Screen.Rows) return; Screen.Resize(c, r); _ax = -1; Resized?.Invoke(c, r); Refresh(); }

        // --- output ----------------------------------------------------------------------------------------------------
        /// <summary>May be called from any thread. When a program prints faster than the screen can show it, the program waits.</summary>
        public void Feed(string t) { while (true) { lock (_in) if (_in.Length < 1 << 18) { _in.Append(t); if (_posted) return; _posted = true; break; } System.Threading.Thread.Sleep(5); if (Dispatcher.HasShutdownStarted) return; } Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Soon)); }
        /// <summary>A single key is answered at once; during a flood 25 pictures a second are enough.</summary>
        void Soon() { int since = Environment.TickCount - _last; if (since < 0 || since >= 40) { Take(); return; } if (_wait == null) { _wait = new DispatcherTimer(DispatcherPriority.Input); _wait.Tick += (s, e) => { _wait.Stop(); Take(); }; } _wait.Interval = TimeSpan.FromMilliseconds(40 - since); _wait.Start(); }
        int _last = Environment.TickCount - 1000; DispatcherTimer _wait;
        void Take() { _last = Environment.TickCount; string t; lock (_in) { t = _in.ToString(); _in.Clear(); _posted = false; } Screen.Write(t); long gone = Screen.Dropped - _dropped; _dropped = Screen.Dropped; if (gone > 0) { if (!_follow) _top = (int)Math.Max(0, _top - gone); if (_ax >= 0) { _ay -= (int)gone; _by -= (int)gone; if (_ay < 0 || _by < 0) _ax = -1; } } _on = true; Refresh(); }
        void Refresh() { int max = Screen.Past.Count; if (_follow) _top = max; _top = Math.Max(0, Math.Min(max, _top)); Bar.Maximum = max; Bar.ViewportSize = Screen.Rows; Bar.LargeChange = Screen.Rows; Bar.Value = _top; Bar.Visibility = max > 0 && !Screen.Alternate ? Visibility.Visible : Visibility.Hidden; if (IsVisible) Redraw(); }
        public void ScrollTo(int line) { _top = Math.Max(0, Math.Min(Screen.Past.Count, line)); _follow = _top == Screen.Past.Count; Refresh(); }

        static readonly Dictionary<int, SolidColorBrush> Brushes0 = new Dictionary<int, SolidColorBrush>();
        static SolidColorBrush Brush(int c, bool dim = false) { int k = c | (dim ? 1 << 24 : 0); if (!Brushes0.TryGetValue(k, out var b)) { if (Brushes0.Count > 4000) Brushes0.Clear(); b = new SolidColorBrush(Color.FromArgb((byte)(dim ? 150 : 255), (byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); Brushes0[k] = b; } return b; }
        const int Ink = 0xE6F3FA, Paper = 0x071A26; static int Colour(uint c, int none, bool bold = false) { if (c == 0) return none; if (c >> 24 == 2) return (int)(c & 0xFFFFFF); int n = (int)(c & 0xFF); return VtScreen.Palette(bold && n < 8 ? n + 8 : n, First); }
        static readonly Brush Mark = Frozen(Color.FromArgb(120, 90, 180, 235)); static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        // Every line is a picture of its own, and the cursor too. Only what has changed is drawn again: a blinking cursor or one moving word must not cost a whole page.
        readonly List<DrawingVisual> _rows = new List<DrawingVisual>(); readonly List<ulong> _marks = new List<ulong>(); readonly DrawingVisual _cursor = new DrawingVisual(); bool _due; internal int Drawn { get; private set; }
        protected override int VisualChildrenCount => _rows.Count + (_added ? 1 : 0); protected override Visual GetVisualChild(int i) => i < _rows.Count ? _rows[i] : _cursor; bool _added;
        void Redraw() { if (_due) return; _due = true; Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(Now)); }
        protected override void OnRender(DrawingContext d) { d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); Now(); }
        protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); _marks.Clear(); Redraw(); }
        const double L = 6, T = 3;
        void Now()
        {
            _due = false; if (_face == null || !IsVisible && ActualWidth < 20) return; double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; Order(out var sx, out var sy, out var ex, out var ey);
            if (_added && _rows.Count != Screen.Rows) { RemoveVisualChild(_cursor); _added = false; } while (_rows.Count > Screen.Rows) { RemoveVisualChild(_rows[_rows.Count - 1]); _rows.RemoveAt(_rows.Count - 1); } while (_rows.Count < Screen.Rows) { var v = new DrawingVisual(); RenderOptions.SetEdgeMode(v, EdgeMode.Aliased); _rows.Add(v); AddVisualChild(v); }
            if (!_added) { RenderOptions.SetEdgeMode(_cursor, EdgeMode.Aliased); _added = true; AddVisualChild(_cursor); } while (_marks.Count > _rows.Count) _marks.RemoveAt(_marks.Count - 1); while (_marks.Count < _rows.Count) _marks.Add(0);
            for (int r = 0; r < _rows.Count; r++)
            {
                int row = _top + r; var l = row < Screen.Lines ? Screen.Line(row) : null; int n = l == null ? 0 : Math.Min(l.Length, Screen.Columns), from = 0, to = 0; if (_ax >= 0 && row >= sy && row <= ey && l != null) { from = row == sy ? sx : 0; to = row == ey ? ex : Screen.Columns; }
                var mark = Hash(l, n, from, to); if (mark == _marks[r]) continue; _marks[r] = mark; Drawn++; _rows[r].Offset = new Vector(0, T + r * _h); using (var d = _rows[r].RenderOpen()) if (l != null) Row(d, l, n, from, to, dpi);
            }
            using (var d = _cursor.RenderOpen()) Cursor1(d);
        }
        /// <summary>A number for how a line looks. Zero is never one.</summary>
        ulong Hash(Cell[] l, int n, int from, int to)
        {
            unchecked { ulong h = 14695981039346656037; void Add(ulong v) { h = (h ^ v) * 1099511628211; h ^= h >> 29; } Add((ulong)n); Add((ulong)from << 32 | (uint)to); Add((ulong)BitConverter.DoubleToInt64Bits(_size)); for (int i = 0; i < n; i++) { Add((uint)l[i].Rune | (ulong)l[i].Style << 32); Add(l[i].Fore | (ulong)l[i].Back << 32); } return h == 0 ? 1 : h; }
        }
        void Row(DrawingContext d, Cell[] l, int n, int from, int to, double dpi)
        {
            for (int i = 0; i < n;)
            {
                var a = l[i]; int j = i + 1; while (j < n && l[j].Fore == a.Fore && l[j].Back == a.Back && l[j].Style == a.Style) j++; bool inv = (a.Style & Cell.Inverse) != 0, bold = (a.Style & Cell.Bold) != 0; int f = Colour(inv ? a.Back : a.Fore, inv ? Paper : Ink, bold && !inv); double x = L + i * _w, w = (j - i) * _w;
                if (inv || a.Back != 0) d.DrawRectangle(Brush(inv ? Colour(a.Fore, Ink, bold) : Colour(a.Back, Paper)), null, new Rect(x, 0, w, _h)); if ((a.Style & Cell.Hidden) == 0) Text(d, l, i, j, x, 0, Brush(f, (a.Style & Cell.Dim) != 0), bold, dpi);
                if ((a.Style & Cell.Underline) != 0) d.DrawRectangle(Brush(f), null, new Rect(x, _base + 2, w, 1)); if ((a.Style & Cell.Strike) != 0) d.DrawRectangle(Brush(f), null, new Rect(x, Math.Floor(_h / 2), w, 1)); i = j;
            }
            if (to > from) d.DrawRectangle(Mark, null, new Rect(L + from * _w, 0, (to - from) * _w, _h));
        }
        void Cursor1(DrawingContext d)
        {
            int cy = Screen.Past.Count + Screen.Y - _top; if (!Screen.CursorVisible || cy < 0 || cy >= Screen.Rows) return; var c = new Rect(L + Screen.X * _w, T + cy * _h, _w, _h); int s = Screen.CursorShape;
            if (!IsKeyboardFocused) d.DrawRectangle(null, new Pen(Brush(0x9BD8F5), 1), new Rect(c.X + .5, c.Y + .5, c.Width - 1, c.Height - 1)); else if (_on) { if (s == 1 || s == 2) { d.PushOpacity(.6); d.DrawRectangle(Brush(0xBFE9FF), null, c); d.Pop(); } else if (s == 3 || s == 4) d.DrawRectangle(Brush(0xBFE9FF), null, new Rect(c.X, c.Bottom - 3, c.Width, 2)); else d.DrawRectangle(Brush(0xBFE9FF), null, new Rect(c.X, c.Y + 1, 2, c.Height - 2)); }
        }
        void Text(DrawingContext d, Cell[] l, int from, int to, double x, double y, Brush b, bool bold, double dpi)
        {
            var face = bold ? _bold ?? _face : _face; List<ushort> g = null; List<double> adv = null; double start = x; void Flush() { if (g != null && g.Count > 0) d.DrawGlyphRun(b, new GlyphRun(face, 0, false, _size, (float)dpi, g, new Point(start, y + _base), adv, null, null, null, null, null, null)); g = null; }
            for (int i = from; i < to; i++, x += _w)
            {
                int r = l[i].Rune; if (r == ' ' || r <= 0) { if (g != null && r == ' ') { g.Add(face.CharacterToGlyphMap[' ']); adv.Add(_w); } else if (r == Cell.Tail && g != null) Flush(); continue; }
                if (r >= 0x2580 && r <= 0x259F && Block(d, r, x, y, b)) { Flush(); continue; }
                if (face.CharacterToGlyphMap.TryGetValue(r, out var id)) { if (g == null) { g = new List<ushort>(); adv = new List<double>(); start = x; } g.Add(id); adv.Add(_w); }
                else { Flush();
#pragma warning disable CS0618
                    var t = new FormattedText(char.ConvertFromUtf32(r), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol, Segoe UI Emoji, Microsoft YaHei UI"), _size * .92, b, dpi); d.DrawText(t, new Point(x, y + _base - t.Baseline));
#pragma warning restore CS0618
                }
            }
            Flush();
        }
        /// <summary>The commonest block characters are filled exactly, so that bars and logos have no seams.</summary>
        bool Block(DrawingContext d, int r, double x, double y, Brush b)
        {
            Rect q; if (r == 0x2588) q = new Rect(x, y, _w, _h); else if (r == 0x2580) q = new Rect(x, y, _w, _h / 2); else if (r >= 0x2581 && r < 0x2588) { double h = _h * (r - 0x2580) / 8; q = new Rect(x, y + _h - h, _w, h); } else if (r >= 0x2589 && r <= 0x258F) q = new Rect(x, y, _w * (0x2590 - r) / 8, _h); else if (r == 0x2590) q = new Rect(x + _w / 2, y, _w / 2, _h); else return false; d.DrawRectangle(b, null, q); return true;
        }

        // --- selection ---------------------------------------------------------------------------------------------------
        void Order(out int sx, out int sy, out int ex, out int ey) { bool f = _ay < _by || _ay == _by && _ax <= _bx; sx = f ? _ax : _bx; sy = f ? _ay : _by; ex = f ? _bx : _ax; ey = f ? _by : _ay; }
        public string Selection() { if (_ax < 0) return ""; Order(out var sx, out var sy, out var ex, out var ey); var b = new StringBuilder(); for (int r = sy; r <= ey && r < Screen.Lines; r++) { if (r > sy) b.Append("\r\n"); b.Append(VtScreen.Text(Screen.Line(r), r == sy ? sx : 0, r == ey ? ex : int.MaxValue).TrimEnd()); } return b.ToString(); }
        public void SelectAll() { _ax = 0; _ay = 0; _bx = Screen.Columns; _by = Screen.Lines - 1; Redraw(); }
        public bool Copy() { var t = Selection(); if (t.Length == 0) return false; try { Clipboard.SetText(t); } catch (System.Runtime.InteropServices.COMException) { } _ax = -1; Redraw(); return true; }
        public void Paste()
        {
            string t; try { t = Clipboard.GetText(); } catch (System.Runtime.InteropServices.COMException) { return; } if (t.Length == 0) return; t = t.Replace("\r\n", "\r").Replace('\n', '\r'); t = new string(t.Where(c => c >= ' ' || c == '\t' || c == '\r').ToArray()); // control characters could end the bracket below and run something
            if (t.IndexOf('\r') >= 0 && !Screen.BracketedPaste && MayPaste != null && !MayPaste(t)) return; Typed(Screen.BracketedPaste ? "\x1b[200~" + t + "\x1b[201~" : t);
        }
        void At(MouseEventArgs e, out int x, out int y) { var p = e.GetPosition(this); x = Math.Max(0, Math.Min(Screen.Columns, (int)Math.Round((p.X - 6) / _w))); y = Math.Max(0, Math.Min(Screen.Lines - 1, _top + (int)Math.Floor((p.Y - 3) / _h))); }
        bool ToProgram => Screen.MouseMode > 0 && Screen.MouseSgr && (Keyboard.Modifiers & ModifierKeys.Shift) == 0;
        void Report(MouseEventArgs e, int button, bool up) { var p = e.GetPosition(this); int x = Math.Max(1, Math.Min(Screen.Columns, (int)((p.X - 6) / _w) + 1)), y = Math.Max(1, Math.Min(Screen.Rows, (int)((p.Y - 3) / _h) + 1)); Send?.Invoke("\x1b[<" + button + ";" + x + ";" + y + (up ? "m" : "M")); }
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e); Focus(); e.Handled = true; int b = e.ChangedButton == MouseButton.Left ? 0 : e.ChangedButton == MouseButton.Middle ? 1 : 2; if (b < 3 && ToProgram) { Report(e, b, false); return; }
            if (e.ChangedButton == MouseButton.Right) { if (!Copy()) Paste(); return; } if (e.ChangedButton != MouseButton.Left) return; At(e, out var x, out var y);
            if (e.ClickCount == 2) { var l = Screen.Line(y); int c = Math.Min(l.Length - 1, Math.Max(0, (int)((e.GetPosition(this).X - 6) / _w))); bool W(int i) => l[i].Rune > ' ' && "\"'()[]{}<>|,;".IndexOf((char)Math.Min(l[i].Rune, 0xFFFF)) < 0; if (W(c)) { int a = c, z = c; while (a > 0 && W(a - 1)) a--; while (z < l.Length - 1 && W(z + 1)) z++; _ax = a; _bx = z + 1; _ay = _by = y; } } else if (e.ClickCount == 3) { _ax = 0; _bx = Screen.Columns; _ay = _by = y; } else { _ax = _bx = x; _ay = _by = y; _drag = true; CaptureMouse(); } Redraw();
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_drag) { At(e, out _bx, out _by); var y = e.GetPosition(this).Y; if (y < 0) ScrollTo(_top - 1); else if (y > ActualHeight) ScrollTo(_top + 1); Redraw(); } else if (e.LeftButton == MouseButtonState.Pressed && Screen.MouseMode >= 1002 && ToProgram) Report(e, 32, false); }
        protected override void OnMouseUp(MouseButtonEventArgs e) { base.OnMouseUp(e); if (_drag) { _drag = false; ReleaseMouseCapture(); if (_ax == _bx && _ay == _by) { _ax = -1; Redraw(); } } else if (ToProgram && e.ChangedButton <= MouseButton.Right) Report(e, e.ChangedButton == MouseButton.Left ? 0 : e.ChangedButton == MouseButton.Middle ? 1 : 2, true); }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e); e.Handled = true; int n = e.Delta / 40; if (Keyboard.Modifiers == ModifierKeys.Control) { FontSize += Math.Sign(e.Delta); return; } if (ToProgram) { Report(e, e.Delta > 0 ? 64 : 65, false); return; } if (Screen.Alternate) { for (int i = 0; i < Math.Abs(n); i++) Send?.Invoke((Screen.AppKeys ? "\x1bO" : "\x1b[") + (n > 0 ? "A" : "B")); return; } ScrollTo(_top - n);
        }

        // --- keyboard ----------------------------------------------------------------------------------------------------
        void Typed(string t) { if (!_follow) { _follow = true; Refresh(); } if (_ax >= 0) { _ax = -1; Redraw(); } _on = true; Send?.Invoke(t); }
        protected override void OnTextInput(TextCompositionEventArgs e) { base.OnTextInput(e); if (e.Text.Length == 0 || e.Text[0] < ' ' || e.Text[0] == 0x7F) return; Typed(e.Text); e.Handled = true; }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.Handled) return; var t = Sequence(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers, Screen.AppKeys); if (t == null) return; e.Handled = true; Typed(t); }
        /// <summary>What a key sends, in the form that Windows expects from a terminal. Null: the key is not one of these and arrives as text.</summary>
        public static string Sequence(Key k, ModifierKeys m, bool app)
        {
            bool c = (m & ModifierKeys.Control) != 0, a = (m & ModifierKeys.Alt) != 0, s = (m & ModifierKeys.Shift) != 0; int q = 1 + (s ? 1 : 0) + (a ? 2 : 0) + (c ? 4 : 0); string Cur(char x) => q > 1 ? "\x1b[1;" + q + x : (app ? "\x1bO" : "\x1b[") + x; string Til(int n) => "\x1b[" + n + (q > 1 ? ";" + q : "") + "~";
            switch (k)
            {
                case Key.Up: return Cur('A'); case Key.Down: return Cur('B'); case Key.Right: return Cur('C'); case Key.Left: return Cur('D'); case Key.Home: return Cur('H'); case Key.End: return Cur('F'); case Key.Insert: return Til(2); case Key.Delete: return Til(3); case Key.PageUp: return Til(5); case Key.PageDown: return Til(6);
                case Key.Enter: return a ? "\x1b\r" : "\r"; case Key.Tab: return s ? "\x1b[Z" : "\t"; case Key.Escape: return "\x1b"; case Key.Back: return c ? "\b" : a ? "\x1b\x7f" : "\x7f"; case Key.Space: return c ? "\0" : null;
                case Key.F1: case Key.F2: case Key.F3: case Key.F4: return q > 1 ? "\x1b[1;" + q + "PQRS"[k - Key.F1] : "\x1bO" + "PQRS"[k - Key.F1]; case Key.F5: return Til(15); case Key.F6: case Key.F7: case Key.F8: case Key.F9: case Key.F10: return Til(17 + (k - Key.F6)); case Key.F11: return Til(23); case Key.F12: return Til(24);
            }
            if (c && !a && k >= Key.A && k <= Key.Z) return ((char)(k - Key.A + 1)).ToString(); if (a && !c && k >= Key.A && k <= Key.Z) return "\x1b" + (char)((s ? 'A' : 'a') + (k - Key.A)); return null; // Ctrl+Alt is AltGr on many keyboards and types a character
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
        /// <summary>Screen readers get the visible lines as the value of the terminal.</summary>
        sealed class Peer : FrameworkElementAutomationPeer, IValueProvider
        {
            readonly TermView _v; public Peer(TermView v) : base(v) { _v = v; } protected override string GetClassNameCore() => "Terminal"; protected override string GetNameCore() => "Terminal text"; protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Document; public override object GetPattern(PatternInterface p) => p == PatternInterface.Value ? this : base.GetPattern(p);
            public bool IsReadOnly => false; public void SetValue(string v) => _v.Typed((v ?? "").Replace("\r\n", "\r").Replace('\n', '\r')); /* dictation and other input aids type this way */ public string Value => string.Join("\n", Enumerable.Range(0, _v.Screen.Rows).Select(i => VtScreen.Text(_v.Screen.Line(_v._top + i)).TrimEnd())).TrimEnd();
        }
    }
}
