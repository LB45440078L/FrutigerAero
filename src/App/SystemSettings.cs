using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace FrutigerAero.App
{
    // Ordinary Windows settings, read and changed through documented calls. They belong to the user, not to the theme:
    // nothing here is changed by applying a look, and restoring the original look does not touch them.

    static class Display
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Orientation, FixedOutput; public short Color, Duplex, YRes, TT, Collate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short LogPixels; public int Bpp, Width, Height, Flags, Hz, I1, I2, I3, I4, I5, I6, I7, I8; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, ref DEVMODE m); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, ref DEVMODE m, IntPtr h, uint f, IntPtr p);
        static DEVMODE New() => new DEVMODE { Size = (short)Marshal.SizeOf(typeof(DEVMODE)) };
        public struct Mode { public int W, H, Hz; public override string ToString() => W + " \u00d7 " + H; }
        public static Mode Now() { var m = New(); EnumDisplaySettingsW(null, -1, ref m); return new Mode { W = m.Width, H = m.Height, Hz = m.Hz }; }
        public static List<Mode> Modes()
        {
            var l = new HashSet<Mode>(); var n = New(); EnumDisplaySettingsW(null, -1, ref n); for (int i = 0; ; i++) { var m = New(); if (!EnumDisplaySettingsW(null, i, ref m)) break; if (m.Bpp == n.Bpp && m.Width >= 1024 && m.Height >= 720 && m.Orientation == n.Orientation) l.Add(new Mode { W = m.Width, H = m.Height, Hz = m.Hz }); }
            return l.OrderByDescending(x => (long)x.W * x.H).ThenByDescending(x => x.Hz).ToList();
        }
        /// <summary>Tries a mode without storing it, so that signing out or a restart always brings the old one back.</summary>
        public static bool Try(Mode w) => Set(w, 0); public static bool Keep(Mode w) => Set(w, 1);
        static bool Set(Mode w, uint flags) { var m = New(); if (!EnumDisplaySettingsW(null, -1, ref m)) return false; m.Width = w.W; m.Height = w.H; m.Hz = w.Hz; m.Fields = 0x80000 | 0x100000 | 0x400000; return ChangeDisplaySettingsExW(null, ref m, IntPtr.Zero, 2, IntPtr.Zero) == 0 && ChangeDisplaySettingsExW(null, ref m, IntPtr.Zero, flags, IntPtr.Zero) == 0; }

        /// <summary>Brightness of a built-in screen, or -1 when it cannot be set from here.</summary>
        public static int Brightness() { try { using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (var o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]); } catch (System.Management.ManagementException) { } catch (COMException) { } return -1; }
        public static void Brightness(int v) { try { using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)Math.Max(0, Math.Min(100, v)) }); } catch (System.Management.ManagementException) { } catch (COMException) { } }
    }

    static class Audio
    {
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out ICollection c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICollection { [PreserveSig] int GetCount(out uint n); [PreserveSig] int Item(uint i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; } [StructLayout(LayoutKind.Sequential)] struct VARIANT { public short Type, R1, R2, R3; public IntPtr A, B; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { void GetCount(out int n); void GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VARIANT v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            void A(); void B(); void C(); void D(); [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr ctx); void E(); [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
            void F(); void G(); void H(); void I(); [PreserveSig] int SetMute(bool on, IntPtr ctx); [PreserveSig] int GetMute(out bool on);
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v);
        static IEnumerator All() => (IEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        static IVolume Output() { if (All().GetDefaultAudioEndpoint(0, 1, out var d) != 0) return null; var g = typeof(IVolume).GUID; return d.Activate(ref g, 23, IntPtr.Zero, out var o) == 0 ? (IVolume)o : null; }
        public static int Volume { get { var v = Output(); return v != null && v.GetMasterVolumeLevelScalar(out var f) == 0 ? (int)Math.Round(f * 100) : -1; } set { Output()?.SetMasterVolumeLevelScalar(value / 100f, IntPtr.Zero); } }
        public static bool Mute { get { var v = Output(); return v != null && v.GetMute(out var m) == 0 && m; } set { Output()?.SetMute(value, IntPtr.Zero); } }
        /// <summary>Names of the active devices, the one in use first. 0 plays sound, 1 records it.</summary>
        public static List<string> Devices(int flow)
        {
            var l = new List<string>(); var e = All(); if (e.GetDefaultAudioEndpoint(flow, 1, out var main) != 0) return l; main.GetId(out var id); l.Add(Name(main)); if (e.EnumAudioEndpoints(flow, 1, out var c) != 0) return l; c.GetCount(out var n);
            for (uint i = 0; i < n; i++) if (c.Item(i, out var d) == 0) { d.GetId(out var x); if (x != id) l.Add(Name(d)); } return l;
        }
        static string Name(IDevice d) { if (d.OpenPropertyStore(0, out var s) != 0) return "Audio device"; var k = new KEY { F = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), P = 14 }; if (s.GetValue(ref k, out var v) != 0) return "Audio device"; try { return v.Type == 31 ? Marshal.PtrToStringUni(v.A) : "Audio device"; } finally { PropVariantClear(ref v); } }
    }

    static class Power
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g); [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr r, ref Guid g); [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr r, IntPtr s, IntPtr sub, uint what, uint i, ref Guid b, ref uint n);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr r, ref Guid s, IntPtr sub, IntPtr set, StringBuilder b, ref uint n);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid set, out uint v); [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid set, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid set, uint v); [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr r, ref Guid s, ref Guid sub, ref Guid set, uint v); [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        public static readonly Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), ScreenOff = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e"), Sleeping = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), SleepAfter = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da"), Buttons = new Guid("4f971e89-eebd-4455-a8de-9e59040e7347"), Lid = new Guid("5ca83367-6e45-459f-a27b-476b1d01c936"), PowerButton = new Guid("7648efa3-dd9c-4e3e-b566-50f929386280");
        public static Guid Active() { if (PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return Guid.Empty; try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); } }
        public static bool Activate(Guid g) => PowerSetActiveScheme(IntPtr.Zero, ref g) == 0;
        public static List<KeyValuePair<Guid, string>> Plans() { var l = new List<KeyValuePair<Guid, string>>(); for (uint i = 0; ; i++) { var g = Guid.Empty; uint n = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref g, ref n) != 0) break; uint m = 512; var b = new StringBuilder(256); PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref m); l.Add(new KeyValuePair<Guid, string>(g, b.ToString())); } return l; }
        public static uint? Get(Guid sub, Guid set, bool plugged) { var s = Active(); uint v; return (plugged ? PowerReadACValueIndex(IntPtr.Zero, ref s, ref sub, ref set, out v) : PowerReadDCValueIndex(IntPtr.Zero, ref s, ref sub, ref set, out v)) == 0 ? v : (uint?)null; }
        public static bool Set(Guid sub, Guid set, bool plugged, uint v) { var s = Active(); return (plugged ? PowerWriteACValueIndex(IntPtr.Zero, ref s, ref sub, ref set, v) : PowerWriteDCValueIndex(IntPtr.Zero, ref s, ref sub, ref set, v)) == 0 && PowerSetActiveScheme(IntPtr.Zero, ref s) == 0; }
    }

    static class Input
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Read(uint a, uint p, out int v, uint f); [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Write(uint a, uint p, IntPtr v, uint f);
        [DllImport("user32.dll")] static extern bool SwapMouseButton(bool on); [DllImport("user32.dll")] static extern uint GetDoubleClickTime(); [DllImport("user32.dll")] static extern uint GetCaretBlinkTime(); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        static int Get(uint a) => Read(a, 0, out var v, 0) ? v : 0;
        public static int PointerSpeed { get => Get(0x70); set => Write(0x71, 0, new IntPtr(value), 3); }
        public static int WheelLines { get => Get(0x68); set => Write(0x69, (uint)value, IntPtr.Zero, 3); }
        public static int RepeatDelay { get => Get(0x16); set => Write(0x17, (uint)value, IntPtr.Zero, 3); }
        public static int RepeatSpeed { get => Get(0x0A); set => Write(0x0B, (uint)value, IntPtr.Zero, 3); }
        public static int DoubleClick { get => (int)GetDoubleClickTime(); set => Write(0x20, (uint)value, IntPtr.Zero, 3); }
        public static bool LeftHanded { get => GetSystemMetrics(23) != 0; set => Write(0x21, value ? 1u : 0u, IntPtr.Zero, 3); }
        public static bool SnapTo { get => Get(0x5F) != 0; set => Write(0x60, value ? 1u : 0u, IntPtr.Zero, 3); }
    }

    sealed class InstalledProgram
    {
        public string Name, Publisher, Version, Icon, Uninstall; public long Size; public DateTime? Date;
        public static List<InstalledProgram> All()
        {
            var l = new Dictionary<string, InstalledProgram>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var (root, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Registry64) })
                using (var b = RegistryKey.OpenBaseKey(root, view)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) if (k != null) foreach (var n in k.GetSubKeyNames()) using (var p = k.OpenSubKey(n))
                            {
                                var name = p?.GetValue("DisplayName") as string; var un = p?.GetValue("UninstallString") as string; if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(un) || Equals(p.GetValue("SystemComponent"), 1) || p.GetValue("ParentKeyName") != null) continue;
                                var x = new InstalledProgram { Name = name.Trim(), Publisher = p.GetValue("Publisher") as string, Version = p.GetValue("DisplayVersion") as string, Icon = p.GetValue("DisplayIcon") as string, Uninstall = un, Size = (p.GetValue("EstimatedSize") as int? ?? 0) * 1024L };
                                if (Equals(p.GetValue("WindowsInstaller"), 1) && n.StartsWith("{")) x.Uninstall = "MsiExec.exe /X" + n; if (DateTime.TryParseExact(p.GetValue("InstallDate") as string, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d)) x.Date = d; l[name] = x;
                            }
            return l.Values.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        /// <summary>Splits a command line into the program and the rest, also when a path with spaces has no quotes.</summary>
        public static void Split(string c, out string exe, out string args)
        {
            c = Environment.ExpandEnvironmentVariables(c.Trim()); if (c.StartsWith("\"")) { int q = c.IndexOf('"', 1); exe = c.Substring(1, q < 0 ? c.Length - 1 : q - 1); args = q < 0 ? "" : c.Substring(q + 1).Trim(); return; }
            int i = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (i > 0) { exe = c.Substring(0, i + 4); args = c.Substring(i + 4).Trim(); } else { i = c.IndexOf(' '); exe = i < 0 ? c : c.Substring(0, i); args = i < 0 ? "" : c.Substring(i + 1); }
        }
        public void Remove() { Split(Uninstall, out var exe, out var args); Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true })?.Dispose(); }
    }

    /// <summary>Programs of this user that start with Windows. The on/off state is kept where Task Manager keeps it.</summary>
    sealed class StartupItem
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", State = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; public string Name, Command;
        public static List<StartupItem> Mine() { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k == null ? new List<StartupItem>() : k.GetValueNames().Where(n => n.Length > 0).Select(n => new StartupItem { Name = n, Command = k.GetValue(n) as string ?? "" }).OrderBy(x => x.Name).ToList(); }
        public bool On
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(State)) return !(k?.GetValue(Name) is byte[] b) || b.Length == 0 || (b[0] & 1) == 0; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(State)) { var b = new byte[12]; b[0] = (byte)(value ? 2 : 3); if (!value) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b, 4); k.SetValue(Name, b, RegistryValueKind.Binary); } }
        }
    }

    static class Computer
    {
        [StructLayout(LayoutKind.Sequential)] struct MEM { public int Size, Load; public ulong Total, Free, A, B, C, D, E; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m); [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DEVICE { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; } [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string d, uint i, ref DEVICE x, uint f);
        static string Reg(string path, string name) { using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = b.OpenSubKey(path)) return (k?.GetValue(name) as string)?.Trim(); }
        public static string Processor => Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "Unknown";
        public static string Model => string.Join(" ", new[] { Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemManufacturer"), Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName") }.Where(x => !string.IsNullOrEmpty(x)));
        public static string Memory { get { var m = new MEM { Size = Marshal.SizeOf(typeof(MEM)) }; return GlobalMemoryStatusEx(ref m) ? Ui.Parts.Bytes((long)m.Total) + " (" + Ui.Parts.Bytes((long)m.Free) + " free)" : "Unknown"; } }
        public static string Graphics { get { var l = new List<string>(); for (uint i = 0; ; i++) { var d = new DEVICE { Size = Marshal.SizeOf(typeof(DEVICE)) }; if (!EnumDisplayDevicesW(null, i, ref d, 0)) break; if (!l.Contains(d.Text) && (d.Flags & 1) != 0) l.Add(d.Text); } return string.Join(", ", l); } }
        public static string Uptime { get { var t = TimeSpan.FromMilliseconds(GetTickCount64()); return (t.Days > 0 ? t.Days + (t.Days == 1 ? " day, " : " days, ") : "") + t.Hours + " h " + t.Minutes + " min"; } }
    }
}
