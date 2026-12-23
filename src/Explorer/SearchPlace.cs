using System;
using System.Runtime.InteropServices;

namespace FrutigerAero.Explorer
{
    /// <summary>Builds a search as a place that the folder view can show: names that contain a text, in one folder and below it.</summary>
    static class SearchPlace
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; }
        [ComImport, Guid("a0ffbc28-5482-4366-be27-3e81e78e06c2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISearchFolderItemFactory
        {
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string n); [PreserveSig] int SetFolderTypeID(ref Guid t); [PreserveSig] int SetFolderLogicalViewMode(int m); [PreserveSig] int SetIconSize(int s); [PreserveSig] int SetVisibleColumns(uint n, IntPtr k); [PreserveSig] int SetSortColumns(uint n, IntPtr k); [PreserveSig] int SetGroupColumn(ref KEY k); [PreserveSig] int SetStacks(uint n, IntPtr k);
            [PreserveSig] int SetScope(IItems items); [PreserveSig] int SetCondition(ICondition c); [PreserveSig] int GetShellItem(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object item);
        }
        [ComImport, Guid("71D222E1-432F-429e-8C13-B6DAFDE5077A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IConditionFactory2
        {
            void MakeNot(); void MakeAndOr(); void MakeLeaf(); void Resolve(); void CreateTrueFalse(); void CreateNegation(); void CreateCompoundFromObjectArray(); void CreateCompoundFromArray();
            [PreserveSig] int CreateStringLeaf(ref KEY k, int operation, [MarshalAs(UnmanagedType.LPWStr)] string value, [MarshalAs(UnmanagedType.LPWStr)] string locale, uint options, ref Guid iid, out ICondition c);
        }
        [ComImport, Guid("0FC988D4-C935-4b97-A973-46282EA175C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICondition { }
        [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromShellItem([MarshalAs(UnmanagedType.IUnknown)] object item, ref Guid iid, out IItems items);
        static object New(string id) => Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));

        public static Place Create(string text, Place where)
        {
            try
            {
                var condition = typeof(ICondition).GUID; var name = new KEY { F = new Guid("41CF5AE0-F75A-4806-BD87-59C7D9248EB9"), P = 100 }; bool wild = text.IndexOfAny(new[] { '*', '?' }) >= 0; // *.txt works too
                if (((IConditionFactory2)New("E03E85B0-7BE3-4000-BA98-6C13DE9FA486")).CreateStringLeaf(ref name, wild ? 11 : 9, text, null, 0, ref condition, out var c) != 0) return null;
                var items = typeof(IItems).GUID; if (SHCreateShellItemArrayFromShellItem(where.Item, ref items, out var scope) != 0) return null;
                var f = (ISearchFolderItemFactory)New("14010e02-bbbd-41f0-88e3-eda371216584"); f.SetDisplayName("Search in " + where.Name); if (f.SetScope(scope) != 0 || f.SetCondition(c) != 0) return null; var item = ShellApi.ShellItem; return f.GetShellItem(ref item, out var o) == 0 ? new Place((IItem)o) : null;
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException) { return null; }
        }
    }
}
