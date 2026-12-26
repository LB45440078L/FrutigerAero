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

    public sealed class TextFileTests
    {
        static byte[] B(string s, Encoding e, bool pre = false) => (pre ? e.GetPreamble() : new byte[0]).Concat(e.GetBytes(s)).ToArray();
        [Fact] public void Every_file_is_written_back_byte_for_byte()
        {
            const string t = "Grüße\r\nПривет 日本\r\n"; foreach (var b in new[] { B(t, new UTF8Encoding(false)), B(t, new UTF8Encoding(true), true), B(t, Encoding.Unicode, true), B(t, Encoding.BigEndianUnicode, true), B("a\nb\n", Encoding.ASCII), B("a\rb\r", Encoding.ASCII), B("a\r\nb\nc\rd", Encoding.ASCII), new byte[] { 0x63, 0x61, 0x66, 0xE9 }, new byte[0], new byte[] { 0xFF, 0xFE }, B("no end", Encoding.ASCII) }) Assert.Equal(b, TextFile.Parse(b).Bytes());
        }
        [Fact] public void Line_ends_and_encoding_are_recognised() { Assert.Equal(TextFile.Lf, TextFile.Parse(B("a\nb", Encoding.ASCII)).LineEnd); Assert.Equal(TextFile.Mixed, TextFile.Parse(B("a\nb\r\n", Encoding.ASCII)).LineEnd); Assert.Equal("ANSI", TextFile.Parse(new byte[] { 0xE9, 0x20 }).Encoding); Assert.Equal("UTF-8", TextFile.Parse(B("é", Encoding.UTF8)).Encoding); }
        [Fact] public void New_lines_take_the_form_of_the_file() { var f = TextFile.Parse(B("a\nb", Encoding.ASCII)); f.Text = "a\nnew\r\nb"; Assert.Equal("a\nnew\nb", Encoding.ASCII.GetString(f.Bytes())); f.LineEnd = TextFile.Crlf; Assert.Equal("a\r\nnew\r\nb", Encoding.ASCII.GetString(f.Bytes())); }
        [Fact] public void Characters_that_would_be_lost_are_noticed() { Assert.False(TextFile.Holds("日本", "ANSI")); Assert.True(TextFile.Holds("日本", "UTF-8")); Assert.True(TextFile.Holds("plain", "ANSI")); }
        [Fact] public void Saving_replaces_the_file_and_leaves_nothing_behind()
        {
            var d = Path.Combine(Path.GetTempPath(), "fa-text-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); try { var p = Path.Combine(d, "a.txt"); File.WriteAllText(p, new string('x', 5000)); var f = TextFile.Read(p); f.Text = "short"; f.Write(p); Assert.Equal("short", File.ReadAllText(p)); File.SetAttributes(p, FileAttributes.Hidden); f.Text = "hid"; f.Write(p); Assert.Equal("hid", File.ReadAllText(p)); File.SetAttributes(p, FileAttributes.ReadOnly); Assert.Throws<UnauthorizedAccessException>(() => f.Write(p)); File.SetAttributes(p, FileAttributes.Normal); Assert.Single(Directory.GetFiles(d)); } finally { Directory.Delete(d, true); }
        }
        [Theory] [InlineData("cat Cat concat", "cat", 1, false, false, false, 4)] [InlineData("cat Cat concat", "cat", 1, true, false, false, 11)] [InlineData("cat Cat concat", "cat", 5, false, false, true, 0)] [InlineData("cat Cat concat", "cat", 4, false, true, false, 0)] [InlineData("abc", "x", 0, false, false, false, -1)] [InlineData("aaa", "aa", 0, false, false, false, 0)]
        public void Finding_goes_both_ways(string t, string w, int from, bool match, bool up, bool words, int want) => Assert.Equal(want, TextFile.Find(t, w, from, match, up, true, words));
    }

    public sealed class TaskDataTests
    {
        [Fact] public void This_test_itself_is_found_with_sensible_figures()
        {
            var d = new TaskData(); d.Read(); var clock = System.Diagnostics.Stopwatch.StartNew(); double x = 0; while (clock.ElapsedMilliseconds < 400) x += Math.Sqrt(x + 1); var l = d.Read(); var me = System.Diagnostics.Process.GetCurrentProcess(); var r = l.Single(p => p.Id == me.Id);
            Assert.Equal(Path.GetFileName(me.MainModule.FileName), r.Name, true); Assert.Equal(me.MainModule.FileName, r.Path, true); Assert.Equal(Environment.UserName, r.User, true); Assert.InRange(r.Cpu, 0.1, 100); Assert.InRange(r.Memory, 1 << 20, 4L << 30); Assert.Equal(me.SessionId, r.Session); Assert.InRange(d.Cpu, 0.1, 100); Assert.Equal(Environment.ProcessorCount, d.Cores.Length); Assert.All(d.Cores, c => Assert.InRange(c, 0, 100)); Assert.Equal(l.Count, l.Select(p => p.Id).Distinct().Count());
        }
        [Fact] public void What_Windows_needs_is_known() { Assert.True(TaskData.Critical(4)); Assert.False(TaskData.Critical(System.Diagnostics.Process.GetCurrentProcess().Id)); }
        [Fact] public void A_tree_leaves_out_reused_numbers() { TaskRow R(int id, int parent, long made) => new TaskRow { Id = id, Parent = parent, Created = made }; var t = TaskData.Tree(new[] { R(10, 1, 5), R(11, 10, 6), R(12, 11, 7), R(13, 10, 2), R(14, 99, 8) }, 10); Assert.Equal(new[] { 12, 11, 10 }, t.Select(x => x.Id)); }
    }

    public sealed class UpgradeTests
    {
        [Fact] public void No_look_turns_a_screen_saver_on() { foreach (var n in new[] { Profiles.Frutiger, Profiles.Classic, Profiles.Vista, Profiles.Modern }) Assert.False(Profiles.Create(n).Screensaver); }
        [Fact] public void An_older_settings_file_loses_the_screen_saver_once_and_a_later_choice_stays()
        {
            var s = Json.Read<Settings>("{\"Profile\":\"Custom\",\"Screensaver\":true,\"AppFrames\":true}"); Assert.False(s.Screensaver); Assert.True(s.AppFrames); Assert.True(s.AeroPrograms); s.Screensaver = true; Assert.True(s.Clone().Screensaver);
        }
        [Fact] public void Prompts_open_their_own_shell_but_shortcuts_with_arguments_are_left_alone()
        {
            const string sys = "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\"; Assert.Equal("Terminal", StandIns.For(sys + "cmd.exe").Name); Assert.Equal("/shell cmd", StandIns.Args(sys + "cmd.exe")); Assert.Equal("/shell powershell", StandIns.Args(sys + @"WindowsPowerShell\v1.0\powershell.exe")); Assert.Equal("", StandIns.Args("Microsoft.WindowsTerminal_x!App"));
            Assert.Null(StandIns.For("Microsoft.AutoGenerated.{40811653-B1E1-D2FC-1404-AFC04D45190E}", Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\System32\cmd.exe")); Assert.Equal("/page Control", StandIns.Args("windows.immersivecontrolpanel_cw5n1h2txyewy!x")); Assert.Equal("Media Player", StandIns.For("Microsoft.ZuneMusic_8wekyb3d8bbwe!x").Name);
        }
    }

    public sealed class RasterTests
    {
        static Raster R(params string[] rows) { var r = new Raster(rows[0].Length, rows.Length, 0); for (int y = 0; y < r.H; y++) for (int x = 0; x < r.W; x++) r[x, y] = rows[y][x]; return r; }
        static string[] S(Raster r) => Enumerable.Range(0, r.H).Select(y => new string(Enumerable.Range(0, r.W).Select(x => (char)r[x, y]).ToArray())).ToArray();
        [Fact] public void Filling_stops_at_other_colours_and_does_not_leak_through_corners() { var r = R("..#..", ".#...", "#....", "..#.."); Assert.Equal(new[] { 0, 0, 2, 2 }, r.Fill(0, 0, 'o')); Assert.Equal(new[] { "oo#..", "o#...", "#....", "..#.." }, S(r)); Assert.Null(r.Fill(0, 0, 'o')); Assert.Null(r.Fill(-1, 0, 'x')); }
        [Fact] public void A_large_sheet_is_filled_quickly() { var r = new Raster(4000, 3000); for (int y = 0; y < 3000; y += 2) for (int x = y % 4; x < 4000 - (y / 2 % 2); x++) if (x != 7) r[x, y] = 1; var c = System.Diagnostics.Stopwatch.StartNew(); r.Fill(7, 1, 5); Assert.True(c.ElapsedMilliseconds < 3000, c.ElapsedMilliseconds + " ms"); Assert.DoesNotContain(-1, r.P); }
        [Fact] public void Turning_and_flipping_come_back() { var r = R("abc", "def"); Assert.Equal(new[] { "da", "eb", "fc" }, S(r.Turn(1))); Assert.Equal(S(r), S(r.Turn(1).Turn(3))); Assert.Equal(new[] { "fed", "cba" }, S(r.Turn(2))); Assert.Equal(new[] { "cba", "fed" }, S(r.Flip(true))); Assert.Equal(new[] { "def", "abc" }, S(r.Flip(false))); }
        [Fact] public void Parts_may_reach_over_the_edge() { var r = R("....", "...."); r.Put(R("ab", "cd"), 3, 1); r.Put(R("ab", "cd"), -1, -1); Assert.Equal(new[] { "d...", "...a" }, S(r)); Assert.Equal(new[] { "a\0", "\0\0" }, S(r.Cut(3, 1, 2, 2))); }
        [Fact] public void Undo_and_redo_restore_every_state_even_across_sizes()
        {
            var rnd = new Random(4); var h = new RasterHistory(); var now = new Raster(20, 15); var states = new System.Collections.Generic.List<int[]> { (int[])now.P.Clone() }; for (int i = 0; i < 60; i++) { var b = now.Copy(); if (i % 13 == 5) now = now.Turn(1); else now.Clear(rnd.Next(18), rnd.Next(13), 1 + rnd.Next(4), 1 + rnd.Next(4), 100 + i); if (h.Note(b, now)) states.Add((int[])now.P.Clone()); }
            int at = states.Count - 1; for (int i = 0; i < 400; i++) { bool back = rnd.Next(2) == 0; if (back && h.CanUndo) { now = h.Undo(now); at--; } else if (!back && h.CanRedo) { now = h.Redo(now); at++; } Assert.Equal(states[at], now.P); } Assert.False(h.Note(now.Copy(), now));
        }
        [Fact] public void History_keeps_to_its_memory_limit() { var h = new RasterHistory { Limit = 4000 }; var r = new Raster(20, 20); for (int i = 0; i < 50; i++) { var b = r.Copy(); r.Clear(0, 0, 20, 20, i); h.Note(b, r); } Assert.InRange(h.Count, 1, 3); }
    }

    public sealed class PictureListTests
    {
        [Fact] public void Pictures_are_in_the_order_of_Explorer_and_wrap_around()
        {
            var d = Path.Combine(Path.GetTempPath(), "fa-pics-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); try
            {
                foreach (var n in new[] { "img10.jpg", "img2.JPG", "img1.png", "note.txt" }) File.WriteAllText(Path.Combine(d, n), ""); var l = PictureList.Of(Path.Combine(d, "img2.JPG")); Assert.Equal(new[] { "img1.png", "img2.JPG", "img10.jpg" }, l.Files.Select(Path.GetFileName)); Assert.Equal(1, l.At); Assert.EndsWith("img10.jpg", l.Step(1)); Assert.EndsWith("img1.png", l.Step(1)); Assert.EndsWith("img10.jpg", l.Step(-1)); Assert.EndsWith("img2.JPG", l.Remove()); Assert.Null(PictureList.Of(null).Step(1)); Assert.Null(new PictureList().Remove()); Assert.Equal(0, PictureList.Of(d).At);
            }
            finally { Directory.Delete(d, true); }
        }
    }
}
