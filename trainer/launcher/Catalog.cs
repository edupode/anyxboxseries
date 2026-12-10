// Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode: https://github.com/edupode/Xbox-game-trainer
// The mod catalog: catalog/mods.json on the repository's main branch, signed by edupode (mods.json.sig, Ed25519),
// lists the mods; each mod is one DLL from one of this repository's releases. The launcher installs a mod by
// copying that DLL into every mods folder of the game's builds, and keeps a record (installed.json) of what it
// wrote, so that removing a mod only ever removes its own files and a file of the same name that someone else put
// there is left alone. Switching a mod off renames it to <id>.dll.off, which no loader picks up.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    class CatalogMod
    {
        public string Id, Version, Author, License, Source, File, Sha256, MinLauncher;
        public long Size;
        public string[] GameExe = new string[0], Conflicts = new string[0];
        public Dictionary<string, string> Names = new Dictionary<string, string>(), Descriptions = new Dictionary<string, string>(), KeysText = new Dictionary<string, string>();

        static string Pick(Dictionary<string, string> d, string lang, string fallback)
        {
            string v;
            if (lang != null && d.TryGetValue(lang, out v) && v.Length > 0) return v;
            if (d.TryGetValue("en", out v) && v.Length > 0) return v;
            return fallback;
        }

        public string Name(string lang) { return Pick(Names, lang, Id); }
        public string Description(string lang) { return Pick(Descriptions, lang, ""); }
        /// How to use it (its keys), in the language; empty when the mod lists none.
        public string Keys(string lang) { return Pick(KeysText, lang, ""); }
        /// The author as the mod is credited: a plain user name gets an @ (every mod of the catalog credits @edupode).
        public string Credit { get { return string.IsNullOrEmpty(Author) ? "" : Author.IndexOf(' ') < 0 && !Author.StartsWith("@") ? "@" + Author : Author; } }
    }

    class CatalogList
    {
        public int Format;
        public DateTime Updated;
        public List<CatalogMod> Mods = new List<CatalogMod>();
        /// The entries left out, and why (a bad id, a file outside our releases...).
        public List<string> Rejected = new List<string>();
    }

    class Installed
    {
        public string Id, Version;
        public bool On = true;
        /// Every copy written, as <folder>\<id>.dll (the file is <id>.dll.off while the mod is off).
        public List<string> Files = new List<string>();
        /// Each copy's SHA-256 when it was written, by path.
        public Dictionary<string, string> Shas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    class InstallResult
    {
        public bool Ok;
        public string Why;
        public List<string> Written = new List<string>();
        /// Folders with a file of the mod's name that is not ours: left as they were.
        public List<string> Skipped = new List<string>();
    }

    static class Catalog
    {
        public const string ReleasePrefix = "https://github.com/edupode/Xbox-game-trainer/releases/download/";
        public const int Format = 1;

        /// The keys a catalog may be signed with (edupode's, made 2026-12-09; its seed is only in the repository's
        /// CATALOG_SIGNING_KEY secret). More than one may be listed, so a key can be replaced.
        public static byte[][] Keys = { FromHex("2e9692c8f0f24b9467013733c00eaf0d79d7706268800b14aed789d9aa1b54cb") };

        static byte[] FromHex(string h)
        {
            var b = new byte[h.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
            return b;
        }

        static readonly Regex IdRule = new Regex("^[a-z0-9-]{1,40}$");
        static readonly Regex ShaRule = new Regex("^[0-9a-f]{64}$");

        public static bool ValidId(string id) { return id != null && IdRule.IsMatch(id); }

        public static string Sha256(byte[] b)
        {
            using (var s = SHA256.Create()) return string.Concat(s.ComputeHash(b).Select(x => x.ToString("x2")));
        }

        public static bool Check(byte[] json, byte[] sig, byte[][] keys)
        {
            if (json == null || sig == null || keys == null) return false;
            return keys.Any(k => Ed25519.Verify(json, sig, k));
        }

        // --- The catalog --------------------------------------------------------------------------------------

        static string Str(Dictionary<string, object> o, string k)
        {
            object v;
            return o.TryGetValue(k, out v) ? v as string : null;
        }

        static string[] Strs(Dictionary<string, object> o, string k)
        {
            object v;
            var l = o.TryGetValue(k, out v) ? v as List<object> : null;
            return l == null ? new string[0] : l.OfType<string>().ToArray();
        }

        static Dictionary<string, string> Langs(Dictionary<string, object> o, string k)
        {
            object v;
            var d = new Dictionary<string, string>();
            if (!o.TryGetValue(k, out v)) return d;
            var s = v as string;
            if (s != null) { d["en"] = s; return d; }
            var m = v as Dictionary<string, object>;
            if (m != null) foreach (var kv in m) if (kv.Value is string) d[kv.Key] = (string)kv.Value;
            return d;
        }

        public static CatalogList Parse(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("the catalog is not a JSON object");
            var list = new CatalogList();
            object v;
            list.Format = root.TryGetValue("format", out v) && v is double ? (int)(double)v : 0;
            DateTime t;
            var up = Str(root, "updated");
            list.Updated = up != null && DateTime.TryParse(up, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : DateTime.MinValue;
            var mods = root.TryGetValue("mods", out v) ? v as List<object> : null;
            if (mods == null) return list;
            foreach (var e in mods.OfType<Dictionary<string, object>>())
            {
                var m = new CatalogMod
                {
                    Id = Str(e, "id"), Version = Str(e, "version"), Author = Str(e, "author"), License = Str(e, "license"),
                    Source = Str(e, "source"), File = Str(e, "file"), Sha256 = (Str(e, "sha256") ?? "").ToLowerInvariant(),
                    MinLauncher = Str(e, "min_launcher"), GameExe = Strs(e, "game_exe"), Conflicts = Strs(e, "conflicts"),
                    Names = Langs(e, "name"), Descriptions = Langs(e, "description"), KeysText = Langs(e, "keys"),
                };
                m.Size = e.TryGetValue("size", out v) && v is double ? (long)(double)v : 0;
                string why = null;
                if (!ValidId(m.Id)) why = "a bad id";
                else if (string.IsNullOrEmpty(m.Version)) why = "no version";
                else if (m.File == null || !m.File.StartsWith(ReleasePrefix, StringComparison.Ordinal) || m.File.Contains("..")) why = "a file outside this repository's releases";
                else if (!ShaRule.IsMatch(m.Sha256)) why = "no SHA-256";
                else if (m.Size <= 0) why = "no size";
                else if (list.Mods.Any(x => x.Id == m.Id)) why = "listed twice";
                if (why == null) list.Mods.Add(m);
                else list.Rejected.Add((m.Id ?? "?") + ": " + why);
            }
            return list;
        }

        /// The catalog, from `fetch` ("mods.json", "mods.json.sig") when it is signed, of a format this launcher
        /// reads and not older than the copy kept in `cacheDir`; that copy otherwise, `why` saying what happened.
        /// Null when there is neither.
        public static CatalogList Load(string cacheDir, Func<string, byte[]> fetch, out string why)
        {
            why = null;
            var jPath = Path.Combine(cacheDir, "mods.json");
            var sPath = jPath + ".sig";
            CatalogList cached = null;
            try
            {
                if (System.IO.File.Exists(jPath) && System.IO.File.Exists(sPath))
                {
                    var cj = System.IO.File.ReadAllBytes(jPath);
                    if (Check(cj, System.IO.File.ReadAllBytes(sPath), Keys)) cached = Parse(Encoding.UTF8.GetString(cj));
                }
            }
            catch (Exception e) { if (e is IOException || e is UnauthorizedAccessException || e is FormatException) cached = null; else throw; }

            byte[] json, sig;
            try
            {
                json = fetch("mods.json");
                sig = fetch("mods.json.sig");
            }
            catch (Exception e)
            {
                why = "the catalog could not be downloaded (" + e.Message + ")";
                return cached;
            }
            if (!Check(json, sig, Keys))
            {
                why = "the downloaded catalog is not signed by edupode: it was ignored";
                return cached;
            }
            CatalogList fresh;
            try { fresh = Parse(Encoding.UTF8.GetString(json)); }
            catch (FormatException e) { why = "the downloaded catalog could not be read (" + e.Message + ")"; return cached; }
            if (fresh.Format != Format)
            {
                why = "the catalog is of a newer format: update Julia's Trainer Mod Loader";
                return cached;
            }
            if (cached != null && fresh.Updated < cached.Updated)
            {
                why = "the downloaded catalog is older than the one already here: it was ignored";
                return cached;
            }
            try
            {
                Directory.CreateDirectory(cacheDir);
                System.IO.File.WriteAllBytes(jPath, json);
                System.IO.File.WriteAllBytes(sPath, sig);
            }
            catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; }
            return fresh;
        }

        /// The catalog `catalogJson` with the mod of `metaJson` (its mods/<id>/mod.json) at the version of `tag`
        /// (mod-<id>-v<version>), its DLL `dll` as that release's <id>.dll, and `updated` set to `now`. Used by the
        /// release workflow (CatalogTool set).
        public static string WithMod(string catalogJson, string metaJson, byte[] dll, string tag, DateTime now)
        {
            var root = Json.Parse(catalogJson) as Dictionary<string, object>;
            var meta = Json.Parse(metaJson) as Dictionary<string, object>;
            if (root == null || meta == null) throw new FormatException("the catalog and mod.json must be JSON objects");
            var id = Str(meta, "id");
            if (!ValidId(id)) throw new FormatException("mod.json has no valid id");
            var head = "mod-" + id + "-v";
            if (tag == null || !tag.StartsWith(head, StringComparison.Ordinal) || tag.Length == head.Length)
                throw new FormatException("the tag " + tag + " is not " + head + "<version>");
            var version = tag.Substring(head.Length);
            var entry = new Dictionary<string, object>();
            foreach (var kv in meta) entry[kv.Key] = kv.Value;
            entry["version"] = version;
            entry["file"] = ReleasePrefix + tag + "/" + id + ".dll";
            entry["sha256"] = Sha256(dll);
            entry["size"] = (double)dll.LongLength;
            object v;
            var mods = root.TryGetValue("mods", out v) && v is List<object> ? (List<object>)v : new List<object>();
            mods.RemoveAll(o => { var d = o as Dictionary<string, object>; return d != null && Str(d, "id") == id; });
            mods.Add(entry);
            mods.Sort((a, b) => string.CompareOrdinal(Str((Dictionary<string, object>)a, "id"), Str((Dictionary<string, object>)b, "id")));
            root["format"] = (double)Format;
            root["updated"] = now.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            root["mods"] = mods;
            return Json.Write(root) + "\n";
        }

        /// Whether a launcher of version `current` is older than `min` (dotted numbers).
        public static bool TooOld(string min, string current)
        {
            if (string.IsNullOrEmpty(min)) return false;
            Func<string, int[]> parts = s => s.Split('.').Select(p => { int n; return int.TryParse(p, out n) ? n : 0; }).ToArray();
            var a = parts(current);
            var b = parts(min);
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x < y;
            }
            return false;
        }

        // --- The record ---------------------------------------------------------------------------------------

        public static List<Installed> Read(string recordPath)
        {
            var list = new List<Installed>();
            if (!System.IO.File.Exists(recordPath)) return list;
            List<object> root;
            try { root = Json.Parse(System.IO.File.ReadAllText(recordPath, Encoding.UTF8)) as List<object>; }
            catch (FormatException) { return list; }
            if (root == null) return list;
            foreach (var e in root.OfType<Dictionary<string, object>>())
            {
                var m = new Installed { Id = Str(e, "id"), Version = Str(e, "version") };
                object v;
                m.On = !e.TryGetValue("on", out v) || !(v is bool) || (bool)v;
                var files = e.TryGetValue("files", out v) ? v as List<object> : null;
                if (files != null)
                    foreach (var f in files.OfType<Dictionary<string, object>>())
                    {
                        var p = Str(f, "path");
                        if (p == null) continue;
                        m.Files.Add(p);
                        m.Shas[p] = Str(f, "sha256") ?? "";
                    }
                if (ValidId(m.Id)) list.Add(m);
            }
            return list;
        }

        static void Write(string recordPath, List<Installed> list)
        {
            var root = list.Select(m => (object)new Dictionary<string, object>
            {
                { "id", m.Id }, { "version", m.Version }, { "on", m.On },
                { "files", m.Files.Select(f => (object)new Dictionary<string, object> { { "path", f }, { "sha256", m.Shas.ContainsKey(f) ? m.Shas[f] : "" } }).ToList() },
            }).ToList();
            var dir = Path.GetDirectoryName(recordPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = recordPath + ".tmp";
            System.IO.File.WriteAllText(tmp, Json.Write(root), new UTF8Encoding(false));
            // One step: the old record stays until the new one replaces it (never a moment with no record).
            if (System.IO.File.Exists(recordPath)) System.IO.File.Replace(tmp, recordPath, null);
            else System.IO.File.Move(tmp, recordPath);
        }

        /// Whether `path` is one of the mod's recorded copies and still holds the bytes the record wrote: only such a
        /// file is ever loaded into a game.
        public static bool Verified(Installed m, string path)
        {
            string sha;
            return m != null && m.Files.Contains(path, StringComparer.OrdinalIgnoreCase) && m.Shas.TryGetValue(path, out sha)
                && !string.IsNullOrEmpty(sha) && ShaOf(path) == sha;
        }

        /// Puts back what each written path held before (deletes it when it was not there), newest first.
        static void Undo(List<KeyValuePair<string, byte[]>> undo)
        {
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (undo[i].Value == null) { if (System.IO.File.Exists(undo[i].Key)) System.IO.File.Delete(undo[i].Key); }
                    else System.IO.File.WriteAllBytes(undo[i].Key, undo[i].Value);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static string ShaOf(string path)
        {
            try { return Sha256(System.IO.File.ReadAllBytes(path)); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// Copies the mod's DLL (`file`, checked against the catalog's SHA-256 and size) into every folder as
        /// <id>.dll (or <id>.dll.off when the mod was switched off). A folder holding a file of that name that the
        /// record does not know as ours is skipped. When a folder cannot be written, every copy written by this
        /// call is taken back and nothing is recorded.
        public static InstallResult Install(CatalogMod m, byte[] file, IEnumerable<string> folders, string recordPath)
        {
            var r = new InstallResult();
            if (file == null || file.LongLength != m.Size || Sha256(file) != m.Sha256)
            {
                r.Why = "the downloaded file is not the one the catalog lists (its SHA-256 differs)";
                return r;
            }
            var record = Read(recordPath);
            var entry = record.FirstOrDefault(x => x.Id == m.Id);
            bool on = entry == null || entry.On;
            var undo = new List<KeyValuePair<string, byte[]>>(); // path, the bytes it held (null: it was not there)
            try
            {
                foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var path = Path.Combine(folder, m.Id + ".dll");
                    var off = path + ".off";
                    var target = on ? path : off;
                    var existing = System.IO.File.Exists(path) ? path : System.IO.File.Exists(off) ? off : null;
                    byte[] before = null;
                    if (existing != null)
                    {
                        string sha;
                        bool ours = entry != null && entry.Shas.TryGetValue(path, out sha) && ShaOf(existing) == sha;
                        if (!ours) { r.Skipped.Add(folder); continue; }
                        before = System.IO.File.ReadAllBytes(existing);
                        if (existing != target) { undo.Add(new KeyValuePair<string, byte[]>(existing, before)); System.IO.File.Delete(existing); before = null; }
                    }
                    Directory.CreateDirectory(folder);
                    undo.Add(new KeyValuePair<string, byte[]>(target, before));
                    System.IO.File.WriteAllBytes(target, file);
                    r.Written.Add(path);
                }
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException)) throw;
                Undo(undo);
                r.Written.Clear();
                r.Why = "a mods folder could not be written (" + e.Message + "): nothing was installed";
                return r;
            }
            if (r.Written.Count == 0)
            {
                r.Why = r.Skipped.Count > 0 ? "every mods folder already has a file of that name that is not ours" : "no mods folder to install into";
                return r;
            }
            if (entry == null)
            {
                entry = new Installed { Id = m.Id };
                record.Add(entry);
            }
            entry.Version = m.Version;
            entry.On = on;
            foreach (var p in r.Written)
            {
                if (!entry.Files.Contains(p, StringComparer.OrdinalIgnoreCase)) entry.Files.Add(p);
                entry.Shas[p] = m.Sha256;
            }
            try { Write(recordPath, record); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                // A copy no record knows could never be removed: take them back.
                Undo(undo);
                try { System.IO.File.Delete(recordPath + ".tmp"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                r.Written.Clear();
                r.Why = "the list of installed mods could not be written (" + e.Message + "): nothing was installed";
                return r;
            }
            r.Ok = true;
            return r;
        }

        /// Deletes the mod's copies that are as they were written; a copy changed since is left (and named in the
        /// answer). The mod leaves the record. Null when everything went.
        public static string Remove(string id, string recordPath)
        {
            var record = Read(recordPath);
            var entry = record.FirstOrDefault(x => x.Id == id);
            if (entry == null) return id + " is not installed";
            var notes = new List<string>();
            var kept = new List<string>();
            foreach (var p in entry.Files)
            {
                foreach (var f in new[] { p, p + ".off" })
                {
                    if (!System.IO.File.Exists(f)) continue;
                    string sha;
                    if (!entry.Shas.TryGetValue(p, out sha) || ShaOf(f) != sha) { notes.Add("left " + f + ": it changed since it was installed"); continue; }
                    try { System.IO.File.Delete(f); }
                    catch (Exception e)
                    {
                        if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                        notes.Add("could not delete " + f + " (" + e.Message + ")");
                        kept.Add(p);
                    }
                }
            }
            entry.Files.RemoveAll(p => !kept.Contains(p));
            if (entry.Files.Count == 0) record.Remove(entry);
            Write(recordPath, record);
            return notes.Count == 0 ? null : string.Join("\r\n", notes);
        }

        /// Switches the mod on (<id>.dll) or off (<id>.dll.off) in every folder; null when done.
        public static string SetOn(string id, bool on, string recordPath)
        {
            var record = Read(recordPath);
            var entry = record.FirstOrDefault(x => x.Id == id);
            if (entry == null) return id + " is not installed";
            var done = new List<KeyValuePair<string, string>>();
            try
            {
                foreach (var p in entry.Files)
                {
                    string from = on ? p + ".off" : p, to = on ? p : p + ".off";
                    if (!System.IO.File.Exists(from)) continue;
                    if (System.IO.File.Exists(to)) throw new IOException(to + " is already there");
                    System.IO.File.Move(from, to);
                    done.Add(new KeyValuePair<string, string>(from, to));
                }
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                foreach (var d in Enumerable.Reverse(done))
                {
                    try { System.IO.File.Move(d.Value, d.Key); } catch (IOException) { }
                }
                return "could not switch " + id + " " + (on ? "on" : "off") + " (" + e.Message + ")";
            }
            entry.On = on;
            Write(recordPath, record);
            return null;
        }
    }

    /// A small JSON reader and writer: objects are Dictionary<string, object>, arrays List<object>, numbers
    /// double, then string, bool and null.
    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            var v = Value(s, ref i);
            Space(s, ref i);
            if (i != s.Length) throw new FormatException("text after the JSON value");
            return v;
        }

        static void Space(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static FormatException Bad(int i) { return new FormatException("bad JSON at " + i); }

        static object Value(string s, ref int i)
        {
            Space(s, ref i);
            if (i >= s.Length) throw Bad(i);
            char c = s[i];
            if (c == '{')
            {
                var o = new Dictionary<string, object>();
                i++;
                Space(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return o; }
                while (true)
                {
                    Space(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw Bad(i);
                    var k = Text(s, ref i);
                    Space(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw Bad(i);
                    i++;
                    o[k] = Value(s, ref i);
                    Space(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return o; }
                    throw Bad(i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Space(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Space(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw Bad(i);
                }
            }
            if (c == '"') return Text(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            double d;
            if (i == start || !double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw Bad(start);
            return d;
        }

        static string Text(string s, ref int i)
        {
            var b = new StringBuilder();
            i++;
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw Bad(i);
                        b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: b.Append(e); break;
                }
            }
            throw Bad(i);
        }

        public static string Write(object v)
        {
            var b = new StringBuilder();
            Put(b, v, "");
            return b.ToString();
        }

        static void Put(StringBuilder b, object v, string indent)
        {
            var inner = indent + "  ";
            if (v == null) b.Append("null");
            else if (v is bool) b.Append((bool)v ? "true" : "false");
            else if (v is string) Quote(b, (string)v);
            else if (v is double || v is int || v is long) b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
            else if (v is Dictionary<string, object>)
            {
                var o = (Dictionary<string, object>)v;
                b.Append("{");
                bool first = true;
                foreach (var kv in o)
                {
                    b.Append(first ? "\n" : ",\n").Append(inner);
                    first = false;
                    Quote(b, kv.Key);
                    b.Append(": ");
                    Put(b, kv.Value, inner);
                }
                b.Append(first ? "}" : "\n" + indent + "}");
            }
            else if (v is List<object>)
            {
                var l = (List<object>)v;
                b.Append("[");
                for (int i = 0; i < l.Count; i++)
                {
                    b.Append(i == 0 ? "\n" : ",\n").Append(inner);
                    Put(b, l[i], inner);
                }
                b.Append(l.Count == 0 ? "]" : "\n" + indent + "]");
            }
            else throw new ArgumentException("JSON cannot hold a " + v.GetType().Name);
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (var c in s)
            {
                if (c == '"') b.Append("\\\"");
                else if (c == '\\') b.Append("\\\\");
                else if (c == '\n') b.Append("\\n");
                else if (c == '\r') b.Append("\\r");
                else if (c == '\t') b.Append("\\t");
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            b.Append('"');
        }
    }
}
