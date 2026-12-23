using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace FrutigerAero.Search
{
    public struct Hit
    {
        public int Id, Score; public string Name, Folder; public bool IsFolder; public long Size; public DateTime Modified;
        public string FullPath => Path.Combine(Folder, Name);
        public string Extension => IsFolder ? "" : Path.GetExtension(Name);
    }
    public sealed class SearchResult { public List<Hit> Hits = new List<Hit>(); public int Total; public double Milliseconds; }

    /// <summary>
    /// File and folder names of chosen folders, held in flat arrays: about 75 bytes for each item, and a million names are
    /// scanned in a few hundredths of a second. A parent always has a lower number than its children, which lets whole-tree questions
    /// (is it inside this folder, was a folder above it deleted) be answered in one forward pass.
    /// </summary>
    public sealed unsafe class FileIndex
    {
        const byte Dir = 1, Gone = 2, Root = 4; const int Magic = 0x31584146; // "FAX1"
        int _n; int[] _parent = new int[1024], _off = new int[1024]; ushort[] _len = new ushort[1024]; long[] _size = new long[1024]; uint[] _time = new uint[1024]; byte[] _flags = new byte[1024];
        char[] _pool = new char[16384]; int _used; int _live;
        readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim(); readonly HashSet<string> _skip;
        public string[] Roots { get; private set; }
        public string[] Skip { get; private set; }
        public DateTime Built { get; private set; }
        public int Count => _live;

        FileIndex(IEnumerable<string> roots, IEnumerable<string> skip) { Roots = Normalise(roots); Skip = skip.ToArray(); _skip = new HashSet<string>(Skip, StringComparer.OrdinalIgnoreCase); }

        /// <summary>Full paths without duplicates, and without folders that are already inside another one.</summary>
        public static string[] Normalise(IEnumerable<string> roots)
        {
            var l = roots.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => { var f = Path.GetFullPath(r); return f.Length > 3 ? f.TrimEnd('\\') : f; }).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r => r.Length).ToList(); var o = new List<string>();
            foreach (var r in l) if (!o.Any(x => Inside(r, x))) o.Add(r); return o.ToArray();
        }
        static bool Inside(string path, string folder) => path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        // --- reading folders ------------------------------------------------------------------------------------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct FindData { public uint Attributes; public long Created, Accessed, Written; public uint SizeHigh, SizeLow, Tag, Reserved; public fixed char Name[260]; public fixed char Alternate[14]; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string p, int level, out FindData d, int op, IntPtr f, int flags);
        [DllImport("kernel32.dll")] static extern bool FindNextFileW(IntPtr h, out FindData d); [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        struct Item { public string Name; public bool Dir; public long Size; public uint Time; }
        static readonly long Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc();

        /// <summary>One folder's contents. Links to other places are listed but never followed; cloud placeholders are normal files here and are not downloaded.</summary>
        bool List(string folder, List<Item> into)
        {
            into.Clear(); var h = FindFirstFileExW(@"\\?\" + folder.TrimEnd('\\') + @"\*", 1, out var d, 0, IntPtr.Zero, 2); if (h == new IntPtr(-1)) { int e = Marshal.GetLastWin32Error(); return e == 5 || e == 21; } // no access: treat as empty
            try
            {
                do
                {
                    int l = 0; while (l < 260 && d.Name[l] != 0) l++; if (d.Name[0] == '.' && (l == 1 || l == 2 && d.Name[1] == '.')) continue;
                    bool dir = (d.Attributes & 0x10) != 0, link = (d.Attributes & 0x400) != 0 && (d.Tag & 0x20000000) != 0; var name = new string(d.Name, 0, l); if (dir && _skip.Contains(name)) continue;
                    if ((d.Attributes & 6) == 6) continue; // hidden system items
                    long t = (d.Written - Epoch) / 10000000; into.Add(new Item { Name = name, Dir = dir && !link, Size = dir ? 0 : (long)d.SizeHigh << 32 | d.SizeLow, Time = t < 0 ? 0 : t > uint.MaxValue ? uint.MaxValue : (uint)t });
                } while (FindNextFileW(h, out d));
            }
            finally { FindClose(h); }
            return true;
        }

        int Add(int parent, string name, byte flags, long size, uint time)
        {
            if (_n == _parent.Length) { int c = _n * 2; Array.Resize(ref _parent, c); Array.Resize(ref _off, c); Array.Resize(ref _len, c); Array.Resize(ref _size, c); Array.Resize(ref _time, c); Array.Resize(ref _flags, c); }
            if (_used + name.Length > _pool.Length) Array.Resize(ref _pool, Math.Max(_pool.Length * 2, _used + name.Length));
            name.CopyTo(0, _pool, _used, name.Length); int i = _n++; _parent[i] = parent; _off[i] = _used; _len[i] = (ushort)name.Length; _size[i] = size; _time[i] = time; _flags[i] = flags; _used += name.Length; _live++; return i;
        }

        public static FileIndex Build(IEnumerable<string> roots, IEnumerable<string> skip, CancellationToken stop = default, Action<int> progress = null)
        {
            var x = new FileIndex(roots, skip); var start = new List<KeyValuePair<int, string>>();
            foreach (var r in x.Roots) if (Directory.Exists(r)) start.Add(new KeyValuePair<int, string>(x.Add(-1, r, Dir | Root, 0, 0), r)); x.Walk(start, stop, progress); x.Built = DateTime.UtcNow; return x;
        }
        void Walk(List<KeyValuePair<int, string>> start, CancellationToken stop, Action<int> progress)
        {
            if (start.Count == 0) return; var todo = new ConcurrentStack<KeyValuePair<int, string>>(start); int open = start.Count; var gate = new object(); int workers = Math.Max(2, Math.Min(8, Environment.ProcessorCount));
            void Work()
            {
                var items = new List<Item>(256); var more = new List<KeyValuePair<int, string>>(); var wait = new SpinWait();
                while (Volatile.Read(ref open) > 0 && !stop.IsCancellationRequested)
                {
                    if (!todo.TryPop(out var w)) { wait.SpinOnce(); continue; } wait.Reset();
                    List(w.Value, items); more.Clear();
                    lock (gate) { foreach (var i in items) { int id = Add(w.Key, i.Name, i.Dir ? Dir : (byte)0, i.Size, i.Time); if (i.Dir) more.Add(new KeyValuePair<int, string>(id, w.Value.TrimEnd('\\') + "\\" + i.Name)); } if (progress != null && (w.Key & 255) == 0) progress(_n); }
                    if (more.Count > 0) { Interlocked.Add(ref open, more.Count); todo.PushRange(more.ToArray()); }
                    Interlocked.Decrement(ref open);
                }
            }
            var ts = Enumerable.Range(0, workers).Select(_ => { var t = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "File index" }; t.Start(); return t; }).ToList(); foreach (var t in ts) t.Join(); stop.ThrowIfCancellationRequested();
        }

        // --- keeping up with changes ----------------------------------------------------------------------------
        /// <summary>Reads the given folders again and applies the differences. Returns true when anything changed.</summary>
        public bool Sync(IEnumerable<string> folders)
        {
            var want = Normalise2(folders); if (want.Count == 0) return false; var fresh = new List<KeyValuePair<int, string>>(); bool changed = false; _lock.EnterWriteLock();
            try
            {
                foreach (var f in want)
                {
                    int id = Find(f); if (id < 0) continue; var items = new List<Item>(); if (!List(f, items)) { changed |= Remove(id); continue; }
                    var now = new Dictionary<string, Item>(StringComparer.Ordinal); foreach (var i in items) now[i.Name] = i;
                    for (int c = id + 1, end = _n; c < end; c++)
                    {
                        if (_parent[c] != id || (_flags[c] & Gone) != 0) continue; var name = new string(_pool, _off[c], _len[c]);
                        if (now.TryGetValue(name, out var i) && i.Dir == ((_flags[c] & Dir) != 0)) { if (_size[c] != i.Size || _time[c] != i.Time) { _size[c] = i.Size; _time[c] = i.Time; changed = true; } now.Remove(name); } else changed |= Remove(c);
                    }
                    foreach (var i in now.Values) { int nid = Add(id, i.Name, i.Dir ? Dir : (byte)0, i.Size, i.Time); changed = true; if (i.Dir) fresh.Add(new KeyValuePair<int, string>(nid, f.TrimEnd('\\') + "\\" + i.Name)); }
                }
                Walk(fresh, CancellationToken.None, null);
            }
            finally { _lock.ExitWriteLock(); }
            return changed;
        }
        static List<string> Normalise2(IEnumerable<string> f) => f.Where(x => !string.IsNullOrEmpty(x)).Select(x => x.Length > 3 ? x.TrimEnd('\\') : x).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x.Length).ToList();
        bool Remove(int id)
        {
            if ((_flags[id] & (Gone | Root)) != 0) return false; _flags[id] |= Gone; _live--; if ((_flags[id] & Dir) == 0) return true;
            for (int c = id + 1; c < _n; c++) if ((_flags[c] & Gone) == 0 && _parent[c] >= id && (_flags[_parent[c]] & Gone) != 0) { _flags[c] |= Gone; _live--; } return true;
        }
        /// <summary>The number of a folder, or -1. Walks down from the root it lies in.</summary>
        int Find(string path)
        {
            for (int r = 0; r < _n && (_flags[r] & Root) != 0; r++)
            {
                var root = new string(_pool, _off[r], _len[r]); if (path.Equals(root, StringComparison.OrdinalIgnoreCase)) return r; if (!Inside(path, root)) continue;
                int at = r; foreach (var part in path.Substring(root.TrimEnd('\\').Length + 1).Split('\\')) { int next = -1; for (int c = at + 1; c < _n; c++) if (_parent[c] == at && (_flags[c] & (Dir | Gone)) == Dir && _len[c] == part.Length && string.Compare(new string(_pool, _off[c], _len[c]), part, StringComparison.OrdinalIgnoreCase) == 0) { next = c; break; } if (next < 0) return -1; at = next; }
                return at;
            }
            return -1;
        }
        string PathOf(int id) { var parts = new List<string>(); for (; id >= 0; id = _parent[id]) parts.Add(new string(_pool, _off[id], _len[id])); parts.Reverse(); return parts.Count == 1 ? parts[0] : parts[0].TrimEnd('\\') + "\\" + string.Join("\\", parts.Skip(1)); }

        // --- searching ------------------------------------------------------------------------------------------
        static int IndexOf(char* p, int n, char[] w, char[] fold)
        {
            int last = n - w.Length; fixed (char* f = fold) fixed (char* q = w) { char first = q[0]; for (int i = 0; i <= last; i++) { if (f[p[i]] != first) continue; int k = 1; while (k < w.Length && f[p[i + k]] == q[k]) k++; if (k == w.Length) return i; } } return -1;
        }
        static bool Like(char* p, int n, char[] w, char[] fold)
        {
            int i = 0, j = 0, star = -1, mark = 0; while (i < n) { if (j < w.Length && (w[j] == '?' || w[j] == fold[p[i]]) && w[j] != '*') { i++; j++; } else if (j < w.Length && w[j] == '*') { star = j++; mark = i; } else if (star >= 0) { j = star + 1; i = ++mark; } else return false; } while (j < w.Length && w[j] == '*') j++; return j == w.Length;
        }

        public SearchResult Search(Query q, int limit = 1000, CancellationToken stop = default)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var res = new SearchResult(); if (q.IsEmpty && q.Scope == null) return res; _lock.EnterReadLock();
            try
            {
                int n = _n; var fold = Query.Table; var words = q.Words.Select(w => w.ToCharArray()).ToArray(); var not = q.Not.Select(w => w.ToCharArray()).ToArray(); var pat = q.Patterns.Select(w => w.ToCharArray()).ToArray(); var ins = q.In.Select(w => w.ToCharArray()).ToArray();
                var ext = new HashSet<string>(q.Extensions); if (Query.KindExtensions.TryGetValue(q.Kind, out var ke)) { if (ext.Count == 0) ext.UnionWith(ke); else ext.IntersectWith(ke); if (ext.Count == 0) return res; }
                uint from = Secs(q.From, 0), to = Secs(q.To, uint.MaxValue); uint now = Secs(DateTime.Now, 0); int all = (1 << Math.Min(words.Length, 30)) - 1; string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                // One pass over the folders: which words each folder path contains, whether it is in scope, and whether it is inside the user's own folder.
                var mask = new int[n]; var state = new byte[n]; int scope = q.Scope == null ? -1 : Find(q.Scope.Length > 3 ? q.Scope.TrimEnd('\\') : q.Scope); if (q.Scope != null && scope < 0) return res; int own = Find(profile);
                fixed (char* pool = _pool)
                {
                    for (int i = 0; i < n; i++)
                    {
                        if ((_flags[i] & (Dir | Gone)) != Dir) continue; int par = _parent[i]; int m = par >= 0 ? mask[par] : 0; byte s = par >= 0 ? state[par] : (byte)0; char* p = pool + _off[i]; int l = _len[i];
                        if ((_flags[i] & Root) == 0) for (int w = 0; w < words.Length && w < 30; w++) if ((m & 1 << w) == 0 && IndexOf(p, l, words[w], fold) >= 0) m |= 1 << w;
                        if (i == scope) s |= 1; if (i == own) s |= 2; int need = 0; foreach (var w in ins) if (IndexOf(p, l, w, fold) >= 0) need++; if (need > 0) s = (byte)Math.Min(255, s + need * 4); mask[i] = m; state[i] = s;
                    }
                }
                var found = new ConcurrentBag<List<long>>(); int chunk = Math.Max(4096, n / (Environment.ProcessorCount * 4) + 1);
                Parallel.For(0, (n + chunk - 1) / chunk, new ParallelOptions { CancellationToken = stop }, c =>
                {
                    var mine = new List<long>();
                    fixed (char* pool = _pool) for (int i = c * chunk, end = Math.Min(n, i + chunk); i < end; i++)
                    {
                        byte fl = _flags[i]; if ((fl & (Gone | Root)) != 0) continue; bool dir = (fl & Dir) != 0; int par = _parent[i]; byte st = state[par];
                        if (q.Kind == Kind.Folder && !dir) continue; if (scope >= 0 && (st & 1) == 0) continue; if (ins.Length > 0 && st >> 2 < ins.Length) continue;
                        if (from > 0 && _time[i] < from || _time[i] >= to && to != uint.MaxValue) continue; if (q.MinSize >= 0 && (dir || _size[i] < q.MinSize) || q.MaxSize >= 0 && (dir || _size[i] > q.MaxSize)) continue;
                        char* p = pool + _off[i]; int l = _len[i], stem = l; if (!dir) for (int k = l - 1; k > 0; k--) if (p[k] == '.') { stem = k; break; }
                        if (ext.Count > 0) { if (dir || stem == l || l - stem > 12) continue; var e = new char[l - stem - 1]; for (int k = 0; k < e.Length; k++) e[k] = fold[p[stem + 1 + k]]; if (!ext.Contains(new string(e))) continue; }
                        int score = 0, hit = 0; bool ok = true;
                        for (int w = 0; w < words.Length; w++)
                        {
                            int at = IndexOf(p, l, words[w], fold); if (at < 0) { if ((mask[par] & 1 << w) != 0) { score += 4; continue; } ok = false; break; } int wl = words[w].Length; hit++;
                            score += at == 0 && (wl == stem || wl == l) ? 120 : at == 0 ? 70 : !char.IsLetterOrDigit(p[at - 1]) || char.IsLower(p[at - 1]) && char.IsUpper(p[at]) ? 45 : 20; if (at >= stem) score -= 15;
                        }
                        if (!ok || words.Length > 0 && hit == 0) continue; foreach (var w in not) if (IndexOf(p, l, w, fold) >= 0) { ok = false; break; } if (!ok) continue; foreach (var w in pat) if (!Like(p, l, w, fold)) { ok = false; break; } if (!ok) continue;
                        if (words.Length > 1) score /= words.Length; if (dir) score += 8; if ((st & 2) != 0) score += 14; if (now - _time[i] < 7 * 86400) score += 12; else if (now - _time[i] < 60 * 86400) score += 6; score += Math.Max(0, 10 - l / 6); mine.Add((long)score << 32 | (uint)i);
                    }
                    if (mine.Count > 0) found.Add(mine);
                });
                var total = found.Sum(f => f.Count); res.Total = total; var a = new long[total]; int o = 0; foreach (var f in found) { f.CopyTo(a, o); o += f.Count; }
                if (q.Sort == SortBy.Relevance) { if (total > limit * 4) a = Best(a, limit * 2); Array.Sort(a, (x, y) => { int c = (y >> 32).CompareTo(x >> 32); return c != 0 ? c : _time[(int)y].CompareTo(_time[(int)x]); }); }
                else if (q.Sort == SortBy.Date) Array.Sort(a, (x, y) => _time[(int)y].CompareTo(_time[(int)x])); else if (q.Sort == SortBy.Size) Array.Sort(a, (x, y) => _size[(int)y].CompareTo(_size[(int)x]));
                else { var names = a.Select(x => new string(_pool, _off[(int)x], _len[(int)x])).ToArray(); Array.Sort(names, a, StringComparer.CurrentCultureIgnoreCase); }
                var paths = new Dictionary<int, string>(); foreach (var x in a.Take(limit)) { int i = (int)x, par = _parent[i]; if (!paths.TryGetValue(par, out var folder)) paths[par] = folder = PathOf(par); res.Hits.Add(new Hit { Id = i, Score = (int)(x >> 32), Name = new string(_pool, _off[i], _len[i]), Folder = folder, IsFolder = (_flags[i] & Dir) != 0, Size = _size[i], Modified = DateTimeOffset.FromUnixTimeSeconds(_time[i]).LocalDateTime }); }
            }
            finally { _lock.ExitReadLock(); }
            res.Milliseconds = clock.Elapsed.TotalMilliseconds; return res;
        }
        static uint Secs(DateTime? d, uint none) { if (d == null) return none; var s = new DateTimeOffset(d.Value).ToUnixTimeSeconds(); return s < 0 ? 0 : (uint)s; }
        /// <summary>Keeps at least <paramref name="keep"/> of the best scores without sorting everything.</summary>
        static long[] Best(long[] a, int keep) { var h = new int[512]; int B(long x) => (int)Math.Max(0, Math.Min(511, x >> 32)); foreach (var x in a) h[B(x)]++; int t = 511, sum = 0; for (; t > 0; t--) { sum += h[t]; if (sum >= keep) break; } return a.Where(x => B(x) >= t).ToArray(); }

        // --- the copy on disk -----------------------------------------------------------------------------------
        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)); var tmp = file + ".tmp"; _lock.EnterReadLock();
            try
            {
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) using (var w = new BinaryWriter(f))
                {
                    w.Write(Magic); w.Write(Built.Ticks); w.Write(Roots.Length); foreach (var r in Roots) w.Write(r); w.Write(Skip.Length); foreach (var r in Skip) w.Write(r); w.Write(_n); w.Write(_used); w.Write(_live);
                    void Put(Array a, int bytes) { var b = new byte[bytes]; Buffer.BlockCopy(a, 0, b, 0, bytes); w.Write(b); } Put(_parent, _n * 4); Put(_off, _n * 4); Put(_len, _n * 2); Put(_size, _n * 8); Put(_time, _n * 4); Put(_flags, _n); Put(_pool, _used * 2); w.Write(Magic);
                }
            }
            finally { _lock.ExitReadLock(); }
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        }
        /// <summary>Reads a saved index, or returns null when it is missing, damaged or made for other folders.</summary>
        public static FileIndex Load(string file, IEnumerable<string> roots, IEnumerable<string> skip)
        {
            try
            {
                if (!File.Exists(file)) return null;
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20)) using (var r = new BinaryReader(f))
                {
                    if (r.ReadInt32() != Magic) return null; var built = new DateTime(r.ReadInt64(), DateTimeKind.Utc); string[] Strings() { int c = r.ReadInt32(); if (c < 0 || c > 10000) throw new InvalidDataException(); return Enumerable.Range(0, c).Select(_ => r.ReadString()).ToArray(); }
                    var x = new FileIndex(Strings(), Strings()) { Built = built }; if (!x.Roots.SequenceEqual(Normalise(roots), StringComparer.OrdinalIgnoreCase) || !x.Skip.SequenceEqual(skip)) return null;
                    int n = r.ReadInt32(), u = r.ReadInt32(), live = r.ReadInt32(); if (n < 0 || u < 0 || f.Length - f.Position != (long)n * 23 + (long)u * 2 + 4) return null;
                    T[] Get<T>(int c, int size) { var b = r.ReadBytes(c * size); var a = new T[Math.Max(1, c)]; Buffer.BlockCopy(b, 0, a, 0, b.Length); return a; }
                    x._parent = Get<int>(n, 4); x._off = Get<int>(n, 4); x._len = Get<ushort>(n, 2); x._size = Get<long>(n, 8); x._time = Get<uint>(n, 4); x._flags = Get<byte>(n, 1); x._pool = Get<char>(u, 2); x._n = n; x._used = u; x._live = live; if (r.ReadInt32() != Magic) return null;
                    for (int i = 0; i < n; i++) if (x._parent[i] >= i || x._parent[i] < -1 || x._parent[i] < 0 && (x._flags[i] & Root) == 0 || x._off[i] < 0 || x._off[i] + x._len[i] > u) return null; // never trust the file with pointers
                    return x;
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is ArgumentException) { return null; }
        }
    }
}
