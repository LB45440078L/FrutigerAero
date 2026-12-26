using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace FrutigerAero
{
    /// <summary>The pictures of one folder in the order File Explorer shows them, with a place in the list.</summary>
    public sealed class PictureList
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        public static readonly string[] Kinds = { ".jpg", ".jpeg", ".jpe", ".jfif", ".png", ".bmp", ".dib", ".gif", ".tif", ".tiff", ".ico", ".wdp", ".jxr", ".webp", ".heic", ".heif", ".avif", ".dng", ".cr2", ".nef", ".arw" };
        public static bool IsPicture(string f) => Kinds.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase);
        public List<string> Files = new List<string>(); public int At = -1; public string Now => At >= 0 && At < Files.Count ? Files[At] : null;
        public static PictureList Of(string path)
        {
            var l = new PictureList(); if (string.IsNullOrEmpty(path)) return l; bool dir = Directory.Exists(path); var d = dir ? path : Path.GetDirectoryName(Path.GetFullPath(path)); try { l.Files = Directory.EnumerateFiles(d).Where(IsPicture).ToList(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            l.Files.Sort((a, b) => StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b))); if (!dir && File.Exists(path)) { var f = Path.GetFullPath(path); l.At = l.Files.FindIndex(x => x.Equals(f, StringComparison.OrdinalIgnoreCase)); if (l.At < 0) { l.Files.Insert(0, f); l.At = 0; } } else l.At = l.Files.Count > 0 ? 0 : -1; return l;
        }
        public string Step(int by) { if (Files.Count == 0) return null; At = ((At + by) % Files.Count + Files.Count) % Files.Count; return Now; }
        /// <summary>After a picture was deleted: the next one takes its place.</summary>
        public string Remove() { if (At < 0) return null; Files.RemoveAt(At); if (At >= Files.Count) At = Files.Count - 1; return Now; }
    }
}
