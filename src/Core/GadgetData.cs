using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;

namespace FrutigerAero.Gadgets
{
    /// <summary>One gadget on the desktop: where it is, how it looks, and its own options.</summary>
    [DataContract]
    public sealed class GadgetData
    {
        [DataMember] public string Kind; [DataMember] public double X, Y; [DataMember] public bool Docked; [DataMember] public int Scale = 100, Opacity = 100; [DataMember] public bool OnTop;
        [DataMember] public Dictionary<string, string> Values = new Dictionary<string, string>();
        public string this[string k] { get => Values.TryGetValue(k, out var v) ? v : null; set { if (value == null) Values.Remove(k); else Values[k] = value; } }
        public int Int(string k, int none) => int.TryParse(this[k], NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : none;
        [OnDeserialized] void Fix(StreamingContext c) { if (Values == null) Values = new Dictionary<string, string>(); if (Scale < 75 || Scale > 200) Scale = 100; if (Opacity < 20 || Opacity > 100) Opacity = 100; if (double.IsNaN(X) || double.IsInfinity(X)) X = 0; if (double.IsNaN(Y) || double.IsInfinity(Y)) Y = 0; }
    }
    [DataContract]
    public sealed class GadgetLayout
    {
        [DataMember] public bool Initialised; [DataMember] public List<GadgetData> Items = new List<GadgetData>();
        public bool HasNotes => Items.Any(i => i.Values.Any(v => v.Key.StartsWith("note", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(v.Value)));
        public static string FileOf(ProductPaths p) => Path.Combine(p.Data, "gadgets.json");
        public static GadgetLayout Load(ProductPaths p) { var l = Json.Load<GadgetLayout>(FileOf(p)) ?? new GadgetLayout(); if (l.Items == null) l.Items = new List<GadgetData>(); l.Items.RemoveAll(i => i == null || string.IsNullOrEmpty(i.Kind)); return l; }
        /// <summary>Moves a rectangle so that it is fully inside the given area, for example after a display was unplugged.</summary>
        public static void KeepInside(ref double x, ref double y, double w, double h, double left, double top, double width, double height) { x = Math.Max(left, Math.Min(x, left + width - w)); y = Math.Max(top, Math.Min(y, top + height - h)); }
    }

    /// <summary>The sliding tile puzzle. Shuffled with legal moves only, so it can always be solved.</summary>
    public sealed class SlidePuzzle
    {
        public readonly int Side; public readonly int[] Tiles; public int Moves { get; private set; } readonly Random _r;
        public SlidePuzzle(int side = 4, int? seed = null) { Side = side; Tiles = Enumerable.Range(0, side * side).ToArray(); _r = seed == null ? new Random() : new Random(seed.Value); }
        int Blank => Side * Side - 1; int Hole => Array.IndexOf(Tiles, Blank);
        public bool Solved => Tiles.Select((t, i) => t == i).All(x => x);
        public void Solve() { for (int i = 0; i < Tiles.Length; i++) Tiles[i] = i; Moves = 0; }
        public void Shuffle() { int last = -1; do for (int n = 0; n < Side * Side * 25; n++) { int h = Hole; var o = Neighbours(h).Where(x => x != last).ToList(); int t = o[_r.Next(o.Count)]; Swap(t, h); last = h; } while (Solved); Moves = 0; }
        IEnumerable<int> Neighbours(int p) { int x = p % Side, y = p / Side; if (x > 0) yield return p - 1; if (x < Side - 1) yield return p + 1; if (y > 0) yield return p - Side; if (y < Side - 1) yield return p + Side; }
        void Swap(int a, int b) { int t = Tiles[a]; Tiles[a] = Tiles[b]; Tiles[b] = t; }
        /// <summary>Slides the tile at a place towards the hole, together with those between them. False when it is not in line with the hole.</summary>
        public bool Slide(int place)
        {
            int h = Hole; if (place < 0 || place >= Tiles.Length || place == h) return false; bool row = place / Side == h / Side, col = place % Side == h % Side; if (!row && !col) return false;
            int step = (row ? 1 : Side) * Math.Sign(place - h); while (h != place) { Swap(h, h + step); h += step; } Moves++; return true;
        }
        /// <summary>Arrow keys: the tile beside the hole moves in the direction of the arrow.</summary>
        public bool Push(int dx, int dy) { int h = Hole, x = h % Side - dx, y = h / Side - dy; return x >= 0 && y >= 0 && x < Side && y < Side && Slide(y * Side + x); }
    }

