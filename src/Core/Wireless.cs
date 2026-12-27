using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace FrutigerAero
{
    /// <summary>Wireless networks through the WLAN interface of Windows (wlanapi). A key typed here goes straight into the network profile of Windows, which keeps it encrypted.</summary>
    public static class Wireless
    {
        [StructLayout(LayoutKind.Sequential)] struct SSID { public uint Length; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Text; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public Guid Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name; public int State; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct NETWORK { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile; public SSID Ssid; public int Bss, Stations; public bool Connectable; public int Reason, Phys; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public int[] PhyTypes; public bool MorePhys; public int Quality; public bool Secured; public int Auth, Cipher; public int Flags, Reserved; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PARAMETERS { public int Mode; [MarshalAs(UnmanagedType.LPWStr)] public string Profile; public IntPtr Ssid, Bssids; public int Type, Flags; }
        [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int v, IntPtr r, out int had, out IntPtr h); [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r); [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr l); [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p); [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h, ref Guid i, IntPtr s, IntPtr d, IntPtr r);
        [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid i, int f, IntPtr r, out IntPtr l); [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanConnect(IntPtr h, ref Guid i, ref PARAMETERS p, IntPtr r); [DllImport("wlanapi.dll")] static extern int WlanDisconnect(IntPtr h, ref Guid i, IntPtr r); [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanSetProfile(IntPtr h, ref Guid i, int f, string xml, IntPtr sec, bool over, IntPtr r, out int why); [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(IntPtr h, ref Guid i, string name, IntPtr r);

        public enum Lock { Open, Personal, Personal3, Other }
        public sealed class Network { public string Name, Profile; public int Quality; public bool Connected; public Lock Lock; public Guid Card; public int Bars => Quality >= 80 ? 5 : Quality >= 60 ? 4 : Quality >= 40 ? 3 : Quality >= 20 ? 2 : 1; public bool Known => !string.IsNullOrEmpty(Profile); }
        /// <summary>Windows gives the names of networks only to programs that may know the location, because the names give it away.</summary>
        public sealed class NotAllowed : Exception { }

        static T With<T>(Func<IntPtr, T> f) { int e; IntPtr h; try { e = WlanOpenHandle(2, IntPtr.Zero, out _, out h); } catch (DllNotFoundException) { throw new Win32Exception(1062); } if (e == 5) throw new NotAllowed(); if (e != 0) throw new Win32Exception(e); try { return f(h); } finally { WlanCloseHandle(h, IntPtr.Zero); } }
        static List<INFO> Cards(IntPtr h) { int e = WlanEnumInterfaces(h, IntPtr.Zero, out var l); if (e == 5) throw new NotAllowed(); if (e != 0) throw new Win32Exception(e); try { int n = Marshal.ReadInt32(l), size = Marshal.SizeOf(typeof(INFO)); return Enumerable.Range(0, n).Select(i => (INFO)Marshal.PtrToStructure(l + 8 + i * size, typeof(INFO))).ToList(); } finally { WlanFreeMemory(l); } }
        /// <summary>False on a PC without a wireless card.</summary>
        public static bool Present { get { try { return With(h => Cards(h).Count > 0); } catch (Win32Exception) { return false; } catch (NotAllowed) { return true; } } }
        public static void Scan() { try { With(h => { foreach (var c in Cards(h)) { var g = c.Id; WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); } return 0; }); } catch (Win32Exception) { } catch (NotAllowed) { } }
        public static List<Network> List() => With(h =>
        {
            var r = new List<Network>(); foreach (var c in Cards(h))
            {
                var g = c.Id; int e = WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out var l); if (e == 5) throw new NotAllowed(); if (e != 0) continue; // the card is switched off
                try { int n = Marshal.ReadInt32(l), size = Marshal.SizeOf(typeof(NETWORK)); for (int i = 0; i < n; i++) { var x = (NETWORK)Marshal.PtrToStructure(l + 8 + i * size, typeof(NETWORK)); var name = Encoding.UTF8.GetString(x.Ssid.Text, 0, (int)Math.Min(32, x.Ssid.Length)); if (name.Trim('\0').Length > 0) r.Add(new Network { Name = name, Profile = x.Profile, Quality = x.Quality, Connected = (x.Flags & 1) != 0, Lock = LockOf(x.Secured, x.Auth), Card = c.Id }); } } finally { WlanFreeMemory(l); }
            }
            return Tidy(r);
        });
        internal static Lock LockOf(bool secured, int auth) => !secured ? Lock.Open : auth == 9 ? Lock.Personal3 : auth == 7 || auth == 4 ? Lock.Personal : Lock.Other;
        /// <summary>Windows lists a network once for its profile and once for itself. Shown is one line each: the connected one first, then by strength.</summary>
        internal static List<Network> Tidy(IEnumerable<Network> all) => all.GroupBy(n => n.Name + "\u0001" + n.Card).Select(g => { var b = g.OrderByDescending(n => n.Connected).ThenByDescending(n => n.Known).ThenByDescending(n => n.Quality).First(); b.Quality = g.Max(n => n.Quality); return b; }).OrderByDescending(n => n.Connected).ThenByDescending(n => n.Bars).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        static string X(string s) => SecurityElement.Escape(s);
        /// <summary>The profile that Windows wants for a network with a key, or without any.</summary>
        internal static string ProfileFor(string name, Lock k, string key, bool automatic)
        {
            var hex = string.Concat(Encoding.UTF8.GetBytes(name).Select(b => b.ToString("X2"))); bool raw = key != null && key.Length == 64 && key.All(Uri.IsHexDigit) && k == Lock.Personal;
            return "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>" + X(name) + "</name><SSIDConfig><SSID><hex>" + hex + "</hex><name>" + X(name) + "</name></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>" + (automatic ? "auto" : "manual") + "</connectionMode><MSM><security><authEncryption><authentication>" + (k == Lock.Open ? "open" : k == Lock.Personal3 ? "WPA3SAE" : "WPA2PSK") + "</authentication><encryption>" + (k == Lock.Open ? "none" : "AES") + "</encryption><useOneX>false</useOneX></authEncryption>"
                + (k == Lock.Open ? "" : "<sharedKey><keyType>" + (raw ? "networkKey" : "passPhrase") + "</keyType><protected>false</protected><keyMaterial>" + X(key) + "</keyMaterial></sharedKey>") + "</security></MSM></WLANProfile>";
        }
        public static bool KeyFits(string key) => key != null && (key.Length >= 8 && key.Length <= 63 || key.Length == 64 && key.All(Uri.IsHexDigit));
        /// <summary>Starts connecting. For a new network a key is needed, unless it is open; its profile belongs to this user only.</summary>
        public static void Connect(Network n, string key = null, bool automatic = true) => With(h =>
        {
            var g = n.Card; var profile = n.Profile; if (!n.Known || key != null) { int e = WlanSetProfile(h, ref g, 2, ProfileFor(n.Name, n.Lock, key, automatic), IntPtr.Zero, true, IntPtr.Zero, out _); if (e != 0) throw new Win32Exception(e); profile = n.Name; }
            var p = new PARAMETERS { Mode = 0, Profile = profile, Type = 1 }; int r = WlanConnect(h, ref g, ref p, IntPtr.Zero); if (r != 0) throw new Win32Exception(r); return 0;
        });
        public static void Disconnect(Network n) => With(h => { var g = n.Card; int e = WlanDisconnect(h, ref g, IntPtr.Zero); if (e != 0) throw new Win32Exception(e); return 0; });
        /// <summary>Takes back a profile whose key was wrong, so that Windows does not try it for ever.</summary>
        public static void Forget(Network n) => With(h => { var g = n.Card; WlanDeleteProfile(h, ref g, n.Name, IntPtr.Zero); return 0; });
    }
}
