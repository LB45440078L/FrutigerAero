using System;
using System.Runtime.InteropServices;

namespace FrutigerAero.Explorer
{
    // The documented shell interfaces that put the real Windows folder view into a window of our own.
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct FOLDERSETTINGS { public int ViewMode; public uint Flags; }

    [ComImport, Guid("dfd3b6b5-c10c-4be9-85f6-a66969f402f6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExplorerBrowser
    {
        [PreserveSig] int Initialize(IntPtr parent, ref RECT r, ref FOLDERSETTINGS fs);
        [PreserveSig] int Destroy();
        [PreserveSig] int SetRect(IntPtr defer, RECT r);
        [PreserveSig] int SetPropertyBag([MarshalAs(UnmanagedType.LPWStr)] string name);
        [PreserveSig] int SetEmptyText([MarshalAs(UnmanagedType.LPWStr)] string text);
        [PreserveSig] int SetFolderSettings(ref FOLDERSETTINGS fs);
        [PreserveSig] int Advise(IExplorerBrowserEvents e, out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetOptions(uint o);
        [PreserveSig] int GetOptions(out uint o);
        [PreserveSig] int BrowseToIDList(IntPtr pidl, uint flags);
        [PreserveSig] int BrowseToObject([MarshalAs(UnmanagedType.IUnknown)] object o, uint flags);
        [PreserveSig] int FillFromObject([MarshalAs(UnmanagedType.IUnknown)] object o, uint flags);
        [PreserveSig] int RemoveAll();
        [PreserveSig] int GetCurrentView(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object v);
    }
    [ComImport, Guid("361bbdc7-e6ee-4e13-be58-58e2240c810f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExplorerBrowserEvents
    {
        [PreserveSig] int OnNavigationPending(IntPtr pidl); [PreserveSig] int OnViewCreated([MarshalAs(UnmanagedType.IUnknown)] object view);
        [PreserveSig] int OnNavigationComplete(IntPtr pidl); [PreserveSig] int OnNavigationFailed(IntPtr pidl);
    }
    [ComImport, Guid("FC4801A3-2BA9-11CF-A229-00AA003D7352"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IObjectWithSite { [PreserveSig] int SetSite([MarshalAs(UnmanagedType.IUnknown)] object s); [PreserveSig] int GetSite(ref Guid iid, out IntPtr p); }
    [ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IServiceProvider { [PreserveSig] int QueryService(ref Guid service, ref Guid iid, out IntPtr p); }
    [ComImport, Guid("e07010ec-bc17-44c0-97b0-46c7c95b9edc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExplorerPaneVisibility { [PreserveSig] int GetPaneState(ref Guid pane, out uint state); }
    [ComImport, Guid("68284faa-6a48-11d0-8c78-00c04fd918b4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInputObject { [PreserveSig] int UIActivateIO(bool on, ref MSG m); [PreserveSig] int HasFocusIO(); [PreserveSig] int TranslateAcceleratorIO(ref MSG m); }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr Hwnd; public int Message; public IntPtr W, L; public uint Time; public int X, Y; }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IItem
    {
        [PreserveSig] int BindToHandler(IntPtr bc, ref Guid handler, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int GetParent(out IItem p);
        [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int GetAttributes(uint mask, out uint a);
        [PreserveSig] int Compare(IItem other, uint hint, out int order);
    }
    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IItems
    {
        [PreserveSig] int BindToHandler(IntPtr bc, ref Guid handler, ref Guid iid, out IntPtr p); [PreserveSig] int GetPropertyStore(int f, ref Guid iid, out IntPtr p); [PreserveSig] int GetPropertyDescriptionList(IntPtr k, ref Guid iid, out IntPtr p); [PreserveSig] int GetAttributes(int f, uint mask, out uint a);
        [PreserveSig] int GetCount(out uint n); [PreserveSig] int GetItemAt(uint i, out IItem item);
    }
    [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IEnumItems { [PreserveSig] int Next(uint n, out IItem item, out uint got); }
    [ComImport, Guid("cde725b0-ccc9-4519-917e-325d72fab4ce"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFolderView
    {
        [PreserveSig] int GetCurrentViewMode(out uint m); [PreserveSig] int SetCurrentViewMode(uint m); [PreserveSig] int GetFolder(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int Item(int i, out IntPtr pidl); [PreserveSig] int ItemCount(uint f, out int n); [PreserveSig] int Items(uint f, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int GetSelectionMarkedItem(out int i); [PreserveSig] int GetFocusedItem(out int i); [PreserveSig] int GetItemPosition(IntPtr pidl, out long p); [PreserveSig] int GetSpacing(out long p); [PreserveSig] int GetDefaultSpacing(out long p); [PreserveSig] int GetAutoArrange(); [PreserveSig] int SelectItem(int i, uint f);
    }
    [ComImport, Guid("c8ad25a1-3294-41ee-8165-71174bd01c57"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICommDlgBrowser3
    {
        [PreserveSig] int OnDefaultCommand([MarshalAs(UnmanagedType.IUnknown)] object view); [PreserveSig] int OnStateChange([MarshalAs(UnmanagedType.IUnknown)] object view, uint change); [PreserveSig] int IncludeObject([MarshalAs(UnmanagedType.IUnknown)] object view, IntPtr pidl);
        [PreserveSig] int Notify([MarshalAs(UnmanagedType.IUnknown)] object view, uint type); [PreserveSig] int GetDefaultMenuText([MarshalAs(UnmanagedType.IUnknown)] object view, IntPtr text, int n); [PreserveSig] int GetViewFlags(out uint f);
        [PreserveSig] int OnColumnClicked([MarshalAs(UnmanagedType.IUnknown)] object view, int column); [PreserveSig] int GetCurrentFilter(IntPtr text, int n); [PreserveSig] int OnPreViewCreated([MarshalAs(UnmanagedType.IUnknown)] object view);
    }

    /// <summary>One place or file as the shell knows it. Works for real folders and for This PC, Network and the like.</summary>
    public sealed class Place
    {
        public readonly IItem Item; public readonly string Id, Name, File; public readonly bool Folder;
        public Place(IItem i) { Item = i; Id = Text(0x80028000) ?? ""; Name = Text(0) ?? ""; File = Text(0x80058000); Folder = i.GetAttributes(0x20000000, out var a) >= 0 && (a & 0x20000000) != 0; }
        string Text(uint k) => Item.GetDisplayName(k, out var s) == 0 ? s : null;
        public string Address => File ?? Name;
        public Place Parent => Item.GetParent(out var p) == 0 && p != null ? new Place(p) : null;
        public static Place From(string id) { var g = ShellApi.ShellItem; return ShellApi.SHCreateItemFromParsingName(id, IntPtr.Zero, ref g, out var o) == 0 ? new Place((IItem)o) : null; }
        public static Place From(IntPtr pidl) { var g = ShellApi.ShellItem; return ShellApi.SHCreateItemFromIDList(pidl, ref g, out var o) == 0 ? new Place((IItem)o) : null; }
        /// <summary>The folders inside, up to a limit, for the little arrows of the address bar.</summary>
        public System.Collections.Generic.List<Place> Folders(int max)
        {
            var l = new System.Collections.Generic.List<Place>(); var h = new Guid("94f60519-2850-4924-aa5a-d15e84868039"); var g = typeof(IEnumItems).GUID; if (Item.BindToHandler(IntPtr.Zero, ref h, ref g, out var o) != 0 || !(o is IEnumItems e)) return l;
            while (l.Count < max && e.Next(1, out var i, out var n) == 0 && n == 1) { if (i.GetAttributes(0x20000000 | 0x00400000, out var a) >= 0 && (a & 0x20000000) != 0 && (a & 0x00400000) == 0) l.Add(new Place(i)); } // folders, but not archives
            return l;
        }
    }

    public static class ShellApi
    {
        public static readonly Guid ExplorerBrowserId = new Guid("71f96385-ddd6-48d3-a0c1-ae06e8b055fb");
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)] public static extern int SHCreateItemFromParsingName(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("shell32.dll")] public static extern int SHCreateItemFromIDList(IntPtr pidl, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SetCurrentProcessExplicitAppUserModelID(string id);
        public static readonly Guid ShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
    }
}
