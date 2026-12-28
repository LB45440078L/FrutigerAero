using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FrutigerAero.Ui
{
    /// <summary>A check box that does the same for a screen reader as for the mouse. The one of WPF changes its mark, but the program is not told that it was clicked.</summary>
    public sealed class AeroCheck : System.Windows.Controls.CheckBox
    {
        public AeroCheck() => SetResourceReference(StyleProperty, typeof(System.Windows.Controls.CheckBox)); protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
        sealed class Peer : CheckBoxAutomationPeer, IToggleProvider { public Peer(AeroCheck c) : base(c) { } void IToggleProvider.Toggle() { if (!IsEnabled()) throw new System.Windows.Automation.ElementNotEnabledException(); ((AeroCheck)Owner).OnClick(); } }
    }
    /// <summary>The same for a button that stays down.</summary>
    public sealed class AeroToggle : System.Windows.Controls.Primitives.ToggleButton
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);
        sealed class Peer : ToggleButtonAutomationPeer, IToggleProvider { public Peer(AeroToggle c) : base(c) { } void IToggleProvider.Toggle() { if (!IsEnabled()) throw new System.Windows.Automation.ElementNotEnabledException(); ((AeroToggle)Owner).OnClick(); } }
    }

    /// <summary>What people need who do not see the screen well, or at all: words for screen readers, the contrast colours of Windows, and its text size.</summary>
    public static class Access
    {
        // --- screen readers -----------------------------------------------------------------------------------------------------
        static readonly DependencyProperty EchoProperty = DependencyProperty.RegisterAttached("Echo", typeof(string), typeof(Access), new PropertyMetadata(null, (o, e) => Changed((TextBlock)o))), PendingProperty = DependencyProperty.RegisterAttached("Pending", typeof(bool), typeof(Access));
        /// <summary>
        /// A text that is read out whenever it changes or appears. WPF does not do that by itself: LiveSetting only says how urgent it is, the event has to be raised.
        /// </summary>
        public static TextBlock Live(TextBlock t, bool urgent = false)
        {
            AutomationProperties.SetLiveSetting(t, urgent ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite); BindingOperations.SetBinding(t, EchoProperty, new Binding("Text") { RelativeSource = RelativeSource.Self }); t.IsVisibleChanged += (s, e) => { if (t.IsVisible) Changed(t); }; return t;
        }
        /// <summary>How often a live text was announced; for the tests.</summary>
        public static int Announced { get; private set; }
        static void Changed(TextBlock t)
        {
            if ((bool)t.GetValue(PendingProperty)) return; t.SetValue(PendingProperty, true); // text and visibility often change together: once is enough
            t.Dispatcher.BeginInvoke(new Action(() => { t.SetValue(PendingProperty, false); if (!t.IsVisible || string.IsNullOrWhiteSpace(t.Text)) return; Announced++; (UIElementAutomationPeer.FromElement(t) ?? UIElementAutomationPeer.CreatePeerForElement(t))?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged); }), DispatcherPriority.Background);
        }
        /// <summary>Says something that is only visible as a change, such as a message that has gone.</summary>
        public static void Tell(UIElement from, string text)
        {
            if (from == null || string.IsNullOrEmpty(text)) return; Told = text; var peer = UIElementAutomationPeer.FromElement(from) ?? UIElementAutomationPeer.CreatePeerForElement(from); if (peer == null) return;
            // WPF offers this only from .NET Framework 4.8.1 on; Windows itself has had it for longer.
            try { if (typeof(AutomationPeer).GetMethod("ProviderFromPeer", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(peer, new object[] { peer }) is IRawElementProviderSimple p) UiaRaiseNotificationEvent(p, 2, 3, text, "FrutigerAero"); } catch (Exception e) when (e is EntryPointNotFoundException || e is DllNotFoundException || e is TargetInvocationException || e is COMException) { }
        }
        /// <summary>The last words said that way; for the tests.</summary>
        public static string Told { get; private set; }
        [DllImport("UIAutomationCore.dll", CharSet = CharSet.Unicode)] static extern int UiaRaiseNotificationEvent(IRawElementProviderSimple from, int kind, int processing, [MarshalAs(UnmanagedType.BStr)] string text, [MarshalAs(UnmanagedType.BStr)] string id);

        static readonly DependencyProperty Level = typeof(AutomationProperties).GetField("HeadingLevelProperty")?.GetValue(null) as DependencyProperty; // .NET Framework 4.8.1, which Windows 11 has contained since version 22H2
        /// <summary>Marks a text as a heading, so that a screen reader can jump from one to the next: 1 for the page, 2 for its parts.</summary>
        public static readonly DependencyProperty HeadingProperty = DependencyProperty.RegisterAttached("Heading", typeof(int), typeof(Access), new PropertyMetadata(0, (o, e) => { if (Level != null) o.SetValue(Level, Enum.ToObject(Level.PropertyType, (int)e.NewValue)); }));
        public static int GetHeading(DependencyObject o) => (int)o.GetValue(HeadingProperty); public static void SetHeading(DependencyObject o, int v) => o.SetValue(HeadingProperty, v);

        // --- contrast themes ----------------------------------------------------------------------------------------------------
        /// <summary>Set by the tests and for pictures; otherwise Windows decides.</summary>
        public static bool? ForceContrast; public static bool Contrast => ForceContrast ?? Native.IsHighContrast();
        /// <summary>Under a contrast theme every colour of the theme becomes one the user chose in Windows. Only pairs that Windows promises to be readable are used.</summary>
        internal static void Apply(ResourceDictionary r)
        {
            r["PrimaryText"] = Brushes.White; r["Ink"] = Chrome.Ink.CloneCurrentValue(); /* a copy, because resources of a program are frozen */ if (!Contrast) return;
            Brush ground = SystemColors.WindowBrush, text = SystemColors.WindowTextBrush, mark = SystemColors.HighlightBrush, none = Brushes.Transparent; void All(Brush b, params string[] keys) { foreach (var k in keys) r[k] = b; }
            All(ground, "Panel", "Menu", "Field", "Btn", "BtnHot", "BtnDown", "Track", "ScrollTrack", "ScrollTrackH", "NavSel", "Wash", "Solid", "TaskPane", "Page", "Hover", "Header", "MenuBar", "CommandBar", "Desk", "Photo", "KeyFace");
            All(text, "Text", "TextSoft", "Heading", "HeadText", "CheckMark", "Warn", "Bad", "Good", "Line", "TaskLine", "BtnLine", "GreenLine", "Knob", "ScrollThumb", "ScrollThumbH"); All(mark, "Accent", "NavLine", "HoverLine", "Primary", "Green", "ScrollThumbHot", "ScrollThumbHHot"); All(none, "Inner", "Gloss", "GlossSoft");
            r["LinkText"] = r["LinkHot"] = SystemColors.HotTrackBrush; r["PrimaryLine"] = text; r["PrimaryText"] = SystemColors.HighlightTextBrush;
        }

        // --- text size ------------------------------------------------------------------------------------------------------------
        public static double? ForceText;
        /// <summary>Settings, Accessibility, Text size: 1 to 2.25. WPF does not follow it by itself.</summary>
        public static double TextScale { get { if (ForceText != null) return ForceText.Value; try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility")) return k?.GetValue("TextScaleFactor") is int n ? Math.Max(1, Math.Min(2.25, n / 100.0)) : 1; } catch (Exception e) when (e is System.Security.SecurityException || e is System.IO.IOException) { return 1; } } }
        /// <summary>Enlarges a part of a window by the text size of Windows.</summary>
        public static T Sized<T>(T e) where T : FrameworkElement { double k = TextScale; if (k > 1) e.LayoutTransform = new ScaleTransform(k, k); return e; }
        /// <summary>Makes room for the larger text, as far as the screen allows.</summary>
        public static void Grow(Window w) { double k = TextScale; if (k <= 1) return; var a = SystemParameters.WorkArea; if (!double.IsNaN(w.Width)) w.Width = Math.Min(a.Width - 20, w.Width * k); if (!double.IsNaN(w.Height)) w.Height = Math.Min(a.Height - 20, w.Height * k); }

        // --- keyboard ---------------------------------------------------------------------------------------------------------------
        /// <summary>F6 and Shift+F6 go from pane to pane, as in Windows itself.</summary>
        public static void Panes(Window w, params Func<UIElement>[] panes)
        {
            w.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != System.Windows.Input.Key.F6) return; var l = new List<UIElement>(); foreach (var p in panes) { var x = p(); if (x != null && x.IsVisible && x.IsEnabled) l.Add(x); } if (l.Count == 0) return; e.Handled = true; int at = l.FindIndex(x => x.IsKeyboardFocusWithin), step = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0 ? l.Count - 1 : 1;
                for (int i = 1; i <= l.Count; i++) { var x = l[(Math.Max(at, step == 1 ? -1 : 0) + i * step + l.Count) % l.Count]; if (x is ListBox b && b.SelectedItem != null && b.ItemContainerGenerator.ContainerFromItem(b.SelectedItem) is ListBoxItem item ? item.Focus() : x.Focusable ? x.Focus() : x.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First))) return; }
            };
        }
    }
}
