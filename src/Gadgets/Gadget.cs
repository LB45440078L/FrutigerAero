using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using FrutigerAero;
using FrutigerAero.Gadgets;
using FrutigerAero.Ui;

namespace AeroGadgets
{
    /// <summary>A gadget draws itself, says how often it wants to be woken, and may offer options.</summary>
    public abstract class Gadget
    {
        public GadgetData Data; public ProductPaths Paths; public Settings Look; public Log Log; public Action Save = () => { };
        public const double W = 148; // every gadget has the same width, so they line up in the sidebar and on the desktop
        public abstract double H { get; }
        /// <summary>The silhouette, for the shadow.</summary>
        public virtual Geometry Outline => new RectangleGeometry(new Rect(0, 0, W, H), 8, 8);
        public abstract FrameworkElement Build();
        public virtual TimeSpan? Every => null;
        /// <summary>How long until it wants to be woken again. A clock wakes when the hand moves, not several times in between.</summary>
        public virtual TimeSpan Wait => Every ?? TimeSpan.FromMinutes(1);
        public virtual void Tick() { }
        /// <summary>Adds rows to the options window; null title rows are free text. Returns false when there is nothing to set.</summary>
        public virtual bool Options(OptionsPanel p) => false;
        public virtual void Close() { }
        protected Color Accent => ToColor(Tint.Parse(Look.AccentHex));
        protected static Color ToColor(Tint t) => Color.FromRgb(t.R, t.G, t.B);
        protected Color Mix(Tint with, double a) => ToColor(Tint.Parse(Look.AccentHex).Mix(with, a));

        /// <summary>The smoked glass tile most gadgets sit on. Dark enough for white text over any wallpaper.</summary>
        protected Grid Tile(UIElement content, Thickness? pad = null)
        {
            var dark = new Tint(6, 22, 34); byte a = 214; Color C(double m) { var c = Mix(dark, m); c.A = a; return c; } var g = new Grid { Width = W, Height = H };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(.68), 0), new GradientStop(C(.80), .5), new GradientStop(C(.86), .5), new GradientStop(C(.72), 1) }, 90), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 0, 14, 24)), BorderThickness = new Thickness(1) });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(7), Margin = new Thickness(1), BorderThickness = new Thickness(1), BorderBrush = new LinearGradientBrush(Color.FromArgb(190, 255, 255, 255), Color.FromArgb(56, 255, 255, 255), 90) });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(7, 7, 40, 40), Height = Math.Min(26, H * .24), Margin = new Thickness(3, 3, 3, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Background = new LinearGradientBrush(Color.FromArgb(84, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), 90) });
            g.Children.Add(new Border { Padding = pad ?? new Thickness(10), Child = content }); return g;
        }
        protected static TextBlock White(string t, double size, FontWeight? w = null, double opacity = 1) => new TextBlock { Text = t, FontSize = size, FontWeight = w ?? FontWeights.Normal, Foreground = Brushes.White, Opacity = opacity, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        /// <summary>A small round glass button for use on the dark tiles.</summary>
        protected static Button Round(string glyph, string name, Action a, double size = 22)
        {
            var b = new Button { Style = Parts.Style("Glass"), Content = new TextBlock { Text = glyph, FontSize = size * .5, FontFamily = new FontFamily("Segoe UI Symbol") }, Width = size, Height = size, ToolTip = name }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
        }
    }

    public sealed class OptionsPanel : StackPanel
    {
        public readonly Action Changed; public OptionsPanel(Action changed) { Changed = changed; }
        public void Row(string title, FrameworkElement c) { var d = new DockPanel { Margin = new Thickness(0, 6, 0, 6) }; DockPanel.SetDock(c, Dock.Right); System.Windows.Automation.AutomationProperties.SetName(c, title); d.Children.Add(c); d.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }); Children.Add(d); }
        public ComboBox Pick(string title, IEnumerable<string> names, int now, Action<int> set) { var c = new ComboBox { MinWidth = 190, MaxWidth = 230, MaxDropDownHeight = 300 }; foreach (var n in names) c.Items.Add(new ComboBoxItem { Content = n }); c.SelectedIndex = now; c.SelectionChanged += (s, e) => { set(c.SelectedIndex); Changed(); }; Row(title, c); return c; }
        public void Switch(string title, bool now, Action<bool> set) { var t = new System.Windows.Controls.Primitives.ToggleButton { Style = Parts.Style("Switch"), IsChecked = now }; t.Click += (s, e) => { set(t.IsChecked == true); Changed(); }; Row(title, t); }
        public void Note(string t) => Children.Add(new TextBlock { Text = t, Style = Parts.Style("Sub"), Margin = new Thickness(0, 4, 0, 6), MaxWidth = 400, HorizontalAlignment = HorizontalAlignment.Left });
    }

    /// <summary>
    /// The only way to the network. A gadget may use it after the user pressed its own "Connect" button, and only for the
    /// addresses it names. Requests carry no name, no identifier and no cookies.
    /// </summary>
    static class Net
    {
        static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() => { var c = new HttpClient(new HttpClientHandler { UseCookies = false, MaxAutomaticRedirections = 4, AutomaticDecompression = System.Net.DecompressionMethods.GZip }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 4 << 20 }; c.DefaultRequestHeaders.UserAgent.ParseAdd("FrutigerAero"); return c; });
        public static async Task<byte[]> Get(string url) { if (FeedReader.WebLink(url) == null) throw new HttpRequestException("Not a web address."); return await Client.Value.GetByteArrayAsync(url).ConfigureAwait(false); }
        public static async Task<T> Json<T>(string url) => FrutigerAero.Json.Read<T>(System.Text.Encoding.UTF8.GetString(await Get(url).ConfigureAwait(false)));
        public static bool IsNetworkError(Exception e) => e is HttpRequestException || e is TaskCanceledException || e is System.IO.IOException || e is System.IO.InvalidDataException || e is System.Runtime.Serialization.SerializationException || e is System.Xml.XmlException;
    }

    public sealed class GadgetType
    {
        public string Id, Name, Text; public bool Online; public Func<Gadget> Make;
        public static readonly GadgetType[] All =
        {
            new GadgetType { Id = "clock", Name = "Clock", Text = "Four faces, any time zone.", Make = () => new ClockGadget() },
            new GadgetType { Id = "calendar", Name = "Calendar", Text = "Today, or the whole month.", Make = () => new CalendarGadget() },
            new GadgetType { Id = "meter", Name = "CPU Meter", Text = "Processor and memory dials.", Make = () => new MeterGadget() },
            new GadgetType { Id = "slides", Name = "Slide Show", Text = "Pictures from a folder you choose.", Make = () => new SlidesGadget() },
            new GadgetType { Id = "notes", Name = "Notes", Text = "Sticky notes, several pages.", Make = () => new NotesGadget() },
            new GadgetType { Id = "puzzle", Name = "Picture Puzzle", Text = "Slide the tiles into place.", Make = () => new PuzzleGadget() },
            new GadgetType { Id = "drives", Name = "Drives", Text = "Free space on each drive.", Make = () => new DrivesGadget() },
            new GadgetType { Id = "weather", Name = "Weather", Text = "Now and the next three days.", Online = true, Make = () => new WeatherGadget() },
            new GadgetType { Id = "headlines", Name = "Feed Headlines", Text = "News from a feed you choose.", Online = true, Make = () => new HeadlinesGadget() },
            new GadgetType { Id = "currency", Name = "Currency", Text = "Reference exchange rates.", Online = true, Make = () => new CurrencyGadget() },
        };
        public static GadgetType Of(string id) => All.FirstOrDefault(t => t.Id == id);
    }
}
