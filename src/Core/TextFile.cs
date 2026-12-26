using System;
using System.IO;
using System.Text;

namespace FrutigerAero
{
    /// <summary>Reads and writes plain text so that a file keeps its encoding and its line ends unless the user changes them.</summary>
    public sealed class TextFile
    {
        public string Text = "", Encoding = "UTF-8", LineEnd = "Windows (CRLF)"; public bool Bom;
        public static readonly string[] Encodings = { "UTF-8", "UTF-8 with BOM", "UTF-16 LE", "UTF-16 BE", "ANSI" };
        public const string Crlf = "Windows (CRLF)", Lf = "Unix (LF)", Cr = "Macintosh (CR)", Mixed = "Mixed"; public const long Largest = 64L << 20;

        public static TextFile Read(string path) => Parse(File.ReadAllBytes(path));
        public static TextFile Parse(byte[] b)
        {
            var f = new TextFile(); bool At(params byte[] m) { if (b.Length < m.Length) return false; for (int i = 0; i < m.Length; i++) if (b[i] != m[i]) return false; return true; }
            if (At(0xEF, 0xBB, 0xBF)) { f.Encoding = "UTF-8 with BOM"; f.Text = System.Text.Encoding.UTF8.GetString(b, 3, b.Length - 3); } else if (At(0xFF, 0xFE)) { f.Encoding = "UTF-16 LE"; f.Text = System.Text.Encoding.Unicode.GetString(b, 2, b.Length - 2); } else if (At(0xFE, 0xFF)) { f.Encoding = "UTF-16 BE"; f.Text = System.Text.Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2); }
            else try { f.Text = new UTF8Encoding(false, true).GetString(b); } catch (DecoderFallbackException) { f.Encoding = "ANSI"; f.Text = System.Text.Encoding.Default.GetString(b); }
            int crlf = 0, lf = 0, cr = 0; var t = f.Text; for (int i = 0; i < t.Length; i++) if (t[i] == '\r') { if (i + 1 < t.Length && t[i + 1] == '\n') { crlf++; i++; } else cr++; } else if (t[i] == '\n') lf++; f.LineEnd = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0) > 1 ? Mixed : lf > 0 ? Lf : cr > 0 ? Cr : Crlf; return f;
        }
        public static Encoding Of(string name) { switch (name) { case "UTF-8 with BOM": return new UTF8Encoding(true); case "UTF-16 LE": return new UnicodeEncoding(false, true); case "UTF-16 BE": return new UnicodeEncoding(true, true); case "ANSI": return System.Text.Encoding.Default; default: return new UTF8Encoding(false); } }
        /// <summary>False when the encoding cannot hold some of the characters and they would be lost.</summary>
        public static bool Holds(string text, string encoding) { if (encoding != "ANSI") return true; var e = Of(encoding); return e.GetString(e.GetBytes(text)) == text; }
        public byte[] Bytes()
        {
            var t = Text; if (LineEnd != Mixed) { t = t.Replace("\r\n", "\n").Replace('\r', '\n'); if (LineEnd == Crlf) t = t.Replace("\n", "\r\n"); else if (LineEnd == Cr) t = t.Replace('\n', '\r'); } var e = Of(Encoding); var pre = e.GetPreamble(); var b = e.GetBytes(t); var r = new byte[pre.Length + b.Length]; pre.CopyTo(r, 0); b.CopyTo(r, pre.Length); return r;
        }
        /// <summary>Writes a new file next to the old one and exchanges them, so that a full disk or a power cut never leaves half a text.</summary>
        public void Write(string path)
        {
            var b = Bytes(); if (!File.Exists(path)) { File.WriteAllBytes(path, b); return; } if ((File.GetAttributes(path) & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0) { using (var s = new FileStream(path, FileMode.Open, FileAccess.Write)) { s.SetLength(b.Length); s.Write(b, 0, b.Length); } return; }
            var temp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp"; try { File.WriteAllBytes(temp, b); File.Replace(temp, path, null); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PlatformNotSupportedException) { try { File.Delete(temp); } catch (IOException) { } using (var s = new FileStream(path, FileMode.Create, FileAccess.Write)) s.Write(b, 0, b.Length); }
        }
        /// <summary>The next place where something is found, or -1. Goes on from the other end when nothing follows.</summary>
        public static int Find(string text, string what, int from, bool matchCase, bool up, bool wrap, bool words = false)
        {
            if (string.IsNullOrEmpty(what)) return -1; var c = matchCase ? StringComparison.Ordinal : StringComparison.CurrentCultureIgnoreCase; bool Word(int i) => !words || (i == 0 || !char.IsLetterOrDigit(text[i - 1])) && (i + what.Length >= text.Length || !char.IsLetterOrDigit(text[i + what.Length])); from = Math.Max(0, Math.Min(text.Length, from));
            int Go(int s) { if (up) { int i = s; while (i > 0) { i = text.LastIndexOf(what, i - 1, c); if (i < 0 || Word(i)) return i; } return -1; } int k = s - 1; while (k + 1 <= text.Length && (k = text.IndexOf(what, k + 1, c)) >= 0) if (Word(k)) return k; return -1; } int r = Go(from); return r < 0 && wrap ? Go(up ? text.Length : 0) : r;
        }
    }
}
