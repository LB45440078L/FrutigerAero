using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace FrutigerAero.Search
{
    /// <summary>Owns the index: loads the saved copy at once, reads the disk again in the background, then follows changes as they happen.</summary>
    public sealed class SearchService : IDisposable
    {
        readonly string _file; readonly Log _log; readonly string[] _roots, _skip; readonly HashSet<string> _skipSet; readonly CancellationTokenSource _stop = new CancellationTokenSource();
        readonly List<FileSystemWatcher> _watch = new List<FileSystemWatcher>(); readonly HashSet<string> _dirty = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly Timer _settle; Thread _work; volatile bool _building, _again, _unsaved, _disposed;
        public FileIndex Index { get; private set; }
        public bool Building => _building;
        public int Progress { get; private set; }
        /// <summary>Raised on a background thread when the contents or the state changed.</summary>
        public event Action Changed;

        public SearchService(ProductPaths p, Settings s, Log log = null)
        {
            _file = IndexFile(p); _log = log; _roots = Roots(s); _skip = s.SearchSkip.ToArray(); _skipSet = new HashSet<string>(_skip, StringComparer.OrdinalIgnoreCase); _settle = new Timer(_ => Flush());
        }
        public static string IndexFile(ProductPaths p) => Path.Combine(p.Data, "search.index");
        /// <summary>The folders the user chose, or their own folder and every other fixed drive.</summary>
        public static string[] Roots(Settings s)
        {
            if (s.SearchFolders.Count > 0) return FileIndex.Normalise(s.SearchFolders);
            var system = Path.GetPathRoot(Environment.SystemDirectory); var l = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
            foreach (var d in DriveInfo.GetDrives()) if (d.DriveType == DriveType.Fixed && !d.Name.Equals(system, StringComparison.OrdinalIgnoreCase) && d.IsReady) l.Add(d.Name); return FileIndex.Normalise(l);
        }

        /// <param name="maxAge">The saved copy is used without reading the disk again when it is younger than this.</param>
        /// <param name="follow">Keep watching for changes. Aero Start only looks briefly and does not need it.</param>
        public void Start(TimeSpan maxAge, bool follow = true)
        {
            _work = new Thread(() =>
            {
                try { Index = FileIndex.Load(_file, _roots, _skip); if (Index != null) Changed?.Invoke(); if (follow) Watch(); if (Index == null || DateTime.UtcNow - Index.Built > maxAge) Rebuild(); }
                catch (OperationCanceledException) { } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _log?.Error("Search index", e); }
            }) { IsBackground = true, Name = "Search service" }; _work.Start();
        }
        public void Rebuild()
        {
            if (_building) { _again = true; return; } _building = true; Changed?.Invoke();
            try
            {
                do
                {
                    _again = false; var t = System.Diagnostics.Stopwatch.StartNew(); var last = 0L; var x = FileIndex.Build(_roots, _skip, _stop.Token, n => { Progress = n; if (t.ElapsedMilliseconds - last > 200) { last = t.ElapsedMilliseconds; Changed?.Invoke(); } });
                    Index = x; _log?.Info("Search index: " + x.Count + " items in " + t.ElapsedMilliseconds + " ms"); x.Save(_file); _unsaved = false;
                } while (_again && !_disposed);
            }
            finally { _building = false; Changed?.Invoke(); }
            _settle.Change(0, Timeout.Infinite); // changes that arrived while the disk was being read
        }

        void Watch()
        {
            foreach (var r in _roots)
            {
                if (_disposed || !Directory.Exists(r)) continue;
                var w = new FileSystemWatcher(r) { IncludeSubdirectories = true, InternalBufferSize = 65536, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
                w.Created += (s, e) => Dirty(e.FullPath); w.Deleted += (s, e) => Dirty(e.FullPath); w.Changed += (s, e) => Dirty(e.FullPath); w.Renamed += (s, e) => { Dirty(e.OldFullPath); Dirty(e.FullPath); };
                w.Error += (s, e) => ThreadPool.QueueUserWorkItem(_ => { try { Rebuild(); } catch (OperationCanceledException) { } }); // too many changes at once to follow one by one
                try { w.EnableRaisingEvents = true; _watch.Add(w); } catch (Exception e) when (e is IOException || e is ArgumentException) { w.Dispose(); _log?.Warn("Cannot follow changes in " + r); }
            }
        }
        void Dirty(string path)
        {
            var dir = Path.GetDirectoryName(path); if (dir == null) return; var root = _roots.FirstOrDefault(r => dir.StartsWith(r, StringComparison.OrdinalIgnoreCase)); if (root == null) return;
            foreach (var part in dir.Substring(root.Length).Split('\\')) if (_skipSet.Contains(part)) return; // only below the chosen folder: the folder itself may lie inside a skipped one
            lock (_dirty) { bool first = _dirty.Count == 0; _dirty.Add(dir); if (first) _settle.Change(350, Timeout.Infinite); }
        }
        void Flush()
        {
            if (_disposed || _building) return; string[] d; lock (_dirty) { if (_dirty.Count == 0) return; d = _dirty.ToArray(); _dirty.Clear(); } var x = Index; if (x == null) return;
            if (d.Length > 400) { try { Rebuild(); } catch (OperationCanceledException) { } return; } if (x.Sync(d)) { _unsaved = true; Changed?.Invoke(); }
        }
        public void Dispose()
        {
            if (_disposed) return; _disposed = true; _stop.Cancel(); foreach (var w in _watch) w.Dispose(); _settle.Dispose(); _work?.Join(2000);
            if (_unsaved && !_building) try { Index?.Save(_file); } catch (IOException) { }
        }
    }

    /// <summary>Search inside files, using the index Windows already keeps. Only folders Windows indexes are covered.</summary>
    public static class ContentSearch
    {
        public static string Sql(string text, int limit, string scope = null)
        {
            var words = new string((text ?? "").Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : ' ').ToArray()).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0) return null; // letters and digits only, so nothing can escape the quotes
            var b = new StringBuilder("SELECT TOP " + limit + " System.ItemPathDisplay, System.Size, System.DateModified FROM SystemIndex WHERE SCOPE='file:" + (scope == null ? "" : scope.Replace("'", "''").Replace('\\', '/')) + "' AND CONTAINS(System.Search.Contents, '");
            return b.Append(string.Join(" AND ", words.Select(w => "\"" + w + "*\""))).Append("') ORDER BY System.Search.Rank DESC").ToString();
        }
        /// <summary>Returns null when Windows Search is switched off or does not answer.</summary>
        public static List<Hit> Find(string text, int limit, string scope = null)
        {
            var sql = Sql(text, limit, scope); var r = new List<Hit>(); if (sql == null) return r;
            try
            {
                using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"))
                {
                    c.Open(); using (var cmd = new OleDbCommand(sql, c) { CommandTimeout = 10 }) using (var d = cmd.ExecuteReader())
                        while (d.Read()) { var p = d[0] as string; if (string.IsNullOrEmpty(p) || p.Length < 4 || p[1] != ':') continue; r.Add(new Hit { Name = Path.GetFileName(p), Folder = Path.GetDirectoryName(p), Size = d[1] is DBNull ? 0 : Convert.ToInt64(d[1]), Modified = d[2] is DateTime t ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime() : default }); }
                }
                return r;
            }
            catch (Exception e) when (e is OleDbException || e is InvalidOperationException || e is System.Runtime.InteropServices.COMException) { return null; }
        }
    }
}
