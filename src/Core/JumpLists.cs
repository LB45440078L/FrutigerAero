using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    /// <summary>One line of a jump list: a file, a folder, or something the program can do, such as opening a new window.</summary>
    public sealed class JumpItem { public string Title = "", Target = "", Args = "", Folder = ""; public bool IsFile; }
    /// <summary>A heading with its lines.</summary>
    public sealed class JumpGroup { public string Name = ""; public List<JumpItem> Items = new List<JumpItem>(); }

    /// <summary>
    /// What Windows keeps for the menu of a taskbar button. Recent and frequent files come through the documented interface. The tasks that a program has registered
    /// for itself are read from the small file Windows stores them in; nothing is ever written, and a file in an unexpected form gives an empty list.
    /// </summary>
    public static class JumpLists
    {
        [ComImport, Guid("3c594f9f-9f30-47a1-979a-c9e83d3d0a06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ILists { void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int GetList(int type, uint max, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("92CA9DCD-5622-4bba-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IArray { void GetCount(out uint n); [PreserveSig] int GetAt(uint i, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IItem { void N1(); void N2(); [PreserveSig] int GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int GetAttributes(uint mask, out uint a); }
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILink { [PreserveSig] int GetPath([MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr find, uint f); void N2(); void N3(); [PreserveSig] int GetDescription([MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void N5(); [PreserveSig] int GetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void N7(); [PreserveSig] int GetArguments([MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); }
        [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPersistStream { void GetClassID(out Guid g); [PreserveSig] int IsDirty(); [PreserveSig] int Load(System.Runtime.InteropServices.ComTypes.IStream s); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; } [StructLayout(LayoutKind.Sequential)] struct VARIANT { public ushort Type, a, b, c; public IntPtr A, B; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { void GetCount(out int n); void GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VARIANT v); }
        [DllImport("shlwapi.dll")] static extern System.Runtime.InteropServices.ComTypes.IStream SHCreateMemStream(byte[] b, uint n); [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v); [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder o, int n, IntPtr r);
        static readonly Guid LinkClass = new Guid("00021401-0000-0000-C000-000000000046"); const uint PathForm = 0x80058000; const int End = unchecked((int)0xBABFFBAB);

        /// <summary>The name under which Windows files the lists of a program: a check sum of its identity in capital letters.</summary>
        public static string Hash(string appId) { ulong h = ulong.MaxValue; foreach (var b in Encoding.Unicode.GetBytes(appId.ToUpperInvariant())) { h ^= b; for (int i = 0; i < 8; i++) h = (h & 1) != 0 ? h >> 1 ^ 0x92C64265D32139A4 : h >> 1; } return h.ToString("x"); }

        /// <summary>The files a program opened last, or, for File Explorer, the folders used most.</summary>
        public static List<JumpItem> Recent(string appId, int max, bool frequent = false)
        {
            var r = new List<JumpItem>(); if (string.IsNullOrEmpty(appId) || appId.Length > 128) return r; try
            {
                var l = (ILists)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("86bec222-30f2-47e0-9f25-60d11cd75c28"))); l.SetAppID(appId); var g = typeof(IArray).GUID; if (l.GetList(frequent ? 1 : 0, (uint)max, ref g, out var o) != 0) return r; var a = (IArray)o; a.GetCount(out var n);
                for (uint i = 0; i < n && r.Count < max; i++)
                {
                    var item = typeof(IItem).GUID; if (a.GetAt(i, ref item, out var x) == 0 && x is IItem s) { if (s.GetDisplayName(PathForm, out var path) == 0 && s.GetDisplayName(0, out var name) == 0 && !string.IsNullOrEmpty(path)) r.Add(new JumpItem { Title = name, Target = path, IsFile = true }); continue; }
                    var link = typeof(ILink).GUID; if (a.GetAt(i, ref link, out var y) == 0 && y is ILink k) { var j = Read(k); if (j != null) r.Add(j); }
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is ArgumentException || e is UnauthorizedAccessException) { }
            return r;
        }

        public static string TasksFile(string appId) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent\CustomDestinations", Hash(appId) + ".customDestinations-ms");
        /// <summary>What the program has put into its own list: groups of its own, and tasks (a group without a name).</summary>
        public static List<JumpGroup> Tasks(string appId) { if (string.IsNullOrEmpty(appId)) return new List<JumpGroup>(); try { var f = new FileInfo(TasksFile(appId)); if (!f.Exists || f.Length > 4 << 20) return new List<JumpGroup>(); using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var b = new byte[f.Length]; int n = s.Read(b, 0, b.Length); return n == b.Length ? Parse(b) : new List<JumpGroup>(); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new List<JumpGroup>(); } }
        public static List<JumpGroup> Parse(byte[] b)
        {
            var r = new List<JumpGroup>(); if (b == null || b.Length < 16 || BitConverter.ToInt32(b, 0) != 2) return r; int groups = BitConverter.ToInt32(b, 4), at = 12; if (groups < 0 || groups > 64) return r;
            try
            {
                for (int g = 0; g < groups; g++)
                {
                    int kind = Number(b, ref at); var x = new JumpGroup(); if (kind == 1) { at += 4; } // recent or frequent: they come through the interface
                    else { if (kind == 0) { int n = BitConverter.ToUInt16(b, at); at += 2; if (n > 512) return r; x.Name = Resolve(Encoding.Unicode.GetString(b, at, n * 2)); at += n * 2; } else if (kind != 2) return r; int count = Number(b, ref at); if (count < 0 || count > 200) return r; for (int i = 0; i < count; i++) { var j = Entry(b, ref at); if (j == null) { if (at < 0) return Add(r, x); continue; } x.Items.Add(j); } Add(r, x); }
                    if (Number(b, ref at) != End) return r;
                }
            }
            catch (Exception e) when (e is ArgumentException || e is IndexOutOfRangeException || e is COMException || e is InvalidCastException) { }
            return r;
        }
        static List<JumpGroup> Add(List<JumpGroup> r, JumpGroup g) { if (g.Items.Count > 0) r.Add(g); return r; }
        static int Number(byte[] b, ref int at) { int v = BitConverter.ToInt32(b, at); at += 4; return v; }
        /// <summary>One stored link. Null for something else than a link, or for a separator; "at" becomes -1 when the rest cannot be read.</summary>
        static JumpItem Entry(byte[] b, ref int at)
        {
            var g = new byte[16]; Array.Copy(b, at, g, 0, 16); at += 16; if (new Guid(g) != LinkClass) { at = -1; return null; } var rest = new byte[b.Length - at]; Array.Copy(b, at, rest, 0, rest.Length); var s = SHCreateMemStream(rest, (uint)rest.Length); var o = Activator.CreateInstance(Type.GetTypeFromCLSID(LinkClass)); var p = Marshal.AllocHGlobal(8);
            try { if (((IPersistStream)o).Load(s) != 0) { at = -1; return null; } Marshal.WriteInt64(p, 0); s.Seek(0, 1, p); at += (int)Marshal.ReadInt64(p); return Read((ILink)o); } finally { Marshal.FreeHGlobal(p); Marshal.FinalReleaseComObject(o); Marshal.ReleaseComObject(s); }
        }
        static JumpItem Read(ILink l)
        {
            string T(Func<StringBuilder, int, int> f) { var s = new StringBuilder(2048); return f(s, s.Capacity) == 0 ? s.ToString() : ""; } var j = new JumpItem { Target = T((s, n) => l.GetPath(s, n, IntPtr.Zero, 4)), Args = T(l.GetArguments), Folder = T(l.GetWorkingDirectory) }; if (j.Target.Length == 0) return null; // 4: as stored, with variables
            j.Target = Environment.ExpandEnvironmentVariables(j.Target); j.Folder = Environment.ExpandEnvironmentVariables(j.Folder); var k = new KEY { F = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), P = 2 }; if (l is IStore st && st.GetValue(ref k, out var v) == 0) try { if (v.Type == 31 && v.A != IntPtr.Zero) j.Title = Resolve(Marshal.PtrToStringUni(v.A)); } finally { PropVariantClear(ref v); }
            if (j.Title.Length == 0) j.Title = T(l.GetDescription); if (j.Title.Length == 0) j.Title = Path.GetFileNameWithoutExtension(j.Target); return j;
        }
        /// <summary>Some programs store the place of a text instead of the text.</summary>
        static string Resolve(string s) { if (string.IsNullOrEmpty(s) || s[0] != '@') return s ?? ""; var o = new StringBuilder(512); return SHLoadIndirectString(s, o, o.Capacity, IntPtr.Zero) == 0 ? o.ToString() : ""; }
    }

    /// <summary>
    /// The programs that stay on the Aero taskbar. Until the user pins or unpins something here, it follows the list of the Windows taskbar. From then on it has a
    /// list of its own, and the one of Windows is left as it was.
    /// </summary>
    [System.Runtime.Serialization.DataContract]
    public sealed class TaskbarPins
    {
        [System.Runtime.Serialization.DataMember] public List<string> Own; string _file;
        public static TaskbarPins Load(ProductPaths p) { var f = Path.Combine(p.Data, "taskbar.json"); var t = Json.Load<TaskbarPins>(f) ?? new TaskbarPins(); t._file = f; return t; }
        /// <summary>The identities in the order of the buttons.</summary>
        public List<string> Order(List<string> windows) => Own ?? windows;
        public bool Has(string id, List<string> windows) => Order(windows).Contains(id, StringComparer.OrdinalIgnoreCase);
        public void Set(string id, bool on, List<string> windows) { var l = new List<string>(Order(windows)); l.RemoveAll(x => x.Equals(id, StringComparison.OrdinalIgnoreCase)); if (on) l.Add(id); Own = l; Save(); }
        /// <summary>Moves a program to the place of another one.</summary>
        public void Move(string id, string to, List<string> windows) { var l = new List<string>(Order(windows)); int a = l.FindIndex(x => x.Equals(id, StringComparison.OrdinalIgnoreCase)), b = l.FindIndex(x => x.Equals(to, StringComparison.OrdinalIgnoreCase)); if (a < 0 || b < 0 || a == b) return; var x1 = l[a]; l.RemoveAt(a); l.Insert(b, x1); Own = l; Save(); }
        public void Follow() { Own = null; Save(); }
        void Save() { if (_file == null) return; Directory.CreateDirectory(Path.GetDirectoryName(_file)); Json.Save(_file, this); }
    }

    /// <summary>What the second display shows: the same choice as with Windows+P, through the documented call.</summary>
    public static class Projection
    {
        public enum Mode { Unknown = 0, This = 1, Same = 2, Extended = 4, Second = 8 }
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint paths, out uint modes); [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint paths, IntPtr p, ref uint modes, IntPtr m, out int topology); [DllImport("user32.dll")] static extern int SetDisplayConfig(uint paths, IntPtr p, uint modes, IntPtr m, uint f);
        public static Mode Now { get { if (GetDisplayConfigBufferSizes(4, out var p, out var m) != 0) return Mode.Unknown; IntPtr a = Marshal.AllocHGlobal((int)p * 72), b = Marshal.AllocHGlobal((int)m * 64); try { return QueryDisplayConfig(4, ref p, a, ref m, b, out var t) == 0 && Enum.IsDefined(typeof(Mode), t) ? (Mode)t : Mode.Unknown; } finally { Marshal.FreeHGlobal(a); Marshal.FreeHGlobal(b); } } }
        /// <summary>False when Windows has no arrangement for it, usually because there is no second display.</summary>
        public static bool Set(Mode m) => m != Mode.Unknown && SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, 0x80 | (uint)m) == 0;
    }
}
