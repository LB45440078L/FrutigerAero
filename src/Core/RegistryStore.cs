using System;
using System.Runtime.Serialization;
using System.Text;
using Microsoft.Win32;

namespace FrutigerAero
{
    /// <summary>A registry value with its exact type, encoded so that it survives a JSON round trip.</summary>
    [DataContract]
    public sealed class RegValue : IEquatable<RegValue>
    {
        [DataMember(Order = 0)] public string Kind { get; set; }
        [DataMember(Order = 1)] public string Data { get; set; }

        public static RegValue Dword(uint v) => new RegValue { Kind = "DWord", Data = v.ToString() };
        public static RegValue Sz(string v) => new RegValue { Kind = "String", Data = v };
        public static RegValue ExpandSz(string v) => new RegValue { Kind = "ExpandString", Data = v };
        public static RegValue Binary(byte[] v) => new RegValue { Kind = "Binary", Data = Convert.ToBase64String(v) };

        public static RegValue FromRaw(object raw, RegistryValueKind kind)
        {
            string data;
            switch (kind)
            {
                case RegistryValueKind.DWord: data = unchecked((uint)(int)raw).ToString(); break;
                case RegistryValueKind.QWord: data = unchecked((ulong)(long)raw).ToString(); break;
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString: data = (string)raw; break;
                case RegistryValueKind.MultiString:
                    data = Convert.ToBase64String(Encoding.Unicode.GetBytes(string.Join("\0", (string[])raw))); break;
                default: data = Convert.ToBase64String(raw as byte[] ?? new byte[0]); break;
            }
            return new RegValue { Kind = kind.ToString(), Data = data };
        }

        public object ToRaw(out RegistryValueKind kind)
        {
            kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), Kind);
            switch (kind)
            {
                case RegistryValueKind.DWord: return unchecked((int)uint.Parse(Data));
                case RegistryValueKind.QWord: return unchecked((long)ulong.Parse(Data));
                case RegistryValueKind.String:
                case RegistryValueKind.ExpandString: return Data ?? "";
                case RegistryValueKind.MultiString:
                    var s = Encoding.Unicode.GetString(Convert.FromBase64String(Data));
                    return s.Length == 0 ? new string[0] : s.Split('\0');
                default: return Convert.FromBase64String(Data ?? "");
            }
        }

        public bool Equals(RegValue o) => o != null && o.Kind == Kind && (o.Data ?? "") == (Data ?? "");
        public override bool Equals(object o) => Equals(o as RegValue);
        public override int GetHashCode() => ((Kind ?? "") + (Data ?? "")).GetHashCode();
        public override string ToString() => Kind + ":" + Data;
    }

    /// <summary>Per-user registry access. Paths are relative to HKEY_CURRENT_USER.</summary>
    public interface IRegistryStore
    {
        bool KeyExists(string path);
        RegValue Read(string path, string name);
        void Write(string path, string name, RegValue value);
        void DeleteValue(string path, string name);
        /// <summary>Deletes the key only when it holds no values and no subkeys.</summary>
        bool DeleteKeyIfEmpty(string path);
    }

    public sealed class UserRegistry : IRegistryStore
    {
        readonly string _root;
        /// <param name="root">Optional subkey that replaces the HKCU root. Tests use it to stay away from live settings.</param>
        public UserRegistry(string root = null) { _root = string.IsNullOrEmpty(root) ? "" : root.TrimEnd('\\') + "\\"; }

        public bool KeyExists(string path)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(_root + path)) return k != null;
        }

        public RegValue Read(string path, string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(_root + path))
            {
                var raw = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                return raw == null ? null : RegValue.FromRaw(raw, k.GetValueKind(name));
            }
        }

        public void Write(string path, string name, RegValue value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(_root + path))
            {
                if (k == null) throw new UnauthorizedAccessException("Cannot open HKCU\\" + path);
                var raw = value.ToRaw(out var kind);
                k.SetValue(name, raw, kind);
            }
        }

        public void DeleteValue(string path, string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(_root + path, true)) k?.DeleteValue(name, false);
        }

        public bool DeleteKeyIfEmpty(string path)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(_root + path))
            {
                if (k == null) return true;
                if (k.ValueCount > 0 || k.SubKeyCount > 0) return false;
            }
            Registry.CurrentUser.DeleteSubKey(_root + path, false);
            return true;
        }
    }
}
