using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FrutigerAero.Explorer
{
    /// <summary>One tab: the folder view of Windows with its command bar and navigation pane, inside our window.</summary>
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class FolderPane : HwndHost, IServiceProvider, IExplorerPaneVisibility, ICommDlgBrowser3, IExplorerBrowserEvents
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h); [DllImport("user32.dll")] static extern bool IsChild(IntPtr p, IntPtr h); [DllImport("user32.dll")] static extern IntPtr GetFocus(); [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
        [DllImport("shell32.dll")] static extern IntPtr ILClone(IntPtr p); [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        bool _sizing; IExplorerBrowser _browser; IntPtr _host; uint _cookie; Place _start; string _select;
        public Place Current { get; private set; }
        public event Action Navigated, SelectionChanged; public event Action<Place> Failed;
        /// <summary>The user chose a folder with Ctrl held down.</summary>
        public event Action<Place> NewTab;
        readonly List<Place> _back = new List<Place>(), _forward = new List<Place>(); bool _travel;
        public IReadOnlyList<Place> Back => _back; public IReadOnlyList<Place> Forward => _forward;

        public FolderPane(Place start, string select = null) { _start = start; _select = select; }
        protected override HandleRef BuildWindowCore(HandleRef parent)
        {
            _host = CreateWindowExW(0, "static", "", 0x40000000 | 0x10000000 | 0x02000000, 0, 0, 10, 10, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Dispatcher.BeginInvoke(new Action(Begin), System.Windows.Threading.DispatcherPriority.Render); return new HandleRef(this, _host); // not during layout: the folder view handles messages while it loads
        }
        void Begin()
        {
            if (_host == IntPtr.Zero) return; GetClientRect(_host, out var r);
            _browser = (IExplorerBrowser)Activator.CreateInstance(Type.GetTypeFromCLSID(ShellApi.ExplorerBrowserId)); ((IObjectWithSite)_browser).SetSite(this); _browser.SetOptions(0x02 | 0x10); // with frames, never as a separate window
            _browser.SetPropertyBag("FrutigerAero.Explorer"); var fs = new FOLDERSETTINGS { ViewMode = -1 }; Marshal.ThrowExceptionForHR(_browser.Initialize(_host, ref r, ref fs)); _browser.Advise(this, out _cookie);
            if (_start != null) Go(_start);
        }
        protected override void DestroyWindowCore(HandleRef h) { if (_browser != null) { _browser.Unadvise(_cookie); ((IObjectWithSite)_browser).SetSite(null); _browser.Destroy(); Marshal.FinalReleaseComObject(_browser); _browser = null; } _host = IntPtr.Zero; DestroyWindow(h.Handle); }
        protected override void OnWindowPositionChanged(Rect r)
        {
            base.OnWindowPositionChanged(r); if (_sizing) return; _sizing = true; Dispatcher.BeginInvoke(new Action(() => { _sizing = false; if (_browser != null && GetClientRect(_host, out var c)) _browser.SetRect(IntPtr.Zero, c); }), System.Windows.Threading.DispatcherPriority.Render);
        }

        public void Go(Place p) { if (p == null) return; if (_browser == null) { _start = p; return; } int hr = _browser.BrowseToObject(p.Item, 0); if (hr < 0) Failed?.Invoke(p); }
        public void GoBack() { if (_back.Count > 0) Travel(_back, _forward); }
        public void GoForward() { if (_forward.Count > 0) Travel(_forward, _back); }
        void Travel(List<Place> from, List<Place> to) { var p = from[from.Count - 1]; from.RemoveAt(from.Count - 1); if (Current != null) to.Add(Current); _travel = true; Go(p); }
        public void GoUp() { var p = Current?.Parent; if (p != null) { _select = Current.Id; Go(p); } }

        T View<T>() where T : class { if (_browser == null) return null; var g = typeof(T).GUID; return _browser.GetCurrentView(ref g, out var o) == 0 ? o as T : null; }
        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellView
        {
            [PreserveSig] int GetWindow(out IntPtr h); [PreserveSig] int ContextSensitiveHelp(bool b); [PreserveSig] int TranslateAccelerator(IntPtr m); [PreserveSig] int EnableModeless(bool b); [PreserveSig] int UIActivate(uint s); [PreserveSig] int Refresh();
            [PreserveSig] int CreateViewWindow(IntPtr a, IntPtr b, IntPtr c, IntPtr d, out IntPtr h); [PreserveSig] int DestroyViewWindow(); [PreserveSig] int GetCurrentInfo(out FOLDERSETTINGS f); [PreserveSig] int AddPropertySheetPages(uint a, IntPtr b, IntPtr c); [PreserveSig] int SaveViewState(); [PreserveSig] int SelectItem(IntPtr pidl, uint f);
        }
        public void Reload() => View<IShellView>()?.Refresh();
        public void FocusView() => View<IShellView>()?.UIActivate(2);
        public int Count { get { var v = View<IFolderView>(); return v != null && v.ItemCount(2, out var n) == 0 ? n : 0; } }
        public List<Place> Selection(int max)
        {
            var l = new List<Place>(); var v = View<IFolderView>(); var g = typeof(IItems).GUID; if (v == null || v.Items(1, ref g, out var o) != 0 || !(o is IItems a) || a.GetCount(out var n) != 0) return l;
            for (uint i = 0; i < n && l.Count < max; i++) if (a.GetItemAt(i, out var it) == 0) l.Add(new Place(it)); return l;
        }
        public int SelectedCount { get { var v = View<IFolderView>(); return v != null && v.ItemCount(1, out var n) == 0 ? n : 0; } }

        /// <summary>Gives keys such as F2, Delete and Ctrl+C to the folder view. Returns true when it used the key.</summary>
        public bool Key(ref System.Windows.Interop.MSG m)
        {
            if (_browser == null || !HasInput) return false; var x = new MSG { Hwnd = m.hwnd, Message = m.message, W = m.wParam, L = m.lParam, Time = (uint)m.time, X = m.pt_x, Y = m.pt_y }; return ((IInputObject)_browser).TranslateAcceleratorIO(ref x) == 0;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, ref TVITEM l); delegate bool EnumProc(IntPtr h, IntPtr p); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc e, IntPtr p);
        [StructLayout(LayoutKind.Sequential)] struct TVITEM { public uint Mask; public IntPtr Item; public uint State, StateMask; public IntPtr Text; public int Max, Image, Selected, Children; public IntPtr Param; }
        /// <summary>Windows marks "Gallery" in the navigation pane when the open folder is not listed there. This takes such a wrong mark away.</summary>
        public void KeepMark(ICollection<string> names)
        {
            var tree = IntPtr.Zero; EnumChildWindows(_host, (h, p) => { if (Native.ClassOf(h) == "SysTreeView32") { tree = h; return false; } return true; }, IntPtr.Zero); if (tree == IntPtr.Zero) return; var at = SendMessageW(tree, 0x110A, new IntPtr(9), IntPtr.Zero); if (at == IntPtr.Zero) return; // TVM_GETNEXTITEM, TVGN_CARET
            var b = Marshal.AllocHGlobal(600); try { Marshal.WriteInt16(b, 0); var i = new TVITEM { Mask = 1, Item = at, Text = b, Max = 299 }; if (SendMessageW(tree, 0x113E, IntPtr.Zero, ref i) != IntPtr.Zero && !names.Contains(Marshal.PtrToStringUni(i.Text) ?? "")) SendMessageW(tree, 0x110B, new IntPtr(9), IntPtr.Zero); } finally { Marshal.FreeHGlobal(b); }
        }
        public bool HasInput { get { var f = GetFocus(); return f != IntPtr.Zero && IsChild(_host, f); } }

        // ---- what the folder view asks us ----
        int IServiceProvider.QueryService(ref Guid s, ref Guid iid, out IntPtr p)
        {
            p = IntPtr.Zero; if (iid == typeof(IExplorerPaneVisibility).GUID) p = Marshal.GetComInterfaceForObject(this, typeof(IExplorerPaneVisibility));
            else if (iid == typeof(ICommDlgBrowser3).GUID || iid == new Guid("000214F1-0000-0000-C000-000000000046") || iid == new Guid("10339516-2894-11d2-9039-00C04F8EEB3E")) p = Marshal.GetComInterfaceForObject(this, typeof(ICommDlgBrowser3)); // the two older versions are its first methods
            return p == IntPtr.Zero ? unchecked((int)0x80004002) : 0;
        }
        static readonly Guid Status = new Guid("65fe56ce-5cfe-4bc4-ad8a-7ae3fe7e8f7c"), Details = new Guid("43abf98b-89b8-472d-b9ce-e69b8229f019"), Preview = new Guid("893c63d1-45c8-4d17-be19-223be71be365"), Ribbon = new Guid("d27524a8-c9f2-4834-a106-df8889fd4f37");
        int IExplorerPaneVisibility.GetPaneState(ref Guid pane, out uint state) { state = pane == Status || pane == Details || pane == Ribbon ? 0x10002u : pane == Preview ? 2u : 1u; return 0; } // our own details pane takes the place of the first two
        int ICommDlgBrowser3.OnDefaultCommand(object view)
        {
            var s = Selection(2); if (s.Count != 1 || !s[0].Folder || s[0].File != null && System.IO.File.Exists(s[0].File)) return 1; // files, archives and several items: Windows opens them
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0) NewTab?.Invoke(s[0]); else Dispatcher.BeginInvoke(new Action(() => Go(s[0]))); return 0;
        }
        int ICommDlgBrowser3.OnStateChange(object view, uint change) { if (change == 2) SelectionChanged?.Invoke(); return 0; }
        int ICommDlgBrowser3.IncludeObject(object view, IntPtr pidl) => 0;
        int ICommDlgBrowser3.Notify(object view, uint type) => 1;
        int ICommDlgBrowser3.GetDefaultMenuText(object view, IntPtr text, int n) => 1;
        int ICommDlgBrowser3.GetViewFlags(out uint f) { f = 0; return 0; }
        int ICommDlgBrowser3.OnColumnClicked(object view, int c) => 1;
        int ICommDlgBrowser3.GetCurrentFilter(IntPtr text, int n) => unchecked((int)0x80004001);
        int ICommDlgBrowser3.OnPreViewCreated(object view) => 0;
        int IExplorerBrowserEvents.OnNavigationPending(IntPtr pidl) => 0;
        int IExplorerBrowserEvents.OnViewCreated(object view) => 0;
        int IExplorerBrowserEvents.OnNavigationFailed(IntPtr pidl) { _travel = false; var p = Place.From(pidl); Dispatcher.BeginInvoke(new Action(() => Failed?.Invoke(p))); return 0; }
        int IExplorerBrowserEvents.OnNavigationComplete(IntPtr pidl)
        {
            var p = Place.From(pidl); if (p == null) return 0; if (Current != null && !_travel && Current.Id != p.Id) { _back.Add(Current); if (_back.Count > 60) _back.RemoveAt(0); _forward.Clear(); } _travel = false; Current = p;
            Dispatcher.BeginInvoke(new Action(() => { Navigated?.Invoke(); if (_select != null) { var s = Place.From(_select); _select = null; Select(s); } })); return 0;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetIDListFromObject([MarshalAs(UnmanagedType.IUnknown)] object o, out IntPtr pidl); [DllImport("shell32.dll")] static extern IntPtr ILFindLastID(IntPtr p);
        void Select(Place p) { if (p == null || SHGetIDListFromObject(p.Item, out var id) != 0) return; try { View<IShellView>()?.SelectItem(ILFindLastID(id), 1 | 4 | 8 | 16); } finally { CoTaskMemFree(id); } } // select, deselect others, make visible, focus
    }
}