    public sealed class Headline { public string Title, Link; public DateTime? When; }
    /// <summary>Reads RSS and Atom without trusting them: no external entities, a size limit, and only web links are kept.</summary>
    public static class FeedReader
    {
        public static List<Headline> Parse(Stream s, out string title, int max = 40)
        {
            title = null; var r = new List<Headline>(); var set = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = 4 << 20, MaxCharactersFromEntities = 1024, IgnoreComments = true, IgnoreWhitespace = true };
            var d = new XmlDocument { XmlResolver = null }; using (var x = XmlReader.Create(s, set)) d.Load(x); if (d.DocumentElement == null) return r;
            foreach (XmlElement i in d.GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName == "item" || e.LocalName == "entry").Take(max))
            {
                var t = Child(i, "title"); if (t == null) continue; var links = i.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == "link").ToList(); var l = links.FirstOrDefault(e => e.GetAttribute("rel") == "alternate") ?? links.FirstOrDefault(e => e.GetAttribute("rel") != "self") ?? links.FirstOrDefault();
                r.Add(new Headline { Title = Clean(t.InnerText), Link = WebLink(l == null ? null : l.HasAttribute("href") ? l.GetAttribute("href") : l.InnerText), When = Date((Child(i, "pubDate") ?? Child(i, "updated") ?? Child(i, "published") ?? Child(i, "date"))?.InnerText) });
            }
            var head = d.DocumentElement.LocalName == "feed" ? d.DocumentElement : d.DocumentElement.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.LocalName == "channel"); if (head != null) title = Clean(Child(head, "title")?.InnerText ?? ""); return r;
        }
        static XmlElement Child(XmlElement e, string n) => e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.LocalName == n && (c.Prefix.Length == 0 || c.Prefix == "dc" || c.Prefix == "atom"));
        public static string WebLink(string u) => Uri.TryCreate((u ?? "").Trim(), UriKind.Absolute, out var x) && (x.Scheme == "https" || x.Scheme == "http") ? x.AbsoluteUri : null;
        static string Clean(string s) { s = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(s, "<[^>]{0,300}>", " ")); var b = new StringBuilder(); foreach (var c in s) if (char.IsWhiteSpace(c) || char.IsControl(c)) { if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' '); } else b.Append(c); var r = b.ToString().Trim(); return r.Length > 240 ? r.Substring(0, 240) + "\u2026" : r; }
        static DateTime? Date(string s) => DateTimeOffset.TryParse((s ?? "").Replace(" GMT", " +0000").Replace(" UT", " +0000"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.LocalDateTime : (DateTime?)null;
    }

    // --- weather and currency answers ---------------------------------------------------------------------------
    [DataContract] public sealed class Place { [DataMember(Name = "name")] public string Name; [DataMember(Name = "admin1")] public string Region; [DataMember(Name = "country")] public string Country; [DataMember(Name = "latitude")] public double Latitude; [DataMember(Name = "longitude")] public double Longitude; public override string ToString() => string.Join(", ", new[] { Name, Region, Country }.Where(x => !string.IsNullOrEmpty(x)).Distinct()); }
    [DataContract] public sealed class Places { [DataMember(Name = "results")] public List<Place> Results; }
    [DataContract] public sealed class Weather
    {
        [DataContract] public sealed class Now { [DataMember(Name = "temperature_2m")] public double Temperature; [DataMember(Name = "weather_code")] public int Code; [DataMember(Name = "is_day")] public int IsDay; [DataMember(Name = "wind_speed_10m")] public double Wind; [DataMember(Name = "relative_humidity_2m")] public double Humidity; }
        [DataContract] public sealed class Days { [DataMember(Name = "time")] public List<string> Date; [DataMember(Name = "weather_code")] public List<int?> Code; [DataMember(Name = "temperature_2m_max")] public List<double?> Max; [DataMember(Name = "temperature_2m_min")] public List<double?> Min; }
        [DataMember(Name = "current")] public Now Current; [DataMember(Name = "daily")] public Days Daily;
        public bool Usable => Current != null && Daily?.Date != null && Daily.Code != null && Daily.Max != null && Daily.Min != null && Daily.Date.Count > 0 && Daily.Code.Count >= Daily.Date.Count && Daily.Max.Count >= Daily.Date.Count && Daily.Min.Count >= Daily.Date.Count;
        public static string FindUrl(string town) => "https://geocoding-api.open-meteo.com/v1/search?count=6&language=en&format=json&name=" + Uri.EscapeDataString(town);
        /// <summary>Coordinates are rounded to about ten kilometres: enough for weather, and no more than is needed.</summary>
        public static string Url(double lat, double lon, bool fahrenheit) => string.Format(CultureInfo.InvariantCulture, "https://api.open-meteo.com/v1/forecast?latitude={0:0.0}&longitude={1:0.0}&current=temperature_2m,weather_code,is_day,wind_speed_10m,relative_humidity_2m&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4{2}", lat, lon, fahrenheit ? "&temperature_unit=fahrenheit&wind_speed_unit=mph" : "");
        /// <summary>World Meteorological Organization codes as sky, words.</summary>
        public static Tuple<string, string> Describe(int c)
        {
            if (c == 0) return Tuple.Create("clear", "Clear"); if (c == 1) return Tuple.Create("clear", "Mostly clear"); if (c == 2) return Tuple.Create("partly", "Partly cloudy"); if (c == 3) return Tuple.Create("cloud", "Cloudy"); if (c == 45 || c == 48) return Tuple.Create("fog", "Fog");
            if (c >= 51 && c <= 57) return Tuple.Create("rain", "Drizzle"); if (c >= 61 && c <= 67) return Tuple.Create("rain", c >= 66 ? "Freezing rain" : "Rain"); if (c >= 71 && c <= 77 || c == 85 || c == 86) return Tuple.Create("snow", "Snow"); if (c >= 80 && c <= 82) return Tuple.Create("rain", "Showers"); if (c >= 95) return Tuple.Create("storm", "Thunderstorm"); return Tuple.Create("cloud", "");
        }
    }
    [DataContract] public sealed class Rate
    {
        [DataMember(Name = "date")] public string Date; [DataMember(Name = "base")] public string From; [DataMember(Name = "quote")] public string To; [DataMember(Name = "rate")] public double Value;
        public static readonly string[] Codes = "EUR USD GBP CHF JPY CAD AUD NZD SEK NOK DKK PLN CZK HUF RON TRY CNY HKD KRW INR IDR MYR PHP SGD THB BRL MXN ZAR ILS ISK".Split(' ');
        public static string Url(string from, string to) { if (!Codes.Contains(from) || !Codes.Contains(to)) throw new ArgumentException("currency"); return "https://api.frankfurter.dev/v2/rate/" + from + "/" + to; }
    }
}
