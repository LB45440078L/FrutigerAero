using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace FrutigerAero
{
    /// <summary>Playback devices, their loudness, and the loudness of every program that is playing (Core Audio).</summary>
    public static class Sound
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out ICollection c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; } [StructLayout(LayoutKind.Sequential)] struct VARIANT { public ushort Type, a, b, c; public IntPtr A, B; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { void GetCount(out int n); void GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VARIANT v); }
        [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface INotify { [PreserveSig] int OnNotify(IntPtr data); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEndpointVolume { [PreserveSig] int RegisterControlChangeNotify(INotify n); [PreserveSig] int UnregisterControlChangeNotify(INotify n); void N3(); void N4(); [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr c); void N6(); [PreserveSig] int GetMasterVolumeLevelScalar(out float v); void N8(); void N9(); void N10(); void N11(); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMeter { [PreserveSig] int GetPeakValue(out float p); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IManager { void N1(); void N2(); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out ISession s); }
        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISession { [PreserveSig] int GetState(out int s); [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n); void N3(); void N4(); void N5(); void N6(); void N7(); void N8(); void N9(); void N10(); void N11(); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession(); }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { [PreserveSig] int SetMasterVolume(float v, IntPtr c); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr c); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
        /// <summary>Not documented by Microsoft, but unchanged since Windows 7 and used by many programs: the only way to choose the playback device. Used only when the user picks one.</summary>
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPolicy { void N1(); void N2(); void N3(); void N4(); void N5(); void N6(); void N7(); void N8(); void N9(); void N10(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v);

        public sealed class Device { public string Id, Name; public bool Default; }
        /// <summary>One line of the mixer. A program may have several streams, which are changed together.</summary>
        public sealed class Program { public string Name, File; public uint Pid; public bool System; internal readonly List<object> Streams = new List<object>(); public int Volume { get { ((IVolume)Streams[0]).GetMasterVolume(out var v); return (int)Math.Round(v * 100); } set { foreach (IVolume s in Streams) s.SetMasterVolume(Math.Max(0, Math.Min(100, value)) / 100f, IntPtr.Zero); } } public bool Mute { get { ((IVolume)Streams[0]).GetMute(out var m); return m; } set { foreach (IVolume s in Streams) s.SetMute(value, IntPtr.Zero); } } public float Peak { get { float p = 0; foreach (IMeter s in Streams) if (s.GetPeakValue(out var x) == 0) p = Math.Max(p, x); return p; } } }

        static T Try<T>(Func<T> f, T otherwise) { try { return f(); } catch (Exception e) when (e is COMException || e is InvalidCastException || e is UnauthorizedAccessException || e is TypeLoadException) { return otherwise; } }
        static IEnumerator All() => (IEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        static IDevice Output() => All().GetDefaultAudioEndpoint(0, 1, out var d) == 0 ? d : null;
        static T Get<T>(IDevice d) where T : class { if (d == null) return null; var g = typeof(T).GUID; return d.Activate(ref g, 23, IntPtr.Zero, out var o) == 0 ? (T)o : null; }
        static string Name(IDevice d) { if (d.OpenPropertyStore(0, out var s) != 0) return "Audio device"; var k = new KEY { F = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), P = 14 }; if (s.GetValue(ref k, out var v) != 0) return "Audio device"; try { return v.Type == 31 ? Marshal.PtrToStringUni(v.A) : "Audio device"; } finally { PropVariantClear(ref v); } }

        /// <summary>0 to 100, or -1 without a playback device.</summary>
        public static int Volume { get => Try(() => { var v = Get<IEndpointVolume>(Output()); return v != null && v.GetMasterVolumeLevelScalar(out var f) == 0 ? (int)Math.Round(f * 100) : -1; }, -1); set => Try(() => Get<IEndpointVolume>(Output())?.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, value)) / 100f, IntPtr.Zero), null); }
        public static bool Mute { get => Try(() => { var v = Get<IEndpointVolume>(Output()); return v != null && v.GetMute(out var m) == 0 && m; }, false); set => Try(() => Get<IEndpointVolume>(Output())?.SetMute(value, IntPtr.Zero), null); }
        /// <summary>Windows says when the volume of the playback device changes, so that nobody has to ask again and again. It says so on a thread of its own.</summary>
        public sealed class Listener : INotify, IDisposable
        {
            readonly Action _changed; IEndpointVolume _v; string _id; public Listener(Action changed) { _changed = changed; Follow(); }
            /// <summary>Goes over to another playback device when the user has chosen one. False when Windows says nothing here.</summary>
            public bool Follow() => Try(() => { var d = Output(); string id = null; d?.GetId(out id); if (id == _id) return _v != null; Leave(); _id = id; var v = Get<IEndpointVolume>(d); if (v == null || v.RegisterControlChangeNotify(this) != 0) return false; _v = v; return true; }, false);
            int INotify.OnNotify(IntPtr data) { _changed(); return 0; }
            void Leave() { var v = _v; _v = null; if (v != null) Try(() => v.UnregisterControlChangeNotify(this), 0); }
            public void Dispose() => Leave();
        }
        /// <summary>How loud it is right now, 0 to 1.</summary>
        public static Func<float> Meter() { var m = Try(() => Get<IMeter>(Output()), null); return () => m != null && Try(() => m.GetPeakValue(out var p) == 0 ? p : 0, 0) is float f ? f : 0; }
        public static List<Device> Devices() => Try(() => { var r = new List<Device>(); string now = null; Output()?.GetId(out now); if (All().EnumAudioEndpoints(0, 1, out var c) != 0) return r; c.GetCount(out var n); for (uint i = 0; i < n; i++) if (c.Item(i, out var d) == 0 && d.GetId(out var id) == 0) r.Add(new Device { Id = id, Name = Name(d), Default = id == now }); return r; }, new List<Device>());
        public static bool Use(Device d) => Try(() => { var p = (IPolicy)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"))); return new[] { 0, 1, 2 }.All(r => p.SetDefaultEndpoint(d.Id, r) == 0); }, false);
        public static List<Program> Programs() => Try(() =>
        {
            var l = new List<Program>(); var m = Get<IManager>(Output()); if (m == null || m.GetSessionEnumerator(out var e) != 0) return l; e.GetCount(out var n);
            for (int i = 0; i < n; i++)
            {
                if (e.GetSession(i, out var s) != 0 || s.GetState(out var state) != 0 || state == 2) continue; bool sys = s.IsSystemSoundsSession() == 0; s.GetProcessId(out var pid); s.GetDisplayName(out var name); string file = null; if (!sys) try { using (var p = Process.GetProcessById((int)pid)) { file = p.MainModule.FileName; if (string.IsNullOrEmpty(name) || name[0] == '@') name = FileVersionInfo.GetVersionInfo(file).FileDescription; if (string.IsNullOrWhiteSpace(name)) name = p.ProcessName; } } catch (Exception x) when (x is ArgumentException || x is InvalidOperationException || x is System.ComponentModel.Win32Exception || x is System.IO.IOException) { if (file == null && state != 1) continue; if (string.IsNullOrWhiteSpace(name)) name = "Program " + pid; }
                if (sys) name = "System Sounds"; var had = l.FirstOrDefault(x => x.System == sys && (sys || x.File != null && x.File == file || x.Pid == pid)); if (had == null) l.Add(had = new Program { Name = name.Trim(), File = file, Pid = pid, System = sys }); had.Streams.Add(s);
            }
            return l.OrderByDescending(x => x.System).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }, new List<Program>());
    }
}
