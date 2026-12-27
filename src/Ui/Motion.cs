using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FrutigerAero.Ui
{
    /// <summary>
    /// The one place for movement. Feedback on something the user points at is quick (100 ms) and fades out more slowly; pages and panels take 200 ms.
    /// Things arrive fast and settle gently (ease out), leave faster than they came, and never move when Windows is told to show no animation.
    /// </summary>
    public static class Motion
    {
        public const int Fast = 100, Normal = 200, Slow = 320;
        /// <summary>Set while a picture is drawn off screen, where nothing ever moves on.</summary>
        public static bool Still; public static bool On => !Still && SystemParameters.ClientAreaAnimation;
        static readonly IEasingFunction Out = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut }), In = Frozen(new QuadraticEase { EasingMode = EasingMode.EaseIn });
        static IEasingFunction Frozen(EasingFunctionBase e) { e.Freeze(); return e; }
        public static DoubleAnimation To(double to, int ms, bool leaving = false) => new DoubleAnimation(to, TimeSpan.FromMilliseconds(On ? ms : 0)) { EasingFunction = leaving ? In : Out };
        public static DoubleAnimation From(double from, double to, int ms) { var a = To(to, ms); a.From = from; return a; }
        public static void Fade(UIElement e, double to, int ms = Normal) => e.BeginAnimation(UIElement.OpacityProperty, To(to, ms));
        /// <summary>A glow under the pointer: on at once, off gently.</summary>
        public static void Glow(UIElement e, bool on, double full = 1) => Fade(e, on ? full : 0, on ? Fast : Slow);
        /// <summary>New content slides in by a few pixels from the side it comes from.</summary>
        public static void Enter(FrameworkElement e, double dx = 0, double dy = 8, int ms = Normal)
        {
            if (!On || e == null) return; var t = new TranslateTransform(dx, dy); e.RenderTransform = t; e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Out, FillBehavior = FillBehavior.Stop });
            var last = To(0, ms); last.Completed += (s, a) => { if (e.RenderTransform == t) e.RenderTransform = null; }; t.BeginAnimation(TranslateTransform.XProperty, To(0, ms)); t.BeginAnimation(TranslateTransform.YProperty, last);
        }
        /// <summary>Runs an action after something has faded out; at once when there is no animation.</summary>
        public static void Leave(FrameworkElement e, double dy, Action then)
        {
            if (!On) { then(); return; } var t = new TranslateTransform(); e.RenderTransform = t; var a = To(0, 110, true); a.Completed += (s, x) => { then(); e.BeginAnimation(UIElement.OpacityProperty, null); e.RenderTransform = null; }; t.BeginAnimation(TranslateTransform.YProperty, To(dy, 110, true)); e.BeginAnimation(UIElement.OpacityProperty, a);
        }

        /// <summary>
        /// The gleam in a progress bar without a known end. A mask over the whole bar moves, in parts of its width and not in pixels, so nothing can leave the bar at any
        /// size. Without animation the bar is simply pale. It rests while nobody can see it.
        /// </summary>
        public static readonly DependencyProperty GleamProperty = DependencyProperty.RegisterAttached("Gleam", typeof(bool), typeof(Motion), new PropertyMetadata(false, (o, e) => { var b = (FrameworkElement)o; b.IsVisibleChanged -= Seen; if ((bool)e.NewValue) b.IsVisibleChanged += Seen; Run(b); }));
        public static bool GetGleam(DependencyObject o) => (bool)o.GetValue(GleamProperty); public static void SetGleam(DependencyObject o, bool v) => o.SetValue(GleamProperty, v);
        static void Seen(object s, DependencyPropertyChangedEventArgs e) => Run((FrameworkElement)s);
        static void Run(FrameworkElement b)
        {
            if (!GetGleam(b) || !b.IsVisible || !On) { b.OpacityMask = null; b.Opacity = GetGleam(b) ? .45 : 1; return; } b.Opacity = 1; var at = new TranslateTransform(-Far, 0); Color no = Color.FromArgb(0, 255, 255, 255);
            b.OpacityMask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(no, .18), new GradientStop(Colors.White, .45), new GradientStop(Colors.White, .55), new GradientStop(no, .82) }, new Point(0, 0), new Point(1, 0)) { RelativeTransform = at }; at.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-Far, Far, TimeSpan.FromSeconds(1.6)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        const double Far = .82; // here the light has just left the bar on one side
    }
}
