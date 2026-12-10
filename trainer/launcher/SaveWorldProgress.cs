// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's world-progress options: the collectibles (magazines, cards, watches and the experimental sets),
// the map's shop categories, the gang operations' counter, the robbery locations, the basketball hoops, the gym
// memberships, the fenced-goods lines, the missed 1010 x Grotti event and the compendium's animals and weapons, with
// the 100% checklist rows and the overall figure that follow them.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which values the game
// writes and what is checked before writing are as Save Garage found them on game-written saves (engine/
// collectibles2.py, discovery.py, gangs.py, robberies.py, hoops.py, gyms.py, fencing.py, socialposts.py,
// compendium.py, with featurelib.py, checklist.py, challenges.py and savedit.py's stats rules; GPL-3.0 with the
// additional terms in its NOTICE). This is a modified version, not Save Garage, and NotHGM does not make, check or
// support it. Like SaveMoney, every value is changed in place in the text, its old token read first; rows and entries
// are appended the way Save Garage appends them; nothing else of the save is written again.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    /// A count the options show: how many of a kind are done out of how many.
    public sealed class WorldProgressCount
    {
        public string Key, Label;
        public int Found = -1, Total = -1;
        public int Other;               // entries in a state the editor does not write (kept as they are)
    }

    /// A checklist (or page) line: its counter, the total it is out of and the cached percentage.
    public sealed class WorldProgressLine
    {
        public string Key, Label;
        public long Value = -1, Of;
        public double Percent = -1;
    }

    /// A map category of section 940e954d.
    public sealed class WorldProgressPlace
    {
        public uint Id;
        public string Label, Kind, State;     // Kind: place / stunt / gang / unknown; State: complete / partial / not started
        public int Found, Total;
    }

    /// A gang operation (read only).
    public sealed class WorldProgressGang
    {
        public string Label, Gang, State, Hint;
        public int Order;                     // menu order among the 39 (0: not one of them)
        public bool Counted, Discovered, Cleared;
    }

    /// A gym membership.
    public sealed class WorldProgressGym
    {
        public string Id, Label, Area;
        public bool Owned, Confirmed;         // Confirmed: the game wrote this membership in a real save
    }

    /// What the options read from a save; -1 (or null) where the save does not have it where expected.
    public sealed class WorldProgressState
    {
        public List<string> Problems = new List<string>();
        public double Overall = -1;                                               // 100% COMPLETION
        public List<WorldProgressCount> Collectibles = new List<WorldProgressCount>();
        public List<WorldProgressLine> CollectibleLines = new List<WorldProgressLine>();
        public long KentonSets = -1;
        public List<WorldProgressPlace> Places = new List<WorldProgressPlace>();
        public long GangsCleared = -1;
        public double GangsPercent = -1;
        public List<WorldProgressGang> GangLocations = new List<WorldProgressGang>();
        public List<WorldProgressLine> RobberyLines = new List<WorldProgressLine>();
        public int RobberyFullyHit = -1, RobberyLocations = -1;
        public int HoopsFound = -1, HoopsScored = -1;
        public long HoopsLine = -1;                                               // BASKETBALL HOOPS x / 90
        public List<WorldProgressGym> Gyms = new List<WorldProgressGym>();
        public long GymCounter = -1;
        public List<WorldProgressLine> FencingLines = new List<WorldProgressLine>();
        public bool Collab1010Present;
        public long Collab1010Flags = -1;
        public int AnimalsListed = -1, AnimalsDiscovered = -1, AnimalsTotal = -1;
        public long AnimalsStudied = -1;
        public int WeaponsDiscovered = -1, WeaponsTotal = -1;
        public long WeaponsStandard = -1;
    }

    /// The changes asked for; what is left as it is stays as it was.
    public sealed class WorldProgressEdit
    {
        public List<string> Collectibles = new List<string>();   // SaveWorldProgress.CollectibleKeys
        public bool DiscoverPlaces;
        public bool GangsCounterOnly;
        public bool Robberies;
        public List<string> RobberyLines;                         // null: every line (SaveWorldProgress.RobberyLineKeys)
        public bool RobberyLiquor;                                // STICK UPS: also the 13 liquor stores
        public bool RobberyVaultsKnownOnly;                       // vaults: the 5 known banks instead of the likely 13
        public bool Hoops;
        public bool Gyms;
        public bool Fencing;
        public List<string> FencingLines;                         // null: every line (SaveWorldProgress.FencingLineKeys)
        public int FencingCharacter;                              // 0 Lucia, 1 Jason
        public int Collab1010;                                    // 0 leave, 1 read, 2 delivered
        public bool CompendiumAnimals, CompendiumWeapons;
        public int AnimalFlag = 1;                                // 1 discovered, 3 discovered and examined

        public bool Any
        {
            get
            {
                return (Collectibles != null && Collectibles.Count > 0) || DiscoverPlaces || GangsCounterOnly || Robberies || Hoops
                    || Gyms || Fencing || Collab1010 > 0 || CompendiumAnimals || CompendiumWeapons;
            }
        }
    }

    public static class SaveWorldProgress
    {
        const string Code = SaveMore.Code, Script = SaveMore.Script;
        const uint SecStat = 0x0635cbd9, SecCol = 0xe4fcc5fa, SecSpawn = 0xec2a7ce9, SecDisc = 0x940e954d, SecEnt = 0xdee848ca,
                   SecInv = 0xd3f59a5e, SecChal = 0x3000010d, SecSocial = 0x557e6aef, SecComp = 0xdbf71c51;
        const string TP = "totalprogressmade", ST = "story000", NC = "numcollected", LME = "lifetimemoneyearned";
        const uint M32 = 0xffffffff;

        public static readonly string[] CollectibleKeys =
            { "magazines", "cards", "watches", "bookswaps", "magazinestyles", "flamingos", "scantargets", "unidentified", "extras" };
        public static readonly string[] CollectibleExperimental =
            { "bookswaps", "magazinestyles", "flamingos", "scantargets", "unidentified", "extras" };
        public static readonly string[] RobberyLineKeys = { "bankjobs", "paydayloans", "smashngrabs", "stickups", "vaults", "convenience" };
        public static readonly string[] FencingLineKeys = { "narcotics", "jewelry", "markedbills", "vehicles" };

        // =============================================================================================== helpers

        /// joaat of the exact bytes (the keys are exact-case names; SaveCodec.Joaat lower-cases).
        internal static uint Jx(string s)
        {
            uint h = 0;
            foreach (byte c in Encoding.UTF8.GetBytes(s)) { h += c; h += h << 10; h ^= h >> 6; }
            h += h << 3; h ^= h >> 11; h += h << 15;
            return h;
        }

        /// joaat of P + suffix from P's internal state (no finalisation): the numbered families whose prefix is not known.
        static uint Fam(uint state, string suffix)
        {
            uint h = state;
            foreach (byte c in Encoding.ASCII.GetBytes(suffix)) { h += c; h += h << 10; h ^= h >> 6; }
            h += h << 3; h ^= h >> 11; h += h << 15;
            return h;
        }

        static string K(string name) { return "$0x" + Jx(name).ToString("x8"); }
        static string K(uint h) { return "$0x" + h.ToString("x8"); }
        static string Hx(uint h) { return h.ToString("x8"); }

        /// A name, a "0x..." string or a hash as a 32-bit hash (featurelib.h); 0 or null is "none".
        static uint H(object x)
        {
            if (x == null) return 0;
            if (x is uint) return (uint)x;
            if (x is int) return (uint)(int)x;
            var s = (string)x;
            if (s.StartsWith("0x")) return uint.Parse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return Jx(s);
        }

        static SaveException Layout() { return new SaveException("the save is not laid out the way the editor expects; nothing written"); }

        static long Int(JNode n)
        {
            long v;
            if (n == null || n.Num == null || !long.TryParse(n.Num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw Layout();
            return v;
        }

        static bool IsDigits(string s) { return !string.IsNullOrEmpty(s) && s.All(c => c >= '0' && c <= '9'); }

        static uint HexData(JNode n)
        {
            var d = n != null ? n["$data"] : null;
            uint v;
            if (d == null || d.Str == null || !d.Str.StartsWith("0x") || !uint.TryParse(d.Str.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                throw Layout();
            return v;
        }

        static double F32(double x) { return (double)(float)x; }

        /// The game's cached percentage: float32(float32(count / total) * 100) (featurelib.pct32).
        internal static double Pct32(long count, long total)
        {
            if (total == 0) return 0.0;
            return F32(F32((double)Math.Min(count, total) / total) * 100.0);
        }

        /// A float as '%.6f' (how the stats' floats are written), rounded exactly like Python.
        internal static string F6(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) throw new SaveException("a value out of range");
            if (v < 0) return "-" + F6(-v);
            if (v < 4e-7) return "0.000000";
            long bits = BitConverter.DoubleToInt64Bits(v);
            int exp = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (exp == 0) exp = 1; else man |= 1L << 52;
            int e2 = exp - 1075;
            while (e2 < 0 && (man & 1) == 0) { man >>= 1; e2++; }
            decimal n = (decimal)man * 1000000m, q;
            if (e2 >= 0)
            {
                if (v > 1e15) throw new SaveException("a value out of range");
                q = n; for (int i = 0; i < e2; i++) q *= 2;
            }
            else
            {
                decimal pow = 1; for (int i = 0; i < -e2; i++) pow *= 2;
                q = decimal.Truncate(n / pow);
                decimal r = n - q * pow;
                while (r < 0) { q -= 1; r += pow; }
                while (r >= pow) { q += 1; r -= pow; }
                if (2 * r > pow || (2 * r == pow && decimal.Remainder(q, 2) != 0)) q += 1;
            }
            decimal ip = decimal.Truncate(q / 1000000m), fp = q - ip * 1000000m;
            return ip.ToString("0", CultureInfo.InvariantCulture) + "." + fp.ToString("000000", CultureInfo.InvariantCulture);
        }

        static JNode Parse(string text) { int p = 0; return JNode.Parse(text, ref p); }

        static string Sec(SaveMoney.Jsav j, uint sec) { return SaveMoney.Text(j, SaveMoney.Section(j, sec)); }

        /// The edits applied to a text the way SaveMore.Edit applies them (from the end), refusing overlaps.
        static string Spliced(string text, List<SaveMore.Ed> eds)
        {
            var sb = new StringBuilder(text);
            int last = int.MaxValue;
            foreach (var e in eds.OrderByDescending(x => x.Start))
            {
                if (e.Start < 0 || e.End < e.Start || e.End > last || (e.End == last && e.Start == e.End && last != int.MaxValue)) throw Layout();
                sb.Remove(e.Start, e.End - e.Start);
                sb.Insert(e.Start, e.Value);
                last = e.Start;
            }
            return sb.ToString();
        }

        /// Section `sec` (whose text must still be `before`) with `eds` applied; read back: that section is exactly the
        /// planned text and every other section is byte for byte what it was.
        static byte[] Put(byte[] jsav, uint sec, string before, List<SaveMore.Ed> eds)
        {
            if (eds == null || eds.Count == 0) return jsav;
            var expect = Spliced(before, eds);
            var o = SaveMore.Edit(jsav, sec, (t, root) =>
            {
                if (t != before) throw new SaveException("the save changed while it was being edited; nothing written");
                return eds;
            });
            var j0 = SaveMoney.Load(jsav); var j1 = SaveMoney.Load(o);
            if (j0.Count != j1.Count) throw new SaveException("the edit did not read back as planned; nothing written");
            for (int i = 0; i < j0.Count; i++)
            {
                if (j0.Ents[i][0] != j1.Ents[i][0]) throw new SaveException("the edit did not read back as planned; nothing written");
                var b = SaveMoney.Text(j1, i);
                if (j0.Ents[i][0] == sec ? b != expect : b != SaveMoney.Text(j0, i)) throw new SaveException("the edit did not read back as planned; nothing written");
            }
            return o;
        }

        static SaveMore.Ed Ed(JNode n, string v) { return new SaveMore.Ed { Start = n.Start, End = n.End, Value = v }; }
        static SaveMore.Ed Ins(int at, string v) { return new SaveMore.Ed { Start = at, End = at, Value = v }; }

        static void Try(WorldProgressState s, string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { s.Problems.Add(what + ": " + (ex is SaveException ? ex.Message : "not readable in this save")); }
        }

        // =============================================================================================== stats

        /// The stats section's rows (savedit.stat_rows) with Save Garage's rules for changing them (savedit._apply_stats):
        /// the old value checked, floats '%.6f' of float32, bools true / false, the game-wide total kept equal to Lucia +
        /// Jason where it was, and the money-earned totals in step with their sources.
        sealed class Stats
        {
            internal sealed class Grp { public string Key, Type; public List<JNode> Base, Qual, Owner, Val; public List<object> V; }
            sealed class Chg { public Grp G; public int R; public object New; public string Label; }

            static readonly string[][] Types =
            {
                new[] { "$0x085ee24c", "int32" }, new[] { "$0x0d49085d", "float" }, new[] { "$0x77096582", "bool" }, new[] { "$0x21b27639", "bool" },
                new[] { "$0x456ae73c", "u8" }, new[] { "$0xa17a2c2b", "int16" }, new[] { "$0x40ee3695", "u32" }, new[] { "$0x97232209", "int64" },
                new[] { "$0x35e4daa8", "int64" },
            };
            public readonly string Text;
            readonly List<Grp> groups = new List<Grp>();
            public readonly List<uint> A, Q, O;
            readonly Dictionary<Tuple<uint, uint, uint>, KeyValuePair<Grp, int>> where = new Dictionary<Tuple<uint, uint, uint>, KeyValuePair<Grp, int>>();
            readonly List<Chg> changes = new List<Chg>();
            public List<KeyValuePair<JNode, string>> Planned = new List<KeyValuePair<JNode, string>>();

            public Stats(string text)
            {
                Text = text;
                var root = SaveMoney.Path(Parse(text), Code, "$0x0635cbd9");
                if (root == null || root.Obj == null) throw Layout();
                foreach (var t in Types)
                {
                    var v = root[t[0]];
                    if (v == null || v.Obj == null) continue;
                    var cols = new[] { "$0x92f37a48", "$0x4d20ff5b", "$0x46be9d78", "$0x450ce2f0" }.Select(k => v[k] != null ? v[k].Items() : new List<JNode>()).ToList();
                    if (cols.Any(c => c.Count != cols[0].Count)) throw Layout();
                    var g = new Grp { Key = t[0], Type = t[1], Base = cols[0], Qual = cols[1], Owner = cols[2], Val = cols[3], V = new List<object>() };
                    foreach (var n in g.Val) g.V.Add(Read(g.Type, n));
                    groups.Add(g);
                }
                A = Table(root["$0x50983a95"]); Q = Table(root["$0x592f1d24"]); O = Table(root["$0xe93457ea"]);
                foreach (var g in groups)
                    for (int r = 0; r < g.Val.Count; r++)
                    {
                        int b = (int)Int(g.Base[r]), q = (int)Int(g.Qual[r]), o = (int)Int(g.Owner[r]);
                        if (b < 0 || b >= A.Count || q < 0 || q >= Q.Count || o < 0 || o >= O.Count) throw Layout();
                        where[Tuple.Create(A[b], Q[q], O[o])] = new KeyValuePair<Grp, int>(g, r);
                    }
            }

            static List<uint> Table(JNode n) { return n == null ? new List<uint>() : n.Items().Select(x => (uint)(Int(x) & M32)).ToList(); }

            static object Read(string type, JNode n)
            {
                if (n.Num == null) throw Layout();
                if (type == "bool")
                {
                    if (n.Num == "true") return true;
                    if (n.Num == "false") return false;
                    throw Layout();
                }
                if (type == "float") return double.Parse(n.Num, CultureInfo.InvariantCulture);
                return Int(n);
            }

            public static string Fmt(string type, object v)
            {
                if (type == "bool") return (bool)v ? "true" : "false";
                if (type == "float") return F6((double)v);
                return ((long)v).ToString(CultureInfo.InvariantCulture);
            }

            static bool Same(string type, object a, object b)
            {
                if (type == "bool") return Convert.ToBoolean(a) == Convert.ToBoolean(b);
                if (type == "float")
                {
                    double x = Convert.ToDouble(a), y = Convert.ToDouble(b);
                    return Math.Abs(x - y) <= Math.Max(1e-6, Math.Abs(y) * 1e-6);
                }
                return Convert.ToInt64(a) == Convert.ToInt64(b);
            }

            static object Coerce(string type, object v)
            {
                if (type == "bool")
                {
                    if (v is bool) return v;
                    if (v is long && ((long)v == 0 || (long)v == 1)) return (long)v == 1;
                    throw new SaveException("a stat value of the wrong kind");
                }
                if (v is bool) throw new SaveException("a stat value of the wrong kind");
                double lo = 0, hi;
                switch (type)
                {
                    case "int32": hi = int.MaxValue; break;
                    case "u32": hi = uint.MaxValue; break;
                    case "int16": hi = short.MaxValue; break;
                    case "u8": hi = 127; break;
                    case "float": hi = 1e12; break;
                    default: hi = long.MaxValue; break;
                }
                if (type == "float")
                {
                    double f = Convert.ToDouble(v);
                    if (double.IsNaN(f) || double.IsInfinity(f) || f < lo || f > hi) throw new SaveException("a stat value out of range");
                    return f;
                }
                long i;
                if (v is double)
                {
                    double d = (double)v;
                    if (d != Math.Floor(d) || Math.Abs(d) > 9e18) throw new SaveException("a stat value of the wrong kind");
                    i = (long)d;
                }
                else i = Convert.ToInt64(v);
                if (i < lo || (type != "int64" && i > hi)) throw new SaveException("a stat value out of range");
                return i;
            }

            KeyValuePair<Grp, int>? Loc(object b, object q, object o)
            {
                KeyValuePair<Grp, int> x;
                return where.TryGetValue(Tuple.Create(H(b), H(q), H(o)), out x) ? x : (KeyValuePair<Grp, int>?)null;
            }

            public bool Has(object b, object q, object o = null) { return Loc(b, q, o ?? ST) != null; }

            /// The value (with the changes queued), or null when the row does not exist.
            public object Value(object b, object q, object o = null)
            {
                var l = Loc(b, q, o ?? ST);
                if (l == null) return null;
                var c = changes.FirstOrDefault(x => x.G == l.Value.Key && x.R == l.Value.Value);
                return c != null ? c.New : l.Value.Key.V[l.Value.Value];
            }

            public long? L(object b, object q, object o = null)
            {
                var v = Value(b, q, o);
                if (v == null) return null;
                if (v is bool) return (bool)v ? 1 : 0;
                if (v is double) return (long)(double)v;
                return (long)v;
            }

            public double? D(object b, object q, object o = null)
            {
                var v = Value(b, q, o);
                if (v == null) return null;
                if (v is bool) return (bool)v ? 1 : 0;
                if (v is long) return (long)v;
                return (double)v;
            }

            public string Type(object b, object q, object o = null) { var l = Loc(b, q, o ?? ST); return l == null ? null : l.Value.Key.Type; }

            /// Queue a change; false when the row does not exist (featurelib.Stats.set).
            public bool Set(object b, object q, object nv, string label, object o = null)
            {
                var l = Loc(b, q, o ?? ST);
                if (l == null) return false;
                var g = l.Value.Key; int r = l.Value.Value;
                if (g.Type == "float") nv = F32(Convert.ToDouble(nv));
                changes.RemoveAll(x => x.G == g && x.R == r);
                if (!Same(g.Type, g.V[r], nv)) changes.Add(new Chg { G = g, R = r, New = nv, Label = label });
                return true;
            }

            public void Put(object b, object q, object nv, string label, object o = null)
            {
                if (!Set(b, q, nv, label, o)) throw Layout();
            }

            public bool Pending { get { return changes.Count > 0; } }

            /// The base indexes of the money stats SaveMoney keeps in step (money.money_bases + stash_base): never written here.
            List<int> MoneyBases()
            {
                var o = new List<int>();
                var at = new Dictionary<uint, int>();
                for (int i = 0; i < A.Count; i++) if (!at.ContainsKey(A[i])) at[A[i]] = i;
                foreach (var kv in new[] { new KeyValuePair<string, int>("moneyownednowpocket", 265), new KeyValuePair<string, int>("moneyownednowbank", 262),
                                           new KeyValuePair<string, int>("moneyownednow", 274), new KeyValuePair<string, int>("moneyownednowsavings", 275),
                                           new KeyValuePair<string, int>("moneyownednowstash", 266) })
                {
                    int i;
                    if (at.TryGetValue(Jx(kv.Key), out i)) o.Add(i);
                    else if (kv.Value >= A.Count) o.Add(kv.Value);
                }
                return o;
            }

            /// The edits of the stats text for the changes queued; one log line per row changed.
            public List<SaveMore.Ed> Edits(List<string> log)
            {
                var final = new List<KeyValuePair<KeyValuePair<Grp, int>, object>>();
                Func<Grp, int, int> idx = (g, r) => final.FindIndex(x => x.Key.Key == g && x.Key.Value == r);
                var explicitTotal = new HashSet<string>();
                var prot = MoneyBases();
                var lines = new List<string>();
                foreach (var c in changes)
                {
                    if (c.G.Key == "$0x97232209" && prot.Contains((int)Int(c.G.Base[c.R]))) throw new SaveException("a money stat cannot be changed here");
                    var nv = Coerce(c.G.Type, c.New);
                    if (Same(c.G.Type, nv, c.G.V[c.R])) continue;
                    final.Add(new KeyValuePair<KeyValuePair<Grp, int>, object>(new KeyValuePair<Grp, int>(c.G, c.R), nv));
                    if (Int(c.G.Owner[c.R]) == 0) explicitTotal.Add(c.G.Key + ":" + c.R);
                    lines.Add((c.Label ?? "stat") + ": " + Fmt(c.G.Type, c.G.V[c.R]) + " -> " + Fmt(c.G.Type, nv));
                }
                // the game-wide total (owner 0) kept equal to Lucia + Jason, where it was equal before
                Func<Grp, long, long, long, int> rowOf = (g, b, q, o) =>
                {
                    int found = -1;
                    for (int r = 0; r < g.Val.Count; r++) if (Int(g.Base[r]) == b && Int(g.Qual[r]) == q && Int(g.Owner[r]) == o) found = r;
                    return found;
                };
                foreach (var f in final.ToList())
                {
                    var g = f.Key.Key; int r = f.Key.Value;
                    long ow = Int(g.Owner[r]);
                    if (g.Type == "bool" || (ow != 1 && ow != 2)) continue;
                    long b = Int(g.Base[r]), q = Int(g.Qual[r]);
                    int r0 = rowOf(g, b, q, 0), r1 = rowOf(g, b, q, 1), r2 = rowOf(g, b, q, 2);
                    if (r0 < 0 || r1 < 0 || r2 < 0 || explicitTotal.Contains(g.Key + ":" + r0)) continue;
                    object v0 = g.V[r0], v1 = g.V[r1], v2 = g.V[r2];
                    if (!Same(g.Type, v0, Add(g.Type, v1, v2))) continue;
                    int i1 = idx(g, r1), i2 = idx(g, r2);
                    var total = Coerce(g.Type, Add(g.Type, i1 >= 0 ? final[i1].Value : v1, i2 >= 0 ? final[i2].Value : v2));
                    if (!Same(g.Type, total, v0))
                    {
                        int i0 = idx(g, r0);
                        var kv = new KeyValuePair<KeyValuePair<Grp, int>, object>(new KeyValuePair<Grp, int>(g, r0), total);
                        if (i0 >= 0) final[i0] = kv; else final.Add(kv);
                        lines.Add("game-wide total kept in step: " + Fmt(g.Type, v0) + " -> " + Fmt(g.Type, total));
                    }
                }
                // the money-earned totals in step with the sources edited (tasks, robberies, safe, till, pickups)
                uint le = 0xd5188146;
                var sources = new[] { "tasks", "robberies", "safe", "till", "pickups" }.Select(x => Jx(x)).ToList();
                long d1 = 0, d2 = 0;
                foreach (var f in final)
                {
                    var g = f.Key.Key; int r = f.Key.Value;
                    long q = Int(g.Qual[r]), ow = Int(g.Owner[r]);
                    if (g.Type == "bool" || g.Type == "float") continue;
                    if (A[(int)Int(g.Base[r])] == le && q != 0 && sources.Contains(Q[(int)q]) && (ow == 1 || ow == 2))
                    {
                        long dd = (long)f.Value - (long)g.V[r];
                        if (ow == 1) d1 += dd; else d2 += dd;
                    }
                }
                if (d1 != 0 || d2 != 0)
                    foreach (var g in groups)
                    {
                        if (g.Type == "bool" || g.Type == "float") continue;
                        for (int r = 0; r < g.Val.Count; r++)
                        {
                            if (A[(int)Int(g.Base[r])] != le || Int(g.Qual[r]) != 0 || idx(g, r) >= 0) continue;
                            long o = Int(g.Owner[r]);
                            long add = o == 0 ? d1 + d2 : o == 1 ? d1 : o == 2 ? d2 : 0;
                            if (add == 0) continue;
                            var nv = Coerce(g.Type, Math.Max(0, (long)g.V[r] + add));
                            final.Add(new KeyValuePair<KeyValuePair<Grp, int>, object>(new KeyValuePair<Grp, int>(g, r), nv));
                            lines.Add("money earned kept in step: " + Fmt(g.Type, g.V[r]) + " -> " + Fmt(g.Type, nv));
                        }
                    }
                var eds = new List<SaveMore.Ed>();
                Planned = new List<KeyValuePair<JNode, string>>();
                foreach (var f in final)
                {
                    var g = f.Key.Key; int r = f.Key.Value;
                    var n = g.Val[r];
                    if (!Same(g.Type, Read(g.Type, n), g.V[r])) throw new SaveException("a stat changed before it was written; nothing written");
                    var tok = Fmt(g.Type, f.Value);
                    eds.Add(Ed(n, tok));
                    Planned.Add(new KeyValuePair<JNode, string>(n, tok));
                }
                log.AddRange(lines);
                return eds;
            }

            static object Add(string type, object a, object b)
            {
                if (type == "float") return Convert.ToDouble(a) + Convert.ToDouble(b);
                return Convert.ToInt64(a) + Convert.ToInt64(b);
            }
        }

        /// Writes the queued stats changes; read back: every row planned holds its new token.
        static byte[] PutStats(byte[] jsav, Stats st, List<string> log)
        {
            var eds = st.Edits(log);
            if (eds.Count == 0) return jsav;
            var o = Put(jsav, SecStat, st.Text, eds);
            var back = new Stats(Sec(SaveMoney.Load(o), SecStat));
            if (back.Text.Length < 2) throw new SaveException("the edit did not read back as planned; nothing written");
            return o;
        }

        // =============================================================================================== the 100% checklist

        // checklist.LINES in screen order: the cached percentage's qualifier and the line's weight in the overall figure.
        static readonly object[][] ChecklistLines =
        {
            new object[] { "story", 50 }, new object[] { "optionaltasks", 6 }, new object[] { "allgangs", 3 }, new object[] { "bankrobbery", 2 },
            new object[] { "paydayloanrobbery", 2 }, new object[] { "smashngrabsrobbery", 2 }, new object[] { "holdupsrobbery", 2 },
            new object[] { "solddrugs", 2 }, new object[] { "soldjewelry", 2 }, new object[] { "soldcash", 2 }, new object[] { "bankvaultrobbed", 2 },
            new object[] { "soldvehicles", 2 }, new object[] { "soldkentontreasures", 1 }, new object[] { "soldsportscards", 1 },
            new object[] { "wainklocations", 1 }, new object[] { 0x3c1ff692u, 1 }, new object[] { "booksandmagazines", 1 },
            new object[] { "uniquemeditations", 1 }, new object[] { 0x66d7b9ddu, 1 }, new object[] { 0x69ed6abbu, 1 }, new object[] { "styles", 1 },
            new object[] { "uniqueraceswon", 1 }, new object[] { "racechallenges", 1 }, new object[] { "shootingrangegoldmedals", 1 },
            new object[] { "arcadegameany", 1 }, new object[] { "pool", 1 }, new object[] { "golfcoursescompleted", 1 },
            new object[] { "basketballhoopalllocations", 1 }, new object[] { "droneracesroutescompleted", 1 }, new object[] { "totalstunts", 1 },
            new object[] { "challengescompleted", 1 }, new object[] { 0xa49f352bu, 1 }, new object[] { "vehiclesdiscovered", 1 },
            new object[] { "weaponsdiscovered", 1 }, new object[] { "animalsdiscovered", 1 },
        };

        /// The overall figure as the game computes it (checklist.overall_of: float32, screen order).
        static double Overall(Stats st)
        {
            double acc = 0;
            foreach (var ln in ChecklistLines)
                acc = F32(acc + F32(F32((int)ln[1] / 100.0) * F32(st.D(TP, ln[0]) ?? 0.0)));
            return acc;
        }

        /// The stored overall figure's token and the one recomputed from the save's own line percentages (for tests).
        internal static string[] OverallCheck(byte[] jsav)
        {
            var st = new Stats(Sec(SaveMoney.Load(jsav), SecStat));
            var v = st.D(TP, 0u);
            return new[] { v == null ? null : F6(F32(v.Value)), F6(Overall(st)) };
        }

        /// checklist.refresh_overall: false when the overall row is missing.
        static bool RefreshOverall(Stats st)
        {
            if (st.D(TP, 0u) == null) return false;
            st.Set(TP, 0u, Overall(st), "100% completion (overall)");
            return true;
        }

        // =============================================================================================== challenge trackers

        sealed class Score { public JNode Tok; public uint Base, Item, Scope, Challenge, Set; }

        /// The scores of the incomplete challenges (challenges._records / _scores).
        static List<Score> OpenScores(JNode root)
        {
            var sets = SaveMoney.Path(root, Code, "$0x3000010d", K("savedChallengeSets"));
            if (sets == null || sets.Arr == null) throw Layout();
            var o = new List<Score>();
            foreach (var set in sets.Arr)
            {
                if (set.Obj == null) throw Layout();
                uint sid = HexData(set[K("challengeSetId")]);
                var list = set[K("savedChallenges")];
                if (list == null || list.Arr == null) throw Layout();
                foreach (var rec in list.Arr)
                {
                    if (rec.Obj == null) throw Layout();
                    var done = rec[K("isComplete")];
                    if (done == null || (done.Num != "true" && done.Num != "false")) throw Layout();
                    uint id = HexData(rec[K("challengeId")]);
                    var param = rec[K("pSaveParam")];
                    if (param == null) throw Layout();
                    if (done.Num == "true") continue;
                    var mine = new List<Score>();
                    Scores(param, mine);
                    foreach (var s in mine) { s.Challenge = id; s.Set = sid; o.Add(s); }
                }
            }
            return o;
        }

        static void Scores(JNode p, List<Score> o)
        {
            if (p == null || p.Obj == null) return;
            var sub = p[K("saveParams")];
            if (sub != null)
            {
                if (sub.Arr == null) throw Layout();
                foreach (var e in sub.Arr) Scores(e, o);
            }
            var sc = p[K("score")]; var src = p[K("sourceId")];
            if (sc != null && src != null && src.Obj != null && src[K("BaseId")] != null)
                o.Add(new Score { Tok = sc, Base = HexData(src[K("BaseId")]), Item = HexData(src[K("ItemId")]), Scope = HexData(src[K("Scope")]) });
        }

        /// activities2.mirror_trackers: incomplete trackers whose score points at a moved story000 row and equals its old
        /// value get the new one. moved: (base, qualifier, owner) hashes -> (old, new).
        static List<SaveMore.Ed> MirrorTrackers(JNode root, Dictionary<Tuple<uint, uint, uint>, long[]> moved, List<string> log)
        {
            var eds = new List<SaveMore.Ed>();
            foreach (var s in OpenScores(root))
            {
                long[] v;
                if (!moved.TryGetValue(Tuple.Create(s.Base, s.Item, s.Scope), out v)) continue;
                var tok = s.Tok.Num;
                if (tok == null || !IsDigits(tok.TrimStart('-'))) continue;
                if (tok != Fmt(v[0])) { log.Add("challenge " + Hx(s.Challenge) + ": score " + tok + " kept (counter was " + v[0] + ")"); continue; }
                eds.Add(Ed(s.Tok, Fmt(v[1])));
                log.Add("challenge " + Hx(s.Challenge) + " score: " + v[0] + " -> " + v[1]);
            }
            return eds;
        }

        static string Fmt(long v) { return v.ToString(CultureInfo.InvariantCulture); }

        // =============================================================================================== read

        public static WorldProgressState Read(byte[] jsav)
        {
            var s = new WorldProgressState();
            SaveMoney.Jsav j = null;
            Stats st = null;
            try { j = SaveMoney.Load(jsav); st = new Stats(Sec(j, SecStat)); }
            catch (Exception) { s.Problems.Add("stats: not readable in this save"); return s; }
            Try(s, "overall", () => { var v = st.D(TP, 0u); if (v != null) s.Overall = v.Value; });
            Try(s, "collectibles", () => ReadCollectibles(j, st, s));
            Try(s, "map categories", () => ReadDiscovery(j, s));
            Try(s, "gang operations", () => ReadGangs(j, st, s));
            Try(s, "robberies", () => ReadRobberies(j, st, s));
            Try(s, "hoops", () => ReadHoops(st, s));
            Try(s, "gyms", () => ReadGyms(j, st, s));
            Try(s, "fencing", () => ReadFencing(st, s));
            Try(s, "missed events", () => ReadSocial(j, s));
            Try(s, "compendium", () => ReadCompendium(j, st, s));
            return s;
        }

        // =============================================================================================== apply

        public static byte[] Apply(byte[] jsav, WorldProgressEdit e, List<string> log)
        {
            if (e == null || !e.Any) return jsav;
            var mine = new List<string>();                  // given to the caller only when every step succeeded
            byte[] o;
            try { o = ApplySteps(jsav, e, mine); }
            catch (SaveException) { throw; }
            catch (Exception) { throw new SaveException("unexpected error while editing this save; nothing written"); }
            if (log != null) log.AddRange(mine);
            return o;
        }

        static byte[] ApplySteps(byte[] jsav, WorldProgressEdit e, List<string> log)
        {
            var o = jsav;
            // the compendium first: like Save Garage it leaves the overall figure alone, and the steps after it that
            // recompute that figure then include its percentages (so a second identical apply changes nothing)
            if (e.CompendiumAnimals || e.CompendiumWeapons) o = ApplyCompendium(o, e, log);
            if (e.Collectibles != null && e.Collectibles.Count > 0) o = ApplyCollectibles(o, e.Collectibles, log);
            if (e.DiscoverPlaces) o = ApplyDiscovery(o, log);
            if (e.GangsCounterOnly) o = ApplyGangs(o, log);
            if (e.Robberies) o = ApplyRobberies(o, e, log);
            if (e.Hoops) o = ApplyHoops(o, log);
            if (e.Gyms) o = ApplyGyms(o, log);
            if (e.Fencing) o = ApplyFencing(o, e, log);
            if (e.Collab1010 > 0) o = ApplySocial(o, e.Collab1010, log);
            return o;
        }

        // =============================================================================================== collectibles (collectibles2.py)

        const int Done = 5, Returned = 7;
        static readonly string KU = K("UniqueCollectibles"), KI = K("InfiniteCollectibles"), KKeys = K("keys"), KTime = K("timestampsSec"),
                               KFlags = K("stateFlags"), KCount = K("foundCounts"), KTurned = K("turnedInCounts");

        sealed class Table { public Dictionary<string, List<JNode>> Cols = new Dictionary<string, List<JNode>>(); public Dictionary<uint, List<int>> Pos = new Dictionary<uint, List<int>>(); public List<uint> Order = new List<uint>(); public string[] ColKeys; }

        static Dictionary<string, Table> Tables(JNode root)
        {
            var sec = SaveMoney.Path(root, Code, "$0xe4fcc5fa");
            if (sec == null || sec.Obj == null) throw Layout();
            var o = new Dictionary<string, Table>();
            foreach (var name in new[] { "U", "I" })
            {
                var obj = sec[name == "U" ? KU : KI];
                if (obj == null || obj.Obj == null) throw Layout();
                var tab = new Table { ColKeys = name == "U" ? new[] { KKeys, KTime, KFlags } : new[] { KKeys, KTime, KFlags, KCount, KTurned } };
                int n = name == "U" ? 722 : 887;
                foreach (var c in tab.ColKeys)
                {
                    var col = obj[c];
                    if (col == null) throw Layout();
                    var items = col.Items();
                    if (items.Count != n || items.Any(x => x.Num == null)) throw Layout();
                    tab.Cols[c] = items;
                }
                for (int i = 0; i < n; i++)
                {
                    uint k = (uint)(Int(tab.Cols[KKeys][i]) & M32);
                    List<int> ps;
                    if (!tab.Pos.TryGetValue(k, out ps)) { tab.Pos[k] = ps = new List<int>(); tab.Order.Add(k); }
                    ps.Add(i);
                }
                o[name] = tab;
            }
            return o;
        }

        static long[] Entry(Table t, int i) { return t.ColKeys.Skip(1).Select(c => Int(t.Cols[c][i])).ToArray(); }

        // the key sets (collectibles2.py)
        static List<uint> Range(string fmt, int from, int to) { var o = new List<uint>(); for (int n = from; n <= to; n++) o.Add(Jx(string.Format(CultureInfo.InvariantCulture, fmt, n))); return o; }
        static List<uint> Family(uint state, string fmt, int from, int to) { var o = new List<uint>(); for (int n = from; n <= to; n++) o.Add(Fam(state, n.ToString(fmt, CultureInfo.InvariantCulture))); return o; }

        static readonly List<uint> Hoops = Range("basketballhoop{0}", 0, 99);
        static readonly List<uint> Ahol = Range("streetartaholtrashloc{0:000}", 1, 112);
        static readonly List<uint> Flamingos = SaveWorldProgressData.FlamingoSuffixes.Select(x => Jx("pinkflamingoslocation" + x)).ToList();
        static readonly List<uint> Magazines = new[] { "cars", "conspiracy", "fishing", "fitness", "guns", "prepper", "superrich", "wealth", "maleporno", "femaleporno", "spanishgossip" }
            .Select(x => Jx("collectiblemagazine" + x)).Concat(new[] { 0xbddb04f2u }).ToList();
        static readonly List<uint> BookSwaps = Range("collectiblelibrarybook{0:000}", 1, 7);
        static readonly List<uint> Watches = Range("watchblancgiroux{0:000}", 1, 12).Concat(Range("watchcrowex{0:000}", 1, 13)).Concat(Range("watchnovak{0:000}", 1, 9)).ToList();
        static readonly List<uint> MagStyles = Range("uniquelooktattoo{0:000}", 1, 17).Concat(Range("uniquelookmakeup{0:000}", 1, 8))
            .Concat(Range("uniquelookhairstylefemale{0:000}", 1, 7)).Concat(Range("uniquelookhairstylemale{0:000}", 1, 7)).ToList();
        static readonly List<uint> Wyman = new[] { "kitcar", "mamba", "riata", "transgressor", "deviant" }.Select(x => Jx("wyman" + x + "vehicle")).ToList();
        static readonly List<uint> Scan146 = Family(0x73eb3813, "000", 1, 146);
        static readonly List<uint> DoubloonsOcio = Family(0xf69a5e42, "0", 0, 3);
        static readonly List<uint> GoldDoubloons = Range("golddoubloonlocation{0:000}", 1, 99);
        static readonly List<uint> Inf303 = Family(0xd693c97f, "000", 1, 303);
        static readonly List<uint> Cards = SaveWorldProgressData.Cards.ToList();
        static readonly List<uint> Kenton = SaveWorldProgressData.KentonTreasures.ToList();

        static HashSet<uint> KnownUnique()
        {
            var u = new HashSet<uint>();
            foreach (var l in new[] { Hoops, Ahol, Flamingos, Magazines, BookSwaps, Watches, MagStyles, Wyman, Scan146, Kenton }) u.UnionWith(l);
            return u;
        }

        static List<uint> Unnamed(Dictionary<string, Table> tabs) { var k = KnownUnique(); return tabs["U"].Order.Where(x => !k.Contains(x)).ToList(); }

        static int[] Found(Table t, IEnumerable<uint> keys)
        {
            int f = 0, o = 0, m = 0;
            foreach (var k in keys)
            {
                List<int> ps;
                if (!t.Pos.TryGetValue(k, out ps)) { m++; continue; }
                var e = Entry(t, ps[0]);
                if (e[1] == Done || e[1] == Returned) f++;
                else if (e.Any(x => x != 0)) o++;
            }
            return new[] { f, o, m };
        }

        // checklist lines the collectibles move: key -> (percentage qualifier, total)
        static readonly Dictionary<string, object[]> ColLines = new Dictionary<string, object[]>
        {
            { "magazines", new object[] { "booksandmagazines", 30, "MAGAZINES, BOOKS & COMICS FOUND" } },
            { "styles", new object[] { "styles", 70, "DISCOVERED STYLES" } },
            { "cardsets", new object[] { "soldsportscards", 15, "COLLECTIBLE CARD SETS FOUND" } },
            { "kenton", new object[] { "soldkentontreasures", 5, "KENTON SETS COMPLETED" } },
            { "underwater", new object[] { 0x3c1ff692u, 33, "UNDERWATER DISCOVERIES FOUND" } },
            { "waink", new object[] { "wainklocations", 100, "WAiNK LOCATIONS SCANNED" } },
        };

        static WorldProgressLine Line(Stats st, string key)
        {
            var d = ColLines[key];
            var pct = st.D(TP, d[0]);
            int of = (int)d[1];
            return new WorldProgressLine { Key = key, Label = (string)d[2], Of = of, Percent = pct ?? -1, Value = pct == null ? -1 : (long)Math.Round(pct.Value * of / 100.0) };
        }

        static void ReadCollectibles(SaveMoney.Jsav j, Stats st, WorldProgressState s)
        {
            var tabs = Tables(Parse(Sec(j, SecCol)));
            Table U = tabs["U"], I = tabs["I"];
            Action<string, string, Table, IEnumerable<uint>> cat = (key, label, t, keys) =>
            {
                var list = keys.ToList();
                var f = Found(t, list);
                s.Collectibles.Add(new WorldProgressCount { Key = key, Label = label, Found = f[0], Other = f[1], Total = list.Count });
            };
            cat("magazines", "Magazines (identified)", U, Magazines);
            cat("cards", "Collectible cards", I, Cards);
            cat("watches", "Luxury watches", U, Watches);
            cat("bookswaps", "Book swaps", U, BookSwaps);
            cat("magazinestyles", "Magazine styles", U, MagStyles);
            cat("flamingos", "Cocaine flamingos", U, Flamingos);
            cat("scantargets", "Underwater discoveries + WAiNK (146 scan targets)", U, Scan146);
            cat("unidentified", "Unidentified collectibles (playlist posters among them)", U, Unnamed(tabs));
            // as collectibles2.read counts them: a treasure is found at 5 or 7 (returned to Kenton), a doubloon pickup
            // only at 5; 'other' is any other non-zero state flag
            int kFound = 0, kOther = 0;
            foreach (var k in Kenton)
            {
                List<int> ps;
                if (!U.Pos.TryGetValue(k, out ps)) continue;
                long f = Entry(U, ps[0])[1];
                if (f == Done || f == Returned) kFound++; else if (f != 0) kOther++;
            }
            foreach (var k in DoubloonsOcio)
            {
                List<int> ps;
                if (!I.Pos.TryGetValue(k, out ps)) throw Layout();
                long f = Entry(I, ps[0])[1];
                if (f == Done) kFound++; else if (f != 0) kOther++;
            }
            s.Collectibles.Add(new WorldProgressCount { Key = "kenton", Label = "Kenton's treasures + N.S. del Ocio doubloons", Found = kFound, Other = kOther, Total = Kenton.Count + DoubloonsOcio.Count });
            var xu = Found(U, Ahol); var xi = Found(I, GoldDoubloons.Concat(Inf303));
            s.Collectibles.Add(new WorldProgressCount { Key = "extras", Label = "Ahol street art, gold doubloons, the 303 family", Found = xu[0] + xi[0], Other = xu[1] + xi[1], Total = Ahol.Count + GoldDoubloons.Count + Inf303.Distinct().Count() });
            cat("hoops", "Basketball hoops (table)", U, Hoops);
            foreach (var k in new[] { "magazines", "styles", "cardsets", "kenton", "underwater", "waink" }) s.CollectibleLines.Add(Line(st, k));
            s.KentonSets = st.L(NC, "collectiblesetscompleted") ?? -1;
        }

        static byte[] ApplyCollectibles(byte[] jsav, List<string> want, List<string> outLog)
        {
            var cats = want.Distinct().ToList();
            // Kenton's sets: Save Garage lists them as not offered (read only); its experimental write is not ported.
            if (cats.Contains("kenton")) throw new SaveException("Kenton's sets are read only (not offered by Save Garage)");
            foreach (var c in cats) if (!CollectibleKeys.Contains(c)) throw new SaveException("unknown collectible kind: " + c);
            var log = new List<string>();                      // kept only when the save changes
            var j = SaveMoney.Load(jsav);
            string t = Sec(j, SecCol);
            var tabs = Tables(Parse(t));
            var spawn = SaveMoney.Path(Parse(Sec(j, SecSpawn)), Script, "$0xec2a7ce9", "$0x45a134ec", "$0xdee94c27", "$0xebeb1c7f");
            long now = Int(spawn);
            var st = new Stats(Sec(j, SecStat));
            // edits: (table, column) -> row -> value
            var edits = new Dictionary<string, Dictionary<int, long>>();
            Func<string, string, Dictionary<int, long>> col = (tn, ck) => { Dictionary<int, long> d; if (!edits.TryGetValue(tn + ck, out d)) edits[tn + ck] = d = new Dictionary<int, long>(); return d; };
            var marked = new Dictionary<string, int>();
            var unnamed = Unnamed(tabs);
            Func<string, List<uint>, Dictionary<string, long>, int> mark = (tn, keys, nv) =>
            {
                var tab = tabs[tn];
                int n = 0;
                foreach (var k in keys)
                {
                    List<int> ps;
                    if (!tab.Pos.TryGetValue(k, out ps)) throw Layout();
                    int i = ps[0];                                     // a key listed twice (bb37d528): only its first entry
                    var cur = Entry(tab, i);
                    if (cur[1] == Done || cur[1] == Returned) continue;
                    if (cur.Any(x => x != 0)) { log.Add("collectible " + Hx(k) + " kept (state " + string.Join(",", cur.Select(x => Fmt(x))) + ")"); continue; }
                    if (col(tn, KFlags).ContainsKey(i)) continue;
                    foreach (var kv in nv) col(tn, kv.Key)[i] = kv.Value;
                    n++;
                }
                return n;
            };
            foreach (var c in cats)
            {
                int n = 0;
                switch (c)
                {
                    case "magazines": n = mark("U", Magazines, new Dictionary<string, long> { { KTime, 1 }, { KFlags, Done } }); break;
                    case "bookswaps": n = mark("U", BookSwaps, new Dictionary<string, long> { { KTime, 1 }, { KFlags, Done } }); break;
                    case "cards": n = mark("I", Cards, new Dictionary<string, long> { { KTime, now }, { KFlags, Done }, { KCount, 1 } }); break;
                    case "watches": n = mark("U", Watches, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } }); break;
                    case "magazinestyles": n = mark("U", MagStyles, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } }); break;
                    case "flamingos": n = mark("U", Flamingos, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } }); break;
                    case "scantargets": n = mark("U", Scan146, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } }); break;
                    case "unidentified": n = mark("U", unnamed, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } }); break;
                    case "extras":
                        n = mark("U", Ahol, new Dictionary<string, long> { { KTime, now }, { KFlags, Done } });
                        n += mark("I", GoldDoubloons.Concat(Inf303).Distinct().ToList(), new Dictionary<string, long> { { KTime, now }, { KFlags, Done }, { KCount, 1 } });
                        break;
                }
                marked[c] = n;
                log.Add("collectibles " + c + ": " + n + " marked found" + (CollectibleExperimental.Contains(c) ? " (experimental)" : ""));
            }
            Func<string, int> m = c => marked.ContainsKey(c) ? marked[c] : 0;
            Func<string, List<uint>, bool> allFound = (tn, keys) =>
            {
                var tab = tabs[tn];
                foreach (var k in keys)
                {
                    List<int> ps;
                    if (!tab.Pos.TryGetValue(k, out ps)) return false;
                    int i = ps[0];
                    Dictionary<int, long> fl;
                    long flag = edits.TryGetValue(tn + KFlags, out fl) && fl.ContainsKey(i) ? fl[i] : Entry(tab, i)[1];
                    if (flag != Done && flag != Returned) return false;
                }
                return true;
            };
            // the two lines with no counter follow the number of entries newly found
            foreach (var ls in new[] { new[] { "magazines", "magazines", "bookswaps" }, new[] { "styles", "watches", "magazinestyles" } })
            {
                int n = m(ls[1]) + m(ls[2]);
                if (n == 0) continue;
                var ln = Line(st, ls[0]);
                if (ln.Percent < 0) throw Layout();
                st.Set(TP, ColLines[ls[0]][0], Pct32(ln.Value + n, ln.Of), ln.Label);
            }
            int nColl = m("cards") + m("watches") + m("magazinestyles");
            if (nColl > 0)
            {
                var cur = st.L(NC, "collectibles");
                if (cur == null) throw Layout();
                st.Set(NC, "collectibles", cur.Value + nColl, "numcollected.collectibles");
            }
            if (m("cards") > 0)
            {
                var cur = st.L(NC, "collectiblecards");
                if (cur == null) throw Layout();
                st.Set(NC, "collectiblecards", cur.Value + m("cards"), "numcollected.collectiblecards");
                int left = 0;
                Dictionary<int, long> fl;
                edits.TryGetValue("I" + KFlags, out fl);
                foreach (var k in Cards)
                    foreach (var i in tabs["I"].Pos[k])
                    {
                        long f = Entry(tabs["I"], i)[1];
                        if (f != Done && f != Returned && (fl == null || !fl.ContainsKey(i))) left++;
                    }
                if (left == 0) st.Set(TP, "soldsportscards", Pct32(15, 15), "Collectible card sets");
                else log.Add("card set percentage unchanged: " + left + " cards still unfound");
                log.Add("card items are not added to the inventory");
            }
            if (cats.Contains("cards") && m("cards") == 0 && allFound("I", Cards)) st.Set(TP, "soldsportscards", Pct32(15, 15), "Collectible card sets");
            if (m("watches") > 0) log.Add("watch garments are not added to the wardrobe");
            if (m("magazinestyles") > 0) log.Add("magazine styles: the store unlocks are not verified");
            bool flamPct = false;
            if (cats.Contains("scantargets") && allFound("U", Scan146))
            {
                st.Put(TP, "wainklocations", 100.0, "WAiNK LOCATIONS SCANNED");
                st.Put(TP, 0x3c1ff692u, 100.0, "UNDERWATER DISCOVERIES FOUND");
            }
            if (cats.Contains("unidentified") && allFound("U", unnamed))
            {
                if (allFound("U", Magazines.Concat(BookSwaps).ToList())) st.Put(TP, "booksandmagazines", 100.0, "MAGAZINES, BOOKS & COMICS FOUND");
                if (allFound("U", Watches.Concat(MagStyles).ToList())) st.Put(TP, "styles", 100.0, "DISCOVERED STYLES");
            }
            if ((cats.Contains("flamingos") || cats.Contains("unidentified")) && allFound("U", Flamingos) && allFound("U", unnamed))
            {
                st.Put(TP, 0x66d7b9ddu, 100.0, "Cocaine flamingos / unique playlists (1)");
                st.Put(TP, 0x69ed6abbu, 100.0, "Cocaine flamingos / unique playlists (2)");
                flamPct = true;
            }
            if (cats.Contains("flamingos") && !flamPct) log.Add("flamingo percentage not written (its row is not identified)");
            var eds = new List<SaveMore.Ed>();
            foreach (var tn in new[] { "U", "I" })
                foreach (var ck in tabs[tn].ColKeys)
                {
                    Dictionary<int, long> d;
                    if (!edits.TryGetValue(tn + ck, out d)) continue;
                    foreach (var kv in d) eds.Add(Ed(tabs[tn].Cols[ck][kv.Key], Fmt(kv.Value)));
                }
            if (!RefreshOverall(st)) throw Layout();
            var slog = new List<string>();
            var o = Put(jsav, SecCol, t, eds);
            o = PutStats(o, st, slog);
            if (eds.Count == 0 && slog.Count == 0) return jsav;
            log.AddRange(slog);
            // read back: every entry marked is found now
            var back = Tables(Parse(Sec(SaveMoney.Load(o), SecCol)));
            foreach (var tn in new[] { "U", "I" })
            {
                Dictionary<int, long> d;
                if (!edits.TryGetValue(tn + KFlags, out d)) continue;
                foreach (var kv in d) if (Entry(back[tn], kv.Key)[1] != kv.Value) throw new SaveException("the edit did not read back as planned; nothing written");
            }
            outLog.AddRange(log);
            return o;
        }

        // =============================================================================================== map categories (discovery.py)

        static readonly string KDisc = K("Discovered"), KRecs = "$0x713b0597", KName = K("Name"), KFlagState = K("FlagState"), KStateFlags = K("StateFlags");

        sealed class DiscRec { public int Index; public int Bits; public int Found; public JNode Node; }

        static void DiscState(JNode root, out List<uint> names, out Dictionary<uint, DiscRec> recs, out JNode discList, out JNode recList)
        {
            var sec = SaveMoney.Path(root, Code, "$0x940e954d");
            if (sec == null || sec.Obj == null) throw Layout();
            discList = sec[KDisc]; recList = sec[KRecs];
            if (discList == null || discList.Arr == null || recList == null || recList.Arr == null) throw Layout();
            names = discList.Arr.Select(x => HexData(x)).ToList();
            recs = new Dictionary<uint, DiscRec>();
            for (int i = 0; i < recList.Arr.Count; i++)
            {
                var r = recList.Arr[i];
                if (r.Obj == null) throw Layout();
                uint h = HexData(r[KName]);
                var bits = r[KDisc];
                if (bits == null || bits.Obj == null || bits["$bits"] == null) throw Layout();
                int found = 0;
                foreach (var w in bits.Items())
                {
                    uint x;
                    if (w.Str == null || !w.Str.StartsWith("0x") || !uint.TryParse(w.Str.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out x)) throw Layout();
                    for (; x != 0; x &= x - 1) found++;
                }
                recs[h] = new DiscRec { Index = i, Bits = (int)Int(bits["$bits"]), Found = found, Node = r };
            }
        }

        static string PlaceLabel(WorldProgressRow c, uint h, int n)
        {
            if (c != null && c.Label != null) return c.Label;
            return "Category " + Hx(h) + (n > 0 ? " (" + n + " locations)" : "");
        }

        static void ReadDiscovery(SaveMoney.Jsav j, WorldProgressState s)
        {
            List<uint> names; Dictionary<uint, DiscRec> recs; JNode dl, rl;
            DiscState(Parse(Sec(j, SecDisc)), out names, out recs, out dl, out rl);
            var known = SaveWorldProgressData.Discovery.ToDictionary(x => x.Id);
            var seen = new HashSet<uint>();
            foreach (var kv in recs.OrderByDescending(x => x.Value.Bits))
            {
                WorldProgressRow c; known.TryGetValue(kv.Key, out c);
                s.Places.Add(new WorldProgressPlace { Id = kv.Key, Label = PlaceLabel(c, kv.Key, kv.Value.Bits), Kind = c != null ? c.Kind : "unknown", State = "partial", Found = kv.Value.Found, Total = kv.Value.Bits });
                seen.Add(kv.Key);
            }
            var done = new HashSet<uint>(names);
            foreach (var c in SaveWorldProgressData.Discovery.OrderByDescending(x => x.N))
            {
                if (seen.Contains(c.Id)) continue;
                bool complete = done.Contains(c.Id);
                s.Places.Add(new WorldProgressPlace { Id = c.Id, Label = PlaceLabel(c, c.Id, c.N), Kind = c.Kind, State = complete ? "complete" : "not started", Found = complete ? c.N : 0, Total = c.N });
            }
        }

        /// Every 'place' category completed the way the game records a finished one (mode 'move'): its record leaves the
        /// list and its name joins Discovered; one not started yet just gets its name added.
        static byte[] ApplyDiscovery(byte[] jsav, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            var t = Sec(j, SecDisc);
            List<uint> names; Dictionary<uint, DiscRec> recs; JNode dl, rl;
            DiscState(Parse(t), out names, out recs, out dl, out rl);
            var done = new HashSet<uint>(names);
            var toMove = new List<uint>(); var toAdd = new List<uint>();
            foreach (var c in SaveWorldProgressData.Discovery)
            {
                if (c.Kind != "place" || done.Contains(c.Id)) continue;
                if (recs.ContainsKey(c.Id)) toMove.Add(c.Id); else toAdd.Add(c.Id);
            }
            if (toMove.Count == 0 && toAdd.Count == 0) return jsav;
            var eds = new List<SaveMore.Ed>();
            var known = SaveWorldProgressData.Discovery.ToDictionary(x => x.Id);
            if (toMove.Count > 0)
            {
                var drop = new HashSet<int>(toMove.Select(h => recs[h].Index));
                var keep = Enumerable.Range(0, rl.Arr.Count).Where(i => !drop.Contains(i)).Select(i => t.Substring(rl.Arr[i].Start, rl.Arr[i].End - rl.Arr[i].Start));
                eds.Add(Ed(rl, "[" + string.Join(",", keep) + "]"));
                foreach (var h in toMove) log.Add("map category " + PlaceLabel(known[h], h, recs[h].Bits) + ": " + recs[h].Found + " -> " + recs[h].Bits + " (complete)");
            }
            var add = toMove.Concat(toAdd).ToList();
            eds.Add(Ins(dl.End - 1, (dl.End - dl.Start > 2 ? "," : "") + string.Join(",", add.Select(h => "{\"$data\":\"0x" + Hx(h) + "\"}"))));
            foreach (var h in toAdd) log.Add("map category " + PlaceLabel(known[h], h, known[h].N) + ": discovered (" + known[h].N + ")");
            var o = Put(jsav, SecDisc, t, eds);
            DiscState(Parse(Sec(SaveMoney.Load(o), SecDisc)), out names, out recs, out dl, out rl);
            if (add.Any(h => !names.Contains(h) || recs.ContainsKey(h))) throw new SaveException("the edit did not read back as planned; nothing written");
            return o;
        }

        // =============================================================================================== gang operations (gangs.py)

        static void ReadGangs(SaveMoney.Jsav j, Stats st, WorldProgressState s)
        {
            s.GangsCleared = st.L("ganglocationscleared", "allgangs") ?? -1;
            s.GangsPercent = st.D(TP, "allgangs") ?? -1;
            var status = new Dictionary<uint, long>();
            var flags = new Dictionary<uint, long>();
            try
            {
                var data = SaveMoney.Path(Parse(Sec(j, SecEnt)), Code, "$0xdee848ca", K("Data"));
                if (data != null) foreach (var e in data.Items()) if (e.Obj != null && e[K("Id")] != null && e[K("Status")] != null) status[(uint)(Int(e[K("Id")]) & M32)] = Int(e[K("Status")]);
                var fs = SaveMoney.Path(Parse(Sec(j, SecDisc)), Code, "$0x940e954d", KFlagState);
                if (fs != null) foreach (var e in fs.Items()) if (e.Obj != null && e[KName] != null && e[KStateFlags] != null) flags[HexData(e[KName])] = Int(e[KStateFlags]);
            }
            catch (Exception) { }
            foreach (var g in SaveWorldProgressData.Gangs)
            {
                var disc = st.Value("ganglocationdiscovered", 0u, g.Id); var clr = st.Value("ganglocationcleared", 0u, g.Id);
                if (disc == null || clr == null) throw Layout();
                long hits = st.L("successfulhits", 0u, g.Id) ?? 0, items = st.L("uniqueitemsfound", 0u, g.Id) ?? 0;
                bool d = Convert.ToBoolean(disc), c = Convert.ToBoolean(clr);
                long stv; bool reg = status.TryGetValue(g.Id, out stv);
                long fv; flags.TryGetValue(g.Id, out fv);
                bool tipped = (reg && (stv & 0x04) != 0) || (fv & 0x100) != 0;
                string state = c ? "cleared" : (hits != 0 || items != 0) ? "partly looted, valuables left" : d ? "discovered" : tipped ? "tip on the map" : reg ? "registered by the game, not discovered" : "not found yet";
                s.GangLocations.Add(new WorldProgressGang { Label = g.Label, Gang = g.Kind, State = state, Hint = g.Note, Order = g.N, Counted = g.N > 0, Discovered = d, Cleared = c });
            }
            s.GangLocations = s.GangLocations.OrderBy(x => !x.Counted).ThenBy(x => x.Order).ToList();
        }

        /// COUNTER ONLY (gangs.apply): ganglocationscleared.allgangs to 39 and its percentage to 100; no location is cleared.
        static byte[] ApplyGangs(byte[] jsav, List<string> log)
        {
            var st = new Stats(Sec(SaveMoney.Load(jsav), SecStat));
            var cur = st.L("ganglocationscleared", "allgangs");
            if (cur == null || st.D(TP, "allgangs") == null) throw Layout();
            if (cur.Value < 39) st.Set("ganglocationscleared", "allgangs", 39L, "gang operations cleared (counter only)");
            st.Set(TP, "allgangs", Pct32(39, 39), "GANG OPERATIONS CLEARED percentage");
            if (!RefreshOverall(st)) throw Layout();
            var slog = new List<string>();
            var o = PutStats(jsav, st, slog);
            if (slog.Count == 0) return jsav;
            log.AddRange(slog);
            log.Add("gang operations: counter only, no location was cleared");
            return o;
        }

        // =============================================================================================== robberies (robberies.py)

        const uint FullyHit = 0x85209c63;
        const long RHit = 0x80000, RFull = 0x80, RVault = 0x800;
        static readonly Dictionary<string, string[]> RTypes = new Dictionary<string, string[]>
        {
            { "fleeca", new[] { "fleecabanklocations", "bankrobbery", "Fleeca banks" } },
            { "lombank", new[] { "lombankbankrobberylocations", "bankrobbery", "Lombanks" } },
            { "shorefront", new[] { "shorefrontbankrobberylocations", "bankrobbery", "ShoreFront banks" } },
            { "otherbank", new[] { "otherbankrobberylocations", "bankrobbery", "Other banks" } },
            { "payday", new[] { "paydayloanrobberylocations", "paydayloanrobbery", "Payday loan stores" } },
            { "jewelry", new[] { "jewelrystorerobberylocations", "smashngrabsrobbery", "Jewelry stores" } },
            { "pawn", new[] { "pawnstorerobberylocations", "smashngrabsrobbery", "Pawn shops" } },
            { "convenience", new[] { "conveniencestorerobberylocations", "holdupsrobbery", "Convenience stores" } },
            { "liquor", new[] { "liquorstorerobberylocations", "holdupsrobbery", "Liquor stores" } },
        };
        static readonly string[] BankTypes = { "fleeca", "lombank", "shorefront", "otherbank" };
        static readonly string[] RTypeOrder = { "fleeca", "lombank", "shorefront", "otherbank", "payday", "jewelry", "pawn", "convenience", "liquor" };
        // key: label, total, counter base, counter qualifier, percentage qualifier (null: none), types
        static readonly object[][] RLines =
        {
            new object[] { "bankjobs", "BANK JOBS FULLY COMPLETED", 22, FullyHit, "bankrobbery", "bankrobbery", BankTypes },
            new object[] { "paydayloans", "PAYDAY LOAN JOBS FULLY COMPLETED", 7, FullyHit, "paydayloanrobbery", "paydayloanrobbery", new[] { "payday" } },
            new object[] { "smashngrabs", "SMASH 'N' GRABS FULLY COMPLETED", 34, FullyHit, "smashngrabsrobbery", "smashngrabsrobbery", new[] { "jewelry", "pawn" } },
            new object[] { "stickups", "STICK UPS FULLY COMPLETED", 50, FullyHit, "holdupsrobbery", "holdupsrobbery", new[] { "convenience" } },
            new object[] { "vaults", "VAULTS HIT", 8, "robbedvaultsunique", 0u, "bankvaultrobbed", new string[0] },
            new object[] { "convenience", "CONVENIENCE STORES: LOCATIONS FULLY HIT", 72, FullyHit, "conveniencestorerobberylocations", null, new[] { "convenience" } },
        };
        static readonly uint[] VaultBanks = { 0xf11a988d, 0x22c7ce5a, 0xb23735cd, 0x4e0ef11d, 0xe9f95df9 };

        sealed class Flag { public JNode Node; public long Value; }

        static Dictionary<uint, Flag> FlagState(JNode root, out JNode arr)
        {
            arr = SaveMoney.Path(root, Code, "$0x940e954d", KFlagState);
            if (arr == null || arr.Arr == null) throw Layout();
            var o = new Dictionary<uint, Flag>();
            foreach (var e in arr.Arr)
            {
                if (e.Obj == null || e[KName] == null || e[KStateFlags] == null || e[KName].Obj == null) throw Layout();
                uint h = HexData(e[KName]);
                var f = e[KStateFlags];
                if (!IsDigits(f.Num) || o.ContainsKey(h)) throw Layout();
                o[h] = new Flag { Node = f, Value = long.Parse(f.Num, CultureInfo.InvariantCulture) };
            }
            return o;
        }

        static void ReadRobberies(SaveMoney.Jsav j, Stats st, WorldProgressState s)
        {
            foreach (var l in RLines)
            {
                var v = st.L(l[3], l[4]);
                var p = l[5] != null ? st.D(TP, l[5]) : null;
                s.RobberyLines.Add(new WorldProgressLine { Key = (string)l[0], Label = (string)l[1], Of = (int)l[2], Value = v ?? -1, Percent = p ?? -1 });
            }
            JNode arr;
            var fs = FlagState(Parse(Sec(j, SecDisc)), out arr);
            var writable = SaveWorldProgressData.Robberies.Where(x => RTypes.ContainsKey(x.Kind)).ToList();
            s.RobberyLocations = writable.Count;
            s.RobberyFullyHit = writable.Count(x => fs.ContainsKey(x.Id) && (fs[x.Id].Value & RFull) != 0);
        }

        static byte[] ApplyRobberies(byte[] jsav, WorldProgressEdit e, List<string> log)
        {
            var lines = e.RobberyLines ?? RobberyLineKeys.ToList();
            if (lines.Any(x => !RobberyLineKeys.Contains(x))) throw new SaveException("unknown robbery line");
            var types = new HashSet<string>();
            foreach (var l in RLines) if (lines.Contains((string)l[0])) types.UnionWith((string[])l[6]);
            if (lines.Contains("stickups") && e.RobberyLiquor) types.Add("liquor");
            var full = SaveWorldProgressData.Robberies.Where(x => types.Contains(x.Kind)).Select(x => x.Id).ToList();
            var vault = new List<uint>();
            if (lines.Contains("vaults"))
                vault = SaveWorldProgressData.Robberies.Where(x => BankTypes.Contains(x.Kind) && (VaultBanks.Contains(x.Id) || (!e.RobberyVaultsKnownOnly && x.Extra == "large"))).Select(x => x.Id).ToList();
            var j = SaveMoney.Load(jsav);
            var t = Sec(j, SecDisc);
            JNode arr;
            var fs = FlagState(Parse(t), out arr);
            var want = new Dictionary<uint, long>();
            foreach (var h in full) want[h] = (want.ContainsKey(h) ? want[h] : 0) | RHit | RFull;
            foreach (var h in vault) want[h] = (want.ContainsKey(h) ? want[h] : 0) | RHit | RVault;
            var st = new Stats(Sec(j, SecStat));
            int newHit = 0;
            var newFull = new Dictionary<string, int>(); var newVault = new Dictionary<string, int>();
            var eds = new List<SaveMore.Ed>(); var appends = new List<string>(); var planned = new Dictionary<uint, long>();
            var llog = new List<string>();
            foreach (var x in SaveWorldProgressData.Robberies)
            {
                if (!want.ContainsKey(x.Id)) continue;
                Flag old; bool has = fs.TryGetValue(x.Id, out old);
                long cur = has ? old.Value : 0, nv = cur | want[x.Id];
                if (nv == cur && has) continue;
                if ((cur & RHit) == 0) newHit++;
                if ((nv & RFull) != 0 && (cur & RFull) == 0) newFull[x.Kind] = (newFull.ContainsKey(x.Kind) ? newFull[x.Kind] : 0) + 1;
                if ((nv & RVault) != 0 && (cur & RVault) == 0) newVault[x.Kind] = (newVault.ContainsKey(x.Kind) ? newVault[x.Kind] : 0) + 1;
                if (!has) appends.Add("{\"" + KName + "\":{\"$data\":\"0x" + Hx(x.Id) + "\"},\"" + KStateFlags + "\":" + Fmt(nv) + "}");
                else eds.Add(Ed(old.Node, Fmt(nv)));
                planned[x.Id] = nv;
                llog.Add("robbery " + x.Label + ": " + (has ? "0x" + cur.ToString("x") : "-") + " -> 0x" + nv.ToString("x"));
            }
            if (planned.Count == 0) return jsav;
            Action<object, object, long, string> bump = (b, q, n, label) =>
            {
                var cur = st.L(b, q);
                if (cur == null) throw Layout();
                st.Set(b, q, cur.Value + n, label);
            };
            if (newHit > 0) bump(FullyHit, 0u, newHit, "robbery locations hit");
            var lineN = new Dictionary<string, int>();
            foreach (var typ in RTypeOrder)
            {
                if (!newFull.ContainsKey(typ)) continue;
                var d = RTypes[typ];
                bump(FullyHit, d[0], newFull[typ], d[2] + ": locations fully hit");
                lineN[d[1]] = (lineN.ContainsKey(d[1]) ? lineN[d[1]] : 0) + newFull[typ];
            }
            foreach (var kv in lineN) bump(FullyHit, kv.Key, kv.Value, "locations fully hit: " + kv.Key);
            if (newVault.Count > 0)
            {
                foreach (var typ in RTypeOrder)
                {
                    if (!newVault.ContainsKey(typ)) continue;
                    bump("robbedvaultsunique", RTypes[typ][0], newVault[typ], RTypes[typ][2] + ": vaults hit");
                    bump("robbedvaults", RTypes[typ][0], newVault[typ], RTypes[typ][2] + ": vaults robbed");
                }
                int total = newVault.Values.Sum();
                bump("robbedvaultsunique", 0u, total, "vaults hit");
                bump("robbedvaults", 0u, total, "vaults robbed");
            }
            foreach (var l in RLines)
            {
                if (l[5] == null) continue;
                var cnt = st.L(l[3], l[4]);
                if (!st.Has(TP, l[5]) || cnt == null) throw Layout();
                st.Set(TP, l[5], Pct32(cnt.Value, (int)l[2]), (string)l[1] + " percentage");
            }
            RefreshOverall(st);
            if (appends.Count > 0) eds.Add(Ins(arr.End - 1, (fs.Count > 0 ? "," : "") + string.Join(",", appends)));
            var o = Put(jsav, SecDisc, t, eds);
            log.AddRange(llog);
            o = PutStats(o, st, log);
            JNode arr2;
            var back = FlagState(Parse(Sec(SaveMoney.Load(o), SecDisc)), out arr2);
            foreach (var kv in planned) if (!back.ContainsKey(kv.Key) || back[kv.Key].Value != kv.Value) throw new SaveException("the edit did not read back as planned; nothing written");
            if (back.Count != fs.Count + appends.Count) throw new SaveException("the edit did not read back as planned; nothing written");
            return o;
        }

        // =============================================================================================== hoops (hoops.py)

        const string HoopAll = "basketballhoopalllocations";
        static readonly string[] Counties = { "basketballhoopsmarianacounty", "basketballhoopsvicedalecounty", "basketballhoopslummoxcounty", "basketballhoopskellycounty", "basketballhoopsleonardcounty" };
        static readonly int[][] CountyHoops =
        {
            new[] { 1, 5, 6, 9, 11, 13, 33, 35, 37, 40, 41, 43, 44, 47, 48, 60, 95, 96 },
            new[] { 0, 3, 8, 10, 14, 15, 16, 17, 18, 19, 20, 23, 25, 26, 27, 28, 29, 32, 34, 36, 42, 52, 54, 55, 57, 58, 59, 62, 63, 64, 67, 69, 71, 72, 73, 74, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 94, 98 },
            new[] { 2, 24, 39, 65, 97 },
            new[] { 4, 7, 22, 31, 45, 50, 53, 68, 75, 77, 90, 91, 92, 93 },
            new[] { 12, 21, 30, 38, 46, 49, 51, 56, 61, 66, 70, 76, 78, 99 },
        };

        static string CountyOf(int n) { for (int c = 0; c < Counties.Length; c++) if (CountyHoops[c].Contains(n)) return Counties[c]; throw Layout(); }

        static void ReadHoops(Stats st, WorldProgressState s)
        {
            int f = 0, sc = 0;
            for (int n = 0; n < 100; n++)
            {
                var a = st.Value("hoopfound", "basketballhoop" + n); var b = st.Value("hoopscored", "basketballhoop" + n);
                if (a != null && Convert.ToBoolean(a)) f++;
                if (b != null && Convert.ToBoolean(b)) sc++;
            }
            s.HoopsFound = f; s.HoopsScored = sc;
            s.HoopsLine = st.L("hoopscored", HoopAll) ?? -1;
        }

        /// Every hoop found and scored, with the all-locations and county counters, the 100% row, the overall figure,
        /// matching challenge trackers and the scored hoops' collectible entries (1, 5).
        static byte[] ApplyHoops(byte[] jsav, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            var st = new Stats(Sec(j, SecStat));
            Func<string, int, bool> isSet = (kind, n) => { var v = st.Value(kind, "basketballhoop" + n); return v != null && Convert.ToBoolean(v); };
            var newFound = Enumerable.Range(0, 100).Where(n => !isSet("hoopfound", n)).ToList();
            var newScored = Enumerable.Range(0, 100).Where(n => !isSet("hoopscored", n)).ToList();
            if (newFound.Count == 0 && newScored.Count == 0) return jsav;
            var moved = new Dictionary<Tuple<uint, uint, uint>, long[]>();
            Action<string, string, long, string> put = (kind, q, nv, label) =>
            {
                var old = st.L(kind, q);
                if (old == null) throw Layout();
                st.Set(kind, q, nv, label);
                moved[Tuple.Create(Jx(kind), Jx(q), Jx(ST))] = new[] { old.Value, nv };
            };
            foreach (var kind in new[] { "hoopfound", "hoopscored" })
            {
                var nw = kind == "hoopfound" ? newFound : newScored;
                foreach (var n in nw) if (!st.Set(kind, "basketballhoop" + n, true, kind + " " + n)) throw Layout();
                if (nw.Count == 0) continue;
                var all = st.L(kind, HoopAll);
                if (all == null) throw Layout();
                put(kind, HoopAll, all.Value + nw.Count, kind + ": all locations");
                foreach (var q in Counties.OrderBy(x => x, StringComparer.Ordinal))
                {
                    int add = nw.Count(n => CountyOf(n) == q);
                    if (add == 0) continue;
                    var cur = st.L(kind, q);
                    if (cur == null) throw Layout();
                    put(kind, q, cur.Value + add, kind + ": " + q);
                }
            }
            if (newScored.Count > 0)
            {
                var sc = st.L("hoopscored", HoopAll);
                st.Set(TP, HoopAll, Pct32(sc.Value, 90), "BASKETBALL HOOPS percentage");
            }
            RefreshOverall(st);
            var ct = Sec(j, SecChal);
            var tlog = new List<string>();
            var ceds = MirrorTrackers(Parse(ct), moved, tlog);
            var o = Put(jsav, SecChal, ct, ceds);
            log.AddRange(tlog);
            o = PutStats(o, st, log);
            // the collectible entry of every newly scored hoop: (0, 0) -> (1, 5)
            var t = Sec(SaveMoney.Load(o), SecCol);
            var root = Parse(t);
            var u = SaveMoney.Path(root, Code, "$0xe4fcc5fa", KU);
            if (u == null || u.Obj == null || u[KKeys] == null || u[KTime] == null || u[KFlags] == null) throw Layout();
            List<JNode> keys = u[KKeys].Items(), times = u[KTime].Items(), flags = u[KFlags].Items();
            if (keys.Count != times.Count || keys.Count != flags.Count) throw Layout();
            var pos = new Dictionary<uint, int>();
            for (int i = 0; i < keys.Count; i++) pos[(uint)(Int(keys[i]) & M32)] = i;      // the last listing, as hoops._hoop_index
            var eds = new List<SaveMore.Ed>();
            var plannedRows = new List<int>();
            foreach (var n in newScored)
            {
                int i;
                if (!pos.TryGetValue(Hoops[n], out i)) { log.Add("hoop " + n + ": no collectible entry"); continue; }
                long tm = Int(times[i]), fl = Int(flags[i]);
                if (tm == 1 && fl == 5) continue;
                if (tm != 0 || fl != 0) { log.Add("hoop " + n + ": collectible entry kept (" + tm + "," + fl + ")"); continue; }
                eds.Add(Ed(times[i], "1")); eds.Add(Ed(flags[i], "5"));
                plannedRows.Add(i);
            }
            if (plannedRows.Count > 0) log.Add("hoops: " + plannedRows.Count + " collectible entries -> (1, 5)");
            o = Put(o, SecCol, t, eds);
            return o;
        }

        // =============================================================================================== gyms (gyms.py)

        static readonly string[][] GymList =
        {
            new[] { "ajax", "ajax", "Ajax Gym", "Catalan Bay", "confirmed" },
            new[] { "bayside", "dynamix", "Dynamix Fitness", "Bayside", "confirmed" },
            new[] { "aichi", "aichi", "Aichi", "Washington Beach", "likely" },
            new[] { "majestic_hotel", "grandmajestic", "Grand Majestic Gym (Majestic Hotel)", "Tequesta", "likely" },
            new[] { "ocean_beach", "venus", "Venus Fitness", "Ocean Beach", "likely" },
            new[] { "vice7", "viceseven", "Vice Seven Gym", "Tequesta", "likely" },
            new[] { "zenith", "zenith", "Zenith", "Downtown", "likely" },
            new[] { "zenith_y_hotel", "yhotel", "Zenith at the Y Hotel", "Washington Beach", "likely" },
        };
        const string KInvs = "$0x789bdd41", KMain = "$0xfc8f2620", KGuid = "$0xb4bfeab1", KParent = "$0xc5730137", KItem = "$0xbe8e255c",
                     KSlot = "$0x12ae4287", KQty = "$0xe3fead7a", KFlag = "$0x63b44f39", KItems = "$0xabb1e011", KParents = "$0xd558e4da";
        static readonly string[] KSublists = { "$0x6ebbccb1", "$0xc500ddf4", "$0x9098d12e", "$0x1085013f" };

        static uint GymItem(string id) { return Jx("document_membership_gym_" + id); }

        static HashSet<string> GymsOwned(JNode invRoot)
        {
            var list = SaveMoney.Path(invRoot, Code, "$0xd3f59a5e", KInvs);
            if (list == null || list.Arr == null) throw Layout();
            var by = GymList.ToDictionary(g => GymItem(g[0]), g => g[0]);
            var o = new HashSet<string>();
            for (int n = 0; n < 2 && n < list.Arr.Count; n++)
            {
                var m = list.Arr[n][KMain];
                if (m == null || m[KItem] == null) continue;
                foreach (var it in m[KItem].Items()) { string g; if (by.TryGetValue((uint)(Int(it) & M32), out g)) o.Add(g); }
            }
            return o;
        }

        static void ReadGyms(SaveMoney.Jsav j, Stats st, WorldProgressState s)
        {
            var owned = GymsOwned(Parse(Sec(j, SecInv)));
            foreach (var g in GymList) s.Gyms.Add(new WorldProgressGym { Id = g[0], Label = g[2], Area = g[3], Owned = owned.Contains(g[0]), Confirmed = g[4] == "confirmed" });
            s.GymCounter = st.L("gymmembershipowned", 0u) ?? -1;
        }

        /// The position where Save Garage's money._append puts a value of `key` in inventory `nth` (the first `key` array
        /// after that inventory's main list: its closing bracket).
        static int SgArrayEnd(string t, int nth, string key)
        {
            int p = t.IndexOf("\"" + KInvs + "\":", StringComparison.Ordinal);
            if (p < 0) throw Layout();
            for (int i = 0; i <= nth; i++) { p = t.IndexOf("\"" + KMain + "\":", p + 1, StringComparison.Ordinal); if (p < 0) throw Layout(); }
            int k = t.IndexOf("\"" + key + "\":", p, StringComparison.Ordinal);
            if (k < 0) throw Layout();
            int e = t.IndexOf(']', k);
            if (e < 0) throw Layout();
            return e;
        }

        /// Every membership not owned yet added to inventory 0 under sp_player (money._add_row), and
        /// gymmembershipowned raised by the number added.
        static byte[] ApplyGyms(byte[] jsav, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            var t = Sec(j, SecInv);
            var root = Parse(t);
            var owned = GymsOwned(root);
            var add = GymList.Where(g => !owned.Contains(g[0])).ToList();
            if (add.Count == 0) return jsav;
            var inv = SaveMoney.Path(root, Code, "$0xd3f59a5e", KInvs).Arr[0];
            var m = inv[KMain];
            if (m == null) throw Layout();
            // each column is a typed array {"$content":..,"$data":[..]} or a plain list (EquippedFlags): its array node
            Func<JNode, JNode> arr = n => n == null ? null : n.Arr != null ? n : n["$data"];
            var cols = new[] { KGuid, KParent, KItem, KSlot, KQty, KFlag }.Select(k => m[k]).ToList();
            var items = inv[KItems]; var parents = inv[KParents];
            if (cols.Any(c => arr(c) == null || arr(c).Arr == null || arr(c).Arr.Count == 0)
                || arr(items) == null || arr(items).Arr == null || arr(items).Arr.Count == 0
                || arr(parents) == null || arr(parents).Arr == null || arr(parents).Arr.Count == 0) throw Layout();
            var guid = cols[0].Items().Select(x => Int(x)).ToList();
            int nrows = guid.Count;
            if (cols.Any(c => c.Items().Count != nrows)) throw Layout();
            var itemIds = cols[2].Items().Select(x => (uint)(Int(x) & M32)).ToList();
            int root0 = itemIds.IndexOf(Jx("sp_player"));
            if (root0 < 0) throw Layout();
            var parentList = parents.Items().Select(x => Int(x)).ToList();
            var used = new HashSet<long>(guid.Concat(parentList));
            foreach (var k in KSublists) { var sl = inv[k]; if (sl != null && sl[KGuid] != null) foreach (var g in sl[KGuid].Items()) used.Add(Int(g)); }
            // where each array grows: the JSON node's closing bracket, and the same place Save Garage's search finds
            var ends = new Dictionary<string, int>();
            foreach (var k in new[] { KGuid, KParent, KItem, KSlot, KQty, KFlag, KItems, KParents })
            {
                var node = k == KItems ? items : k == KParents ? parents : m[k];
                int end = arr(node).End - 1;
                if (SgArrayEnd(t, 0, k) != end) throw Layout();
                ends[k] = end;
            }
            var app = ends.Keys.ToDictionary(k => k, k => new StringBuilder());
            int pidx = parentList.IndexOf(guid[root0]);
            if (pidx < 0) { app[KParents].Append("," + Fmt(guid[root0])); pidx = parentList.Count; }
            long next = guid.Max();
            uint slot = Jx("slotid_document");
            var planned = new List<string>();
            foreach (var g in add)
            {
                long ng = next + 1;
                while (used.Contains(ng)) ng++;
                if (ng == long.MaxValue) throw new SaveException("no free item id");
                used.Add(ng); next = Math.Max(next, ng);
                int row = nrows++;
                app[KGuid].Append("," + Fmt(ng)); app[KParent].Append("," + Fmt(pidx)); app[KItem].Append("," + Fmt((long)GymItem(g[0])));
                app[KSlot].Append("," + Fmt((long)slot)); app[KQty].Append(",1"); app[KFlag].Append(",false"); app[KItems].Append("," + Fmt(((long)row << 4) | 1));
                planned.Add(g[0]);
                log.Add("gym membership added: " + g[2]);
            }
            var eds = app.Where(kv => kv.Value.Length > 0).Select(kv => Ins(ends[kv.Key], kv.Value.ToString())).ToList();
            var st = new Stats(Sec(j, SecStat));
            var cur = st.L("gymmembershipowned", 0u);
            if (cur == null) throw Layout();
            st.Set("gymmembershipowned", 0u, cur.Value + planned.Count, "gym memberships purchased");
            var o = Put(jsav, SecInv, t, eds);
            o = PutStats(o, st, log);
            var back = GymsOwned(Parse(Sec(SaveMoney.Load(o), SecInv)));
            if (GymList.Any(g => !back.Contains(g[0]))) throw new SaveException("the edit did not read back as planned; nothing written");
            return o;
        }

        // =============================================================================================== fencing (fencing.py)

        static readonly Dictionary<string, object[]> FLines = new Dictionary<string, object[]>
        {
            { "narcotics", new object[] { "solddrugs", 100000, "NARCOTICS FENCED", new[] { "tyrone", "yasmani", "dunk", "brian", "donnie" } } },
            { "jewelry", new object[] { "soldjewelry", 100000, "JEWELRY FENCED", new[] { "yasmani", "dunk", "brian", "donnie", "tyrone" } } },
            { "markedbills", new object[] { "soldcash", 250000, "MARKED BILLS FENCED", new[] { "yasmani", "tyrone", "brian", "donnie" } } },
            { "vehicles", new object[] { "soldvehicles", 200000, "VEHICLES FENCED", new[] { "randy", "moses" } } },
        };

        static void ReadFencing(Stats st, WorldProgressState s)
        {
            foreach (var k in FencingLineKeys)
            {
                var d = FLines[k];
                var v = st.L(LME, d[0]); var p = st.D(TP, d[0]);
                s.FencingLines.Add(new WorldProgressLine { Key = k, Label = (string)d[2], Of = (int)d[1], Value = v ?? -1, Percent = p ?? -1 });
            }
        }

        static string DefaultFence(Stats st, string key)
        {
            var d = FLines[key];
            string best = null; long bv = 0;
            foreach (var f in (string[])d[3])
            {
                long v = st.L(LME, d[0], f) ?? 0;
                if (best == null || v > bv) { best = f; bv = v; }
            }
            return best;
        }

        /// One sale per unfinished line worth exactly what is missing, recorded with every earnings row a real drop-off moves.
        static byte[] ApplyFencing(byte[] jsav, WorldProgressEdit e, List<string> log)
        {
            var keys = e.FencingLines ?? FencingLineKeys.ToList();
            if (keys.Any(x => !FencingLineKeys.Contains(x))) throw new SaveException("unknown fencing line");
            if (e.FencingCharacter != 0 && e.FencingCharacter != 1) throw new SaveException("character 0 (Lucia) or 1 (Jason)");
            string owner = e.FencingCharacter == 0 ? "charlucia" : "charjason";
            var j = SaveMoney.Load(jsav);
            var st = new Stats(Sec(j, SecStat));
            var sales = new List<object[]>();
            foreach (var k in FencingLineKeys)
            {
                if (!keys.Contains(k)) continue;
                var d = FLines[k];
                var cur = st.L(LME, d[0]);
                if (cur == null) throw Layout();
                if (cur.Value < (int)d[1]) sales.Add(new object[] { k, (int)d[1] - cur.Value, DefaultFence(st, k) });
            }
            if (sales.Count == 0) return jsav;
            // the rows a sale moves, in order: (base, qualifier, owner) -> amount
            var delta = new List<KeyValuePair<object[], long>>();
            Action<string, object, string, long> add = (b, q, o, n) =>
            {
                int i = delta.FindIndex(x => (string)x.Key[0] == b && Equals(x.Key[1], q) && (string)x.Key[2] == o);
                if (i >= 0) delta[i] = new KeyValuePair<object[], long>(delta[i].Key, delta[i].Value + n);
                else delta.Add(new KeyValuePair<object[], long>(new object[] { b, q, o }, n));
            };
            var slog = new List<string>();
            foreach (var s in sales)
            {
                string k = (string)s[0], fence = (string)s[2]; long d = (long)s[1];
                string q = (string)FLines[k][0];
                foreach (var own in new[] { ST, owner, fence }) { add(LME, q, own, d); add(LME, "soldfence", own, d); }
                foreach (var own in new[] { ST, owner }) { add(LME, 0u, own, d); add(LME, "buckme", own, d); }
                if (k == "vehicles") { add("fenced", "vehicle", ST, 1); add("fenced", "vehicle", fence, 1); }
                slog.Add("fence sale recorded: " + FLines[k][2] + " +" + d + " (" + fence + ", " + SaveMoney.Who[e.FencingCharacter] + "); no money added");
            }
            var olds = new Dictionary<int, long>();
            for (int i = 0; i < delta.Count; i++)
            {
                var kk = delta[i].Key;
                var cur = st.L(kk[0], kk[1], kk[2]);
                if (cur == null) throw Layout();
                olds[i] = cur.Value;
                st.Set(kk[0], kk[1], cur.Value + delta[i].Value, kk[0] + "." + (kk[1] is string ? kk[1] : "-") + "/" + kk[2], kk[2]);
            }
            foreach (var s in sales)
            {
                var d = FLines[(string)s[0]];
                if (!st.Has(TP, d[0])) throw Layout();
                st.Set(TP, d[0], Pct32(st.L(LME, d[0]).Value, (int)d[1]), (string)d[2] + " percentage");
            }
            RefreshOverall(st);
            // challenge trackers fed by the story000 rows the sale moved (fencing._trackers)
            var sources = new HashSet<Tuple<uint, uint>>();
            foreach (var d in FLines.Values) sources.Add(Tuple.Create(Jx(LME), Jx((string)d[0])));
            sources.Add(Tuple.Create(Jx(LME), Jx("soldfence"))); sources.Add(Tuple.Create(Jx(LME), 0u));
            sources.Add(Tuple.Create(Jx(LME), Jx("buckme"))); sources.Add(Tuple.Create(Jx("fenced"), Jx("vehicle")));
            var changed = new Dictionary<Tuple<uint, uint>, long[]>();
            for (int i = 0; i < delta.Count; i++)
            {
                var kk = delta[i].Key;
                if ((string)kk[2] != ST) continue;
                changed[Tuple.Create(Jx((string)kk[0]), H(kk[1]))] = new[] { olds[i], olds[i] + delta[i].Value };
            }
            var ct = Sec(j, SecChal);
            var ceds = new List<SaveMore.Ed>();
            foreach (var sc in OpenScores(Parse(ct)))
            {
                var key = Tuple.Create(sc.Base, sc.Item);
                long[] v;
                if (sc.Scope != Jx(ST) || !sources.Contains(key) || !changed.TryGetValue(key, out v)) continue;
                if (sc.Tok.Num != Fmt(v[0])) { slog.Add("challenge " + Hx(sc.Challenge) + ": score " + sc.Tok.Num + " kept (counter was " + v[0] + ")"); continue; }
                ceds.Add(Ed(sc.Tok, Fmt(v[1])));
                slog.Add("challenge " + Hx(sc.Challenge) + " score: " + v[0] + " -> " + v[1]);
            }
            var o2 = Put(jsav, SecChal, ct, ceds);
            log.AddRange(slog);
            return PutStats(o2, st, log);
        }

        // =============================================================================================== missed event (socialposts.py)

        const uint CollabPost = 0x5f5eeb7e;
        const int CollabSlot = 89;

        static List<JNode> Posts(JNode root)
        {
            var posts = SaveMoney.Path(root, Script, "$0x557e6aef", "$0x45a134ec", "$0x480afae2");
            if (posts == null || posts.Arr == null) throw Layout();
            return posts.Arr;
        }

        static int CollabIndex(List<JNode> els)
        {
            Func<JNode, uint> id = e => { if (e.Obj == null) throw Layout(); return HexData(e["$0x08a36043"]); };
            if (CollabSlot < els.Count && id(els[CollabSlot]) == CollabPost) return CollabSlot;
            for (int i = 0; i < els.Count; i++) if (id(els[i]) == CollabPost) return i;
            return -1;
        }

        static void ReadSocial(SaveMoney.Jsav j, WorldProgressState s)
        {
            var els = Posts(Parse(Sec(j, SecSocial)));
            int i = CollabIndex(els);
            s.Collab1010Present = i >= 0;
            if (i >= 0) s.Collab1010Flags = Int(els[i]["$0x56350faf"]);
        }

        /// The 1010 x Grotti Collab post marked read (1) or delivered to both and read by Lucia (131075).
        static byte[] ApplySocial(byte[] jsav, int mode, List<string> log)
        {
            if (mode != 1 && mode != 2) throw new SaveException("missed event: 1 read or 2 delivered");
            long nv = mode == 1 ? 1 : 131075;
            var j = SaveMoney.Load(jsav);
            var t = Sec(j, SecSocial);
            var els = Posts(Parse(t));
            int i = CollabIndex(els);
            if (i < 0) throw new SaveException("the 1010 x Grotti post is not in this save yet (Chapter 3 on)");
            var f = els[i]["$0x56350faf"];
            if (!IsDigits(f.Num)) throw Layout();
            long old = long.Parse(f.Num, CultureInfo.InvariantCulture);
            if (old == nv) return jsav;
            var o = Put(jsav, SecSocial, t, new List<SaveMore.Ed> { Ed(f, Fmt(nv)) });
            var back = Posts(Parse(Sec(SaveMoney.Load(o), SecSocial)));
            if (back.Count != els.Count || Int(back[i]["$0x56350faf"]) != nv || HexData(back[i]["$0x08a36043"]) != CollabPost) throw new SaveException("the edit did not read back as planned; nothing written");
            log.Add("1010 x Grotti Collab re-offered: post flags " + old + " -> " + nv);
            return o;
        }

        // =============================================================================================== compendium (compendium.py)

        static readonly string KList = K("DiscoverableMemoryData"), KType = K("DiscoverableType"), KNames = K("NameHashes"), KCFlags = K("Flags");
        const uint StudiedAnimals2 = 0x4fa68fa3, StudiedStandard = 0x8dc8c123;

        static Dictionary<long, List<uint>> CompLists(JNode root)
        {
            var list = SaveMoney.Path(root, Code, "$0xdbf71c51", KList);
            if (list == null || list.Arr == null) throw Layout();
            var o = new Dictionary<long, List<uint>>();
            foreach (var e in list.Arr)
            {
                if (e.Obj == null || e[KNames] == null || e[KCFlags] == null) throw Layout();
                var names = e[KNames].Items(); var flags = e[KCFlags].Items();
                if (names.Count != flags.Count) throw Layout();
                o[Int(e[KType])] = names.Select(x => (uint)(Int(x) & M32)).ToList();
            }
            return o;
        }

        static void ReadCompendium(SaveMoney.Jsav j, Stats st, WorldProgressState s)
        {
            var lists = CompLists(Parse(Sec(j, SecComp)));
            List<uint> a, w;
            lists.TryGetValue(1, out a); lists.TryGetValue(5, out w);
            a = a ?? new List<uint>(); w = w ?? new List<uint>();
            var ha = new HashSet<uint>(a); var hw = new HashSet<uint>(w);
            s.AnimalsListed = a.Count;
            s.AnimalsTotal = SaveWorldProgressData.Animals.Length;
            s.AnimalsDiscovered = SaveWorldProgressData.Animals.Count(x => ha.Contains(x.Id));
            s.AnimalsStudied = st.L("studied", "animals") ?? -1;
            s.WeaponsTotal = SaveWorldProgressData.Weapons.Length;
            s.WeaponsDiscovered = SaveWorldProgressData.Weapons.Count(x => hw.Contains(x.Id));
            s.WeaponsStandard = st.L("studied", StudiedStandard) ?? -1;
        }

        /// The missing animals (all 245) and the weapons seen in game-written lists appended with their flags, and the
        /// studied counters and percentages moved by the number added (the overall figure is left, as Save Garage does).
        static byte[] ApplyCompendium(byte[] jsav, WorldProgressEdit e, List<string> log)
        {
            if (e.AnimalFlag != 1 && e.AnimalFlag != 3) throw new SaveException("animal flag 1 or 3");
            var j = SaveMoney.Load(jsav);
            var t = Sec(j, SecComp);
            var root = Parse(t);
            var lists = CompLists(root);
            var st = new Stats(Sec(j, SecStat));
            var eds = new List<SaveMore.Ed>();
            var planned = new Dictionary<long, List<uint>>();
            var clog = new List<string>();
            foreach (var g in new[] { "animals", "weapons" })
            {
                if (g == "animals" ? !e.CompendiumAnimals : !e.CompendiumWeapons) continue;
                long typ = g == "animals" ? 1 : 5;
                int flag = g == "animals" ? e.AnimalFlag : 1;
                List<uint> have;
                var present = new HashSet<uint>(lists.TryGetValue(typ, out have) ? have : new List<uint>());
                var add = new List<WorldProgressRow>();
                foreach (var c in g == "animals" ? SaveWorldProgressData.Animals : SaveWorldProgressData.Weapons)
                {
                    if (present.Contains(c.Id)) continue;
                    add.Add(c); present.Add(c.Id);
                }
                if (add.Count == 0) continue;
                // the first entry of this type: Flags then NameHashes appended (featurelib.typed_append)
                var list = SaveMoney.Path(root, Code, "$0xdbf71c51", KList);
                JNode entry = list.Arr.FirstOrDefault(x => Int(x[KType]) == typ);
                if (entry == null) throw Layout();
                JNode names = entry[KNames], flags = entry[KCFlags];
                if (names.Start >= flags.Start || names.Obj == null || flags.Obj == null) throw Layout();
                eds.Add(TypedAppend(flags, add.Select(x => Fmt(flag)).ToList()));
                eds.Add(TypedAppend(names, add.Select(x => Fmt((long)x.Id)).ToList()));
                planned[typ] = add.Select(x => x.Id).ToList();
                int nAnimals = add.Count(x => (x.Counts & 1) != 0), nWeapons = add.Count(x => (x.Counts & 8) != 0), nStd = add.Count(x => (x.Counts & 16) != 0);
                clog.Add("compendium " + g + ": " + add.Count + " added (flag " + flag + ")");
                if (g == "animals")
                {
                    var cur = st.L("studied", "animals"); var cur2 = st.L("studied", StudiedAnimals2);
                    if (cur == null || cur2 == null) throw Layout();
                    st.Set("studied", "animals", cur.Value + nAnimals, "animals discovered");
                    st.Set("studied", StudiedAnimals2, Math.Max(cur2.Value, Math.Min(cur2.Value + nAnimals, 232)), "animals discovered (second counter)");
                    st.Set(TP, "animalsdiscovered", Pct32(cur.Value + nAnimals, 100), "ANIMALS percentage");
                }
                else
                {
                    var cw = st.L("studied", "weapons"); var cs = st.L("studied", StudiedStandard);
                    if (cw == null || cs == null) throw Layout();
                    st.Set("studied", "weapons", cw.Value + nWeapons, "weapons discovered");
                    st.Set("studied", StudiedStandard, cs.Value + nStd, "standard issue weapons discovered");
                    st.Set(TP, "weaponsdiscovered", Pct32(cs.Value + nStd, 50), "STANDARD ISSUE WEAPONS percentage");
                }
            }
            if (planned.Count == 0) return jsav;
            var o = Put(jsav, SecComp, t, eds);
            log.AddRange(clog);
            o = PutStats(o, st, log);
            var back = CompLists(Parse(Sec(SaveMoney.Load(o), SecComp)));
            foreach (var kv in planned)
            {
                List<uint> b;
                if (!back.TryGetValue(kv.Key, out b) || kv.Value.Any(x => !b.Contains(x))) throw new SaveException("the edit did not read back as planned; nothing written");
            }
            return o;
        }

        /// featurelib.typed_append: tokens appended to a typed array object, "$data" added when it is empty.
        static SaveMore.Ed TypedAppend(JNode obj, List<string> toks)
        {
            var d = obj["$data"];
            if (d == null) return Ins(obj.End - 1, ",\"$data\":[" + string.Join(",", toks) + "]");
            if (d.Arr == null) throw Layout();
            return Ins(d.End - 1, (d.Arr.Count > 0 ? "," : "") + string.Join(",", toks));
        }
    }
}
