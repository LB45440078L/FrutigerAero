using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace FrutigerAero
{
    public static class Json
    {
        static readonly DataContractJsonSerializerSettings Opt =
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };

        public static string Write<T>(T value)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, new UTF8Encoding(false), false, true, "  "))
                    new DataContractJsonSerializer(typeof(T), Opt).WriteObject(w, value);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static T Read<T>(string text)
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(text)))
                return (T)new DataContractJsonSerializer(typeof(T), Opt).ReadObject(ms);
        }

        /// <summary>Writes through a temporary file, so a crash or power loss never leaves a half-written file.</summary>
        public static void Save<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = Encoding.UTF8.GetBytes(Write(value));
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true); else File.Move(tmp, path);
        }

        /// <summary>Reads the file, falling back to the previous good copy when the current one is damaged.</summary>
        public static T Load<T>(string path) where T : class
        {
            foreach (var p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                try { var v = Read<T>(File.ReadAllText(p, Encoding.UTF8)); if (v != null) return v; }
                catch (Exception e) when (e is System.Runtime.Serialization.SerializationException || e is IOException || e is FormatException) { }
            }
            return null;
        }
    }
}
