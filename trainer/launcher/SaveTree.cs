// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's "everything" view: the save's whole JSON as a tree that keeps every key in its order (a key that
// appears twice is two nodes), names for the game's hashed keys where our own sources know the string behind them,
// edits by path (set a value, copy or remove a list item) replayed on the text, and a comparison of two saves. Our own
// code; the save is written through SaveMoney.ImportJson like Import JSON, so its blocks must stay where they are.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    public enum TKind { Obj, Arr, Str, Num, Bool, Null }

    /// A value of the JSON and where it is in the text.
    public sealed class TNode
    {
        public string Key;          // its key in an object, or null for a list item and the root
        public int Dup = 1;         // which of the same key in its object (1 for the first)
        public int Index;           // its place among its parent's values
        public TKind Kind;
        public int Start, End;      // the value's text
        public List<TNode> Kids;    // an object's or list's values, in order
        public TNode Parent;
    }

    public sealed class TDoc
    {
        public string Text;
        public TNode Root;
        public string Raw(TNode n) { return Text.Substring(n.Start, n.End - n.Start); }
    }

    /// One change asked for in the tree: "set" (Value is the new value as typed), "copy" or "remove" (a list item).
    public sealed class TreeEdit
    {
        public string Path, Op, Value;
        public override string ToString()
        {
            return Op == "set" ? SaveTree.Pretty(Path) + " = " + Value : Op + " " + SaveTree.Pretty(Path);
        }
    }

    public static class SaveTree
    {
        // ================================================================ parsing

        public static TDoc Parse(string json)
        {
            var d = new TDoc { Text = json };
            int i = 0;
            Ws(json, ref i);
            d.Root = Value(json, ref i, null);
            Ws(json, ref i);
            if (i != json.Length) throw new SaveException("the JSON goes on after its end (at " + i + ")");
            return d;
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        static SaveException Bad(int at) { return new SaveException("the JSON does not read at " + at); }

        static TNode Value(string s, ref int i, TNode parent)
        {
            if (i >= s.Length) throw Bad(i);
            var n = new TNode { Parent = parent, Start = i };
            char c = s[i];
            if (c == '{')
            {
                n.Kind = TKind.Obj; n.Kids = new List<TNode>();
                var seen = new Dictionary<string, int>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; n.End = i; return n; }
                while (true)
                {
                    Ws(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw Bad(i);
                    int ks = i;
                    SkipString(s, ref i);
                    string key = Unescape(s, ks, i);
                    Ws(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw Bad(i);
                    i++; Ws(s, ref i);
                    var k = Value(s, ref i, n);
                    k.Key = key; k.Index = n.Kids.Count;
                    int dup; seen.TryGetValue(key, out dup); k.Dup = seen[key] = dup + 1;
                    n.Kids.Add(k);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; break; }
                    throw Bad(i);
                }
            }
            else if (c == '[')
            {
                n.Kind = TKind.Arr; n.Kids = new List<TNode>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; n.End = i; return n; }
                while (true)
                {
                    Ws(s, ref i);
                    var k = Value(s, ref i, n);
                    k.Index = n.Kids.Count;
                    n.Kids.Add(k);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; break; }
                    throw Bad(i);
                }
            }
            else if (c == '"') { n.Kind = TKind.Str; SkipString(s, ref i); }
            else if (c == 't' && At(s, i, "true") || c == 'f' && At(s, i, "false")) { n.Kind = TKind.Bool; i += c == 't' ? 4 : 5; }
            else if (c == 'n' && At(s, i, "null")) { n.Kind = TKind.Null; i += 4; }
            else if (c == '-' || (c >= '0' && c <= '9'))
            {
                n.Kind = TKind.Num;
                int j = i + 1;
                while (j < s.Length && "0123456789+-.eE".IndexOf(s[j]) >= 0) j++;
                if (!IsNumber(s.Substring(i, j - i))) throw Bad(i);
                i = j;
            }
            else throw Bad(i);
            n.End = i;
            return n;
        }

        static bool At(string s, int i, string w) { return i + w.Length <= s.Length && string.CompareOrdinal(s, i, w, 0, w.Length) == 0; }

        static void SkipString(string s, ref int i)
        {
            i++;
            while (i < s.Length && s[i] != '"') { if (s[i] == '\\') i++; i++; }
            if (i >= s.Length) throw Bad(i);
            i++;
        }

        /// The text of a JSON string token (quotes included) with its escapes undone.
        static string Unescape(string s, int from, int to)
        {
            if (s.IndexOf('\\', from, to - from) < 0) return s.Substring(from + 1, to - from - 2);
            var b = new StringBuilder(to - from);
            for (int i = from + 1; i < to - 1; i++)
            {
                char c = s[i];
                if (c != '\\') { b.Append(c); continue; }
                c = s[++i];
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber)); i += 4; break;
                    default: b.Append(c); break;
                }
            }
            return b.ToString();
        }

        static string Escape(string v)
        {
            var b = new StringBuilder(v.Length + 2);
            b.Append('"');
            foreach (char c in v)
            {
                if (c == '"' || c == '\\') { b.Append('\\').Append(c); }
                else if (c == '\n') b.Append("\\n");
                else if (c == '\r') b.Append("\\r");
                else if (c == '\t') b.Append("\\t");
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        static bool IsNumber(string t)
        {
            int i = 0, n = t.Length;
            if (i < n && t[i] == '-') i++;
            if (i >= n || !char.IsDigit(t[i])) return false;
            if (t[i] == '0') i++; else while (i < n && char.IsDigit(t[i])) i++;
            if (i < n && t[i] == '.') { i++; if (i >= n || !char.IsDigit(t[i])) return false; while (i < n && char.IsDigit(t[i])) i++; }
            if (i < n && (t[i] == 'e' || t[i] == 'E'))
            {
                i++;
                if (i < n && (t[i] == '+' || t[i] == '-')) i++;
                if (i >= n || !char.IsDigit(t[i])) return false;
                while (i < n && char.IsDigit(t[i])) i++;
            }
            return i == n;
        }

        static bool IsInteger(string t) { return IsNumber(t) && t.IndexOfAny(new[] { '.', 'e', 'E' }) < 0; }

        // ================================================================ paths

        static string Seg(string key)
        {
            return key.Replace("~", "~0").Replace("/", "~1").Replace("#", "~2").Replace("[", "~3");
        }

        static string Unseg(string seg)
        {
            return seg.Replace("~3", "[").Replace("~2", "#").Replace("~1", "/").Replace("~0", "~");
        }

        /// "/key", "/key#2" for the second of the same key, "/[3]" for a list item; the root is "".
        public static string Path(TNode n)
        {
            var parts = new List<string>();
            for (var x = n; x.Parent != null; x = x.Parent)
                parts.Add(x.Parent.Kind == TKind.Arr ? "[" + x.Index + "]" : Seg(x.Key) + (x.Dup > 1 ? "#" + x.Dup : ""));
            parts.Reverse();
            return parts.Count == 0 ? "" : "/" + string.Join("/", parts);
        }

        public static TNode Find(TDoc d, string path)
        {
            var n = d.Root;
            if (string.IsNullOrEmpty(path)) return n;
            foreach (var part in path.Substring(1).Split('/'))
            {
                if (n.Kids == null) return null;
                if (n.Kind == TKind.Arr)
                {
                    int ix;
                    if (!part.StartsWith("[") || !part.EndsWith("]") || !int.TryParse(part.Substring(1, part.Length - 2), out ix) || ix < 0 || ix >= n.Kids.Count) return null;
                    n = n.Kids[ix];
                }
                else
                {
                    string key = part; int dup = 1;
                    int h = part.LastIndexOf('#');
                    if (h >= 0) { if (!int.TryParse(part.Substring(h + 1), out dup)) return null; key = part.Substring(0, h); }
                    key = Unseg(key);
                    var at = n;
                    n = at.Kids.FirstOrDefault(k => k.Key == key && k.Dup == dup);
                    if (n == null) return null;
                }
            }
            return n;
        }

        // ================================================================ names

        static Dictionary<uint, string> names;

        static readonly Dictionary<uint, string> shared = new Dictionary<uint, string>();

        static Dictionary<uint, string> Names()
        {
            if (names != null) return names;
            var d = new Dictionary<uint, string>();
            foreach (var s in SaveNamesData.Names)
            {
                uint h = SaveCodec.Joaat(s);
                if (!d.ContainsKey(h)) d[h] = s;
            }
            lock (shared) foreach (var kv in shared) if (!d.ContainsKey(kv.Key)) d[kv.Key] = kv.Value;
            return names = d;
        }

        /// The names everyone shares (names/save-names.txt in the trainer's repository), added to our own: a line is a
        /// name the game hashes ("bank_checking") or a hash and a few words on what it is ("0x2e4a1cda chapter
        /// reached"); "#" starts a comment. Only plain names and short plain words are taken; our own names win.
        /// Returns how many hashes it named that were not named before.
        public static int AddShared(string text)
        {
            if (text == null) return 0;
            int added = 0;
            var known = Names();
            lock (shared)
            {
                foreach (var line0 in text.Split('\n'))
                {
                    var line = line0;
                    int c = line.IndexOf('#');
                    if (c >= 0) line = line.Substring(0, c);
                    line = line.Trim();
                    if (line.Length == 0) continue;
                    uint h; string name;
                    if (!SharedLine(line, out h, out name) || shared.ContainsKey(h) || known.ContainsKey(h)) continue;
                    shared[h] = name;
                    added++;
                }
                names = null;
            }
            return added;
        }

        /// One line of the shared names file read, or false where it is not one.
        public static bool SharedLine(string line, out uint hash, out string name)
        {
            hash = 0; name = null;
            if (line.StartsWith("0x") && line.Length > 11 && line[10] == ' ')
            {
                var words = line.Substring(11).Trim();
                if (words.Length == 0 || words.Length > 60 || !uint.TryParse(line.Substring(2, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hash)) return false;
                foreach (var ch in words) if (!(char.IsLetterOrDigit(ch) || " _-.,'()/&+".IndexOf(ch) >= 0)) return false;
                name = words;
                return true;
            }
            if (line.Length > 64) return false;
            foreach (var ch in line) if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_')) return false;
            hash = SaveCodec.Joaat(line);
            name = line;
            return true;
        }

        /// How many hashes the shared names file named.
        public static int SharedCount { get { lock (shared) return shared.Count; } }

        /// How many hashes the editor can name.
        public static int NameCount { get { return Names().Count; } }

        /// A key or value with the name behind its hash ("$0x92f37a48" -> "totalprogressmade · 0x92f37a48"), else as it is.
        public static string Label(string s)
        {
            if (s == null) return "";
            string hex = s.StartsWith("$0x") ? s.Substring(3) : s.StartsWith("0x") ? s.Substring(2) : null;
            uint h; string name;
            if (hex != null && hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h) && Names().TryGetValue(h, out name))
                return name + " · 0x" + hex;
            return s;
        }

        /// The name behind a whole number that is one of the known hashes (the game writes most names as numbers), or null.
        public static string NumName(string raw)
        {
            long v; string name;
            if (raw == null || raw.Length > 11 || !long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) return null;
            if (v < int.MinValue || v > uint.MaxValue || (v > -1000 && v < 100000)) return null;   // small numbers are counts, not names
            return Names().TryGetValue(unchecked((uint)v), out name) ? name : null;
        }

        /// What a value is called, if anything: the name behind a hashed string or number, else null.
        public static string ValueName(TDoc d, TNode n)
        {
            if (n.Kind == TKind.Num) return NumName(d.Raw(n));
            if (n.Kind == TKind.Str)
            {
                var v = Shown(d, n); var l = Label(v);
                return l != v ? l.Split(new[] { " · " }, StringSplitOptions.None)[0] : null;
            }
            return null;
        }

        /// A path with each hashed key named.
        public static string Pretty(string path)
        {
            if (string.IsNullOrEmpty(path)) return "/";
            var parts = path.Substring(1).Split('/').Select(p =>
            {
                if (p.StartsWith("[")) return p;
                int h = p.LastIndexOf('#');
                string key = Unseg(h >= 0 ? p.Substring(0, h) : p), dup = h >= 0 ? p.Substring(h) : "";
                var l = Label(key);
                int dot = l.IndexOf(" · ", StringComparison.Ordinal);
                return (dot > 0 ? l.Substring(0, dot) : l) + dup;
            });
            return "/" + string.Join("/", parts);
        }

        /// The value as the tree shows it: a string without its quotes and escapes, a list or object by its size.
        public static string Shown(TDoc d, TNode n)
        {
            switch (n.Kind)
            {
                case TKind.Str: return Unescape(d.Text, n.Start, n.End);
                case TKind.Obj: return "{" + n.Kids.Count + "}";
                case TKind.Arr: return "[" + n.Kids.Count + "]";
                default: return d.Raw(n);
            }
        }

        // ================================================================ edits

        /// The text with one edit made; a SaveException says why it can't be.
        public static string ApplyText(string json, TreeEdit e)
        {
            var d = Parse(json);
            var n = Find(d, e.Path);
            if (n == null) throw new SaveException("not in this save: " + Pretty(e.Path));
            if (e.Op == "set")
            {
                string v = (e.Value ?? "").Trim(), put;
                switch (n.Kind)
                {
                    case TKind.Num:
                        if (!IsNumber(v)) throw new SaveException(Pretty(e.Path) + ": not a number: " + v);
                        if (IsInteger(d.Raw(n)) && !IsInteger(v)) throw new SaveException(Pretty(e.Path) + ": a whole number is wanted here, not " + v);
                        put = v; break;
                    case TKind.Bool:
                        if (v != "true" && v != "false") throw new SaveException(Pretty(e.Path) + ": true or false");
                        put = v; break;
                    case TKind.Str:
                        put = Escape(e.Value ?? ""); break;
                    case TKind.Null:
                        if (v != "null") throw new SaveException(Pretty(e.Path) + ": this value is null and stays null");
                        put = v; break;
                    default:
                        throw new SaveException(Pretty(e.Path) + ": a list or object is not set as one value");
                }
                return json.Substring(0, n.Start) + put + json.Substring(n.End);
            }
            if (n.Parent == null || n.Parent.Kind != TKind.Arr) throw new SaveException(Pretty(e.Path) + ": only a list item can be copied or removed");
            var sibs = n.Parent.Kids;
            if (e.Op == "copy")
            {
                var last = sibs[sibs.Count - 1];
                return json.Substring(0, last.End) + "," + d.Raw(n) + json.Substring(last.End);
            }
            if (e.Op == "remove")
            {
                int from, to;
                if (n.Index > 0) { from = sibs[n.Index - 1].End; to = n.End; }
                else if (sibs.Count > 1) { from = n.Start; to = sibs[1].Start; }
                else { from = n.Start; to = n.End; }
                return json.Substring(0, from) + json.Substring(to);
            }
            throw new SaveException("unknown change: " + e.Op);
        }

        /// The save with the edits made in order (each on the text the one before left), written back as Import JSON does.
        public static byte[] Apply(byte[] jsav, IList<TreeEdit> edits, List<string> log)
        {
            if (edits == null || edits.Count == 0) return jsav;
            var json = SaveMoney.ExportJson(jsav);
            foreach (var e in edits)
            {
                json = ApplyText(json, e);
                if (log != null) log.Add(e.ToString());
            }
            return SaveMoney.ImportJson(jsav, json);
        }

        /// The value at a path, or null where the save does not have it (to tell what a tab changed too).
        public static string ValueAt(byte[] jsav, string path)
        {
            var d = Parse(SaveMoney.ExportJson(jsav));
            var n = Find(d, path);
            return n == null ? null : d.Raw(n);
        }

        // ================================================================ comparison

        static void Leaves(TDoc d, TNode n, List<string> order, Dictionary<string, string> at)
        {
            if (n.Kids != null && n.Kids.Count > 0) { foreach (var k in n.Kids) Leaves(d, k, order, at); return; }
            var p = Path(n);
            order.Add(p);
            at[p] = n.Kids != null ? Shown(d, n) : d.Raw(n);
        }

        public const string None = "(none)";

        /// Every value that differs: (path, value in a, value in b), "(none)" where one save does not have it.
        public static List<string[]> CompareText(string a, string b)
        {
            var oa = new List<string>(); var ma = new Dictionary<string, string>();
            var ob = new List<string>(); var mb = new Dictionary<string, string>();
            var da = Parse(a); var db = Parse(b);
            Leaves(da, da.Root, oa, ma);
            Leaves(db, db.Root, ob, mb);
            var rows = new List<string[]>();
            foreach (var p in oa)
            {
                string vb;
                if (!mb.TryGetValue(p, out vb)) rows.Add(new[] { p, ma[p], None });
                else if (vb != ma[p]) rows.Add(new[] { p, ma[p], vb });
            }
            foreach (var p in ob) if (!ma.ContainsKey(p)) rows.Add(new[] { p, None, mb[p] });
            return rows;
        }

        public static List<string[]> Compare(byte[] a, byte[] b)
        {
            return CompareText(SaveMoney.ExportJson(a), SaveMoney.ExportJson(b));
        }
    }
}
