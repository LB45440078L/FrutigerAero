using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class CalculatorTests
    {
        static string Run(Calculator c, string keys) { foreach (var k in keys.Split(' ')) if (k.Length > 0) if (k.All(x => char.IsDigit(x) || x == '.')) foreach (var d in k) c.Press(d.ToString()); else c.Press(k); return c.Display.Replace(System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, "."); }
        static string Do(Calculator.Kind m, string keys) { var c = new Calculator(); c.SetMode(m); return Run(c, keys).Replace(System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberGroupSeparator, ","); }
        [Theory]
        [InlineData("2 + 3 * 4 =", "20")] [InlineData("0.1 + 0.2 =", "0.3")] [InlineData("1.1 * 3 =", "3.3")] [InlineData("1 / 3 =", "0.333333333333333")] [InlineData("200 + 10 % =", "220")] [InlineData("50 % ", "0.5")] [InlineData("5 + = =", "15")] [InlineData("2 * 3 = = =", "54")]
        [InlineData("9 sqrt", "3")] [InlineData("4 inv", "0.25")] [InlineData("5 neg + 8 =", "3")] [InlineData("1 / 0 =", "Cannot divide by zero")] [InlineData("1 / 0 = 7", "7")] [InlineData("8 + * 2 =", "16")] [InlineData("123 back back", "1")] [InlineData("1000000 * 2 =", "2000000")] [InlineData("7 + 3 CE 4 =", "11")]
        public void Standard_mode_works_from_left_to_right(string keys, string want) => Assert.Equal(want, Do(Calculator.Kind.Standard, keys).Replace(",", ""));
        [Theory]
        [InlineData("2 + 3 * 4 =", "14")] [InlineData("( 2 + 3 ) * 4 =", "20")] [InlineData("2 pow 3 pow 2 =", "64")] [InlineData("30 sin", "0.5")] [InlineData("90 cos", "0")] [InlineData("90 tan", "Invalid input")] [InlineData("5 fact", "120")] [InlineData("100 log", "2")] [InlineData("27 cbrt", "3")] [InlineData("1 neg sqrt", "Invalid input")]
        [InlineData("2 * ( 3 + ( 4 - 1 ) ) =", "12")] [InlineData("2 * ( 3 + 4 =", "14")] [InlineData("10 mod 3 =", "1")] [InlineData("8 root 3 =", "2")] [InlineData("1 EE 5 + 1 =", "100001")] [InlineData("171 fact", "Overflow")]
        public void Scientific_mode_respects_the_order(string keys, string want) => Assert.Equal(want, Do(Calculator.Kind.Scientific, keys).Replace(",", ""));
        [Fact] public void Programmer_mode_counts_in_every_base()
        {
            var c = new Calculator(); c.SetMode(Calculator.Kind.Programmer); foreach (var d in "255") c.Press(d.ToString()); Assert.Equal("FF", c.InBase(16)); Assert.Equal("1111 1111", c.InBase(2)); Assert.Equal("377", c.InBase(8)); c.SetBase(16); Assert.Equal("FF", c.Display); c.Press("and"); c.Press("F"); c.Press("="); Assert.Equal("F", c.Display);
            c.Press("not"); c.SetBase(10); Assert.Equal("-16", c.Display); c.SetBits(8); c.Clear(); foreach (var d in "127") c.Press(d.ToString()); c.Press("+"); c.Press("1"); c.Press("="); Assert.Equal("-128", c.Display); c.SetBase(16); Assert.Equal("80", c.Display);
        }
        [Fact] public void Memory_and_history_are_kept() { var c = new Calculator(); Run(c, "6 * 7 = MS C 8 + MR ="); Assert.Equal("50", c.Display); Assert.Equal(2, c.History.Count); Assert.Equal("8 + 42 =", c.History[0].Key); Assert.Equal("42", c.History[1].Value); }
        [Fact] public void Any_sequence_of_keys_is_survived()
        {
            var keys = "0 1 2 9 A F . EE back C CE neg MC MR MS M+ M- ( ) = pi e % + - * / pow root mod and or xor lsh rsh not sqrt sq cube cbrt inv sin cos tan asin acos atan sinh ln log exp tenx fact int".Split(' '); var r = new Random(7); foreach (Calculator.Kind m in Enum.GetValues(typeof(Calculator.Kind))) { var c = new Calculator(); c.SetMode(m); for (int i = 0; i < 40000; i++) { c.Press(keys[r.Next(keys.Length)]); Assert.False(string.IsNullOrEmpty(c.Display)); if (i % 97 == 0) { c.InBase(2); c.SetBase(new[] { 2, 8, 10, 16 }[r.Next(4)]); c.SetBits(new[] { 8, 16, 32, 64 }[r.Next(4)]); } } }
        }
        [Theory] [InlineData("Length", "Miles", "Kilometres", 1, 1.609344)] [InlineData("Temperature", "Celsius", "Fahrenheit", 100, 212)] [InlineData("Temperature", "Fahrenheit", "Kelvin", 32, 273.15)] [InlineData("Data", "Gibibytes", "Bytes", 1, 1073741824)] [InlineData("Speed", "Knots", "Kilometres per hour", 10, 18.52)]
        public void Units_convert(string kind, string from, string to, double v, double want) => Assert.Equal(want, Units.Convert1(kind, from, to, v), 9);
    }

    public sealed class VtScreenTests
    {
        static string L(VtScreen s, int row) => VtScreen.Text(s.Line(s.Past.Count + row)).TrimEnd();
        [Fact] public void Text_wraps_and_scrolls_into_the_past() { var s = new VtScreen(5, 2); s.Write("abcdefg\r\nxy\r\nz"); Assert.Equal("xy", L(s, 0)); Assert.Equal("z", L(s, 1)); Assert.Equal(new[] { "abcde", "fg" }, s.Past.Select(l => VtScreen.Text(l).TrimEnd())); }
        [Fact] public void The_last_column_does_not_wrap_too_early() { var s = new VtScreen(5, 2); s.Write("abcde\r\nf"); Assert.Equal("abcde", L(s, 0)); Assert.Equal("f", L(s, 1)); Assert.Empty(s.Past); }
        [Fact] public void Colours_are_read_in_all_three_forms() { var s = new VtScreen(20, 1); s.Write("\x1b[31ma\x1b[38;5;200mb\x1b[38;2;1;2;3mc\x1b[1;4md\x1b[0me"); var l = s.Line(0); Assert.Equal(0x01000001u, l[0].Fore); Assert.Equal(0x010000C8u, l[1].Fore); Assert.Equal(0x02010203u, l[2].Fore); Assert.Equal(Cell.Bold | Cell.Underline, l[3].Style); Assert.Equal(0u, l[4].Fore); Assert.Equal(0, l[4].Style); }
        [Fact] public void Clearing_and_moving_work() { var s = new VtScreen(10, 3); s.Write("one\r\ntwo\r\nthree\x1b[2;1H\x1b[Kx\x1b[3;3H\x1b[1K"); Assert.Equal("one", L(s, 0)); Assert.Equal("x", L(s, 1)); Assert.Equal("   ee", L(s, 2)); s.Write("\x1b[2J"); Assert.Equal("", L(s, 0)); }
        [Fact] public void Full_screen_programs_leave_the_text_as_it_was() { var s = new VtScreen(10, 2); s.Write("shell\x1b[?1049h\x1b[Heditor"); Assert.True(s.Alternate); Assert.Equal("editor", L(s, 0)); s.Write("\x1b[?1049l"); Assert.False(s.Alternate); Assert.Equal("shell", L(s, 0)); Assert.Equal(5, s.X); }
        [Fact] public void A_scroll_region_keeps_the_rest() { var s = new VtScreen(5, 4); s.Write("a\r\nb\r\nc\r\nd\x1b[2;3r\x1b[3;1H\n"); Assert.Equal(new[] { "a", "c", "", "d" }, Enumerable.Range(0, 4).Select(i => L(s, i))); Assert.Empty(s.Past); }
        [Fact] public void Wide_characters_take_two_cells() { var s = new VtScreen(6, 1); s.Write("日本x"); Assert.Equal(5, s.X); Assert.Equal(Cell.Tail, s.Line(0)[1].Rune); Assert.Equal("日本x", L(s, 0)); s.Write("\x1b[2Gz"); Assert.Equal(' ', (char)s.Line(0)[0].Rune); }
        [Fact] public void Titles_and_questions_are_answered() { var s = new VtScreen(10, 2); string t = null, a = null; s.TitleChanged += () => t = s.Title; s.Reply += r => a = r; s.Write("ab\x1b]0;Name\x07\x1b[6n"); Assert.Equal("Name", t); Assert.Equal("\x1b[1;3R", a); }
        [Fact] public void Making_it_smaller_keeps_the_line_with_the_cursor() { var s = new VtScreen(10, 4); s.Write("1\r\n2\r\n3\r\n4"); s.Resize(10, 2); Assert.Equal("3", L(s, 0)); Assert.Equal("4", L(s, 1)); Assert.Equal(1, s.Y); Assert.Equal(2, s.Past.Count); s.Resize(20, 5); Assert.Equal("3", L(s, 0)); }
        [Fact] public void Damaged_output_is_survived()
        {
            var r = new Random(3); var parts = new[] { "\x1b[", "\x1b]", "\x1b", ";", "?", "1049", "h", "l", "m", "38", "5", "99999", "r", "H", "J", "K", "L", "M", "P", "@", "X", "S", "T", "b", "text", "日", "\r", "\n", "\t", "\b", "\x07", " q", "\ud83d\ude00", "\ud83d", "-", "0", "2" }; var s = new VtScreen(17, 6);
            for (int i = 0; i < 120000; i++) { s.Write(parts[r.Next(parts.Length)]); if (i % 500 == 0) s.Resize(r.Next(1, 60), r.Next(1, 30)); Assert.InRange(s.X, 0, s.Columns - 1); Assert.InRange(s.Y, 0, s.Rows - 1); } for (int i = 0; i < s.Lines; i++) VtScreen.Text(s.Line(i)); Assert.True(s.Past.Count <= s.Keep);
        }
    }

    public sealed class StandInTests
    {
        static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        [Fact] public void Apps_of_Windows_are_recognised()
        {
            Assert.Equal("Calculator", StandIns.For("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App").Name); Assert.Equal("Task Manager", StandIns.For("x", Win + @"\system32\Taskmgr.exe").Name); Assert.Equal("Notepad", StandIns.For(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\notepad.exe").Name); Assert.Null(StandIns.For("Vivaldi.X")); Assert.Null(StandIns.For(null, @"D:\Tools\notepad.exe"));
        }
        [Fact] public void The_user_decides_which_ones_open()
        {
            var d = Path.Combine(Path.GetTempPath(), "fa-standins-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); try
            {
                var p = new ProductPaths(d, d); File.WriteAllText(Path.Combine(d, "AeroCalculator.exe"), ""); var s = new Settings(); const string id = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"; Assert.EndsWith("AeroCalculator.exe", StandIns.Path(s, p, id)); Assert.Null(StandIns.Path(s, p, "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App")); // its file is missing, so Windows' own opens
                s.WindowsPrograms.Add("calculator"); Assert.Null(StandIns.Path(s, p, id)); s.WindowsPrograms.Clear(); s.AeroPrograms = false; Assert.Null(StandIns.Path(s, p, id));
            }
            finally { Directory.Delete(d, true); }
        }
        const string Table = "\r   - \r   \\ \r                                                                                \rName                 ID                      Versione  Disponibile Origine\r\n--------------------------------------------------------------------------\r\n7-Zip 24.08 (x64)    7zip.7zip               24.08     24.09       winget\r\nVLC media player     VideoLAN.VLC            3.0.20    3.0.21      winget\r\n2 aggiornamenti disponibili.\r\n";
        [Fact] public void Store_tables_are_read_in_any_language() { var r = WingetTable.Parse(Table, true); Assert.Equal(2, r.Count); Assert.Equal("7-Zip 24.08 (x64)", r[0].Name); Assert.Equal("VideoLAN.VLC", r[1].Id); Assert.Equal("3.0.21", r[1].Available); Assert.Equal("winget", r[0].Source); }
        [Fact] public void Wide_names_do_not_shift_the_columns() { var r = WingetTable.Parse("Name       Id          Version Source\n-------------------------------------\n微信       Tencent.We  3.9     winget\n"); Assert.Equal("Tencent.We", r.Single().Id); Assert.Equal("3.9", r[0].Version); }
        [Fact] public void Messages_without_a_table_give_nothing() { Assert.Empty(WingetTable.Parse("No package found matching input criteria.")); Assert.Empty(WingetTable.Parse(null)); Assert.Empty(WingetTable.Parse("----------------------------")); }
        [Fact] public void Details_are_read() { var d = WingetTable.Details("Found VLC [VideoLAN.VLC]\nVersion: 3.0.21\nDescription:\n  A free player.\n  Plays most files.\nHomepage: https://www.videolan.org/vlc/\n"); Assert.Equal("3.0.21", d[0].Value); Assert.Equal("A free player.\nPlays most files.", d[1].Value); Assert.Equal("https://www.videolan.org/vlc/", d[2].Value); }
    }
}
