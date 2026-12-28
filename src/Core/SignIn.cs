using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace FrutigerAero
{
    /// <summary>
    /// Starts the theme together with the desktop. Windows works through the Run key one program after the other and waits for each; the theme, last in the row,
    /// once came 72 seconds after signing in. A task of the user's own starts at once. The entry in the Run key stays: it is what Settings and the Task Manager
    /// show, it is respected when the user turns it off there, and it is the way in where Windows allows no task.
    /// </summary>
    public sealed class SignInFacet : IFacet
    {
        readonly ProductPaths _p; readonly Log _log; public SignInFacet(ProductPaths p, Log log) { _p = p; _log = log; }
        public string Id => "SignIn"; public bool Wanted(Settings s) => s.NeedsAgent; public Dictionary<string, string> Capture() => new Dictionary<string, string> { ["task"] = "none" }; // the name is ours alone
        public void Apply(Settings s, IReadOnlyDictionary<string, string> o) { if (_p.CustomData || !File.Exists(_p.AgentExe)) return; try { SignIn.Register(_p.AgentExe); } catch (Exception e) when (SignIn.Odd(e)) { _log.Warn("Windows allows no task at sign-in, so the theme starts with the other programs: " + e.Message); } }
        public void Restore(IReadOnlyDictionary<string, string> o) { if (_p.CustomData) return; try { SignIn.Remove(); } catch (Exception e) when (SignIn.Odd(e)) { _log.Warn("Task at sign-in: " + e.Message); } }
    }

    public static class SignIn
    {
        public const string Argument = "/signin", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        internal static bool Odd(Exception e) => e is COMException || e is UnauthorizedAccessException || e is IOException || e is InvalidCastException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || e is System.Reflection.TargetInvocationException;
        static string Sid { get { using (var me = WindowsIdentity.GetCurrent()) return me.User.Value; } }
        /// <summary>Every user of the PC has a task of their own, so the name says whose it is.</summary>
        public static string TaskName(string sid) => "Frutiger Aero " + sid;
        /// <summary>No administrator rights, no time limit, also on battery, and with ordinary priority: tasks otherwise run below everything else.</summary>
        public static string Definition(string exe, string sid) => "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><RegistrationInfo><Description>Starts the Frutiger Aero look when you sign in. Turn it off in the Aero Control Panel or under Settings, Apps, Startup.</Description></RegistrationInfo>"
            + "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + "</UserId></LogonTrigger></Triggers><Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>"
            + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>"
            + "<Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(exe) + "</Command><Arguments>" + Argument + "</Arguments></Exec></Actions></Task>";
        static dynamic Folder() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); return s.GetFolder("\\"); }
        public static void Register(string exe, string name = null) { var sid = Sid; Folder().RegisterTask(name ?? TaskName(sid), Definition(exe, sid), 6, null, null, 3, null); } // 6 create or update, 3 with the user's own sign-in
        public static bool Registered(string name = null) { try { Folder().GetTask(name ?? TaskName(Sid)); return true; } catch (Exception e) when (e is FileNotFoundException || Odd(e)) { return false; } }
        public static void Remove(string name = null) { if (Registered(name)) Folder().DeleteTask(name ?? TaskName(Sid), 0); }

        /// <summary>False when the theme is off, or when the user has turned its start off in Settings or the Task Manager.</summary>
        public static bool Allowed(Func<string, string, object> read = null)
        {
            read = read ?? ((k, n) => { using (var x = Registry.CurrentUser.OpenSubKey(k)) return x?.GetValue(n); }); if (!(read(Planner.Run, Planner.RunValue) is string)) return false; return !(read(Approved, Planner.RunValue) is byte[] b && b.Length > 0 && (b[0] & 1) != 0);
        }

        // --- the first seconds ---------------------------------------------------------------------------------------------
        /// <summary>The desktop and the taskbar of Windows are there, in their full size.</summary>
        public static bool DesktopReady => Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Progman", null) != IntPtr.Zero && Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) is IntPtr t && t != IntPtr.Zero && Native.GetWindowRect(t, out var r) && r.Width > 200;
        /// <summary>A task starts before Explorer has drawn anything. True as soon as the desktop is there.</summary>
        public static bool WaitForDesktop(TimeSpan most, Func<bool> ready = null) { ready = ready ?? (() => DesktopReady); var t = Stopwatch.StartNew(); while (!ready()) { if (t.Elapsed > most) return false; Thread.Sleep(50); } return true; }
        [DllImport("kernel32.dll")] static extern bool IsProcessInJob(IntPtr p, IntPtr job, out bool yes); [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        /// <summary>Windows keeps a task and everything that it starts together, and may end them together. Programs opened from Aero Start must not belong to that.</summary>
        public static bool Bound => IsProcessInJob(GetCurrentProcess(), IntPtr.Zero, out var y) && y;
        /// <summary>Lets Explorer start the program, as if the user had opened it. False when Explorer does not answer.</summary>
        public static bool ThroughExplorer(string exe, string args = "")
        {
            for (int i = 0; i < 20; i++)
            {
                try { dynamic all = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); int h = 0; object none = null; dynamic desk = all.FindWindowSW(0, none, 8, ref h, 1); if (desk != null) { desk.Document.Application.ShellExecute(exe, args, Path.GetDirectoryName(exe), "", 1); return true; } }
                catch (Exception e) when (Odd(e)) { }
                Thread.Sleep(100);
            }
            return false;
        }
    }
}
