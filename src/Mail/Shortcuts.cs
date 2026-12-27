using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    /// <summary>All keys on one page. F1 opens it.</summary>
    static class Shortcuts
    {
        static readonly string[,] Read = { { "F6, Shift+F6", "Next or previous part of the window" }, { "Alt", "The menus" }, { "Ctrl+N", "New message" }, { "Ctrl+R, Ctrl+Shift+R", "Reply, reply to all" }, { "Ctrl+F", "Forward" }, { "Enter", "Open the message in its own window" }, { "Del, Shift+Del", "Delete, delete for good" }, { "Ctrl+Q, Ctrl+U", "Mark as read, as unread" }, { "Ctrl+G", "Set or remove the flag" }, { "Ctrl+E, F3", "Search in this folder" }, { "F5", "Send and receive" }, { "Ctrl+Plus, Ctrl+Minus, Ctrl+0", "Larger, smaller, normal text" }, { "Shift+F10", "Everything that can be done with the selection" }, { "Ctrl+S, Ctrl+P", "Save the message, print it" } };
        static readonly string[,] Write = { { "Ctrl+Enter", "Send" }, { "Ctrl+S", "Save the draft" }, { "F6, Shift+F6", "Between the address lines and the text" }, { "Ctrl+B, Ctrl+I, Ctrl+U", "Bold, italic, underlined" }, { "Ctrl+Shift+L, Ctrl+Shift+N", "Bulleted list, numbered list" }, { "Ctrl+T, Ctrl+Shift+T", "Indent more, less" }, { "Ctrl+L, Ctrl+E, Ctrl+R", "Align left, centre, right" }, { "Ctrl+K", "Insert a link" }, { "Ctrl+Space", "Remove the formatting" }, { "Ctrl+Shift+V", "Paste as text" }, { "Shift+F10", "Spelling suggestions" }, { "Alt+O", "Fonts, sizes and colours in the Format menu" }, { "Esc", "Close" } };
        public static void Show(Window owner, Hub h, bool write)
        {
            var w = new GlassWindow { Title = "Keyboard Shortcuts", Width = 520, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = owner.Icon }; w.SetLook(h.C.Settings); Access.Grow(w); var all = write ? Write : Read; var l = new ListBox { BorderThickness = new Thickness(0) }; l.SetResourceReference(Control.BackgroundProperty, "Page"); l.SetResourceReference(Control.ForegroundProperty, "Text"); AutomationProperties.SetName(l, "Keyboard shortcuts");
            for (int i = 0; i < all.GetLength(0); i++) { var k = Parts.Text(all[i, 0], null, 0, FontWeights.SemiBold); k.Width = 210; var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 3, 6, 3), Children = { k, Parts.Text(all[i, 1]) } }; var item = new ListBoxItem { Content = row }; AutomationProperties.SetName(item, all[i, 0] + ": " + all[i, 1]); l.Items.Add(item); }
            var ok = Parts.Button("Close", w.Close, true); ok.IsCancel = ok.IsDefault = true; ok.MinWidth = 90; ok.HorizontalAlignment = HorizontalAlignment.Right; var foot = AeroProgram.StatusBar(Access.Sized(ok)); foot.Padding = new Thickness(12, 9, 14, 9); Access.Sized(l); l.MaxHeight = SystemParameters.WorkArea.Height / Access.TextScale - 160; var root = new DockPanel(); DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot); root.Children.Add(l); w.Content = root; w.Loaded += (s, e) => { l.SelectedIndex = 0; ((ListBoxItem)l.Items[0]).Focus(); }; w.ShowDialog();
        }
    }
}
