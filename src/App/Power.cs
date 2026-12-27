using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    /// <summary>Power plans of Windows. Used by the Control Panel and by the battery panel of the taskbar.</summary>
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

    /// <summary>Brightness of a built-in screen, 0 to 100, or -1 where Windows cannot set it.</summary>
    static class Backlight
    {
        public static int Get() { try { using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (var o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]); } catch (System.Management.ManagementException) { } catch (COMException) { } return -1; }
        public static void Set(int v) { try { using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)Math.Max(0, Math.Min(100, v)) }); } catch (System.Management.ManagementException) { } catch (COMException) { } }
    }
}
