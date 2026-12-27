using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;

namespace FrutigerAero.Agent
{
    /// <summary>
    /// "Style other programs": asks Windows to load AeroSkin.dll into File Explorer and classic programs, one named program at a time, through a documented message hook.
    /// Nothing on disk changes and nothing outlives this agent: the library watches the agent and withdraws by itself. Programs that ended badly while styled are not entered again.
    /// </summary>
    sealed class ProgramStyler : IDisposable
    {
        [DllImport("AeroSkin.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern IntPtr SkinAttach(uint thread); [DllImport("AeroSkin.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern void SkinDetach(IntPtr hook);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern bool IsWow64Process(IntPtr p, out bool wow); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr p, out uint code); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t); [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int c, out int v, int n, out int got);

        public const string ExitEvent = @"Local\FrutigerAero.Skin.Exit"; public static string Here(uint pid) => @"Local\FrutigerAero.Skin." + pid;
        [DataContract] public sealed class Memory { [DataMember] public string Build = ""; [DataMember] public List<string> Programs = new List<string>(); }
        readonly Log _log; readonly string _file; volatile HashSet<string> _bad; readonly HashSet<uint> _seen = new HashSet<uint>(); readonly List<uint> _styled = new List<uint>(); readonly BlockingCollection<IntPtr> _work = new BlockingCollection<IntPtr>(200); readonly EventWaitHandle _exit; readonly Win.WinEventProc _proc; readonly IntPtr _hook; readonly Thread _thread; HashSet<string> _added = new HashSet<string>(), _excluded = new HashSet<string>(); volatile bool _end;
        /// <summary>For tests: when set, no other program is even looked at.</summary>
        public static string Only = null;
        /// <summary>Programs that run as administrator are left alone. A test on a machine where everything runs as administrator replaces this in its own process.</summary>
        internal static Func<IntPtr, bool> Refuse = Elevated;
        public int Count { get { lock (_styled) return _styled.Count; } }

