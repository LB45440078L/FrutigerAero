using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    /// <summary>One running program as the Aero Task Manager shows it.</summary>
    public sealed class TaskRow { public int Id, Parent, Session, Threads, Handles; public string Name, User, Path, Description; public long Memory, WorkingSet, CpuTime, Created; public double Cpu; }

    /// <summary>
    /// Reads what is running, in one call for all processes: the same source that the Task Manager of Windows uses. Nothing is opened for writing here,
    /// and processes that may not be looked at simply show less.
    /// </summary>
    public sealed class TaskData
    {
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int c, IntPtr b, int n, out int need);
        [StructLayout(LayoutKind.Sequential)] struct UNICODE { public ushort Length, Max; public IntPtr Text; }
        [StructLayout(LayoutKind.Sequential)] struct SPI
        {
            public uint Next, Threads; public long PrivateWs; public uint HardFaults, HighWater; public ulong Cycles; public long Created, User, Kernel; public UNICODE Name; public int Priority; public IntPtr Pid, Parent; public uint Handles, Session; public IntPtr Key;
            public UIntPtr PeakVirtual, Virtual; public uint Faults; public UIntPtr PeakWs, Ws;
        }
        [StructLayout(LayoutKind.Sequential)] struct SPPI { public long Idle, Kernel, User, Dpc, Interrupt; public uint Count; }
        [StructLayout(LayoutKind.Sequential)] public struct Memory { public int Size; public IntPtr Commit, Limit, Peak, Total, Available, Cache, KernelTotal, KernelPaged, KernelNonpaged, Page; public int Handles, Processes, Threads; }
        [DllImport("psapi.dll", EntryPoint = "GetPerformanceInfo")] static extern bool PerformanceInfo(out Memory m, int n);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint a, bool i, int id); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int f, StringBuilder s, ref int n); [DllImport("kernel32.dll")] static extern bool IsProcessCritical(IntPtr h, out bool c);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr h, uint a, out IntPtr t);
        const uint Query = 0x1000;

        IntPtr _buffer = Marshal.AllocHGlobal(1 << 20); int _size = 1 << 20; readonly Dictionary<int, long> _last = new Dictionary<int, long>(); long _tick; long[][] _cores; readonly Dictionary<long, string[]> _known = new Dictionary<long, string[]>();
        public static readonly int OwnSession = Process.GetCurrentProcess().SessionId; public Memory Now; public double[] Cores = new double[0]; public double Cpu; ~TaskData() { Marshal.FreeHGlobal(_buffer); }
        static long Key(int id, long created) => created ^ (long)id << 40;

        public List<TaskRow> Read()
        {
            int need; while (NtQuerySystemInformation(5, _buffer, _size, out need) == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(_buffer); _size = Math.Max(need + 65536, _size * 2); _buffer = Marshal.AllocHGlobal(_size); }
            var l = new List<TaskRow>(400); long tick = Stopwatch.GetTimestamp(), span = _tick == 0 ? 0 : (long)((tick - _tick) * (1e7 / Stopwatch.Frequency)) * Environment.ProcessorCount; _tick = tick; var p = _buffer; var seen = new HashSet<long>();
            while (true)
            {
                var s = Marshal.PtrToStructure<SPI>(p); int id = s.Pid.ToInt32(); var r = new TaskRow { Id = id, Parent = s.Parent.ToInt32(), Session = (int)s.Session, Threads = (int)s.Threads, Handles = (int)s.Handles, Memory = s.PrivateWs, WorkingSet = (long)s.Ws, CpuTime = s.User + s.Kernel, Created = s.Created, Name = id == 0 ? "System Idle Process" : s.Name.Text == IntPtr.Zero ? "System" : Marshal.PtrToStringUni(s.Name.Text, s.Name.Length / 2) };
                if (span > 0 && _last.TryGetValue(id, out var was) && r.CpuTime >= was) r.Cpu = Math.Min(100, 100.0 * (r.CpuTime - was) / span); var k = Key(id, r.Created); seen.Add(k); if (!_known.TryGetValue(k, out var info)) _known[k] = info = About(r); r.User = info[0]; r.Path = info[1]; r.Description = info[2]; l.Add(r); if (s.Next == 0) break; p += (int)s.Next;
            }
            _last.Clear(); foreach (var r in l) _last[r.Id] = r.CpuTime; foreach (var k in _known.Keys.Where(x => !seen.Contains(x)).ToArray()) _known.Remove(k); PerformanceInfo(out Now, Marshal.SizeOf<Memory>()); ReadCores(); return l;
        }
        void ReadCores()
        {
            int n = Environment.ProcessorCount, z = Marshal.SizeOf<SPPI>(); var b = Marshal.AllocHGlobal(n * z); try
            {
                if (NtQuerySystemInformation(8, b, n * z, out var got) != 0) return; n = Math.Min(n, got / z); var now = new long[n][]; var c = new double[n]; double busy = 0, all = 0; for (int i = 0; i < n; i++) { var s = Marshal.PtrToStructure<SPPI>(b + i * z); now[i] = new[] { s.Idle, s.Kernel + s.User }; if (_cores != null && _cores.Length == n) { double idle = now[i][0] - _cores[i][0], t = now[i][1] - _cores[i][1]; if (t > 0) c[i] = Math.Max(0, Math.Min(100, 100 * (1 - idle / t))); busy += Math.Max(0, t - idle); all += t; } } _cores = now; Cores = c; Cpu = all > 0 ? 100 * busy / all : 0; // kernel time contains the idle time
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        static string[] About(TaskRow r)
        {
            string user = "", path = null, text = ""; if (r.Id <= 4) return new[] { "SYSTEM", null, r.Id == 0 ? "Percentage of time the processor is idle" : "Windows kernel and system" }; var h = OpenProcess(Query, false, r.Id); if (h != IntPtr.Zero) try
                {
                    var b = new StringBuilder(1024); int n = b.Capacity; if (QueryFullProcessImageNameW(h, 0, b, ref n)) path = b.ToString(); if (OpenProcessToken(h, 8, out var t)) try { using (var w = new System.Security.Principal.WindowsIdentity(t)) user = w.Name.Substring(w.Name.LastIndexOf('\\') + 1); } catch (Exception e) when (e is ArgumentException || e is System.Security.SecurityException || e is UnauthorizedAccessException) { } finally { CloseHandle(t); }
                }
                finally { CloseHandle(h); }
            if (path != null) try { text = FileVersionInfo.GetVersionInfo(path).FileDescription ?? ""; } catch (Exception e) when (e is IOException || e is ArgumentException) { } return new[] { user, path, text.Trim() };
        }
        /// <summary>Windows stops with an error when one of these ends.</summary>
        public static bool Critical(int id) { if (id <= 4) return true; var h = OpenProcess(Query, false, id); if (h == IntPtr.Zero) return false; try { return IsProcessCritical(h, out var c) && c; } finally { CloseHandle(h); } }
        /// <summary>A program and everything it has started, children first. Process numbers are reused, so a child must be younger than its parent.</summary>
        public static List<TaskRow> Tree(IReadOnlyList<TaskRow> all, int id) { var r = new List<TaskRow>(); void Add(TaskRow p) { if (r.Contains(p)) return; foreach (var c in all.Where(x => x.Parent == p.Id && x.Id != p.Id && x.Created >= p.Created).ToArray()) Add(c); if (!r.Contains(p)) r.Add(p); } var root = all.FirstOrDefault(x => x.Id == id); if (root != null) Add(root); return r; }
    }

    /// <summary>The open windows, as the Applications page lists them.</summary>
    public static class TaskWindows
    {
        delegate bool Each(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(Each e, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c); [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
        public sealed class Item { public IntPtr Handle; public string Title; public bool Hung; public int Process; }
        public static List<Item> All()
        {
            var l = new List<Item>(); EnumWindows((h, x) => { if (!IsWindowVisible(h)) return true; int ex = GetWindowLongW(h, -20); if ((ex & 0x40000) == 0 && ((ex & 0x80) != 0 || GetWindow(h, 4) != IntPtr.Zero)) return true; if (Native.DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true; var s = new StringBuilder(512); if (GetWindowTextW(h, s, 512) == 0) return true; GetWindowThreadProcessId(h, out var id); l.Add(new Item { Handle = h, Title = s.ToString(), Hung = IsHungAppWindow(h), Process = id }); return true; }, IntPtr.Zero); return l;
        }
    }
}
