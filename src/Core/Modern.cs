using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace FrutigerAero
{
    /// <summary>
    /// The few newer parts of Windows (Windows Runtime) that have no older counterpart: the switches of Wi-Fi and Bluetooth, and the list of notifications.
    /// They are looked up while the program runs, so nothing has to be shipped for them, and where one is missing the feature is simply not offered.
    /// </summary>
    public static class Modern
    {
        static Type T(string name) => Type.GetType(name + ", Windows, ContentType=WindowsRuntime", false) ?? Type.GetType(name + ", " + name.Substring(0, name.LastIndexOf('.')) + ", ContentType=WindowsRuntime", false);
        static readonly Lazy<Type> Bridge = new Lazy<Type>(() => Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", false));
        static object P(object o, string name) => o?.GetType().GetProperty(name)?.GetValue(o); static object P(Type t, string name) => t?.GetProperty(name)?.GetValue(null); static object Call(object o, string name, params object[] a) => o.GetType().GetMethods().First(m => m.Name == name && m.GetParameters().Length == a.Length).Invoke(o, a);
        static async Task<object> Wait(object operation, Type result)
        {
            var m = Bridge.Value.GetMethods().First(x => x.Name == "AsTask" && x.IsGenericMethodDefinition && x.GetGenericArguments().Length == 1 && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1").MakeGenericMethod(result); var t = (Task)m.Invoke(null, new[] { operation }); if (await Task.WhenAny(t, Task.Delay(5000)).ConfigureAwait(false) != t) throw new TimeoutException(); await t.ConfigureAwait(false); return t.GetType().GetProperty("Result").GetValue(t);
        }
        static bool Usual(Exception e) => e is TargetInvocationException || e is COMException || e is TypeLoadException || e is FileNotFoundException || e is FileLoadException || e is BadImageFormatException || e is TimeoutException || e is UnauthorizedAccessException || e is InvalidOperationException || e is NullReferenceException || e is ArgumentException || e is NotSupportedException || e is InvalidCastException || e is AggregateException;

        // --- radios -------------------------------------------------------------------------------------------------------------
        public sealed class Radio { internal object Native; internal Type State; public string Kind; public bool On; }
        /// <summary>Kind is WiFi or Bluetooth. Empty when Windows does not offer them.</summary>
        public static async Task<List<Radio>> Radios()
        {
            try
            {
                var t = T("Windows.Devices.Radios.Radio"); var s = T("Windows.Devices.Radios.RadioState"); if (t == null || s == null) return new List<Radio>(); var all = (IEnumerable)await Wait(t.GetMethod("GetRadiosAsync").Invoke(null, null), typeof(IReadOnlyList<>).MakeGenericType(t)).ConfigureAwait(false);
                return all.Cast<object>().Select(r => new Radio { Native = r, State = s, Kind = t.GetProperty("Kind").GetValue(r).ToString(), On = t.GetProperty("State").GetValue(r).ToString() == "On" }).Where(r => r.Kind == "WiFi" || r.Kind == "Bluetooth").GroupBy(r => r.Kind).Select(g => g.First()).ToList();
            }
            catch (Exception e) when (Usual(e)) { return new List<Radio>(); }
        }
        public static async Task<bool> Switch(Radio r, bool on)
        {
            try { var t = T("Windows.Devices.Radios.Radio"); var a = T("Windows.Devices.Radios.RadioAccessStatus"); var may = await Wait(t.GetMethod("RequestAccessAsync").Invoke(null, null), a).ConfigureAwait(false); if (may.ToString() != "Allowed") return false; return (await Wait(t.GetMethod("SetStateAsync").Invoke(r.Native, new[] { Enum.Parse(r.State, on ? "On" : "Off") }), a).ConfigureAwait(false)).ToString() == "Allowed"; }
            catch (Exception e) when (Usual(e)) { return false; }
        }

        // --- Bluetooth devices --------------------------------------------------------------------------------------------------
        public sealed class Device { internal object Native; public string Name = ""; public bool Connected; }
        /// <summary>The devices that are paired with this PC, each once.</summary>
        public static async Task<List<Device>> Devices()
        {
            var r = new List<Device>(); var info = T("Windows.Devices.Enumeration.DeviceInformation"); if (info == null) return r; var find = info.GetMethods().FirstOrDefault(m => m.Name == "FindAllAsync" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string)); if (find == null) return r;
            foreach (var kind in new[] { "Windows.Devices.Bluetooth.BluetoothDevice", "Windows.Devices.Bluetooth.BluetoothLEDevice" }) try
                {
                    var t = T(kind); async Task<List<object>> All(string selector) => ((IEnumerable)await Wait(find.Invoke(null, new object[] { selector }), T("Windows.Devices.Enumeration.DeviceInformationCollection")).ConfigureAwait(false)).Cast<object>().ToList();
                    var on = new HashSet<string>((await All((string)t.GetMethod("GetDeviceSelectorFromConnectionStatus").Invoke(null, new[] { Enum.Parse(T("Windows.Devices.Bluetooth.BluetoothConnectionStatus"), "Connected") })).ConfigureAwait(false)).Select(d => P(d, "Name") as string ?? ""));
                    foreach (var d in await All((string)t.GetMethod("GetDeviceSelectorFromPairingState").Invoke(null, new object[] { true })).ConfigureAwait(false)) { var name = (P(d, "Name") as string ?? "").Trim(); if (name.Length > 0 && r.All(x => x.Name != name)) r.Add(new Device { Native = d, Name = name, Connected = on.Contains(name) }); }
                }
                catch (Exception e) when (Usual(e)) { }
            return r.OrderByDescending(d => d.Connected).ThenBy(d => d.Name, StringComparer.CurrentCulture).ToList();
        }
        public static async Task<bool> Unpair(Device d)
        {
            try { var p = P(d.Native, "Pairing"); var x = await Wait(Call(p, "UnpairAsync"), T("Windows.Devices.Enumeration.DeviceUnpairingResult")).ConfigureAwait(false); return (P(x, "Status")?.ToString() ?? "").EndsWith("npaired", StringComparison.Ordinal); } catch (Exception e) when (Usual(e)) { return false; }
        }

        // --- notifications ------------------------------------------------------------------------------------------------------
        public sealed class Notice { public uint Id; public string Program = "", ProgramId = "", Title = "", Text = ""; public DateTime When; }
        public enum Permission { Unknown, Allowed, Denied, Missing }
        static Type Listener => T("Windows.UI.Notifications.Management.UserNotificationListener");
        static Permission Of(object status) => status == null ? Permission.Missing : status.ToString() == "Allowed" ? Permission.Allowed : status.ToString() == "Denied" ? Permission.Denied : Permission.Unknown;
        public static Permission MayRead() { try { var l = P(Listener, "Current"); return l == null ? Permission.Missing : Of(Listener.GetMethod("GetAccessStatus").Invoke(l, null)); } catch (Exception e) when (Usual(e)) { return Permission.Missing; } }
        /// <summary>Windows itself asks the user. Must be called from a window.</summary>
        public static async Task<Permission> AskToRead() { try { var l = P(Listener, "Current"); return Of(await Wait(Listener.GetMethod("RequestAccessAsync").Invoke(l, null), T("Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus")).ConfigureAwait(false)); } catch (Exception e) when (Usual(e)) { return Permission.Missing; } }
        public static async Task<List<Notice>> Notices()
        {
            var r = new List<Notice>(); try
            {
                var l = P(Listener, "Current"); var item = T("Windows.UI.Notifications.UserNotification"); var kinds = T("Windows.UI.Notifications.NotificationKinds"); if (l == null || item == null) return r; var text = T("Windows.UI.Notifications.KnownNotificationBindings").GetProperty("ToastGeneric").GetValue(null);
                foreach (var n in (IEnumerable)await Wait(Listener.GetMethod("GetNotificationsAsync").Invoke(l, new[] { Enum.Parse(kinds, "Toast") }), typeof(IReadOnlyList<>).MakeGenericType(item)).ConfigureAwait(false)) try
                    {
                        var x = new Notice { Id = (uint)P(n, "Id"), When = ((DateTimeOffset)P(n, "CreationTime")).LocalDateTime }; try { var app = P(n, "AppInfo"); x.ProgramId = P(app, "AppUserModelId") as string ?? ""; x.Program = P(P(app, "DisplayInfo"), "DisplayName") as string ?? ""; } catch (Exception e) when (Usual(e)) { }
                        var b = Call(P(P(n, "Notification"), "Visual"), "GetBinding", text); if (b != null) { var lines = ((IEnumerable)Call(b, "GetTextElements")).Cast<object>().Select(e => (P(e, "Text") as string ?? "").Trim()).Where(s => s.Length > 0).ToList(); x.Title = lines.FirstOrDefault() ?? ""; x.Text = string.Join("\n", lines.Skip(1)); } r.Add(x);
                    } catch (Exception e) when (Usual(e)) { } // one that cannot be read does not hide the others
            }
            catch (Exception e) when (Usual(e)) { } return r.OrderByDescending(n => n.When).ToList();
        }
        public static void Remove(uint id) { try { Listener.GetMethod("RemoveNotification").Invoke(P(Listener, "Current"), new object[] { id }); } catch (Exception e) when (Usual(e)) { } }
        public static void RemoveAll() { try { Listener.GetMethod("ClearNotifications").Invoke(P(Listener, "Current"), null); } catch (Exception e) when (Usual(e)) { } }

        // --- lock screen --------------------------------------------------------------------------------------------------------
        /// <summary>The picture behind the clock and behind the sign-in, for this user. Uses the documented interface; the sign-in itself is not touched.</summary>
        public static async Task<bool> SetLockPicture(string file)
        {
            try { var f = T("Windows.Storage.StorageFile"); var s = await Wait(f.GetMethod("GetFileFromPathAsync").Invoke(null, new object[] { file }), f).ConfigureAwait(false); var t = T("Windows.System.UserProfile.LockScreen"); var action = t.GetMethod("SetImageFileAsync").Invoke(null, new[] { s }); var m = Bridge.Value.GetMethods().First(x => x.Name == "AsTask" && !x.IsGenericMethodDefinition && x.GetParameters().Length == 1); var task = (Task)m.Invoke(null, new[] { action }); if (await Task.WhenAny(task, Task.Delay(8000)).ConfigureAwait(false) != task) return false; await task.ConfigureAwait(false); return true; }
            catch (Exception e) when (Usual(e)) { return false; }
        }
        /// <summary>The picture that is set now, copied to a file, or null when Windows does not hand it out.</summary>
        public static bool SaveLockPicture(string file)
        {
            try { var t = T("Windows.System.UserProfile.LockScreen"); var s = t.GetMethod("GetImageStream").Invoke(null, null); if (s == null) return false; var x = Type.GetType("System.IO.WindowsRuntimeStreamExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089"); using (var i = (Stream)x.GetMethods().First(m => m.Name == "AsStream" && m.GetParameters().Length == 1).Invoke(null, new[] { s })) using (var o = File.Create(file)) i.CopyTo(o); return new FileInfo(file).Length > 0; }
            catch (Exception e) when (Usual(e) || e is IOException) { return false; }
        }
        public static string LockPicture() { try { return P(T("Windows.System.UserProfile.LockScreen"), "OriginalImageFile")?.ToString(); } catch (Exception e) when (Usual(e)) { return null; } }
    }
}
