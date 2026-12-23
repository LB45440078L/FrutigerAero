using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FrutigerAero.Search
{
    public enum Kind { Any, Folder, Document, Picture, Music, Video, Program, Archive }
    public enum SortBy { Relevance, Name, Date, Size }

    /// <summary>
    /// What the user typed, taken apart. Words must all match. Also understood: "exact words", -without, *.pdf,
    /// ext:pdf, kind:picture, size:>10mb, date:today | week | month | year | 2025, in:folder.
    /// </summary>
    public sealed class Query
    {
        public readonly List<string> Words = new List<string>(), Not = new List<string>(), Patterns = new List<string>(), In = new List<string>();
        public readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.Ordinal);
        public Kind Kind; public long MinSize = -1, MaxSize = -1; public DateTime? From, To; public SortBy Sort; public string Scope;
        /// <summary>Filters that could not be understood, so the window can say so instead of silently ignoring them.</summary>
        public readonly List<string> Unknown = new List<string>();
        public bool IsEmpty => Words.Count == 0 && Patterns.Count == 0 && Extensions.Count == 0 && In.Count == 0 && Kind == Kind.Any && MinSize < 0 && MaxSize < 0 && From == null && To == null;
        /// <summary>The words as typed, for the search inside files.</summary>
        public string PlainText = "";

        static readonly char[] FoldTable = BuildFold();
        static char[] BuildFold()
        {
            var t = new char[65536];
            for (int i = 0; i < 65536; i++)
            {
                char c = (char)i; t[i] = c; if (char.IsSurrogate(c)) continue; char u = char.ToUpperInvariant(c);
                if (u >= 0xC0 && u < 0x1F00) { var d = u.ToString().Normalize(NormalizationForm.FormD); if (d.Length > 1 && char.GetUnicodeCategory(d[1]) == UnicodeCategory.NonSpacingMark) u = d[0]; }
                t[i] = u;
            }
            return t;
        }
        internal static char[] Table => FoldTable;
        /// <summary>Upper case without accents, so that "citta" finds "Città". Never changes the length.</summary>
        public static string Fold(string s) { var a = s.ToCharArray(); for (int i = 0; i < a.Length; i++) a[i] = FoldTable[a[i]]; return new string(a); }

        public static readonly Dictionary<Kind, string[]> KindExtensions = new Dictionary<Kind, string[]>
        {
            [Kind.Document] = "DOC DOCX DOCM DOT DOTX ODT RTF TXT MD PDF EPUB XLS XLSX XLSM CSV ODS PPT PPTX PPSX ODP TEX BIB ONE PAGES HTM HTML XPS".Split(' '),
            [Kind.Picture] = "JPG JPEG JFIF PNG GIF BMP TIF TIFF WEBP HEIC HEIF AVIF SVG ICO RAW CR2 CR3 NEF ARW DNG PSD".Split(' '),
            [Kind.Music] = "MP3 FLAC WAV WMA M4A AAC OGG OPUS AIFF MID MIDI M3U M3U8".Split(' '),
            [Kind.Video] = "MP4 MKV AVI MOV WMV WEBM M4V MPG MPEG FLV 3GP TS".Split(' '),
            [Kind.Program] = "EXE LNK MSI MSIX APPX BAT CMD PS1 SCR COM".Split(' '),
            [Kind.Archive] = "ZIP 7Z RAR TAR GZ BZ2 XZ TGZ ISO CAB".Split(' '),
        };
        static readonly Dictionary<string, Kind> KindNames = new Dictionary<string, Kind>
        {
            ["FOLDER"] = Kind.Folder, ["FOLDERS"] = Kind.Folder, ["DOCUMENT"] = Kind.Document, ["DOCUMENTS"] = Kind.Document, ["DOC"] = Kind.Document, ["PICTURE"] = Kind.Picture, ["PICTURES"] = Kind.Picture, ["PHOTO"] = Kind.Picture, ["IMAGE"] = Kind.Picture,
            ["MUSIC"] = Kind.Music, ["AUDIO"] = Kind.Music, ["VIDEO"] = Kind.Video, ["VIDEOS"] = Kind.Video, ["MOVIE"] = Kind.Video, ["PROGRAM"] = Kind.Program, ["PROGRAMS"] = Kind.Program, ["APP"] = Kind.Program, ["ARCHIVE"] = Kind.Archive, ["ARCHIVES"] = Kind.Archive,
        };

        public static Query Parse(string text, DateTime? now = null)
        {
            var q = new Query(); var today = (now ?? DateTime.Now).Date; var plain = new List<string>();
            foreach (var t in Tokens(text ?? ""))
            {
                bool minus = t.Bare && t.Text.Length > 1 && t.Text[0] == '-'; var s = minus ? t.Text.Substring(1) : t.Text; int colon = t.Bare || t.Prefixed ? s.IndexOf(':') : -1;
                if (minus) { q.Not.Add(Fold(s)); continue; }
                if (colon > 1 && colon < s.Length - 1) // one letter before the colon is a drive, not a filter
                {
                    var key = Fold(s.Substring(0, colon)); var v = s.Substring(colon + 1); var f = Fold(v); bool ok = true;
                    switch (key)
                    {
                        case "EXT": case "TYPE": foreach (var x in f.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)) q.Extensions.Add(x.TrimStart('.', '*')); break;
                        case "KIND": ok = KindNames.TryGetValue(f, out var k); if (ok) q.Kind = k; break;
                        case "IN": case "FOLDER": case "PATH": q.In.Add(f); break;
                        case "SIZE": ok = ParseSize(f, q); break;
                        case "DATE": case "MODIFIED": ok = ParseDate(f, today, q); break;
                        default: ok = false; q.Words.Add(Fold(s)); plain.Add(s); key = null; break;
                    }
                    if (!ok && key != null) q.Unknown.Add(s); continue;
                }
                if (t.Bare && s.IndexOfAny(new[] { '*', '?' }) >= 0) { q.Patterns.Add(Fold(s)); continue; }
                if (s.Length > 0) { q.Words.Add(Fold(s)); plain.Add(s); }
            }
            q.PlainText = string.Join(" ", plain); return q;
        }

        struct Token { public string Text; public bool Bare, Prefixed; }
        static IEnumerable<Token> Tokens(string s)
        {
            var b = new StringBuilder(); bool quoted = false, any = false, prefixed = false;
            foreach (var c in s)
            {
                if (c == '"') { if (!quoted && b.Length > 0 && b[b.Length - 1] == ':') prefixed = true; quoted = !quoted; any = true; continue; }
                if (!quoted && char.IsWhiteSpace(c)) { if (b.Length > 0) yield return new Token { Text = b.ToString(), Bare = !any, Prefixed = prefixed }; b.Clear(); any = prefixed = false; continue; }
                b.Append(c);
            }
            if (b.Length > 0) yield return new Token { Text = b.ToString(), Bare = !any, Prefixed = prefixed };
        }

        static bool ParseSize(string v, Query q)
        {
            switch (v) { case "EMPTY": q.MinSize = 0; q.MaxSize = 0; return true; case "SMALL": q.MinSize = 0; q.MaxSize = 100 << 10; return true; case "LARGE": q.MinSize = 16L << 20; return true; case "HUGE": q.MinSize = 128L << 20; return true; }
            int dots = v.IndexOf("..", StringComparison.Ordinal);
            if (dots > 0) return Bytes(v.Substring(0, dots), out q.MinSize) & Bytes(v.Substring(dots + 2), out q.MaxSize);
            if (v[0] == '>') return Bytes(v.TrimStart('>', '='), out q.MinSize); if (v[0] == '<') return Bytes(v.TrimStart('<', '='), out q.MaxSize); return Bytes(v, out q.MinSize);
        }
        static bool Bytes(string v, out long n)
        {
            n = -1; int i = 0; while (i < v.Length && (char.IsDigit(v[i]) || v[i] == '.' || v[i] == ',')) i++;
            if (i == 0 || !double.TryParse(v.Substring(0, i).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return false;
            double m; switch (v.Substring(i)) { case "": case "B": m = 1; break; case "K": case "KB": m = 1 << 10; break; case "M": case "MB": m = 1 << 20; break; case "G": case "GB": m = 1 << 30; break; default: return false; }
            n = (long)(d * m); return true;
        }
        static bool ParseDate(string v, DateTime today, Query q)
        {
            switch (v)
            {
                case "TODAY": q.From = today; return true;
                case "YESTERDAY": q.From = today.AddDays(-1); q.To = today; return true;
                case "WEEK": q.From = today.AddDays(-7); return true;
                case "MONTH": q.From = today.AddMonths(-1); return true;
                case "YEAR": q.From = today.AddYears(-1); return true;
            }
            char op = v[0]; if (op == '>' || op == '<') v = v.TrimStart('>', '<', '='); DateTime a, b;
            if (v.Length == 4 && int.TryParse(v, out var y) && y > 1970 && y < 2200) { a = new DateTime(y, 1, 1); b = a.AddYears(1); }
            else if (v.Length == 7 && DateTime.TryParseExact(v, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out a)) b = a.AddMonths(1);
            else if (DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out a) || DateTime.TryParse(v, CultureInfo.CurrentCulture, DateTimeStyles.None, out a)) b = a.AddDays(1);
            else return false;
            if (op == '>') q.From = a; else if (op == '<') q.To = a; else { q.From = a; q.To = b; } return true;
        }
    }
}
