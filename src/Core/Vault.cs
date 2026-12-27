using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    /// <summary>Passwords and sign-in tokens, kept by the Credential Manager of Windows: encrypted for this user, visible and removable in Control Panel, never in a file of ours.</summary>
    public static class Vault
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CREDENTIAL { public int Flags, Type; public string Target, Comment; public long Written; public int Size; public IntPtr Blob; public int Persist, Attributes; public IntPtr Attribute; public string Alias, User; }
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredWriteW(ref CREDENTIAL c, int flags); [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredReadW(string target, int type, int flags, out IntPtr c);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredDeleteW(string target, int type, int flags); [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredEnumerateW(string filter, int flags, out int count, out IntPtr list); [DllImport("advapi32.dll")] static extern void CredFree(IntPtr p);
        const int NotFound = 1168, Generic = 1, ThisPc = 2, Piece = 2400; // Windows takes 2560 bytes at most; a long token is kept in pieces
        /// <summary>A test build with its own data folder keeps its secrets apart as well.</summary>
        public static string Prefix { get; internal set; } = "Frutiger Aero" + (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA")) ? "" : " (test)") + "/";

        public static void Save(string name, string user, string secret)
        {
            Remove(name); var b = Encoding.UTF8.GetBytes(secret ?? ""); for (int i = 0, n = 0; n == 0 || i < b.Length; i += Piece, n++)
            {
                int l = Math.Min(Piece, b.Length - i); var p = Marshal.AllocHGlobal(Math.Max(1, l));
                try { Marshal.Copy(b, i, p, l); var c = new CREDENTIAL { Type = Generic, Target = Name(name, n), Size = l, Blob = p, Persist = ThisPc, User = user ?? "" }; if (!CredWriteW(ref c, 0)) throw new Win32Exception(); }
                finally { for (int k = 0; k < l; k++) Marshal.WriteByte(p, k, 0); Marshal.FreeHGlobal(p); }
            }
            Array.Clear(b, 0, b.Length);
        }
        public static string Load(string name)
        {
            var all = new List<byte>(); for (int n = 0; Read(Name(name, n), out var p); n++) try { var c = Marshal.PtrToStructure<CREDENTIAL>(p); var b = new byte[c.Size]; if (c.Size > 0) Marshal.Copy(c.Blob, b, 0, c.Size); all.AddRange(b); if (c.Size < Piece) return Encoding.UTF8.GetString(all.ToArray()); } finally { CredFree(p); }
            return all.Count > 0 ? Encoding.UTF8.GetString(all.ToArray()) : null;
        }
        /// <summary>A store that is busy for a moment is asked again. Otherwise a password would seem to be missing, and the user would have to type it once more.</summary>
        static bool Read(string target, out IntPtr c) { for (int i = 0; ; i++) { if (CredReadW(target, Generic, 0, out c)) return true; if (Marshal.GetLastWin32Error() == NotFound || i == 4) return false; System.Threading.Thread.Sleep(60); } }
        /// <summary>All pieces, also when one in the middle is already gone.</summary>
        public static void Remove(string name) { var first = Name(name, 0); Delete(first + "*", t => t == first || t.StartsWith(first + " ", StringComparison.Ordinal) && int.TryParse(t.Substring(first.Length + 1), out _)); }
        static string Name(string name, int n) => Prefix + name + (n == 0 ? "" : " " + (n + 1));
        /// <summary>Everything this product ever stored. Used when it is removed.</summary>
        public static int RemoveAll(string start = "")
        {
            return Delete(Prefix + start + "*", t => t.StartsWith(Prefix, StringComparison.Ordinal));
        }
        static int Delete(string filter, Func<string, bool> mine)
        {
            if (!CredEnumerateW(filter, 0, out int n, out var list)) return 0; var names = new List<string>(); try { for (int i = 0; i < n; i++) names.Add(Marshal.PtrToStructure<CREDENTIAL>(Marshal.ReadIntPtr(list, i * IntPtr.Size)).Target); } finally { CredFree(list); }
            int gone = 0; foreach (var t in names) if (mine(t)) for (int i = 0; i < 5; i++) { if (CredDeleteW(t, Generic, 0)) { gone++; break; } if (Marshal.GetLastWin32Error() == NotFound) break; System.Threading.Thread.Sleep(60); } return gone;
        }
    }
}
