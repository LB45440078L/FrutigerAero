using System;
using System.IO;
using System.Linq;
using System.Text;

namespace FrutigerAero
{
    /// <summary>The command line shared by aeroctl, the settings application and the installer.</summary>
    public static class CommandRunner
    {
        public const string Usage =
"Frutiger Aero command line\r\n\r\n  status             Show what is active and whether anything has drifted\r\n  apply [profile]    Apply a profile, or the saved settings\r\n  repair             Apply the saved settings again and re-enable the agent\r\n  restore            Bring back your original Windows appearance\r\n  uninstall-cleanup  Restore, then remove this user's Frutiger Aero files\r\n  check              Run the compatibility checks\r\n  stop-agent         Stop the glass agent until the next sign-in\r\n  profiles           List the profiles\r\n  updates            Ask GitHub whether there is a newer version\r\n";

        public static int Run(string[] args, ThemeEngine e, Action<string> o)
        {
            var cmd = args.Length == 0 ? "help" : args[0].TrimStart('/', '-').ToLowerInvariant(); var rest = string.Join(" ", args.Skip(1));
            switch (cmd)
            {
                case "status":
                    var st = e.State; o("State:    " + st.Phase + (st.Profile.Length > 0 ? " (" + Profiles.Canonical(st.Profile) + ", " + st.When + ")" : "")); o("Windows:  " + Compatibility.OsName + " build " + Compatibility.FullBuild); o("Agent:    " + (AgentControl.IsRunning ? "running" : "not running") + (st.AgentDisabledOnBuild.Length > 0 ? ", turned off on build " + st.AgentDisabledOnBuild : ""));
                    o("Backup:   " + (File.Exists(e.Paths.BaselineFile) ? e.Paths.BaselineFile : "none")); foreach (var d in e.Drift()) o("Changed since applied: " + d); foreach (var p in st.Problems) o("Problem:  " + p); if (st.ExplorerRestartPending) o("File Explorer needs a restart, or sign out and in, to finish the last change."); return 0;
                case "profiles": foreach (var n in Profiles.Names) o(n.PadRight(15) + Profiles.Describe(n)); return 0;
                case "updates": try { var u = System.Threading.Tasks.Task.Run(() => new Updates(e.Paths).Look()).GetAwaiter().GetResult(); o(u == null ? "You have the newest version, " + Updates.Own + "." : "Version " + u.Version + " is available: " + u.Page); return 0; } catch (Updates.Problem x) { o(x.Message); return 1; }
                case "check": var c = Compatibility.Run(); foreach (var x in c) o("[" + x.Level.ToString().ToUpperInvariant().PadRight(5) + "] " + x.Title + ": " + x.Detail); return c.Any(x => x.Level == Level.Block) ? 2 : 0;
                case "apply":
                    Settings s; if (rest.Length == 0) s = e.LoadSettings();
                    else { var name = Profiles.Names.FirstOrDefault(n => n.Equals(Profiles.Canonical(rest), StringComparison.OrdinalIgnoreCase)); if (name == null) { o("Unknown profile: " + rest); return 1; } s = name == Profiles.Custom ? e.LoadSettings() : Profiles.Create(name); }
                    return Print(e.Apply(s, x => o("  " + x)), o);
                case "repair": return Print(e.Repair(x => o("  " + x)), o);
                case "restore": return Print(e.Restore(x => o("  " + x)), o);
                case "uninstall-cleanup":
                    int unsent = MailTraces.Remove(e.Paths); if (unsent > 0) o(unsent + " message(s) that were never sent are in Documents, Rescued by Frutiger Aero.");
                    var web = Web.BrowserData.Folder(e.Paths); if (Directory.Exists(web)) MailTraces.Drop(web); // favourites are files of the user in the Favourites folder and stay
                    var r = e.Restore(x => o("  " + x)); if (SharedIcons.Active && SharedIcons.Run(e.Paths, false) != SharedIcons.Done) o("The icons shared by all users were not put back, or not all of them. Their files are in ProgramData\\FrutigerAero."); if (r.Success) e.Purge();
                    else foreach (var f in new[] { "Restore-WindowsLook.ps1", "Restore Windows look.cmd" }) // the backup stays, so leave the tool that can finish the job
                    { var src = Path.Combine(e.Paths.Install, f); if (File.Exists(src)) File.Copy(src, Path.Combine(e.Paths.Data, f), true); }
                    return Print(r, o);
                case "installer-apply": return InstallerApply(rest, e, o);
                case "keep-shell": ExplorerControl.KeepAlive(e.Log, TimeSpan.FromSeconds(120)); return 0;
                case "stop-agent": AgentControl.Stop(e.Log, true); return AgentControl.IsRunning ? 1 : 0;
                default: o(Usage); return cmd == "help" ? 0 : 1;
            }
        }
        /// <summary>First install applies the chosen profile; upgrade and repair keep whatever the user has now.</summary>
        static int InstallerApply(string profile, ThemeEngine e, Action<string> o)
        {
            ExplorerControl.KeepAlive(e.Log, TimeSpan.Zero); // the wallpaper needs Explorer, and so does the user
            var lines = new StringBuilder(); void Both(string x) { o(x); lines.AppendLine(x); }
            Both("Frutiger Aero installation report - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")); Both("Version " + typeof(CommandRunner).Assembly.GetName().Version.ToString(3) + " in " + e.Paths.Install);
            foreach (var x in Compatibility.Run()) Both("[" + x.Level + "] " + x.Title + ": " + x.Detail);
            int code = 0; bool active = e.State.Phase == EngineState.Applied; var name = Profiles.Names.FirstOrDefault(n => n.Equals(Profiles.Canonical(profile), StringComparison.OrdinalIgnoreCase)); // an update passes "keep": whoever has turned the theme off finds it off
            if (active) code = Print(e.Repair(), Both); else if (name == null) Both("Installed without changing how Windows looks."); else code = Print(e.Apply(Profiles.Create(name)), Both);
            Directory.CreateDirectory(e.Paths.LogDir); File.WriteAllText(Path.Combine(e.Paths.LogDir, "install-report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt"), lines.ToString());
            var app = Path.Combine(e.Paths.Install, "FrutigerAero.exe"); if (File.Exists(app) && !e.Paths.CustomData) try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app, "/quiet keep-shell") { UseShellExecute = false })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { } // looks on while setup finishes
            return code;
        }
        static int Print(EngineResult r, Action<string> o) { foreach (var p in r.Problems) o("  ! " + p); o(r.Message); if (r.NeedsExplorerRestart) o("Restart File Explorer, or sign out and in, to finish."); return r.Success ? 0 : 1; }
    }
}
