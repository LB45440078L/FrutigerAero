using System;
using System.IO;

namespace FrutigerAero
{
    public sealed class Log
    {
        readonly string _file; readonly object _gate = new object();
        public Log(string file) { _file = file; }
        public string FilePath => _file;
        public void Info(string m) => Write("INFO ", m);
        public void Warn(string m) => Write("WARN ", m);
        public void Error(string m, Exception e = null) => Write("ERROR", e == null ? m : m + " :: " + e.GetType().Name + ": " + e.Message);
        void Write(string level, string m)
        {
            if (_file == null) return;
            lock (_gate)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_file));
                    var fi = new FileInfo(_file);
                    if (fi.Exists && fi.Length > 512 * 1024) { File.Copy(_file, _file + ".old", true); File.Delete(_file); }
                    File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {m}{Environment.NewLine}");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Every location the product uses. All of them are per user, except the read-only install folder.</summary>
    public sealed class ProductPaths
    {
        public string Install { get; }
        public string Data { get; }
        readonly bool _customData; public bool CustomData => _customData;
        public ProductPaths(string install = null, string data = null)
        {
            data = data ?? Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA"); // lets the interface tests run beside a real installation
            _customData = data != null;
            Install = install ?? Path.GetDirectoryName(typeof(ProductPaths).Assembly.Location);
            Data = data ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrutigerAero");
        }
        public string Assets => Path.Combine(Install, "Assets");
        public string Wallpapers => Path.Combine(Assets, "Wallpapers");
        public string Icons => Path.Combine(Assets, "Icons");
        public string Cursors => Path.Combine(Assets, "Cursors");
        public string Sounds => Path.Combine(Assets, "Sounds");
        public string AgentExe => Path.Combine(Install, "FrutigerAero.Agent.exe");
        public string StartExe => Path.Combine(Install, "AeroStart.exe");
        public string AppExe => Path.Combine(Install, "FrutigerAero.exe");
        public string Screensaver => Path.Combine(Install, "AeroBubbles.scr");
        public string SettingsFile => Path.Combine(Data, "settings.json");
        public string StateFile => Path.Combine(Data, "state.json");
        public string BaselineFile => Path.Combine(Data, "backup", "baseline.json");
        public string BackupDir => Path.Combine(Data, "backup");
        public string LogDir => Path.Combine(Data, "logs");
        public string MainLog => Path.Combine(LogDir, "frutigeraero.log");
        public string AgentMarker => Path.Combine(Data, "agent.running");
        /// <summary>Real installs publish to the user's Themes folder; a custom data folder (tests) keeps the file to itself.</summary>
        public string ThemeFile => Path.Combine(_customData ? Data : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Themes"), "FrutigerAero.theme");
    }
}