        public ProgramStyler(ProductPaths p, Log log)
        {
            _log = log; _file = Path.Combine(p.Data, "unstyled.json"); Memory m = null; try { if (File.Exists(_file)) m = Json.Read<Memory>(File.ReadAllText(_file)); } catch (Exception e) when (e is IOException || e is SerializationException) { } _bad = new HashSet<string>(m != null && m.Build == Compatibility.FullBuild && m.Programs != null ? m.Programs : new List<string>());
            _exit = new EventWaitHandle(false, EventResetMode.ManualReset, ExitEvent); _exit.Reset(); _proc = (h, e, w, o, c, t, ms) => { if (w != IntPtr.Zero && o == 0 && c == 0) _work.TryAdd(w); }; _hook = Win.SetWinEventHook(Win.EVENT_OBJECT_SHOW, Win.EVENT_OBJECT_SHOW, IntPtr.Zero, _proc, 0, 0, 2);
            _thread = new Thread(Work) { IsBackground = true, Name = "Styler" }; _thread.Start();
        }
        public void Configure(Settings s)
        {
            _added = new HashSet<string>(s.StyledApps.Select(StyleRules.Clean).Where(a => a.Length > 0)); _excluded = new HashSet<string>(s.ExcludedApps.Select(StyleRules.Clean)); lock (_seen) _seen.Clear();
            Win.EnumWindows((h, l) => { _work.TryAdd(h); return true; }, IntPtr.Zero);
        }
        void Work()
        {
            try { var asked = DateTime.UtcNow; while (!_end && !_work.IsCompleted) { if (_later.Count > 0 && DateTime.UtcNow - asked > TimeSpan.FromSeconds(1)) { Again(); asked = DateTime.UtcNow; } if (!_work.TryTake(out var h, _later.Count > 0 ? 1000 : -1)) continue; if (_end) return; if (!Win.IsWindowVisible(h) || (Win.GetWindowLongW(h, Win.GWL_STYLE) & Win.WS_CHILD) != 0) continue; var thread = Native.GetWindowThreadProcessId(h, out var pid); lock (_seen) if (_seen.Contains(pid)) continue; var name = Win.ProcessName(pid); if (Only != null && name != Only || !StyleRules.Allowed(name, Native.ClassOf(h), _added, _excluded, _bad)) continue; lock (_seen) _seen.Add(pid); Enter(thread, pid, name); } }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { _log.Error("Styling other programs is not available", e); }
        }
        static bool Present(uint pid) { if (!EventWaitHandle.TryOpenExisting(Here(pid), out var e)) return false; e.Dispose(); return true; }
        bool Enter(uint thread, uint pid, string name)
        {
            lock (_styled) if (_styled.Contains(pid)) return true; if (Present(pid)) { if (!_later.Any(x => x.Item2 == pid)) { _later.Add(Tuple.Create(thread, pid, name, DateTime.UtcNow)); _log.Info(name + " still holds the Aero controls of an earlier run. They are put in anew as soon as it has let go."); } return false; } var p = OpenProcess(0x101000, false, pid); if (p == IntPtr.Zero) return false; bool keep = false; // query limited information, synchronise
            try
            {
                if (!IsWow64Process(p, out var wow) || wow || Refuse(p)) return false; var hook = SkinAttach(thread); if (hook == IntPtr.Zero) { _log.Info("Windows declined to style " + name + " (" + Marshal.GetLastWin32Error() + ")"); return false; }
                bool here = false; for (int i = 0; i < 60 && !_end && !(here = Present(pid)); i++) { if (WaitForSingleObject(p, 50) == 0) break; } SkinDetach(hook); // the library holds itself from now on
                if (here) { lock (_styled) _styled.Add(pid); _log.Info("Styled " + name); keep = true; Watch(p, pid, name); } return here;
            }
            finally { if (!keep) CloseHandle(p); }
        }
        // After an update a program may still be letting go of the earlier library. It is asked again every second; without this it would keep the look of Windows.
        readonly List<Tuple<uint, uint, string, DateTime>> _later = new List<Tuple<uint, uint, string, DateTime>>(); EventWaitHandle _leftover;
        void Again()
        {
            foreach (var x in _later.ToArray())
            {
                bool gone = false; try { using (var p = Process.GetProcessById((int)x.Item2)) gone = p.HasExited; } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { gone = e is ArgumentException; }
                if (gone) _later.Remove(x); else if (!Present(x.Item2))
                {
                    Thread.Sleep(700); _later.Remove(x); // its mark goes a moment before the library itself, and whoever enters in between only gets the old one again
                    if (!Enter(x.Item1, x.Item2, x.Item3) && !_end && DateTime.UtcNow - x.Item4 < TimeSpan.FromMinutes(2)) { _later.RemoveAll(y => y.Item2 == x.Item2); _later.Add(x); }
                }
                else if (_leftover == null && x.Item3 == "explorer" && DateTime.UtcNow - x.Item4 > TimeSpan.FromSeconds(60)) { _leftover = new EventWaitHandle(false, EventResetMode.ManualReset, AgentControl.LeftoverEvent); _log.Warn("File Explorer does not let go of the earlier controls. Folders have the look of Windows until it restarts."); }
            }
            if (_leftover != null && !_later.Any(x => x.Item3 == "explorer")) { _leftover.Dispose(); _leftover = null; }
        }
        static bool Elevated(IntPtr p) { if (!OpenProcessToken(p, 8, out var t)) return true; try { return !GetTokenInformation(t, 20, out var v, 4, out _) || v != 0; } finally { CloseHandle(t); } }
        void Watch(IntPtr p, uint pid, string name)
        {
            var t = new Thread(() =>
            {
                while (!_end && WaitForSingleObject(p, 1000) != 0) { } bool ended = WaitForSingleObject(p, 0) == 0; uint code = 0; if (ended) GetExitCodeProcess(p, out code); CloseHandle(p); lock (_styled) _styled.Remove(pid);
                if (!ended || code < 0x80000000 || code == 0xFFFFFFFF || code == 0xC000013A || code == 0x40010004) return; lock (_styled) { _bad = new HashSet<string>(_bad) { name }; try { Json.Save(_file, new Memory { Build = Compatibility.FullBuild, Programs = _bad.ToList() }); } catch (IOException) { } }
                _log.Error(name + " ended with error 0x" + code.ToString("X8") + " while it was styled. It keeps its own look on this Windows build from now on; Repair allows it again.");
            }, 128 * 1024) { IsBackground = true }; t.Start();
        }
        /// <summary>Takes the library out of every program and waits for it, so that its file can be replaced.</summary>
        public void Dispose()
        {
            _exit.Set(); _end = true; Win.UnhookWinEvent(_hook); _work.CompleteAdding(); _thread.Join(1500); _leftover?.Dispose(); uint[] all; lock (_styled) all = _styled.ToArray(); for (int t = 0; t < 40 && all.Any(Present); t++) Thread.Sleep(100); if (all.Any(Present)) _log.Warn("Some programs still hold the Aero controls."); _exit.Dispose();
        }
    }
}
