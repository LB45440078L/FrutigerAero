using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace FrutigerAero
{
    /// <summary>
    /// Everything opened from Aero Start, the taskbar, Aero Explorer or Aero Terminal inherits the environment of this product. That is only as good as the way the
    /// product itself was started: an installer, or a program that started the installer, may hand down a PATH without the user's own folders. Then "claude", "code" or
    /// "npm" are not found. So the values of Windows are read again before anything is started, as File Explorer does.
    /// </summary>
    public static class UserEnvironment
    {
        [DllImport("userenv.dll", SetLastError = true)] static extern bool CreateEnvironmentBlock(out IntPtr block, IntPtr token, bool inherit);
        [DllImport("userenv.dll")] static extern bool DestroyEnvironmentBlock(IntPtr block);

        /// <summary>The variables a program gets when the user signs in now. Null when Windows does not tell.</summary>
        public static Dictionary<string, string> Read()
        {
            using (var me = System.Security.Principal.WindowsIdentity.GetCurrent())
            {
                if (!CreateEnvironmentBlock(out var b, me.Token, false)) return null;
                try
                {
                    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    for (var p = b; ; ) { var s = Marshal.PtrToStringUni(p); if (s.Length == 0) return d; int i = s.IndexOf('=', 1); if (i > 0 && s[0] != '=') d[s.Substring(0, i)] = s.Substring(i + 1); p += (s.Length + 1) * 2; }
                }
                finally { DestroyEnvironmentBlock(b); }
            }
        }

        static string Plain(string folder) => folder.Trim().Trim('"').TrimEnd('\\');
        /// <summary>Adds the folders that are missing. Nothing is removed and the order stays, so a PATH that was set on purpose keeps working.</summary>
        public static string Merge(string now, string windows)
        {
            var l = (now ?? "").Split(';').Where(x => x.Trim().Length > 0).ToList(); var have = new HashSet<string>(l.Select(Plain), StringComparer.OrdinalIgnoreCase); int n = l.Count;
            foreach (var f in (windows ?? "").Split(';')) if (f.Trim().Length > 0 && have.Add(Plain(f))) l.Add(f); return l.Count == n && now != null ? now : string.Join(";", l);
        }

        static readonly object Gate = new object(); static Dictionary<string, string> _last;
        /// <summary>Brings this process up to date: the PATH is completed, missing variables are added, and variables changed in Windows since the last look are taken over.</summary>
        public static void Refresh()
        {
            lock (Gate)
            {
                var w = Read(); if (w == null) return;
                foreach (var v in w)
                {
                    var now = Environment.GetEnvironmentVariable(v.Key); string then = v.Key.Equals("Path", StringComparison.OrdinalIgnoreCase) ? Merge(now, v.Value) : now == null || _last != null && _last.TryGetValue(v.Key, out var old) && old != v.Value ? v.Value : now;
                    if (then != now) Environment.SetEnvironmentVariable(v.Key, then);
                }
                _last = w;
            }
        }
    }
}
