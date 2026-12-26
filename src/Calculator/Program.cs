using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FrutigerAero.Ui;

namespace FrutigerAero.CalculatorApp
{
    static class Program { [STAThread] static int Main(string[] a) => AeroProgram.Run("Calculator", "Aero Calculator", @"Apps\calculator", a, (c, x) => new CalculatorWindow(c), CalculatorWindow.Pictures); }

    /// <summary>The calculator of Windows 7: a paper display, glossy keys, and panels for units and history.</summary>
    sealed class CalculatorWindow : GlassWindow
    {
        readonly AeroContext _c; readonly Calculator _k = new Calculator(); readonly TextBlock _show = new TextBlock { FontSize = 27, HorizontalAlignment = HorizontalAlignment.Right, TextWrapping = TextWrapping.NoWrap }, _trail = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, TextWrapping = TextWrapping.NoWrap }, _mem = new TextBlock { Text = "M", FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
        readonly Grid _body = new Grid { Margin = new Thickness(10, 8, 10, 10) }; readonly ContentControl _keys = new ContentControl { Focusable = false }, _side = new ContentControl { Focusable = false }; readonly List<MenuItem> _modes = new List<MenuItem>(); MenuItem _units, _hist; readonly Dictionary<string, Button> _by = new Dictionary<string, Button>(); bool _inverse; string _panel = "";
        string StateFile => Path.Combine(_c.Paths.Data, "calculator.txt"); static readonly string Dot = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;

        public CalculatorWindow(AeroContext c)
        {
            _c = c; Title = "Calculator"; ResizeMode = ResizeMode.CanMinimize; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen; _show.FontFamily = new FontFamily("Segoe UI, Consolas"); var root = new DockPanel(); var m = new Menu(); DockPanel.SetDock(m, Dock.Top); root.Children.Add(m);
            var view = AeroProgram.Top(m, "_View"); foreach (Calculator.Kind k in Enum.GetValues(typeof(Calculator.Kind))) { var kind = k; _modes.Add(Parts.Item(view, k.ToString(), () => Mode(kind), null, "Alt+" + ((int)k + 1))); AeroProgram.Key(this, Key.D1 + (int)k, ModifierKeys.Alt, () => Mode(kind)); } view.Items.Add(new Separator()); _hist = Parts.Item(view, "History", () => Panel("History"), null, "Ctrl+H"); _units = Parts.Item(view, "Unit conversion", () => Panel("Units"), null, "Ctrl+U"); AeroProgram.Key(this, Key.H, ModifierKeys.Control, () => Panel("History")); AeroProgram.Key(this, Key.U, ModifierKeys.Control, () => Panel("Units"));
            var edit = AeroProgram.Top(m, "_Edit"); Parts.Item(edit, "Copy", Copy, null, "Ctrl+C"); Parts.Item(edit, "Paste", Paste, null, "Ctrl+V"); AeroProgram.Key(this, Key.C, ModifierKeys.Control, Copy); AeroProgram.Key(this, Key.V, ModifierKeys.Control, Paste);
            var face = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Height = 66, Padding = new Thickness(9, 5, 9, 4), Margin = new Thickness(0, 0, 0, 8) }; face.SetResourceReference(Border.BackgroundProperty, "Panel"); face.SetResourceReference(Border.BorderBrushProperty, "BtnLine"); var g = new Grid(); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) }); g.RowDefinitions.Add(new RowDefinition()); _trail.SetResourceReference(ForegroundProperty, "TextSoft"); g.Children.Add(new Border { ClipToBounds = true, Child = _trail }); var fit = new Viewbox { Child = _show, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom }; Grid.SetRow(fit, 1); g.Children.Add(fit); Grid.SetRow(_mem, 1); g.Children.Add(_mem); face.Child = g; AutomationProperties.SetLiveSetting(_show, AutomationLiveSetting.Assertive);
            _body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); _body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var left = new StackPanel(); left.Children.Add(face); left.Children.Add(_keys); _body.Children.Add(left); Grid.SetColumn(_side, 1); _body.Children.Add(_side); var back = new Border { Child = _body }; back.SetResourceReference(Border.BackgroundProperty, "Wash"); root.Children.Add(back); Content = root;
            PreviewTextInput += (s, e) => { if (e.OriginalSource is TextBox) return; foreach (var ch in e.Text) Typed(ch); e.Handled = true; }; PreviewKeyDown += Keys; Closing += (s, e) => { try { Directory.CreateDirectory(_c.Paths.Data); File.WriteAllText(StateFile, _k.Mode + "|" + _panel); } catch (IOException) { } };
            var last = "Standard|"; try { if (File.Exists(StateFile)) last = File.ReadAllText(StateFile); } catch (IOException) { } var p = last.Split('|'); Enum.TryParse(p[0], out Calculator.Kind now); Mode(now); if (p.Length > 1 && p[1].Length > 0) Panel(p[1]); Update();
        }
        void Copy() { try { Clipboard.SetText(_k.Plain); } catch (System.Runtime.InteropServices.COMException) { } }
        void Paste() { try { if (Keyboard.FocusedElement is TextBox t) { t.Paste(); return; } foreach (var ch in Clipboard.GetText().Trim().Take(200)) Typed(ch); } catch (System.Runtime.InteropServices.COMException) { } }

        void Typed(char ch)
        {
            var t = char.ToUpperInvariant(ch).ToString(); if (t == Dot || t == ".") Press("."); else if (char.IsDigit(ch) || _k.Mode == Calculator.Kind.Programmer && "ABDEF".Contains(t)) Press(t); else if (t == "C" && _k.Mode == Calculator.Kind.Programmer) Press("hexC"); else if ("+-*/%=()".Contains(t)) Press(t); else if (t == "×") Press("*"); else if (t == "÷" || t == ":") Press("/"); else if (t == "−") Press("-"); else if (t == "^") Press("pow"); else if (t == "!") Press("fact"); else if (t == "@") Press("sqrt"); else if (t == "\r") Press("=");
        }
        void Keys(object s, KeyEventArgs e)
        {
            if (e.OriginalSource is TextBox || Keyboard.Modifiers != ModifierKeys.None && Keyboard.Modifiers != ModifierKeys.Shift) return; string k = e.Key == Key.Enter ? "=" : e.Key == Key.Back ? "back" : e.Key == Key.Escape ? "C" : e.Key == Key.Delete ? "CE" : e.Key == Key.F9 ? "neg" : null; if (k == null) return; Press(k); e.Handled = true;
        }
        void Press(string k)
        {
            _k.Press(k); Update(); if (_by.TryGetValue(k, out var b) && !b.IsMouseOver && Motion.On) { b.Opacity = .65; Motion.Fade(b, 1, Motion.Normal); } // the key on the screen answers to the keyboard
        }
        void Update()
        {
            _show.Text = _k.Display; AutomationProperties.SetName(_show, "Display is " + _k.Display); _trail.Text = _k.Trail; _mem.Visibility = _k.HasMemory ? Visibility.Visible : Visibility.Collapsed; if (_k.Mode == Calculator.Kind.Programmer) foreach (var x in _bases) x.Item2.Text = _k.InBase(x.Item1); if (_panel == "History") FillHistory();
        }
        void Mode(Calculator.Kind k) { _k.SetMode(k); for (int i = 0; i < _modes.Count; i++) _modes[i].IsChecked = i == (int)k; _by.Clear(); _bases.Clear(); _keys.Content = k == Calculator.Kind.Standard ? Standard() : k == Calculator.Kind.Scientific ? Scientific() : Programmer(); Motion.Enter((FrameworkElement)_keys.Content, 0, 6); Update(); }

        // --- keys -------------------------------------------------------------------------------------------------------
        const double W = 38, H = 30;
        Grid Pad(string[] rows, Dictionary<string, string> label, Func<string, string> tone)
        {
            var g = new Grid(); int cols = rows.Max(r => r.Split(' ').Length); for (int i = 0; i < cols; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(W + 5) }); foreach (var r in rows) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(H + 5) });
            for (int y = 0; y < rows.Length; y++) { var r = rows[y].Split(' '); for (int x = 0; x < r.Length; x++) { var k = r[x]; if (k == "." && y < rows.Length - 1 || k == "|" || k == "<" || k == "_") continue; var b = Key1(k, label.TryGetValue(k, out var t) ? t : Calculator.Sign(k), tone(k)); if (x + 1 < r.Length && r[x + 1] == "<") Grid.SetColumnSpan(b, 2); if (y + 1 < rows.Length && rows[y + 1].Split(' ').ElementAtOrDefault(x) == "|") Grid.SetRowSpan(b, 2); Grid.SetColumn(b, x); Grid.SetRow(b, y); g.Children.Add(b); } } return g;
        }
        static readonly Dictionary<string, string> Say = new Dictionary<string, string> { ["*"] = "Multiply", ["/"] = "Divide", ["+"] = "Add", ["-"] = "Subtract", ["="] = "Equals", ["neg"] = "Change sign", ["back"] = "Backspace", ["CE"] = "Clear entry", ["C"] = "Clear", ["sqrt"] = "Square root", ["inv"] = "Reciprocal", ["%"] = "Percent", ["."] = "Decimal separator", ["MC"] = "Memory clear", ["MR"] = "Memory recall", ["MS"] = "Memory store", ["M+"] = "Memory add", ["M-"] = "Memory subtract", ["("] = "Open bracket", [")"] = "Close bracket", ["sq"] = "Square", ["pow"] = "Power", ["root"] = "Root", ["fact"] = "Factorial", ["cube"] = "Cube", ["cbrt"] = "Cube root", ["tenx"] = "Ten to the power", ["lsh"] = "Shift left", ["rsh"] = "Shift right" };
        Button Key1(string k, string text, string tone)
        {
            var b = new Button { Content = new TextBlock { Text = text, FontSize = tone == "digit" ? 14.5 : 12, TextWrapping = TextWrapping.NoWrap }, Padding = new Thickness(0), MinHeight = 0, Margin = new Thickness(0, 0, 5, 5), Focusable = true, IsTabStop = false }; if (tone == "digit") b.SetResourceReference(BackgroundProperty, "KeyFace"); if (tone == "equals") { b.Style = Parts.Style("PrimaryButton"); b.Padding = new Thickness(0); b.MinHeight = 0; }
            AutomationProperties.SetName(b, Say.TryGetValue(k, out var say) ? say : text); b.Click += (s, e) => { Press(k); Focus(); }; _by[k] = b; return b;
        }
        static string Tone(string k) => k.Length == 1 && char.IsDigit(k[0]) || k == "." ? "digit" : k == "=" ? "equals" : "";
        UIElement Standard() => Pad(new[] { "MC MR MS M+ M-", "back CE C neg sqrt", "7 8 9 / %", "4 5 6 * inv", "1 2 3 - =", "0 < . + |" }, new Dictionary<string, string> { ["back"] = "←", ["neg"] = "±", ["sqrt"] = "√", ["inv"] = "1/x", ["."] = Dot }, Tone);
        UIElement Scientific()
        {
            var rows = _inverse ? new[] { "inverse ( ) ln tenx MC MR MS M+ M-", "int asin acos atan exp back CE C neg sqrt", "abs sinh cosh tanh e 7 8 9 / %", "pi cube pow root cbrt 4 5 6 * inv", "sq fact mod log EE 1 2 3 - =", "_ _ _ _ _ 0 < . + |" } : new[] { "inverse ( ) ln tenx MC MR MS M+ M-", "int sin cos tan exp back CE C neg sqrt", "abs sinh cosh tanh e 7 8 9 / %", "pi cube pow root cbrt 4 5 6 * inv", "sq fact mod log EE 1 2 3 - =", "_ _ _ _ _ 0 < . + |" };
            var g = Pad(rows, new Dictionary<string, string> { ["inverse"] = "Inv", ["back"] = "←", ["neg"] = "±", ["sqrt"] = "√", ["inv"] = "1/x", ["."] = Dot, ["tenx"] = "10ˣ", ["exp"] = "eˣ", ["pi"] = "π", ["cube"] = "x³", ["sq"] = "x²", ["pow"] = "xʸ", ["root"] = "ʸ√x", ["cbrt"] = "³√x", ["fact"] = "n!", ["EE"] = "Exp", ["int"] = "Int", ["abs"] = "|x|", ["mod"] = "Mod", ["asin"] = "sin⁻¹", ["acos"] = "cos⁻¹", ["atan"] = "tan⁻¹" }, k => k == "inverse" && _inverse ? "equals" : Tone(k)); // the inverse functions replace sine, cosine and tangent
            var inv = _by["inverse"]; g.Children.Remove(inv); var again = Key1("inverse", "Inv", _inverse ? "equals" : ""); again.Click += (s, e) => { _inverse = !_inverse; Mode(Calculator.Kind.Scientific); }; g.Children.Add(again); AutomationProperties.SetName(again, "Inverse functions");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 8) }; foreach (var r in new[] { false, true }) { var o = Radio(r ? "Radians" : "Degrees", "angle", _k.Radians == r); bool v = r; o.Checked += (s, e) => _k.Radians = v; row.Children.Add(o); } return new StackPanel { Children = { row, g } };
        }
        RadioButton Radio(string t, string group, bool on) { var r = new RadioButton { Style = Parts.Style("Command"), Content = new TextBlock { Text = t, FontSize = 12 }, GroupName = group + GetHashCode(), IsChecked = on, Margin = new Thickness(0, 0, 4, 0), MinHeight = 24, Padding = new Thickness(8, 1, 8, 1) }; AutomationProperties.SetName(r, t); return r; }
        readonly List<Tuple<int, TextBlock>> _bases = new List<Tuple<int, TextBlock>>();
        UIElement Programmer()
        {
            var g = Pad(new[] { "A B MC MR MS M+ M-", "C1 D back CE C neg mod", "E1 F 7 8 9 / and", "lsh rsh 4 5 6 * or", "( ) 1 2 3 - xor", "not _ 0 < _ + =" }, new Dictionary<string, string> { ["back"] = "←", ["neg"] = "±", ["mod"] = "Mod", ["C1"] = "C", ["E1"] = "E", ["not"] = "Not" }, Tone);
            void Digit(string from, string to) { var old = _by[from]; int c = Grid.GetColumn(old), r = Grid.GetRow(old); g.Children.Remove(old); _by.Remove(from); var b = Key1(to == "C" ? "hexC" : to, to, ""); Grid.SetColumn(b, c); Grid.SetRow(b, r); g.Children.Add(b); } Digit("C1", "C"); Digit("E1", "E");
            var list = new Grid { Margin = new Thickness(0, 0, 5, 8) }; list.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); list.ColumnDefinitions.Add(new ColumnDefinition()); int n = 0; foreach (var x in new[] { Tuple.Create("Hex", 16), Tuple.Create("Dec", 10), Tuple.Create("Oct", 8), Tuple.Create("Bin", 2) })
            {
                list.RowDefinitions.Add(new RowDefinition { Height = x.Item2 == 2 ? new GridLength(34) : GridLength.Auto }); var o = Radio(x.Item1, "base", _k.Base == x.Item2); o.MinWidth = 46; int b = x.Item2; o.Checked += (s, e) => { _k.SetBase(b); Enable(); Update(); }; Grid.SetRow(o, n); list.Children.Add(o); var v = new TextBlock { FontSize = 11.5, FontFamily = new FontFamily("Consolas"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 245, HorizontalAlignment = HorizontalAlignment.Left }; AutomationProperties.SetName(v, x.Item1); Grid.SetRow(v, n++); Grid.SetColumn(v, 1); list.Children.Add(v); _bases.Add(Tuple.Create(x.Item2, v));
            }
            var size = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) }; foreach (var x in new[] { 64, 32, 16, 8 }) { int b = x; var o = Radio(x + " bit", "bits", _k.Bits == x); o.Checked += (s, e) => { _k.SetBits(b); Update(); }; size.Children.Add(o); }
            void Enable() { foreach (var x in _by) if (x.Key.Length == 1 && "0123456789ABDEF".Contains(x.Key) || x.Key == "hexC") x.Value.IsEnabled = "0123456789ABCDEF".IndexOf(x.Key[x.Key.Length - 1]) < _k.Base; } Enable(); return new StackPanel { Children = { list, size, g } };
        }

        // --- panels -----------------------------------------------------------------------------------------------------
        readonly StackPanel _past = new StackPanel();
        void Panel(string p)
        {
            _panel = _panel == p ? "" : p; _hist.IsChecked = _panel == "History"; _units.IsChecked = _panel == "Units"; if (_panel == "") { _side.Content = null; return; }
            var box = new Border { Width = 232, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Margin = new Thickness(6, 0, 0, 5), Padding = new Thickness(10) }; box.SetResourceReference(Border.BackgroundProperty, "Panel"); box.SetResourceReference(Border.BorderBrushProperty, "BtnLine"); box.Child = _panel == "Units" ? Conversion() : HistoryList(); _side.Content = box; Motion.Enter(box, -14, 0);
        }
        UIElement HistoryList() { var d = new DockPanel(); var b = Chrome.Link("Clear history", () => { _k.History.Clear(); FillHistory(); }); DockPanel.SetDock(b, Dock.Bottom); d.Children.Add(b); (_past.Parent as ScrollViewer)?.SetValue(ContentControl.ContentProperty, null); d.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 260, Content = _past, Focusable = false }); FillHistory(); return d; }
        void FillHistory()
        {
            _past.Children.Clear(); if (_k.History.Count == 0) { _past.Children.Add(new TextBlock { Text = "Your sums will be listed here.", Style = Parts.Style("Sub") }); return; }
            foreach (var h in _k.History) { var v = h; var t = new StackPanel(); var a = new TextBlock { Text = h.Key, FontSize = 11.5, TextAlignment = TextAlignment.Right }; a.SetResourceReference(ForegroundProperty, "TextSoft"); t.Children.Add(a); t.Children.Add(new TextBlock { Text = h.Value, FontSize = 14.5, TextAlignment = TextAlignment.Right }); var b = new Button { Style = Parts.Style("Command"), Content = t, ToolTip = "Copy the result", HorizontalContentAlignment = HorizontalAlignment.Right }; b.Click += (s, e) => { try { Clipboard.SetText(v.Value); } catch (System.Runtime.InteropServices.COMException) { } }; AutomationProperties.SetName(b, h.Key + " " + h.Value); _past.Children.Add(b); }
        }
        UIElement Conversion()
        {
            var p = new StackPanel(); ComboBox Pick(string name) { var x = new ComboBox { MinWidth = 0, Margin = new Thickness(0, 2, 0, 8), MaxDropDownHeight = 300 }; AutomationProperties.SetName(x, name); return x; } var kind = Pick("Kind of unit"); var from = Pick("From unit"); var to = Pick("To unit"); var value = new TextBox { Text = "1", Margin = new Thickness(0, 2, 0, 0) }; AutomationProperties.SetName(value, "Value"); var result = new TextBox { IsReadOnly = true, Margin = new Thickness(0, 2, 0, 0) }; AutomationProperties.SetName(result, "Result"); bool busy = false;
            foreach (var u in Units.All) kind.Items.Add(new ComboBoxItem { Content = u.Key }); string Of(ComboBox x) => (x.SelectedItem as ComboBoxItem)?.Content as string;
            void Work() { if (busy || Of(from) == null || Of(to) == null) return; result.Text = double.TryParse(value.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out var v) ? Calculator.Format(Units.Convert1(Of(kind), Of(from), Of(to), v)) : ""; }
            kind.SelectionChanged += (s, e) => { busy = true; from.Items.Clear(); to.Items.Clear(); foreach (var u in Units.All.First(x => x.Key == Of(kind)).Value) { from.Items.Add(new ComboBoxItem { Content = u.Key }); to.Items.Add(new ComboBoxItem { Content = u.Key }); } from.SelectedIndex = 0; to.SelectedIndex = 1; busy = false; Work(); }; from.SelectionChanged += (s, e) => Work(); to.SelectionChanged += (s, e) => Work(); value.TextChanged += (s, e) => Work();
            void Label(string t) => p.Children.Add(new TextBlock { Text = t, Style = Parts.Style("Sub") }); Label("Kind of unit"); p.Children.Add(kind); Label("From"); p.Children.Add(value); p.Children.Add(from); Label("To"); p.Children.Add(result); p.Children.Add(to); kind.SelectedIndex = 0; var swap = Chrome.Link("Swap", () => { int a = from.SelectedIndex; from.SelectedIndex = to.SelectedIndex; to.SelectedIndex = a; }); p.Children.Add(swap); return p;
        }

        public static void Pictures(AeroContext c, string folder)
        {
            foreach (var k in new[] { "Standard", "Scientific", "Programmer" }) { var w = new CalculatorWindow(c); w.Mode((Calculator.Kind)Enum.Parse(typeof(Calculator.Kind), k)); foreach (var x in k == "Programmer" ? "255" : "1234.5+678.9") w.Typed(x); if (k == "Standard") { w.Press("="); w.Panel("History"); } var e = (FrameworkElement)w.Content; e.Measure(new Size(2000, 2000)); w.SizeToContent = SizeToContent.Manual; w.Width = Math.Ceiling(e.DesiredSize.Width); w.Height = Math.Ceiling(e.DesiredSize.Height); AeroProgram.Shot(w, c, @"Apps\calculator", Path.Combine(folder, "Calculator-" + k + ".png")); }
        }
    }
}
