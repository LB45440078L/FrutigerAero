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
        const int Generic = 1, ThisPc = 2, Piece = 2400; // Windows takes 2560 bytes at most; a long token is kept in pieces
        /// <summary>A test build with its own data folder keeps its secrets apart as well.</summary>
        public static readonly string Prefix = "Frutiger Aero" + (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA")) ? "" : " (test)") + "/";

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
            var all = new List<byte>(); for (int n = 0; CredReadW(Name(name, n), Generic, 0, out var p); n++) try { var c = Marshal.PtrToStructure<CREDENTIAL>(p); var b = new byte[c.Size]; if (c.Size > 0) Marshal.Copy(c.Blob, b, 0, c.Size); all.AddRange(b); if (c.Size < Piece) return Encoding.UTF8.GetString(all.ToArray()); } finally { CredFree(p); }
            return all.Count > 0 ? Encoding.UTF8.GetString(all.ToArray()) : null;
        }
        public static void Remove(string name) { for (int n = 0; CredDeleteW(Name(name, n), Generic, 0); n++) { } }
        static string Name(string name, int n) => Prefix + name + (n == 0 ? "" : " " + (n + 1));
        /// <summary>Everything this product ever stored. Used when it is removed.</summary>
        public static int RemoveAll(string start = "")
        {
            if (!CredEnumerateW(Prefix + start + "*", 0, out int n, out var list)) return 0; var names = new List<string>(); try { for (int i = 0; i < n; i++) names.Add(Marshal.PtrToStructure<CREDENTIAL>(Marshal.ReadIntPtr(list, i * IntPtr.Size)).Target); } finally { CredFree(list); }
            int gone = 0; foreach (var t in names) if (t.StartsWith(Prefix, StringComparison.Ordinal) && CredDeleteW(t, Generic, 0)) gone++; return gone;
        }
    }
}
