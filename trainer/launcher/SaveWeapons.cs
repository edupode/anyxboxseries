// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's weapon options: each character's ammo (set, or filled to a full load, and the ordinary types they
// lack added), the guns they lack added the way the game writes a gun it gives you (verified recipes, experimental
// recipes, or a copy of the other character's gun) with their compendium entries, the finishes and extra parts missing
// under the guns they have, and the unlock state that makes an owned weapon variant equippable.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which rows and values the
// game writes, and every check made before and after writing are as Save Garage found them on game-written saves
// (engine/ammo.py, guns.py, gundata.py, gunvariants.py, weaponunlocks.py, with the parts of savedit.py, money.py,
// items.py, compendium.py and checklist.py they use, GPL-3.0 with the additional terms in its NOTICE). This is a
// modified version, not Save Garage, and NotHGM does not make, check or support it. Like SaveMoney, every value is
// changed in place in the text: new rows are appended column by column, a value is replaced token by token, nothing
// else of the save is written again; each result is read back and refused unless it is exactly what was planned.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    /// A gun the editor can add to a character (or one the character already has).
    public sealed class WeaponsGun
    {
        public string Id;             // the weapon's hash, 8 hex digits: what WeaponsEdit's gun lists take
        public string Name;           // weaponspec_..., or null when the game's name for it is not known
        public string Label, Kind;    // what the game calls it; its kind when the label does not say it ("" otherwise)
        public string Group;          // "verified", "experimental" or "copy" (the other character's gun, with its parts)
        public string State;          // "can_add", "owned", or "ammo_only" (a grenade or bomb's ammo without the weapon: left alone)
        public int Rows;              // inventory entries it takes
        public int Parts;             // parts under its kit
        public bool Thrown;           // grenade or sticky bomb: comes with its own ammo
        public int ThrownAmount;      // how many come with it (0 otherwise)
        public int Discovered = -1;   // 1 listed in the compendium, 0 not, -1 unknown
    }

    /// One ammo type a character carries, or one of the ten ordinary types they lack.
    public sealed class WeaponsAmmo
    {
        public string Type;           // pistol, revolver, smg, rifle, shotgun, sniper, marksman, mg, minigun, sporting,
                                      // thrown_grenade, thrown_bomb, launched_rpg, speargun
        public string Label;          // what the game calls it
        public long Qty = -1;         // what the character carries (all its rows), -1 when it has none
        public int Rows;              // its rows at slotid_ammo (0 none; AmmoSet needs exactly 1)
        public int Full;              // a full load, 0 where it is not known
        public int Max;               // the most AmmoSet takes: the full load, or 9999 where it is not known
        public bool Standard;         // one of the ten ordinary types (pistol to sporting): AmmoAdd can add it when missing
        public bool CanAdd;           // missing, standard, and the inventory is as AmmoAdd needs it
    }

    /// What the weapon options read from a save; -1 (or null, or a problem) where it is not as expected. [0] Lucia, [1] Jason.
    public sealed class WeaponsState
    {
        public string[] Problem = new string[2];      // why guns, finishes and parts can't be added (null when they can)
        public List<WeaponsGun>[] Guns = { new List<WeaponsGun>(), new List<WeaponsGun>() };
        public List<WeaponsGun>[] NotOffered = { new List<WeaponsGun>(), new List<WeaponsGun>() };  // seen in game saves, no recipe
        public int[] Items = { -1, -1 }, ItemsFree = { -1, -1 };   // inventory entries, and how many more fit under 4,422
        public int[] Finishes = { -1, -1 }, Parts = { -1, -1 };    // finishes / extra parts seen in game saves, missing under the guns they have
        public List<WeaponsAmmo>[] Ammo = { new List<WeaponsAmmo>(), new List<WeaponsAmmo>() };
        public string[] AmmoProblem = new string[2];  // why missing ammo can't be added (null when it can)
        public int VariantsOwned = -1;                // weapon variants (non-base kits) either character owns
        public int VariantsLocked = -1;               // of those, not at the owned state 15 yet (not equippable); per save, not per character
        public int VariantsUnlisted = -1;             // of those, in neither unlock list (left alone)
        public string UnlockProblem;                  // why the unlock lists can't be read (null when they can)
    }

    /// The changes asked for; what is left null / false stays as it is. [0] Lucia, [1] Jason.
    public sealed class WeaponsEdit
    {
        public Dictionary<string, long>[] AmmoSet = new Dictionary<string, long>[2];  // type -> rounds, 1..Max, on a type with exactly one row
        public bool[] AmmoFill = new bool[2];          // every ammo row below its known full load raised to it (never lowered)
        public string[][] AmmoAdd = new string[2][];   // ordinary types the character lacks, added at a full load: types, or { "all" }
        public string[][] Guns = new string[2][];      // verified guns to add: ids (8 hex digits), or { "all" }
        public string[][] GunsExperimental = new string[2][];   // experimental recipes: ids, or { "all" }
        public string[][] GunsCopy = new string[2][];  // the other character's guns copied with their kit and parts: ids, or { "all" }
        public bool[] Finishes = new bool[2];          // the finishes seen in game saves, under every gun the character has
        public bool[] Parts = new bool[2];             // the extra parts seen in game saves, under each gun's default kit
        public bool FixVariants;                       // every owned weapon variant made equippable (unlock state | 15; per save)

        public bool Any
        {
            get
            {
                return AmmoSet.Any(x => x != null && x.Count > 0) || AmmoFill.Any(x => x) || AmmoAdd.Any(x => x != null && x.Length > 0)
                    || Guns.Any(x => x != null && x.Length > 0) || GunsExperimental.Any(x => x != null && x.Length > 0)
                    || GunsCopy.Any(x => x != null && x.Length > 0) || Finishes.Any(x => x) || Parts.Any(x => x) || FixVariants;
            }
        }
    }

    public static class SaveWeapons
    {
        public const int ItemLimit = 4095, ItemMax = 4422, AmmoMaxUnknown = 9999;
        const uint SecInv = 0xd3f59a5e, SecStat = 0x0635cbd9, SecComp = 0xdbf71c51;
        const string KInvs = "$0x789bdd41", KInvId = "$0x3e226822", KItems = "$0xabb1e011", KParents = "$0xd558e4da", KHistory = "$0x62edb0ef";
        const string G = "$0xb4bfeab1", P = "$0xc5730137", I = "$0xbe8e255c", S = "$0x12ae4287", Q = "$0xe3fead7a", F = "$0x63b44f39";
        const string Damage = "$0x4b22373a", Attach = "$0xc0251e62", X73 = "$0x73d707b5", Locations = "$0xce559722", Sources = "$0x37cd3fc1",
                     Favourite = "$0xc84eb3e9", X08 = "$0x0882cd47", X59 = "$0x590ad213";
        static readonly string[] Lists = { "$0xfc8f2620", "$0x6ebbccb1", "$0xc500ddf4", "$0x9098d12e", "$0x1085013f" };   // lists 1 to 5
        static readonly string[] MainColumns = { G, P, I, S, Q, F };
        static readonly string[] WeaponColumns = { G, P, I, S, Q, F, Damage, Attach, X73, Locations, Sources, Favourite, X08, X59 };
        static readonly HashSet<string> BoolColumns = new HashSet<string> { F, Favourite, X08, X59 };
        static readonly uint[] InventoryId = { 0xc0000002, 0xc0000003 };
        static readonly uint RootItem = J("character");
        static readonly uint[] RootSlot = { J("slotid_character_0"), J("slotid_character_1") };
        static readonly uint Container = J("weapon_container"), ContainerSlot = J("slotid_weapon_container");
        static readonly uint OwnedSlot = J("slotid_owned_weapons_0"), UnownedSlot = J("slotid_unowned_weapons_0"), AmmoSlot = J("slotid_ammo");
        static readonly uint Unarmed = J("weaponspec_unarmed_default");
        static readonly Regex HistEntry = new Regex(@"\A0x[0-9a-f]{8}\z", RegexOptions.CultureInvariant);

        const string InvLayout = "the inventory is not laid out as the editor expects; nothing written";
        const string Damaged = "this save's inventory already breaks a rule the game keeps; nothing written";
        const string Verify = "the edit did not read back exactly as planned; nothing written";
        const string AmmoLayout = "the ammo rows are not laid out as the editor expects; nothing written";
        const string UnlockLayout = "the unlock lists are not laid out as the editor expects; nothing written";
        const string CompLayout = "the compendium or its counters are not where the editor expects them; nothing written";

        static uint J(string s) { return SaveCodec.Joaat(s); }
        static SaveException Err(string why) { return new SaveException(why); }
        static string Hex8(uint h) { return h.ToString("x8"); }
        static string Who(int c) { return SaveMoney.Who[c]; }

        // ================================================================ the tables (WeaponsData)

        sealed class Recipe
        {
            public string Spec; public uint Hash; public bool HasKit; public uint Kit, KitSlot;
            public List<uint[]> Mods = new List<uint[]>(); public uint ThrownAmmo; public int ThrownAmount; public string Label, Kind;
            public bool Thrown { get { return ThrownAmount > 0; } }
        }

        static Dictionary<string, Recipe> recipes;
        static Dictionary<uint, uint> kitSlot;
        static Dictionary<uint, uint[]> finishes;
        static Dictionary<uint, uint[]> extraParts;   // gun -> default kit, then part, slot pairs
        static HashSet<uint> unlisted, variantKits;
        static List<uint> candOrder;
        static Dictionary<uint, int[]> cands;          // hash -> { order, seen 1/0, counts 0/1/2 }
        static Dictionary<uint, string[]> weaponNames; // hash -> { name, label, kind }
        static Dictionary<uint, string> unnamedLabels;

        static uint Hx(string s) { return uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture); }

        static void LoadData()
        {
            if (recipes != null) return;
            var rs = new Dictionary<string, Recipe>();
            foreach (var line in WeaponsData.Recipes)
            {
                var f = line.Split('|');
                var r = new Recipe { Spec = f[0], Hash = J(f[0]), HasKit = f[1].Length > 0, Label = f[6], Kind = f[7] };
                if (r.HasKit) { r.Kit = Hx(f[1]); r.KitSlot = Hx(f[2]); }
                if (f[3].Length > 0) foreach (var m in f[3].Split(';')) { var p = m.Split(','); r.Mods.Add(new[] { Hx(p[0]), Hx(p[1]) }); }
                if (f[4].Length > 0) { r.ThrownAmmo = Hx(f[4]); r.ThrownAmount = int.Parse(f[5], CultureInfo.InvariantCulture); }
                rs[r.Spec] = r;
            }
            var ks = new Dictionary<uint, uint>();
            foreach (var x in WeaponsData.KitSlot) { var p = x.Split('|'); ks[Hx(p[0])] = Hx(p[1]); }
            var fi = new Dictionary<uint, uint[]>();
            foreach (var x in WeaponsData.Finishes) { var p = x.Split('|'); fi[Hx(p[0])] = p[1].Split(',').Select(v => Hx(v)).ToArray(); }
            var ep = new Dictionary<uint, uint[]>();
            foreach (var x in WeaponsData.ExtraParts)
            {
                var p = x.Split('|');
                var l = new List<uint> { Hx(p[1]) };
                foreach (var m in p[2].Split(';')) { var mm = m.Split(','); l.Add(Hx(mm[0])); l.Add(Hx(mm[1])); }
                ep[Hx(p[0])] = l.ToArray();
            }
            var co = new List<uint>();
            var cd = new Dictionary<uint, int[]>();
            foreach (var x in WeaponsData.Candidates)
            {
                uint h = Hx(x.Substring(0, 8));
                if (cd.ContainsKey(h)) continue;
                cd[h] = new[] { co.Count, x[8] == 's' ? 1 : 0, x[9] - '0' };
                co.Add(h);
            }
            var wn = new Dictionary<uint, string[]>();
            foreach (var x in WeaponsData.WeaponNames) { var p = x.Split('|'); wn[Hx(p[0])] = new[] { p[1], p[2], p[3] }; }
            var ul = new Dictionary<uint, string>();
            foreach (var x in WeaponsData.UnnamedLabels) { int k = x.IndexOf('|'); ul[Hx(x.Substring(0, k))] = x.Substring(k + 1); }
            kitSlot = ks; finishes = fi; extraParts = ep; candOrder = co; cands = cd; weaponNames = wn; unnamedLabels = ul;
            unlisted = new HashSet<uint>(WeaponsData.Unlisted);
            variantKits = new HashSet<uint>(WeaponsData.VariantKits);
            recipes = rs;
        }

        // ================================================================ reading JSON text

        static void Ws(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        /// An object's members in the order written (duplicates kept, so they can be refused).
        internal static List<KeyValuePair<string, JNode>> Members(string t, JNode o, string bad)
        {
            if (o == null || o.Obj == null) throw Err(bad);
            var m = new List<KeyValuePair<string, JNode>>();
            int i = o.Start + 1;
            Ws(t, ref i);
            if (t[i] == '}') return m;
            while (true)
            {
                Ws(t, ref i);
                if (t[i] != '"') throw Err(bad);
                var k = JNode.Parse(t, ref i);
                Ws(t, ref i);
                if (t[i] != ':') throw Err(bad);
                i++;
                var v = JNode.Parse(t, ref i);
                m.Add(new KeyValuePair<string, JNode>(k.Str, v));
                Ws(t, ref i);
                char c = t[i++];
                if (c == '}') break;
                if (c != ',') throw Err(bad);
            }
            return m;
        }

        static string[] Keys(List<KeyValuePair<string, JNode>> m) { return m.Select(x => x.Key).ToArray(); }
        static string Raw(string t, JNode n) { return t.Substring(n.Start, n.End - n.Start); }
        static bool IsInt(JNode n) { return SaveMore.IsInt(n); }
        static JNode RootOf(string t) { int p = 0; return JNode.Parse(t, ref p); }
        static string SectionText(byte[] jsav, uint sec) { var j = SaveMoney.Load(jsav); return SaveMoney.Text(j, SaveMoney.Section(j, sec)); }

        static long Lg(JNode n, string bad)
        {
            long v;
            if (!IsInt(n) || !long.TryParse(n.Num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw Err(bad);
            return v;
        }

        /// A typed array {"$content": ..., "$data": [ints]} (no other keys), or for bools a bare list of true/false.
        static List<JNode> Column(JNode x, bool bools, string bad)
        {
            if (bools)
            {
                if (x == null || x.Arr == null || x.Arr.Any(v => v.Num != "true" && v.Num != "false")) throw Err(bad);
                return x.Arr;
            }
            if (x == null || x.Obj == null || x.Obj.Keys.Any(k => k != "$content" && k != "$data")) throw Err(bad);
            var d = x["$data"];
            if (d == null) return new List<JNode>();
            if (d.Arr == null || !d.Arr.All(v => IsInt(v))) throw Err(bad);
            return d.Arr;
        }

        /// The values of a column: a list, or a typed array's $data, else empty.
        static List<JNode> Loose(JNode x)
        {
            if (x == null) return new List<JNode>();
            if (x.Arr != null) return x.Arr;
            var d = x["$data"];
            return d != null && d.Arr != null ? d.Arr : new List<JNode>();
        }

        static List<string> Tokens(JNode col) { return Loose(col).Select(x => x.Num ?? "").ToList(); }
        static string Content(JNode col) { return col.Obj != null && col["$content"] != null ? col["$content"].Str : null; }

        /// The edit appending `tokens` to a column: a typed array object (with "$data" added when it has none) or a
        /// bare true/false list (featurelib.typed_append, items._append_column).
        static SaveMore.Ed Append(JNode col, List<string> tokens)
        {
            var join = string.Join(",", tokens);
            if (col.Arr != null) return new SaveMore.Ed { Start = col.End - 1, End = col.End - 1, Value = (col.Arr.Count > 0 ? "," : "") + join };
            if (col.Obj == null || col.Obj.Count == 0) throw Err(InvLayout);
            var d = col["$data"];
            if (d == null) return new SaveMore.Ed { Start = col.End - 1, End = col.End - 1, Value = ",\"$data\":[" + join + "]" };
            if (d.Arr == null) throw Err(InvLayout);
            return new SaveMore.Ed { Start = d.End - 1, End = d.End - 1, Value = (d.Arr.Count > 0 ? "," : "") + join };
        }

        // ================================================================ one character's inventory (guns._view)

        sealed class Row { public int List, Pos, Parent; public long Guid, ParentGuid; public uint Item, Slot; }

        sealed class View
        {
            public JNode Inv;
            public List<KeyValuePair<string, JNode>> Mem;
            public Dictionary<int, List<KeyValuePair<string, JNode>>> ListMem = new Dictionary<int, List<KeyValuePair<string, JNode>>>();
            public List<Row> Rows = new List<Row>();
            public List<long> Items, Parents;
            public List<uint> History = new List<uint>();
            public HashSet<uint> Weapons = new HashSet<uint>(), Ammo = new HashSet<uint>();
            public long Root, Container;
            public List<JNode> MainQty, MainFlag;
            public int[] Count = new int[6];
        }

        /// One character's inventory after checking every rule guns._view checks; refused (SaveException) otherwise.
        static View Check(string t, JNode inv, int who)
        {
            const string bad = InvLayout;
            var v = new View { Inv = inv };
            v.Mem = Members(t, inv, bad);
            var keys = Keys(v.Mem);
            if (keys.Distinct().Count() != keys.Length) throw Err(bad);
            foreach (var k in new[] { KInvId, KItems, KParents, KHistory }.Concat(Lists)) if (!keys.Contains(k)) throw Err(bad);
            if ((uint)(Lg(inv[KInvId], bad) & 0xffffffff) != InventoryId[who]) throw Err(bad);
            for (int li = 1; li <= 5; li++)
            {
                var mem = Members(t, inv[Lists[li - 1]], bad);
                var ck = Keys(mem);
                if (ck.Distinct().Count() != ck.Length || MainColumns.Any(k => !ck.Contains(k))) throw Err(bad);
                if ((li == 1 && !ck.SequenceEqual(MainColumns)) || (li == 3 && !ck.SequenceEqual(WeaponColumns))) throw Err(bad);
                v.ListMem[li] = mem;
                var cols = new Dictionary<string, List<JNode>>();
                foreach (var kv in mem)
                {
                    if (kv.Key == G || kv.Key == P || kv.Key == I || kv.Key == S || kv.Key == Q || li == 1 || li == 3)
                        cols[kv.Key] = Column(kv.Value, BoolColumns.Contains(kv.Key), bad);
                    else if (kv.Value.Arr != null) cols[kv.Key] = kv.Value.Arr;
                    else if (kv.Value.Obj != null && (kv.Value["$data"] == null || kv.Value["$data"].Arr != null)) cols[kv.Key] = Loose(kv.Value);
                    else throw Err(bad);
                }
                int n = cols[G].Count;
                if (cols.Values.Any(x => x.Count != n)) throw Err(bad);
                for (int i = 0; i < n; i++)
                {
                    long par = Lg(cols[P][i], bad);
                    if (par < int.MinValue || par > int.MaxValue) throw Err(Damaged);
                    v.Rows.Add(new Row
                    {
                        List = li, Pos = i, Guid = Lg(cols[G][i], bad), Parent = (int)par,
                        Item = (uint)(Lg(cols[I][i], bad) & 0xffffffff), Slot = (uint)(Lg(cols[S][i], bad) & 0xffffffff),
                    });
                }
                v.Count[li] = n;
                if (li == 1) { v.MainQty = cols[Q]; v.MainFlag = cols[F]; }
            }
            v.Items = Column(inv[KItems], false, bad).Select(x => Lg(x, bad)).ToList();
            v.Parents = Column(inv[KParents], false, bad).Select(x => Lg(x, bad)).ToList();
            var guids = v.Rows.Select(r => r.Guid).ToList();
            if (new HashSet<long>(guids).Count != guids.Count || new HashSet<long>(v.Parents).Count != v.Parents.Count) throw Err(Damaged);
            // Items lists every row exactly once (a long Items array is over the usual size, not damage)
            var want = new Dictionary<long, int>();
            foreach (var r in v.Rows) { long e = (long)r.Pos * 16 + r.List; int c; want.TryGetValue(e, out c); want[e] = c + 1; }
            var got = new Dictionary<long, int>();
            foreach (var e in v.Items) { int c; got.TryGetValue(e, out c); got[e] = c + 1; }
            if (want.Count != got.Count || want.Any(kv => { int c; return !got.TryGetValue(kv.Key, out c) || c != kv.Value; })) throw Err(Damaged);
            var known = new HashSet<long>(guids);
            var used = new HashSet<int>();
            foreach (var r in v.Rows)
            {
                if (r.Parent < 0 || r.Parent >= v.Parents.Count || !known.Contains(v.Parents[r.Parent])) throw Err(Damaged);
                used.Add(r.Parent);
                r.ParentGuid = v.Parents[r.Parent];
            }
            if (used.Count != v.Parents.Count) throw Err(Damaged);       // a ParentGuids entry with nothing under it
            var roots = v.Rows.Where(r => r.List == 5 && r.Item == RootItem && r.Slot == RootSlot[who]).ToList();
            if (roots.Count != 1) throw Err(bad);
            v.Root = roots[0].Guid;
            var conts = v.Rows.Where(r => r.List == 1 && r.Item == Container && r.Slot == ContainerSlot).ToList();
            if (conts.Count != 1 || conts[0].ParentGuid != v.Root) throw Err(bad);
            v.Container = conts[0].Guid;
            var hist = inv[KHistory];
            if (hist == null || hist.Arr == null) throw Err(bad);
            foreach (var x in hist.Arr)
            {
                if (x.Obj == null || x.Obj.Count != 1 || x["$data"] == null || x["$data"].Str == null || !HistEntry.IsMatch(x["$data"].Str)) throw Err(bad);
                v.History.Add(Hx(x["$data"].Str.Substring(2)));
            }
            for (int i = 1; i < v.History.Count; i++) if (v.History[i] <= v.History[i - 1]) throw Err(bad);
            foreach (var r in v.Rows)
            {
                if (r.List == 3) v.Weapons.Add(r.Item);
                if (r.List == 1 && r.Slot == AmmoSlot && r.ParentGuid == v.Root) v.Ammo.Add(r.Item);
            }
            return v;
        }

        /// The inventories of the section (at least two), or refused.
        static List<JNode> Invs(JNode root)
        {
            var list = SaveMoney.Path(root, SaveMore.Code, "$0xd3f59a5e", KInvs);
            if (list == null || list.Arr == null || list.Arr.Count < 2) throw Err(InvLayout);
            return list.Arr;
        }

        /// Everything of the section outside Lucia's and Jason's inventories byte for byte as it was, and the inventories
        /// not in `edited` byte for byte as they were.
        static void SameOutside(string ot, string nt, bool[] edited)
        {
            var oi = Invs(RootOf(ot));
            var ni = Invs(RootOf(nt));
            if (oi.Count != ni.Count) throw Err(Verify);
            JNode o0 = oi[0], o1 = oi[1], n0 = ni[0], n1 = ni[1];
            if (o0.Start != n0.Start || ot.Substring(0, o0.Start) != nt.Substring(0, n0.Start)
                || ot.Substring(o0.End, o1.Start - o0.End) != nt.Substring(n0.End, n1.Start - n0.End)
                || ot.Substring(o1.End) != nt.Substring(n1.End)) throw Err(Verify);
            for (int c = 0; c < 2; c++) if (!edited[c] && Raw(ot, oi[c]) != Raw(nt, ni[c])) throw Err(Verify);
        }

        /// The new inventory is the old one with only values appended to its lists, Items and ParentGuids (and entries put
        /// into OwnedWeaponsHistory when `history` is true): every other member byte for byte, every old value where it was.
        static void OnlyAppended(string ot, View ov, string nt, View nv, bool history)
        {
            if (!Keys(ov.Mem).SequenceEqual(Keys(nv.Mem))) throw Err(Verify);
            for (int k = 0; k < ov.Mem.Count; k++)
            {
                string key = ov.Mem[k].Key;
                JNode a = ov.Mem[k].Value, z = nv.Mem[k].Value;
                if (key == KItems || key == KParents)
                {
                    var at = Tokens(a); var zt = Tokens(z);
                    if (Content(a) != Content(z) || zt.Count < at.Count || !zt.Take(at.Count).SequenceEqual(at)) throw Err(Verify);
                }
                else if (Array.IndexOf(Lists, key) >= 0)
                {
                    int li = Array.IndexOf(Lists, key) + 1;
                    // the vehicles, wardrobe and character lists never get rows here (their own columns may hold
                    // strings or objects, which a token comparison would not see): byte for byte as they were
                    if (li != 1 && li != 3) { if (Raw(ot, a) != Raw(nt, z)) throw Err(Verify); continue; }
                    var am = ov.ListMem[li]; var zm = nv.ListMem[li];
                    if (!Keys(am).SequenceEqual(Keys(zm))) throw Err(Verify);
                    for (int m = 0; m < am.Count; m++)
                    {
                        JNode ac = am[m].Value, zc = zm[m].Value;
                        if ((ac.Arr != null) != (zc.Arr != null) || Content(ac) != Content(zc)) throw Err(Verify);
                        var at = Tokens(ac); var zt = Tokens(zc);
                        if (zt.Count < at.Count || !zt.Take(at.Count).SequenceEqual(at)) throw Err(Verify);
                    }
                }
                else if (key == KHistory && history) { }
                else if (Raw(ot, a) != Raw(nt, z)) throw Err(Verify);
            }
            var old = new Dictionary<long, Row>();
            foreach (var r in ov.Rows) old[((long)r.List << 32) | (uint)r.Pos] = r;
            foreach (var r in nv.Rows)
            {
                Row o;
                if (!old.TryGetValue(((long)r.List << 32) | (uint)r.Pos, out o)) continue;
                if (r.Guid != o.Guid || r.Parent != o.Parent || r.Item != o.Item || r.Slot != o.Slot) throw Err(Verify);
            }
            if (!nv.Items.Take(ov.Items.Count).SequenceEqual(ov.Items) || !nv.Parents.Take(ov.Parents.Count).SequenceEqual(ov.Parents)) throw Err(Verify);
        }

        static List<Row> Added(View ov, View nv)
        {
            var old = new HashSet<long>(ov.Rows.Select(r => ((long)r.List << 32) | (uint)r.Pos));
            return nv.Rows.Where(r => !old.Contains(((long)r.List << 32) | (uint)r.Pos)).ToList();
        }

        // ================================================================ appending rows the way money.py and guns.py do

        /// The planned rows of one inventory laid out: the tokens appended to each list's columns, ParentGuids, Items, and
        /// the weapons put into OwnedWeaponsHistory.
        sealed class Laid
        {
            public Dictionary<string, List<string>>[] Cols = new Dictionary<string, List<string>>[6];
            public List<string> NewParents = new List<string>(), NewItems = new List<string>();
            public List<uint> History = new List<uint>();
            public int Rows;

            public void Add(int li, string col, string tok)
            {
                if (Cols[li] == null) Cols[li] = new Dictionary<string, List<string>>();
                List<string> l;
                if (!Cols[li].TryGetValue(col, out l)) { l = new List<string>(); Cols[li][col] = l; }
                l.Add(tok);
            }
        }

        /// money.py's row helpers (_parent_index, _add_row) and guns._append_weapon_row replayed on one inventory: the
        /// ParentGuids, Items and column values guns.py writes, row by row. The GUIDs come from the console's counter
        /// (items._console, as items.py writes these same rows and as the game numbers a bought gun), shared by both
        /// characters: guns.py's own rule (that inventory's highest main-list GUID plus 1) gives GUIDs another inventory
        /// already uses, and the same ones to Lucia and Jason when both get guns.
        sealed class Sim
        {
            readonly ConsoleGuids guids;
            readonly List<long> parents;
            readonly Dictionary<long, int> index = new Dictionary<long, int>();
            readonly int[] count = new int[6];
            public readonly Laid L = new Laid();

            public Sim(View v, ConsoleGuids g)
            {
                guids = g;
                parents = new List<long>(v.Parents);
                for (int i = 0; i < parents.Count; i++) index[parents[i]] = i;
                for (int li = 1; li <= 5; li++) count[li] = v.Count[li];
            }

            long Fresh(bool main) { return guids.Next(); }

            public int ParentIndex(long guid)
            {
                int i;
                if (index.TryGetValue(guid, out i)) return i;
                i = parents.Count;
                parents.Add(guid);
                index[guid] = i;
                L.NewParents.Add(SaveMore.Fmt(guid));
                return i;
            }

            /// money._add_row: a main-list row and its Items entry; returns its GUID.
            public long AddMain(int parentIdx, uint item, uint slot, long qty, bool eq)
            {
                long g = Fresh(true);
                int row = count[1]++;
                L.Add(1, G, SaveMore.Fmt(g)); L.Add(1, P, SaveMore.Fmt((long)parentIdx)); L.Add(1, I, SaveMore.Fmt((long)item));
                L.Add(1, S, SaveMore.Fmt((long)slot)); L.Add(1, Q, SaveMore.Fmt(qty)); L.Add(1, F, eq ? "true" : "false");
                L.NewItems.Add(SaveMore.Fmt(((long)row << 4) | 1));
                L.Rows++;
                return g;
            }

            /// guns._add_planned's weapon row: GUID first, then the 14 columns, then its Items entry; returns its GUID.
            public long AddWeapon(int parentIdx, uint item, bool thrown, uint invId)
            {
                long g = Fresh(false);
                int row = count[3]++;
                var vals = new Dictionary<string, string>
                {
                    { G, SaveMore.Fmt(g) }, { P, SaveMore.Fmt((long)parentIdx) }, { I, SaveMore.Fmt((long)item) },
                    { S, SaveMore.Fmt((long)(thrown ? UnownedSlot : OwnedSlot)) }, { Q, "1" }, { F, "false" }, { Damage, "0" },
                    { Attach, SaveMore.Fmt((long)0xffffffffu) }, { X73, "0" }, { Locations, thrown ? SaveMore.Fmt((long)invId) : "0" },
                    { Sources, thrown ? "0" : SaveMore.Fmt((long)invId) }, { Favourite, "true" }, { X08, "true" }, { X59, "false" },
                };
                foreach (var k in WeaponColumns) L.Add(3, k, vals[k]);
                L.NewItems.Add(SaveMore.Fmt(((long)row << 4) | 3));
                L.Rows++;
                return g;
            }
        }

        /// The edits that append a laid-out plan to one inventory's text, OwnedWeaponsHistory entries put in their sorted
        /// places with the old ones left byte for byte (guns._add_history, items._insert_history).
        static List<SaveMore.Ed> Edits(View v, Laid laid)
        {
            var ed = new List<SaveMore.Ed>();
            for (int li = 1; li <= 5; li++)
            {
                if (laid.Cols[li] == null) continue;
                var mem = v.ListMem[li];
                if (!new HashSet<string>(Keys(mem)).SetEquals(laid.Cols[li].Keys)) throw Err(InvLayout);   // every column gets its value
                foreach (var c in mem) ed.Add(Append(c.Value, laid.Cols[li][c.Key]));
            }
            if (laid.NewParents.Count > 0) ed.Add(Append(v.Inv[KParents], laid.NewParents));
            if (laid.NewItems.Count > 0) ed.Add(Append(v.Inv[KItems], laid.NewItems));
            if (laid.History.Count > 0)
            {
                var hist = v.Inv[KHistory];
                var els = hist.Arr;
                int present = els.Count;
                var before = new SortedDictionary<int, StringBuilder>();
                var tail = new StringBuilder();
                foreach (var h in laid.History.OrderBy(x => x))
                {
                    if (v.History.Contains(h)) throw Err(Verify);
                    string tok = "{\"$data\":\"0x" + Hex8(h) + "\"}";
                    int at = v.History.FindIndex(x => x > h);
                    if (at < 0) tail.Append((present > 0 ? "," : "") + tok);
                    else
                    {
                        StringBuilder sb;
                        if (!before.TryGetValue(at, out sb)) { sb = new StringBuilder(); before[at] = sb; }
                        sb.Append(tok + ",");
                    }
                    present++;
                }
                foreach (var kv in before) ed.Add(new SaveMore.Ed { Start = els[kv.Key].Start, End = els[kv.Key].Start, Value = kv.Value.ToString() });
                if (tail.Length > 0) ed.Add(new SaveMore.Ed { Start = hist.End - 1, End = hist.End - 1, Value = tail.ToString() });
            }
            return ed;
        }

        /// Every column, Items and ParentGuids of the new inventory is the old one's tokens followed by exactly the planned
        /// ones (items._verify's rule, token by token), and the history is the old one with exactly `history` put in.
        static void Exactly(View ov, View nv, Laid laid, List<uint> history)
        {
            for (int li = 1; li <= 5; li++)
            {
                var am = ov.ListMem[li]; var zm = nv.ListMem[li];
                for (int m = 0; m < am.Count; m++)
                {
                    var want = Tokens(am[m].Value);
                    List<string> add;
                    if (laid.Cols[li] != null && laid.Cols[li].TryGetValue(am[m].Key, out add)) want.AddRange(add);
                    if (!Tokens(zm[m].Value).SequenceEqual(want)) throw Err(Verify);
                }
            }
            if (!nv.Items.SequenceEqual(ov.Items.Concat(laid.NewItems.Select(x => long.Parse(x, CultureInfo.InvariantCulture))))) throw Err(Verify);
            if (!nv.Parents.SequenceEqual(ov.Parents.Concat(laid.NewParents.Select(x => long.Parse(x, CultureInfo.InvariantCulture))))) throw Err(Verify);
            var hist = new SortedSet<uint>(ov.History);
            foreach (var h in history) hist.Add(h);
            if (!nv.History.SequenceEqual(hist) || nv.History.Count != ov.History.Count + history.Count) throw Err(Verify);
        }

        /// guns._member_span finds the weapons list, Items, ParentGuids and the history as the first such key after the
        /// inventory's main list: an inventory where any of them comes before the main list would not be edited there.
        static void MainFirst(View v)
        {
            var keys = Keys(v.Mem).ToList();
            int main = keys.IndexOf(Lists[0]);
            foreach (var k in new[] { Lists[1], Lists[2], Lists[3], Lists[4], KItems, KParents, KHistory })
                if (keys.IndexOf(k) < main) throw Err(InvLayout);
        }

        static Dictionary<long, List<Row>> ByParent(IEnumerable<Row> rows)
        {
            var d = new Dictionary<long, List<Row>>();
            foreach (var r in rows)
            {
                List<Row> l;
                if (!d.TryGetValue(r.ParentGuid, out l)) { l = new List<Row>(); d[r.ParentGuid] = l; }
                l.Add(r);
            }
            return d;
        }

        static List<Row> Kids(Dictionary<long, List<Row>> by, long guid)
        {
            List<Row> l;
            return by.TryGetValue(guid, out l) ? l : new List<Row>();
        }

        // ================================================================ the guns a character can get (guns._recipe_plan, _copy_sources)

        sealed class Node { public int P; public uint Item, Slot; public long Qty; public bool Eq; }

        /// One gun to add: its weapon row, and the kit and parts under it (or, thrown, the ammo row under the character).
        sealed class Plan
        {
            public uint Item; public string Name, Label, Kind, Mode;
            public bool Thrown; public uint AmmoItem; public int AmmoAmount;
            public List<Node> Tree = new List<Node>();
            public int Rows, Parts;
        }

        static Plan RecipePlan(string spec, string mode)
        {
            var r = recipes[spec];
            var p = new Plan { Item = r.Hash, Name = spec, Label = r.Label, Kind = r.Kind, Mode = mode };
            if (r.Thrown) { p.Thrown = true; p.AmmoItem = r.ThrownAmmo; p.AmmoAmount = r.ThrownAmount; p.Rows = 2; return p; }
            if (!r.HasKit) { p.Rows = 1; return p; }                 // a bare weapon row, as the game writes a tool or a plain melee weapon
            p.Tree.Add(new Node { P = -1, Item = r.Kit, Slot = r.KitSlot, Qty = 1, Eq = true });
            foreach (var m in r.Mods) p.Tree.Add(new Node { P = 0, Item = m[0], Slot = m[1], Qty = 1, Eq = true });
            p.Rows = 1 + p.Tree.Count;
            p.Parts = r.Mods.Count;
            return p;
        }

        /// guns._label_hash: (name or null, label, kind); the label is "" when the weapon is not identified.
        static void WeaponLabel(uint h, out string name, out string label, out string kind)
        {
            string[] w;
            if (weaponNames.TryGetValue(h, out w)) { name = w[0]; label = w[1]; kind = w[2]; return; }
            string l;
            name = null; kind = "";
            label = unnamedLabels.TryGetValue(h, out l) ? l : "";
        }

        static Recipe ThrownByHash(uint h)
        {
            foreach (var r in recipes.Values) if (r.Thrown && r.Hash == h) return r;
            return null;
        }

        /// The main-list rows under a weapon row, breadth first: (parent index in the list, item, slot, quantity, equipped),
        /// or null when one of them is not a main-list row holding at least 1.
        static List<Node> Subtree(View v, Dictionary<long, List<Row>> by, long guid)
        {
            var tree = new List<Node>();
            var queue = new Queue<KeyValuePair<int, Row>>();
            foreach (var c in Kids(by, guid)) queue.Enqueue(new KeyValuePair<int, Row>(-1, c));
            while (queue.Count > 0)
            {
                var e = queue.Dequeue();
                var node = e.Value;
                if (node.List != 1 || tree.Count > v.Rows.Count) return null;
                long q = Lg(v.MainQty[node.Pos], InvLayout);
                if (q < 1) return null;
                int idx = tree.Count;
                tree.Add(new Node { P = e.Key, Item = node.Item, Slot = node.Slot, Qty = q, Eq = v.MainFlag[node.Pos].Num == "true" });
                foreach (var ch in Kids(by, node.Guid)) queue.Enqueue(new KeyValuePair<int, Row>(idx, ch));
            }
            return tree;
        }

        /// The guns under a character's weapon container that can be copied to the other one, each with its own kit(s) and
        /// parts: the owned row over a trunk or locker copy, then the one with the most rows under it (guns._copy_sources).
        static Dictionary<uint, Plan> CopySources(View v)
        {
            var by = ByParent(v.Rows);
            var grouped = new Dictionary<uint, List<Row>>();
            var order = new List<uint>();
            foreach (var wr in v.Rows)
            {
                if (wr.List != 3 || wr.ParentGuid != v.Container || wr.Item == Unarmed) continue;
                List<Row> l;
                if (!grouped.TryGetValue(wr.Item, out l)) { l = new List<Row>(); grouped[wr.Item] = l; order.Add(wr.Item); }
                l.Add(wr);
            }
            var o = new Dictionary<uint, Plan>();
            foreach (var h in order)
            {
                Plan best = null;
                int bp = 0, bl = 0, bn = 0;
                foreach (var wr in grouped[h])
                {
                    Plan cand;
                    int pri, len;
                    if (wr.Slot == UnownedSlot)
                    {
                        var tr = ThrownByHash(h);
                        if (tr == null) continue;
                        cand = new Plan { Item = h, Name = tr.Spec, Label = tr.Label, Kind = tr.Kind, Mode = "copy", Thrown = true,
                                          AmmoItem = tr.ThrownAmmo, AmmoAmount = tr.ThrownAmount, Rows = 2 };
                        pri = 1; len = 0;
                    }
                    else
                    {
                        string name, label, kind;
                        WeaponLabel(h, out name, out label, out kind);
                        if (string.IsNullOrEmpty(label)) continue;          // unidentified weapons stay off the list
                        var tree = Subtree(v, by, wr.Guid);
                        if (tree == null) continue;
                        cand = new Plan { Item = h, Name = name, Label = label, Kind = kind, Mode = "copy", Tree = tree,
                                          Rows = 1 + tree.Count, Parts = tree.Count(x => x.P >= 0) };
                        pri = wr.Slot == OwnedSlot ? 2 : 1; len = tree.Count;
                    }
                    int neg = -wr.Pos;
                    if (best == null || pri > bp || (pri == bp && (len > bl || (len == bl && neg > bn)))) { best = cand; bp = pri; bl = len; bn = neg; }
                }
                if (best != null) o[h] = best;
            }
            return o;
        }

        /// "owned" (a row of it in the weapons list), "ammo_only" (a grenade's or bomb's ammo without the weapon, which no
        /// save shows: left alone) or "can_add".
        static string StateOf(Plan p, View v)
        {
            if (v.Weapons.Contains(p.Item)) return "owned";
            if (p.Thrown && v.Ammo.Contains(p.AmmoItem)) return "ammo_only";
            return "can_add";
        }

        static readonly Regex HexId = new Regex(@"\A(?:0x)?([0-9a-fA-F]{8})\z", RegexOptions.CultureInvariant);

        /// A list of ids from the edit: null (nothing), "all" (named = false), or the ids in the order given, once each.
        static List<uint> Ids(string[] x, out bool named)
        {
            named = false;
            if (x == null || x.Length == 0) return null;
            if (x.Length == 1 && x[0] == "all") return null;
            named = true;
            var o = new List<uint>();
            foreach (var s in x)
            {
                var m = s == null ? null : HexId.Match(s);
                if (m == null || !m.Success) throw Err("a weapon id the editor does not understand");
                uint h = Hx(m.Groups[1].Value);
                if (!o.Contains(h)) o.Add(h);
            }
            return o;
        }

        static bool AllOf(string[] x) { return x != null && x.Length == 1 && x[0] == "all"; }

        /// The recipes of `allowed` a choice names (guns._parse_specs): all of them, or the named ones in allowed's order.
        static List<string> Specs(string[] x, string[] allowed, out bool named)
        {
            named = false;
            if (x == null || x.Length == 0) return new List<string>();
            if (AllOf(x)) return allowed.ToList();
            var ids = Ids(x, out named);
            var by = allowed.ToDictionary(s => J(s), s => s);
            foreach (var h in ids) if (!by.ContainsKey(h)) throw Err("a gun that can't be added to that character: " + Hex8(h));
            return allowed.Where(s => ids.Contains(J(s))).ToList();
        }

        // ================================================================ adding guns (guns._add_guns)

        static void AddPlanned(Sim sim, View v, int who, Plan wp)
        {
            int cidx = sim.ParentIndex(v.Container);
            long g = sim.AddWeapon(cidx, wp.Item, wp.Thrown, InventoryId[who]);
            if (wp.Thrown)                                          // the grenades or sticky bombs themselves, under the character
            {
                int ridx = sim.ParentIndex(v.Root);
                sim.AddMain(ridx, wp.AmmoItem, AmmoSlot, wp.AmmoAmount, false);
                return;
            }
            var guids = new List<long>();
            foreach (var n in wp.Tree)
            {
                long pg = n.P < 0 ? g : guids[n.P];
                int pi = sim.ParentIndex(pg);
                guids.Add(sim.AddMain(pi, n.Item, n.Slot, n.Qty, n.Eq));
            }
        }

        static string Sig(Dictionary<long, List<Row>> by, long guid, View nv)
        {
            var parts = new List<string>();
            foreach (var r in Kids(by, guid))
            {
                if (r.List != 1) throw Err(Verify);
                parts.Add(Hex8(r.Item) + ":" + Hex8(r.Slot) + ":" + Lg(nv.MainQty[r.Pos], Verify) + ":" + nv.MainFlag[r.Pos].Num + Sig(by, r.Guid, nv));
            }
            parts.Sort(StringComparer.Ordinal);
            return "(" + string.Join(",", parts) + ")";
        }

        static string Sig(List<Node> tree, int parent)
        {
            var parts = new List<string>();
            for (int i = 0; i < tree.Count; i++)
            {
                var n = tree[i];
                if (n.P != parent) continue;
                parts.Add(Hex8(n.Item) + ":" + Hex8(n.Slot) + ":" + n.Qty + ":" + (n.Eq ? "true" : "false") + Sig(tree, i));
            }
            parts.Sort(StringComparer.Ordinal);
            return "(" + string.Join(",", parts) + ")";
        }

        static string Val(View v, int li, string col, int pos) { return Tokens(v.ListMem[li].First(x => x.Key == col).Value)[pos]; }

        /// guns._verify: the new inventory is the old one plus exactly the new rows, Items, ParentGuids and history entries.
        static void VerifyGuns(string ot, View ov, string nt, View nv, int who, List<Plan> planned, Laid laid)
        {
            OnlyAppended(ot, ov, nt, nv, true);
            Exactly(ov, nv, laid, laid.History);
            var added = Added(ov, nv);
            if (added.Count != planned.Sum(x => x.Rows)) throw Err(Verify);
            var addedW = added.Where(r => r.List == 3).ToList();
            if (addedW.Count != planned.Count || addedW.Select(r => r.Item).Distinct().Count() != planned.Count) throw Err(Verify);
            var by = ByParent(added);
            var rootActual = new List<string>();
            foreach (var r in Kids(by, ov.Root))
            {
                if (r.List != 1 || r.Slot != AmmoSlot) throw Err(Verify);
                rootActual.Add(Hex8(r.Item) + ":" + Lg(nv.MainQty[r.Pos], Verify) + ":" + nv.MainFlag[r.Pos].Num);
            }
            var rootWant = new List<string>();
            foreach (var wp in planned)
            {
                var wr = addedW.FirstOrDefault(r => r.Item == wp.Item);
                if (wr == null || wr.ParentGuid != ov.Container || wr.Slot != (wp.Thrown ? UnownedSlot : OwnedSlot)) throw Err(Verify);
                var want = new Dictionary<string, string>
                {
                    { Q, "1" }, { F, "false" }, { Damage, "0" }, { Attach, "4294967295" }, { X73, "0" },
                    { Locations, wp.Thrown ? SaveMore.Fmt((long)InventoryId[who]) : "0" }, { Sources, wp.Thrown ? "0" : SaveMore.Fmt((long)InventoryId[who]) },
                    { Favourite, "true" }, { X08, "true" }, { X59, "false" },
                };
                foreach (var kv in want) if (Val(nv, 3, kv.Key, wr.Pos) != kv.Value) throw Err(Verify);
                if (wp.Thrown)
                {
                    if (Kids(by, wr.Guid).Count > 0) throw Err(Verify);
                    rootWant.Add(Hex8(wp.AmmoItem) + ":" + wp.AmmoAmount + ":false");
                }
                else if (Sig(by, wr.Guid, nv) != Sig(wp.Tree, -1)) throw Err(Verify);
            }
            rootActual.Sort(StringComparer.Ordinal); rootWant.Sort(StringComparer.Ordinal);
            if (!rootActual.SequenceEqual(rootWant)) throw Err(Verify);
        }

        /// The guns asked for, added to the characters who lack them: verified recipes, experimental recipes, and copies of
        /// the other character's guns (copies first, so a gun asked for twice keeps the other character's kit and parts).
        static byte[] AddGuns(byte[] jsav, WeaponsEdit e, List<string> log, List<uint> discovered)
        {
            var copyIds = new List<uint>[2]; var copyNamed = new bool[2];
            var specsV = new List<string>[2]; var namedV = new bool[2];
            var specsE = new List<string>[2]; var namedE = new bool[2];
            var targets = new List<int>();
            for (int c = 0; c < 2; c++)
            {
                specsV[c] = Specs(e.Guns[c], WeaponsData.Verified[c], out namedV[c]);
                specsE[c] = Specs(e.GunsExperimental[c], WeaponsData.Experimental[c], out namedE[c]);
                bool all;
                copyIds[c] = Ids(e.GunsCopy[c], out copyNamed[c]);
                all = AllOf(e.GunsCopy[c]);
                if (!copyNamed[c] && !all) copyIds[c] = null; else if (all) copyIds[c] = new List<uint>();
                // the same gun named in two of the lists for one character is not understood (guns._choice)
                var seenIds = new HashSet<uint>();
                if (copyNamed[c]) foreach (var h in copyIds[c]) if (!seenIds.Add(h)) throw Err("the same gun asked for twice");
                if (namedV[c]) foreach (var s in specsV[c]) if (!seenIds.Add(J(s))) throw Err("the same gun asked for twice");
                if (namedE[c]) foreach (var s in specsE[c]) if (!seenIds.Add(J(s))) throw Err("the same gun asked for twice");
                if (copyIds[c] != null || (e.Guns[c] != null && e.Guns[c].Length > 0) || (e.GunsExperimental[c] != null && e.GunsExperimental[c].Length > 0)) targets.Add(c);
            }
            if (targets.Count == 0) return jsav;
            string t = SectionText(jsav, SecInv);
            var invs = Invs(RootOf(t));
            var views = new View[2];
            foreach (int c in targets.Concat(targets.Where(x => copyIds[x] != null).Select(x => 1 - x)).Distinct()) views[c] = Check(t, invs[c], c);
            var plans = new Dictionary<int, List<Plan>>();
            foreach (int c in targets)
            {
                var v = views[c];
                var add = new List<Plan>();
                var seen = new HashSet<uint>();
                if (copyIds[c] != null)
                {
                    var src = CopySources(views[1 - c]);
                    var hashes = copyNamed[c] ? copyIds[c] : src.Keys.OrderBy(h => src[h].Label.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(h => h).ToList();
                    foreach (var h in hashes)
                    {
                        if (v.Weapons.Contains(h)) continue;
                        Plan wp;
                        if (!src.TryGetValue(h, out wp)) { if (copyNamed[c]) throw Err("a gun " + Who(1 - c) + " does not have to copy: " + Hex8(h)); continue; }
                        var st = StateOf(wp, v);
                        if (st == "ammo_only" && copyNamed[c]) throw Err("a gun that can't be added to that character: " + Hex8(h));
                        if (st == "can_add" && seen.Add(h)) add.Add(wp);
                    }
                }
                foreach (var bucket in new[] { new { Specs = specsV[c], Named = namedV[c], Mode = "verified" }, new { Specs = specsE[c], Named = namedE[c], Mode = "experimental" } })
                    foreach (var spec in bucket.Specs)
                    {
                        uint h = J(spec);
                        if (seen.Contains(h)) continue;
                        var wp = RecipePlan(spec, bucket.Mode);
                        var st = StateOf(wp, v);
                        if (st == "ammo_only" && bucket.Named) throw Err("a gun that can't be added to that character: " + Hex8(h));
                        if (st == "can_add") { add.Add(wp); seen.Add(h); }
                    }
                if (add.Count == 0) continue;
                if (v.Items.Count + add.Sum(x => x.Rows) > ItemMax) throw Err("that would take " + Who(c) + "'s inventory past " + ItemMax + " entries; nothing written");
                MainFirst(v);
                plans[c] = add;
            }
            if (plans.Count == 0) return jsav;
            var laids = new Dictionary<int, Laid>();
            var eds = new List<SaveMore.Ed>();
            var gen = new ConsoleGuids(invs, InvLayout);
            foreach (var kv in plans.OrderBy(x => x.Key))          // Lucia's GUIDs first, then Jason's
            {
                var v = views[kv.Key];
                var sim = new Sim(v, gen);
                foreach (var wp in kv.Value) AddPlanned(sim, v, kv.Key, wp);
                sim.L.History.AddRange(kv.Value.Where(x => !x.Thrown && !v.History.Contains(x.Item)).Select(x => x.Item).Distinct());
                laids[kv.Key] = sim.L;
                eds.AddRange(Edits(v, sim.L));
            }
            var o = SaveMore.Edit(jsav, SecInv, (text, r) => { if (text != t) throw Err(Verify); return eds; });
            string nt = SectionText(o, SecInv);
            SameOutside(t, nt, new[] { plans.ContainsKey(0), plans.ContainsKey(1) });
            var ninvs = Invs(RootOf(nt));
            foreach (var kv in plans)
            {
                int c = kv.Key;
                var nv = Check(nt, ninvs[c], c);
                VerifyGuns(t, views[c], nt, nv, c, kv.Value, laids[c]);
                foreach (var mode in new[] { "verified", "experimental", "copy" })
                {
                    var some = kv.Value.Where(x => x.Mode == mode).ToList();
                    if (some.Count == 0) continue;
                    log.Add((mode == "copy" ? "guns copied from " + Who(1 - c) + " to " + Who(c) : Who(c) + ": " + mode + " guns added") + ": "
                            + string.Join(", ", some.Select(x => x.Label)) + " (" + some.Sum(x => x.Rows) + " inventory entries)");
                }
                foreach (var wp in kv.Value) if (!discovered.Contains(wp.Item)) discovered.Add(wp.Item);
            }
            return o;
        }

        // ================================================================ finishes and extra parts on guns a character has (guns._extend)

        sealed class ExtRow { public long Parent; public uint Item, Slot; public bool Variant; }

        /// guns._ext_plan: the finishes seen in game saves missing under each owned gun (kit rows in the gun's kit slot, 1,
        /// not equipped; only where every kit under the gun is in that slot) and the extra parts missing under its default kit.
        static List<ExtRow> ExtPlan(View v, bool variants, bool mods, out int guns, List<uint> seenKits)
        {
            var by = ByParent(v.Rows);
            var owned = new SortedDictionary<uint, Row>();
            foreach (var r in v.Rows)
                if (r.List == 3 && r.ParentGuid == v.Container && r.Slot == OwnedSlot && !owned.ContainsKey(r.Item)) owned[r.Item] = r;
            var rows = new List<ExtRow>();
            var touched = new HashSet<uint>();
            foreach (var kv in owned)
            {
                uint h = kv.Key; var wr = kv.Value;
                var kids = Kids(by, wr.Guid).Where(c => c.List == 1).ToList();
                var have = new HashSet<uint>(kids.Select(c => c.Item));
                uint ks;
                uint[] fin;
                if (variants && kitSlot.TryGetValue(h, out ks) && kids.All(c => c.Slot == ks) && finishes.TryGetValue(h, out fin))
                    foreach (var k in fin)
                        if (have.Add(k)) { rows.Add(new ExtRow { Parent = wr.Guid, Item = k, Slot = ks, Variant = true }); touched.Add(h); if (seenKits != null) seenKits.Add(k); }
                uint[] em;
                if (mods && extraParts.TryGetValue(h, out em))
                {
                    var kit = kids.FirstOrDefault(c => c.Item == em[0]);
                    if (kit != null)
                    {
                        var mhave = new HashSet<uint>(Kids(by, kit.Guid).Select(c => c.Item));
                        for (int i = 1; i + 1 < em.Length; i += 2)
                            if (mhave.Add(em[i])) { rows.Add(new ExtRow { Parent = kit.Guid, Item = em[i], Slot = em[i + 1], Variant = false }); touched.Add(h); }
                    }
                }
            }
            guns = touched.Count;
            return rows;
        }

        static byte[] Extend(byte[] jsav, WeaponsEdit e, List<string> log, List<uint> seenKits)
        {
            var who = Enumerable.Range(0, 2).Where(c => e.Finishes[c] || e.Parts[c]).ToList();
            if (who.Count == 0) return jsav;
            string t = SectionText(jsav, SecInv);
            var invs = Invs(RootOf(t));
            var plans = new Dictionary<int, List<ExtRow>>();
            var views = new View[2];
            var guns = new int[2];
            var kitsOf = new Dictionary<int, List<uint>>();
            foreach (int c in who)
            {
                views[c] = Check(t, invs[c], c);
                var kits = new List<uint>();
                var rows = ExtPlan(views[c], e.Finishes[c], e.Parts[c], out guns[c], kits);
                if (rows.Count == 0) continue;
                if (views[c].Items.Count + rows.Count > ItemMax) throw Err("that would take " + Who(c) + "'s inventory past " + ItemMax + " entries; nothing written");
                MainFirst(views[c]);
                plans[c] = rows;
                kitsOf[c] = kits;
            }
            if (plans.Count == 0) return jsav;
            var laids = new Dictionary<int, Laid>();
            var eds = new List<SaveMore.Ed>();
            var gen = new ConsoleGuids(invs, InvLayout);
            foreach (var kv in plans.OrderBy(x => x.Key))          // Lucia's GUIDs first, then Jason's
            {
                var sim = new Sim(views[kv.Key], gen);
                foreach (var r in kv.Value) sim.AddMain(sim.ParentIndex(r.Parent), r.Item, r.Slot, 1, false);
                laids[kv.Key] = sim.L;
                eds.AddRange(Edits(views[kv.Key], sim.L));
            }
            var o = SaveMore.Edit(jsav, SecInv, (text, r) => { if (text != t) throw Err(Verify); return eds; });
            string nt = SectionText(o, SecInv);
            SameOutside(t, nt, new[] { plans.ContainsKey(0), plans.ContainsKey(1) });
            var ninvs = Invs(RootOf(nt));
            foreach (var kv in plans)
            {
                int c = kv.Key;
                var ov = views[c];
                var nv = Check(nt, ninvs[c], c);
                OnlyAppended(t, ov, nt, nv, false);
                Exactly(ov, nv, laids[c], new List<uint>());
                var added = Added(ov, nv);
                if (added.Count != kv.Value.Count || added.Any(r => r.List != 1)) throw Err(Verify);
                if (added.Any(r => Lg(nv.MainQty[r.Pos], Verify) != 1 || nv.MainFlag[r.Pos].Num != "false")) throw Err(Verify);
                var want = kv.Value.Select(r => r.Parent + "/" + Hex8(r.Item) + "/" + Hex8(r.Slot)).OrderBy(x => x, StringComparer.Ordinal);
                var got = added.Select(r => r.ParentGuid + "/" + Hex8(r.Item) + "/" + Hex8(r.Slot)).OrderBy(x => x, StringComparer.Ordinal);
                if (!want.SequenceEqual(got)) throw Err(Verify);
                int nf = kv.Value.Count(r => r.Variant);
                log.Add(Who(c) + ": " + nf + " finishes and " + (kv.Value.Count - nf) + " parts added under " + guns[c] + " guns");
                seenKits.AddRange(kitsOf[c]);
            }
            return o;
        }

        // ================================================================ the compendium and the 100% figure (compendium.py, checklist.py)

        // DiscoverableMemoryData, DiscoverableType, NameHashes, Flags (exact-case joaat)
        const string KDiscList = "$0x1b02caf4", KDiscType = "$0x53786a88", KDiscNames = "$0x872289a1", KDiscFlags = "$0x4b621302";

        /// The compendium's entries of each type: type -> its entry object, after checking that names and flags pair up.
        static Dictionary<long, JNode> CompEntries(string t)
        {
            var list = SaveMoney.Path(RootOf(t), SaveMore.Code, "$0xdbf71c51", KDiscList);
            if (list == null || list.Arr == null) throw Err(CompLayout);
            var o = new Dictionary<long, JNode>();
            foreach (var en in list.Arr)
            {
                if (en.Obj == null || en[KDiscNames] == null || en[KDiscFlags] == null || !IsInt(en[KDiscType])) throw Err(CompLayout);
                if (Loose(en[KDiscNames]).Count != Loose(en[KDiscFlags]).Count) throw Err(CompLayout);
                long ty = Lg(en[KDiscType], CompLayout);
                if (o.ContainsKey(ty)) throw Err(CompLayout);           // one entry per type, as every save has it
                o[ty] = en;
            }
            return o;
        }

        static HashSet<uint> CompWeapons(string t)
        {
            JNode en;
            var o = new HashSet<uint>();
            if (CompEntries(t).TryGetValue(5, out en)) foreach (var x in Loose(en[KDiscNames])) o.Add((uint)(Lg(x, CompLayout) & 0xffffffff));
            return o;
        }

        /// guns._discover: the weapons and finishes just added that the compendium lists and lacks are added to it (flag 1,
        /// in the compendium's own order), with studied.weapons, the standard-issue counter and its percentage moved by the
        /// number added; then the 100% figure is worked out again.
        static byte[] Discover(byte[] jsav, List<uint> hashes, List<string> log)
        {
            var ids = new HashSet<uint>(hashes.Where(h => !unlisted.Contains(h)));
            if (ids.Count == 0) return jsav;
            string t = SectionText(jsav, SecComp);
            var found = CompWeapons(t);
            var add = candOrder.Where(h => ids.Contains(h) && !found.Contains(h)).ToList();
            if (add.Count == 0) return jsav;
            int nWeapons = add.Count(h => cands[h][2] >= 1), nStd = add.Count(h => cands[h][2] == 2);
            var o = SaveMore.Edit(jsav, SecComp, (text, root) =>
            {
                if (text != t) throw Err(Verify);
                JNode en;
                if (!CompEntries(text).TryGetValue(5, out en)) throw Err(CompLayout);
                JNode names = en[KDiscNames], flags = en[KDiscFlags];
                if (names.Start >= flags.Start || names.Obj == null || flags.Obj == null) throw Err(CompLayout);
                return new List<SaveMore.Ed>
                {
                    TypedAppend(flags, add.Select(h => "1").ToList()),
                    TypedAppend(names, add.Select(h => SaveMore.Fmt((long)h)).ToList()),
                };
            });
            var back = CompWeapons(SectionText(o, SecComp));
            if (add.Any(h => !back.Contains(h)) || back.Count != found.Count + add.Count) throw Err(Verify);
            var st = WeaponsStats.Load(o);
            double? cw = st.Value("studied", "weapons"), cs = st.Value("studied", "0x8dc8c123");
            if (cw == null || cs == null) throw Err(CompLayout);
            st.Set("studied", "weapons", cw.Value + nWeapons);
            st.Set("studied", "0x8dc8c123", cs.Value + nStd);
            st.Set("totalprogressmade", "weaponsdiscovered", WeaponsStats.Pct32(cs.Value + nStd, 50));
            o = st.Write(o);
            log.Add("compendium weapons: " + add.Count + " added (" + nWeapons + " counted, " + nStd + " standard issue)");
            return Overall(o, log);
        }

        /// checklist.apply's 'recompute': the overall 100% figure from the lines' cached percentages, as the game works it out.
        static byte[] Overall(byte[] jsav, List<string> log)
        {
            var st = WeaponsStats.Load(jsav);
            double? old = st.Value("totalprogressmade", null);
            if (old == null) throw Err(CompLayout);
            float acc = 0f;
            for (int i = 0; i < WeaponsData.LineQual.Length; i++)
            {
                double? p = st.Value("totalprogressmade", "0x" + Hex8(WeaponsData.LineQual[i]));
                acc = (float)((double)acc + (double)(float)((double)(float)(WeaponsData.LineWeight[i] / 100.0) * (double)(float)(p ?? 0.0)));
            }
            st.Set("totalprogressmade", null, acc);
            if (!st.Changed) return jsav;
            var o = st.Write(jsav);
            log.Add("100% completion: " + WeaponsStats.F6(old.Value) + " -> " + WeaponsStats.F6(acc));
            return o;
        }

        /// featurelib.typed_append: tokens appended to a typed array object, "$data" added when it has none.
        static SaveMore.Ed TypedAppend(JNode obj, List<string> toks)
        {
            var d = obj["$data"];
            if (d == null) return new SaveMore.Ed { Start = obj.End - 1, End = obj.End - 1, Value = ",\"$data\":[" + string.Join(",", toks) + "]" };
            if (d.Arr == null) throw Err(CompLayout);
            return new SaveMore.Ed { Start = d.End - 1, End = d.End - 1, Value = (d.Arr.Count > 0 ? "," : "") + string.Join(",", toks) };
        }

        // ================================================================ the unlock lists (weaponunlocks.py)

        const string KUnlockIds = "$0xc17a88eb", KUnlockStates = "$0xd681b464";
        static readonly Regex IntTok = new Regex(@"\A-?[0-9]+\z", RegexOptions.CultureInvariant), ByteTok = new Regex(@"\A[0-9]{1,3}\z", RegexOptions.CultureInvariant);
        const int OwnedState = 15;

        sealed class UnlockAt { public uint Sec; public int N, Pos, State; }

        /// Every unlock list of the save: id -> (section, position, state), after checking each list as weaponunlocks._lists does.
        static Dictionary<uint, UnlockAt> UnlockLists(byte[] jsav)
        {
            var j = SaveMoney.Load(jsav);
            var found = new Dictionary<uint, UnlockAt>();
            try
            {
                for (int n = 0; n < j.Count; n++)
                {
                    string t = SaveMoney.Text(j, n);
                    int ci = Count(t, "\"" + KUnlockIds + "\""), cs = Count(t, "\"" + KUnlockStates + "\"");
                    if (ci == 0 && cs == 0) continue;
                    if (ci != 1 || cs != 1) throw Err(UnlockLayout);
                    uint sec = j.Ents[n][0];
                    var payload = SaveMoney.Path(RootOf(t), SaveMore.Code, "$0x" + Hex8(sec));
                    if (payload == null || payload.Obj == null) throw Err(UnlockLayout);
                    var ids = TypedOf(t, payload[KUnlockIds], "int_array");
                    var states = TypedOf(t, payload[KUnlockStates], "char_array");
                    if (ids.Count != states.Count) throw Err(UnlockLayout);
                    for (int i = 0; i < ids.Count; i++)
                    {
                        long v;
                        if (ids[i].Num == null || !IntTok.IsMatch(ids[i].Num) || !long.TryParse(ids[i].Num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)
                            || v < -0x80000000L || v > 0xffffffffL) throw Err(UnlockLayout);
                        uint u = (uint)(v & 0xffffffff);
                        if (found.ContainsKey(u) || states[i].Num == null || !ByteTok.IsMatch(states[i].Num) || int.Parse(states[i].Num, CultureInfo.InvariantCulture) > 255)
                            throw Err(UnlockLayout);
                        found[u] = new UnlockAt { Sec = sec, N = n, Pos = i, State = int.Parse(states[i].Num, CultureInfo.InvariantCulture) };
                    }
                }
            }
            catch (SaveException) { throw Err(UnlockLayout); }
            catch (Exception) { throw Err(UnlockLayout); }
            return found;
        }

        static int Count(string t, string k)
        {
            int n = 0, i = 0;
            while ((i = t.IndexOf(k, i, StringComparison.Ordinal)) >= 0) { n++; i += k.Length; }
            return n;
        }

        /// challenges._typed: a typed array object of this kind holding nothing but "$content" and "$data"; its values.
        static List<JNode> TypedOf(string t, JNode x, string content)
        {
            if (x == null || x.Obj == null || x.Obj.Keys.Any(k => k != "$content" && k != "$data") || x["$content"] == null || x["$content"].Str != content) throw Err(UnlockLayout);
            var d = x["$data"];
            if (d == null) return new List<JNode>();
            if (d.Arr == null) throw Err(UnlockLayout);
            return d.Arr;
        }

        /// weaponunlocks.owned: the weapon variants (kits that are not a gun's base kit) in Lucia's or Jason's inventory; a
        /// character whose inventory can't be read counts for nothing.
        static SortedSet<uint> OwnedVariants(byte[] jsav)
        {
            var o = new SortedSet<uint>();
            List<JNode> invs;
            string t;
            try { t = SectionText(jsav, SecInv); invs = Invs(RootOf(t)); }
            catch (Exception) { return o; }
            for (int c = 0; c < 2; c++)
            {
                View v;
                try { v = Check(t, invs[c], c); }
                catch (Exception) { continue; }
                foreach (var r in v.Rows) if (variantKits.Contains(r.Item)) o.Add(r.Item);
            }
            return o;
        }

        /// The owned variants whose state is not 15 yet (id -> where), and how many are in neither list.
        static Dictionary<uint, UnlockAt> UnlockPlan(byte[] jsav, out int owned, out int unlisted)
        {
            var have = OwnedVariants(jsav);
            owned = have.Count; unlisted = 0;
            var todo = new Dictionary<uint, UnlockAt>();
            if (have.Count == 0) return todo;
            var found = UnlockLists(jsav);
            foreach (var k in have)
            {
                UnlockAt at;
                if (!found.TryGetValue(k, out at)) { unlisted++; continue; }
                if ((at.State | OwnedState) != at.State) todo[k] = at;
            }
            return todo;
        }

        /// weaponunlocks.apply: every weapon variant a character owns gets state | 15 in the unlock lists, so the weapon
        /// locker equips it; only those state tokens change, and the result is read back.
        static byte[] FixUnlocks(byte[] jsav, List<string> log)
        {
            int owned, unl;
            var todo = UnlockPlan(jsav, out owned, out unl);
            if (todo.Count == 0) return jsav;
            var o = jsav;
            foreach (var grp in todo.GroupBy(kv => kv.Value.Sec))
            {
                uint sec = grp.Key;
                var j = SaveMoney.Load(o);
                int si = SaveMoney.Section(j, sec);
                if (grp.Any(kv => kv.Value.N != si)) throw Err(UnlockLayout);   // a hash two sections share: not as expected
                string before = SaveMoney.Text(j, si);
                JNode data = null;
                o = SaveMore.Edit(o, sec, (t, root) =>
                {
                    var payload = SaveMoney.Path(root, SaveMore.Code, "$0x" + Hex8(sec));
                    data = payload != null && payload[KUnlockStates] != null ? payload[KUnlockStates]["$data"] : null;
                    if (data == null || data.Arr == null) throw Err(Verify);
                    var ed = new List<SaveMore.Ed>();
                    foreach (var kv in grp)
                    {
                        var tok = data.Arr[kv.Value.Pos];
                        if (tok.Num != kv.Value.State.ToString(CultureInfo.InvariantCulture)) throw Err(Verify);
                        ed.Add(SaveMore.Set(tok, (kv.Value.State | OwnedState).ToString(CultureInfo.InvariantCulture)));
                    }
                    return ed;
                });
                // the section is the old one with exactly those state tokens changed
                string after = SaveMoney.Text(SaveMoney.Load(o), si);
                var sb = new StringBuilder(before);
                foreach (var kv in grp.OrderByDescending(x => x.Value.Pos))
                {
                    var tok = data.Arr[kv.Value.Pos];
                    sb.Remove(tok.Start, tok.End - tok.Start);
                    sb.Insert(tok.Start, (kv.Value.State | OwnedState).ToString(CultureInfo.InvariantCulture));
                }
                if (sb.ToString() != after) throw Err(Verify);
            }
            var back = UnlockLists(o);
            foreach (var kv in todo)
            {
                UnlockAt at;
                if (!back.TryGetValue(kv.Key, out at) || at.State != (kv.Value.State | OwnedState)) throw Err(Verify);
            }
            int o2, u2;
            if (UnlockPlan(o, out o2, out u2).Count > 0) throw Err(Verify);
            log.Add("weapon variants made equippable: " + todo.Count + " (unlock state | 15)" + (unl > 0 ? "; " + unl + " owned variants are in neither list and were left alone" : ""));
            return o;
        }

        /// weaponunlocks.after_edit: after a gun edit, the variants owned made equippable; a save whose unlock lists are not
        /// as expected keeps the gun edit as it is.
        static byte[] AfterGunEdit(byte[] jsav, List<string> log)
        {
            try { return FixUnlocks(jsav, log); }
            catch (SaveException ex)
            {
                if (ex.Message != UnlockLayout) throw;
                log.Add("weapon variants: the unlock lists are not as expected; left as they were");
                return jsav;
            }
        }

        // ================================================================ ammo (savedit.ammo / _apply_ammo, and ammo.py)

        static int AmmoIndex(uint item) { return Array.IndexOf(WeaponsData.AmmoItem, item); }
        static int MaxOf(int k) { return WeaponsData.AmmoFull[k] > 0 ? WeaponsData.AmmoFull[k] : AmmoMaxUnknown; }

        /// savedit.ammo: a character's main-list rows of an ammo item at slotid_ammo, as (row, ammo type index).
        static List<KeyValuePair<int, int>> AmmoRows(SaveMoney.Inv v)
        {
            if (v == null || v.Item.Count != v.Slot.Count || v.Item.Count != v.Qty.Count) throw Err(AmmoLayout);
            var o = new List<KeyValuePair<int, int>>();
            for (int r = 0; r < v.Item.Count; r++)
            {
                int k = AmmoIndex((uint)(Lg(v.Item[r], AmmoLayout) & 0xffffffff));
                if (k >= 0 && (uint)(Lg(v.Slot[r], AmmoLayout) & 0xffffffff) == AmmoSlot) o.Add(new KeyValuePair<int, int>(r, k));
            }
            return o;
        }

        /// The quantities asked for (AmmoSet) and the rows below a known full load (AmmoFill), changed in place; nothing is
        /// ever lowered by a fill, and a type with several rows can't be set.
        static byte[] SetAmmo(byte[] jsav, WeaponsEdit e, List<string> log)
        {
            if (!Enumerable.Range(0, 2).Any(c => e.AmmoFill[c] || (e.AmmoSet[c] != null && e.AmmoSet[c].Count > 0))) return jsav;
            var planned = new List<KeyValuePair<int, KeyValuePair<int, long>>>();
            var lines = new List<string>();
            var o = SaveMore.Edit(jsav, SecInv, (t, root) =>
            {
                JNode r2;
                var invs = SaveMoney.Inventories(t, out r2);
                var eds = new List<SaveMore.Ed>();
                for (int c = 0; c < 2; c++)
                {
                    var set = e.AmmoSet[c];
                    if (!e.AmmoFill[c] && (set == null || set.Count == 0)) continue;
                    if (c >= invs.Count || invs[c] == null) throw Err(InvLayout);
                    var v = invs[c];
                    var rows = AmmoRows(v);
                    var target = new SortedDictionary<int, long>();
                    if (e.AmmoFill[c])
                        foreach (var rk in rows)
                        {
                            int full = WeaponsData.AmmoFull[rk.Value];
                            if (full > 0 && Lg(v.Qty[rk.Key], AmmoLayout) < full) target[rk.Key] = full;
                        }
                    if (set != null)
                        foreach (var kv in set)
                        {
                            int k = Array.IndexOf(WeaponsData.AmmoType, kv.Key);
                            if (k < 0) throw Err("an ammo type the editor does not know: " + kv.Key);
                            var mine = rows.Where(x => x.Value == k).ToList();
                            if (mine.Count == 0) throw Err(Who(c) + " carries no " + WeaponsData.AmmoLabel[k] + ": get some in the game first");
                            if (mine.Count > 1) throw Err(Who(c) + " has " + mine.Count + " rows of " + WeaponsData.AmmoLabel[k] + ": not set");
                            if (kv.Value < 1 || kv.Value > MaxOf(k)) throw Err(WeaponsData.AmmoLabel[k] + ": from 1 to " + MaxOf(k));
                            target[mine[0].Key] = kv.Value;
                        }
                    foreach (var kv in target)
                    {
                        var q = v.Qty[kv.Key];
                        long old = Lg(q, AmmoLayout);
                        if (old == kv.Value) continue;
                        eds.Add(SaveMore.Set(q, SaveMore.Fmt(kv.Value)));
                        planned.Add(new KeyValuePair<int, KeyValuePair<int, long>>(c, kv));
                        lines.Add(Who(c) + " " + WeaponsData.AmmoLabel[rows.First(x => x.Key == kv.Key).Value] + ": " + old + " -> " + kv.Value);
                    }
                }
                return eds;
            });
            if (planned.Count == 0) return jsav;
            JNode r3;
            var back = SaveMoney.Inventories(SectionText(o, SecInv), out r3);
            foreach (var p in planned) if (Lg(back[p.Key].Qty[p.Value.Key], Verify) != p.Value.Value) throw Err(Verify);
            log.AddRange(lines);
            return o;
        }

        /// ammo.py's _State: a character's ordinary ammo rows (type index -> main-list row and quantity), each one row under
        /// the character's own row holding at least 1.
        static Dictionary<int, KeyValuePair<int, long>> AmmoState(View v)
        {
            var o = new Dictionary<int, KeyValuePair<int, long>>();
            foreach (var r in v.Rows)
            {
                int k = AmmoIndex(r.Item);
                if (k < 0 || WeaponsData.AmmoFull[k] == 0 || r.Slot != AmmoSlot) continue;
                if (r.List != 1 || r.ParentGuid != v.Root || o.ContainsKey(k)) throw Err(AmmoLayout);
                long q = Lg(v.MainQty[r.Pos], AmmoLayout);
                if (q < 1) throw Err(AmmoLayout);
                o[k] = new KeyValuePair<int, long>(r.Pos, q);
            }
            return o;
        }

        static View CheckAmmo(string t, JNode inv, int c)
        {
            try { return Check(t, inv, c); }
            catch (SaveException ex) { if (ex.Message == InvLayout) throw Err(AmmoLayout); throw; }
        }

        /// items._console's GUIDs: the console's high 32 bits (sp_player's: the row that is its own parent, in Lucia's or
        /// Jason's inventory), the low 32 bits counting up from the highest of that console in any inventory, skipping any
        /// GUID or parent in use.
        sealed class ConsoleGuids
        {
            ulong high, at;
            readonly HashSet<ulong> used = new HashSet<ulong>();

            public ConsoleGuids(List<JNode> invs, string bad)
            {
                long? root = null;
                foreach (var inv in invs.Take(2))
                {
                    var parents = Loose(inv[KParents]).Select(x => Lg(x, bad)).ToList();
                    foreach (var L in Lists)
                    {
                        var cols = inv[L];
                        if (cols == null) continue;
                        List<JNode> gs = Loose(cols[G]), ps = Loose(cols[P]);
                        for (int i = 0; i < Math.Min(gs.Count, ps.Count); i++)
                        {
                            long g = Lg(gs[i], bad), p = Lg(ps[i], bad);
                            if (p >= 0 && p < parents.Count && parents[(int)p] == g) { root = g; break; }
                        }
                        if (root != null) break;
                    }
                    if (root != null) break;
                }
                if (root == null) throw Err(bad);
                high = unchecked((ulong)root.Value) >> 32;
                foreach (var inv in invs)
                {
                    if (inv.Obj == null) continue;
                    foreach (var L in Lists)
                    {
                        var cols = inv[L];
                        if (cols != null) foreach (var x in Loose(cols[G])) used.Add(unchecked((ulong)Lg(x, bad)));
                    }
                    foreach (var x in Loose(inv[KParents])) used.Add(unchecked((ulong)Lg(x, bad)));
                }
                at = 0;
                foreach (var u in used) if (u >> 32 == high) at = Math.Max(at, u & 0xffffffff);
            }

            public long Next()
            {
                while (true)
                {
                    at++;
                    if (at > 0xffffffff) throw Err("no GUIDs left on this console's range; nothing written");
                    ulong u = (high << 32) | at;
                    if (used.Add(u)) return unchecked((long)u);
                }
            }
        }

        /// ammo.py: the ordinary ammo types a character lacks, added under the character's row at a full load, not equipped.
        static byte[] AddAmmo(byte[] jsav, WeaponsEdit e, List<string> log)
        {
            var want = new List<int>[2];
            for (int c = 0; c < 2; c++)
            {
                var x = e.AmmoAdd[c];
                if (x == null || x.Length == 0) continue;
                var std = Enumerable.Range(0, WeaponsData.AmmoType.Length).Where(k => WeaponsData.AmmoFull[k] > 0).ToList();
                if (AllOf(x)) { want[c] = std; continue; }
                foreach (var ty in x)
                {
                    int k = Array.IndexOf(WeaponsData.AmmoType, ty);
                    if (k < 0 || WeaponsData.AmmoFull[k] == 0) throw Err("ammo the editor can't add: " + ty);
                }
                want[c] = std.Where(k => x.Contains(WeaponsData.AmmoType[k])).ToList();
            }
            if (want.All(w => w == null || w.Count == 0)) return jsav;
            string t = SectionText(jsav, SecInv);
            var invs = Invs(RootOf(t));
            var views = new View[2];
            var adds = new List<int>[2];
            for (int c = 0; c < 2; c++)
            {
                if (want[c] == null || want[c].Count == 0) continue;
                views[c] = CheckAmmo(t, invs[c], c);
                var have = AmmoState(views[c]);
                var add = want[c].Where(k => !have.ContainsKey(k)).ToList();
                if (add.Count == 0) continue;
                if (views[c].Items.Count + add.Count > ItemMax) throw Err("that would take " + Who(c) + "'s inventory past " + ItemMax + " entries; nothing written");
                adds[c] = add;
            }
            if (adds.All(a => a == null)) return jsav;
            var guids = new ConsoleGuids(invs, AmmoLayout);
            var laids = new Laid[2];
            var eds = new List<SaveMore.Ed>();
            for (int c = 0; c < 2; c++)                             // Lucia's GUIDs first, then Jason's
            {
                if (adds[c] == null) continue;
                var v = views[c];
                var laid = new Laid();
                var gs = adds[c].Select(k => guids.Next()).ToList();
                int ridx = v.Parents.IndexOf(v.Root);
                if (ridx < 0) { ridx = v.Parents.Count; laid.NewParents.Add(SaveMore.Fmt(v.Root)); }
                int row = v.Count[1];
                for (int i = 0; i < adds[c].Count; i++)
                {
                    int k = adds[c][i];
                    laid.Add(1, G, SaveMore.Fmt(gs[i])); laid.Add(1, P, SaveMore.Fmt((long)ridx)); laid.Add(1, I, SaveMore.Fmt((long)WeaponsData.AmmoItem[k]));
                    laid.Add(1, S, SaveMore.Fmt((long)AmmoSlot)); laid.Add(1, Q, SaveMore.Fmt((long)WeaponsData.AmmoFull[k])); laid.Add(1, F, "false");
                    laid.NewItems.Add(SaveMore.Fmt(((long)(row + i) << 4) | 1));
                    laid.Rows++;
                }
                laids[c] = laid;
                eds.AddRange(Edits(v, laid));
            }
            var o = SaveMore.Edit(jsav, SecInv, (text, r) => { if (text != t) throw Err(Verify); return eds; });
            string nt = SectionText(o, SecInv);
            SameOutside(t, nt, new[] { adds[0] != null, adds[1] != null });
            var ninvs = Invs(RootOf(nt));
            for (int c = 0; c < 2; c++)
            {
                if (adds[c] == null) continue;
                var nv = CheckAmmo(nt, ninvs[c], c);
                OnlyAppended(t, views[c], nt, nv, false);
                Exactly(views[c], nv, laids[c], new List<uint>());
                var after = AmmoState(nv);
                foreach (var k in adds[c])
                {
                    KeyValuePair<int, long> a;
                    if (!after.TryGetValue(k, out a) || a.Value != WeaponsData.AmmoFull[k]) throw Err(Verify);
                }
                log.Add(Who(c) + ": ammo added at a full load: " + string.Join(", ", adds[c].Select(k => WeaponsData.AmmoLabel[k] + " " + WeaponsData.AmmoFull[k])));
            }
            return o;
        }

        // ================================================================ read and apply

        static string Msg(Exception ex) { return ex is SaveException ? ex.Message : "not readable (" + ex.GetType().Name + ")"; }

        static WeaponsGun Entry(Plan p, View v, string group, HashSet<uint> found)
        {
            return new WeaponsGun
            {
                Id = Hex8(p.Item), Name = p.Name, Label = p.Label, Kind = p.Kind ?? "", Group = group, State = StateOf(p, v), Rows = p.Rows,
                Parts = p.Parts, Thrown = p.Thrown, ThrownAmount = p.Thrown ? p.AmmoAmount : 0,
                Discovered = found == null ? -1 : found.Contains(p.Item) ? 1 : 0,
            };
        }

        /// What the options show; never throws (a part that can't be read leaves its fields at -1 / null and says why).
        public static WeaponsState Read(byte[] jsav)
        {
            var s = new WeaponsState();
            try { LoadData(); }
            catch (Exception ex) { s.Problem[0] = s.Problem[1] = s.AmmoProblem[0] = s.AmmoProblem[1] = s.UnlockProblem = Msg(ex); return s; }
            string t = null;
            List<JNode> invs = null;
            string bad = null;
            try { t = SectionText(jsav, SecInv); invs = Invs(RootOf(t)); }
            catch (Exception ex) { bad = Msg(ex); }
            HashSet<uint> found = null;
            try { found = CompWeapons(SectionText(jsav, SecComp)); } catch (Exception) { }
            var views = new View[2];
            for (int c = 0; c < 2; c++)
            {
                if (invs == null) { s.Problem[c] = s.AmmoProblem[c] = bad; continue; }
                try { views[c] = Check(t, invs[c], c); }
                catch (Exception ex) { s.Problem[c] = Msg(ex); }
            }
            for (int c = 0; c < 2; c++)
            {
                var v = views[c];
                try
                {
                    foreach (var x in WeaponsData.NotOffered[c])
                    {
                        var f = x.Split('|');
                        s.NotOffered[c].Add(new WeaponsGun { Id = f[2], Label = f[0], Kind = f[1], Group = "not_offered", State = "", Discovered = -1 });
                    }
                    if (v == null) continue;
                    s.Items[c] = v.Items.Count;
                    s.ItemsFree[c] = Math.Max(0, ItemMax - v.Items.Count);
                    int g;
                    var ext = ExtPlan(v, true, true, out g, null);
                    s.Finishes[c] = ext.Count(x => x.Variant);
                    s.Parts[c] = ext.Count(x => !x.Variant);
                    foreach (var spec in WeaponsData.Verified[c]) s.Guns[c].Add(Entry(RecipePlan(spec, "verified"), v, "verified", found));
                    foreach (var spec in WeaponsData.Experimental[c]) s.Guns[c].Add(Entry(RecipePlan(spec, "experimental"), v, "experimental", found));
                    if (views[1 - c] != null)
                    {
                        var src = CopySources(views[1 - c]);
                        foreach (var p in src.Values.Where(p => StateOf(p, v) == "can_add").OrderBy(p => p.Label.ToLowerInvariant(), StringComparer.Ordinal).ThenBy(p => Hex8(p.Item), StringComparer.Ordinal))
                            s.Guns[c].Add(Entry(p, v, "copy", found));
                    }
                }
                catch (Exception ex) { s.Problem[c] = Msg(ex); }
            }
            for (int c = 0; c < 2; c++)
            {
                try
                {
                    JNode r;
                    var inv = SaveMoney.Inventories(t, out r);
                    if (c >= inv.Count || inv[c] == null) continue;
                    var rows = AmmoRows(inv[c]);
                    Dictionary<int, KeyValuePair<int, long>> st = null;
                    if (views[c] != null)
                    {
                        try { st = AmmoState(views[c]); } catch (Exception ex) { s.AmmoProblem[c] = Msg(ex); }
                    }
                    else if (s.AmmoProblem[c] == null) s.AmmoProblem[c] = s.Problem[c] == InvLayout ? AmmoLayout : s.Problem[c];
                    for (int k = 0; k < WeaponsData.AmmoType.Length; k++)
                    {
                        var mine = rows.Where(x => x.Value == k).ToList();
                        bool std = WeaponsData.AmmoFull[k] > 0;
                        if (mine.Count == 0 && !std) continue;
                        s.Ammo[c].Add(new WeaponsAmmo
                        {
                            Type = WeaponsData.AmmoType[k], Label = WeaponsData.AmmoLabel[k], Rows = mine.Count,
                            Qty = mine.Count == 0 ? -1 : mine.Sum(x => Lg(inv[c].Qty[x.Key], AmmoLayout)),
                            Full = WeaponsData.AmmoFull[k], Max = MaxOf(k), Standard = std,
                            CanAdd = std && mine.Count == 0 && st != null && !st.ContainsKey(k),
                        });
                    }
                }
                catch (Exception ex) { s.Ammo[c].Clear(); if (s.AmmoProblem[c] == null) s.AmmoProblem[c] = Msg(ex); }
            }
            try
            {
                int owned, unl;
                var todo = UnlockPlan(jsav, out owned, out unl);
                s.VariantsOwned = owned; s.VariantsLocked = todo.Count; s.VariantsUnlisted = unl;
            }
            catch (Exception ex)
            {
                s.UnlockProblem = Msg(ex);
                try { s.VariantsOwned = OwnedVariants(jsav).Count; } catch (Exception) { }
            }
            return s;
        }

        /// The save with the changes asked for, in Save Garage's order: ammo quantities, guns (then their finishes and parts,
        /// the compendium and the 100% figure, and the unlock state of every variant owned), the variants on their own, and
        /// the missing ammo. Each step is read back; anything not as expected is refused with nothing written.
        public static byte[] Apply(byte[] jsav, WeaponsEdit e, List<string> log)
        {
            if (e == null) return jsav;
            if (new object[] { e.AmmoSet, e.AmmoFill, e.AmmoAdd, e.Guns, e.GunsExperimental, e.GunsCopy, e.Finishes, e.Parts }.Any(x => x == null || ((Array)x).Length != 2))
                throw Err("a weapons choice the editor does not know");
            if (!e.Any) return jsav;
            LoadData();
            var o = SetAmmo(jsav, e, log);
            var before = o;
            var touched = new List<uint>();
            o = AddGuns(o, e, log, touched);
            o = Extend(o, e, log, touched);
            o = Discover(o, touched, log);
            if (o != before) o = AfterGunEdit(o, log);
            if (e.FixVariants) o = FixUnlocks(o, log);
            o = AddAmmo(o, e, log);
            return o;
        }
    }

    /// The stats section as featurelib.Stats and savedit._apply_stats handle it: rows found by (base, qualifier, owner)
    /// names, changes queued and written in place (floats as float32 "%.6f", ints and bools as the game writes them), the
    /// game-wide total (owner 0) kept equal to Lucia + Jason where it was before, the money mirrors never touched, and
    /// every written row read back. Used by SaveWeapons and SaveGrowth.
    internal sealed class WeaponsStats
    {
        const uint SecStat = 0x0635cbd9;
        static readonly Dictionary<string, string> GroupTypes = new Dictionary<string, string>
        {
            { "$0x085ee24c", "int32" }, { "$0x0d49085d", "float" }, { "$0x77096582", "bool" }, { "$0x21b27639", "bool" },
            { "$0x456ae73c", "u8" }, { "$0xa17a2c2b", "int16" }, { "$0x40ee3695", "u32" }, { "$0x97232209", "int64" }, { "$0x35e4daa8", "int64" },
        };
        const string KBase = "$0x92f37a48", KQual = "$0x4d20ff5b", KOwner = "$0x46be9d78", KVal = "$0x450ce2f0",
                     TBase = "$0x50983a95", TQual = "$0x592f1d24", TOwner = "$0xe93457ea", MoneyGroup = "$0x97232209";
        const string Layout = "the stats are not laid out as the editor expects; nothing written";

        internal sealed class Grp { public string Key, Type; public List<JNode> Base, Qual, Owner, Val; public List<long> B, Qi, O; }

        string text;
        List<uint> A, Q, O;
        readonly List<Grp> groups = new List<Grp>();
        readonly Dictionary<string, KeyValuePair<Grp, int>> where = new Dictionary<string, KeyValuePair<Grp, int>>();
        readonly Dictionary<string, KeyValuePair<KeyValuePair<Grp, int>, double>> changes = new Dictionary<string, KeyValuePair<KeyValuePair<Grp, int>, double>>();

        internal static WeaponsStats Load(byte[] jsav)
        {
            var j = SaveMoney.Load(jsav);
            return new WeaponsStats(SaveMoney.Text(j, SaveMoney.Section(j, SecStat)));
        }

        WeaponsStats(string t)
        {
            text = t;
            int p = 0;
            var st = SaveMoney.Path(JNode.Parse(t, ref p), SaveMore.Code, "$0x0635cbd9");
            if (st == null || st.Obj == null) throw new SaveException(Layout);
            Func<string, List<uint>> table = k => st[k] != null ? st[k].Items().Select(x => (uint)(L(x) & 0xffffffff)).ToList() : new List<uint>();
            A = table(TBase); Q = table(TQual); O = table(TOwner);
            foreach (var kv in GroupTypes)
            {
                var v = st[kv.Key];
                if (v == null || v.Obj == null) continue;
                Func<string, List<JNode>> col = k => v[k] != null ? v[k].Items() : new List<JNode>();
                var g = new Grp { Key = kv.Key, Type = kv.Value, Base = col(KBase), Qual = col(KQual), Owner = col(KOwner), Val = col(KVal) };
                int n = g.Val.Count;
                if (g.Base.Count != n || g.Qual.Count != n || g.Owner.Count != n) throw new SaveException(Layout);
                g.B = g.Base.Select(L).ToList(); g.Qi = g.Qual.Select(L).ToList(); g.O = g.Owner.Select(L).ToList();
                groups.Add(g);
                for (int r = 0; r < n; r++)
                {
                    if (g.B[r] < 0 || g.B[r] >= A.Count || g.Qi[r] < 0 || g.Qi[r] >= Q.Count || g.O[r] < 0 || g.O[r] >= O.Count) throw new SaveException(Layout);
                    where[K(A[(int)g.B[r]], Q[(int)g.Qi[r]], O[(int)g.O[r]])] = new KeyValuePair<Grp, int>(g, r);   // the last one, as a dict keeps it
                }
            }
        }

        static long L(JNode n)
        {
            long v;
            if (!SaveMore.IsInt(n) || !long.TryParse(n.Num, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw new SaveException(Layout);
            return v;
        }

        static string K(uint b, uint q, uint o) { return b.ToString("x8") + "/" + q.ToString("x8") + "/" + o.ToString("x8"); }
        static string K(Grp g, int r) { return g.Key + "#" + r.ToString(CultureInfo.InvariantCulture); }

        /// A name (joaat; the game's stat names are lower case), "0x..." for a hash, or null / "" for none (0).
        internal static uint H(string x)
        {
            if (string.IsNullOrEmpty(x)) return 0;
            if (x.StartsWith("0x")) return uint.Parse(x.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return SaveCodec.Joaat(x);
        }

        bool Find(string b, string q, string o, out Grp g, out int r)
        {
            KeyValuePair<Grp, int> at;
            if (where.TryGetValue(K(H(b), H(q), H(o ?? "story000")), out at)) { g = at.Key; r = at.Value; return true; }
            g = null; r = -1; return false;
        }

        static double Parse(string type, JNode n)
        {
            if (n == null || n.Num == null) throw new SaveException(Layout);
            if (type == "bool")
            {
                if (n.Num == "true") return 1;
                if (n.Num == "false") return 0;
                throw new SaveException(Layout);
            }
            if (type != "float" && !SaveMore.IsInt(n)) throw new SaveException(Layout);
            return double.Parse(n.Num, CultureInfo.InvariantCulture);
        }

        internal static bool Same(string type, double a, double b)
        {
            if (type == "bool") return (a != 0) == (b != 0);
            if (type == "float") return Math.Abs(a - b) <= Math.Max(1e-6, Math.Abs(b) * 1e-6);
            return (long)a == (long)b;
        }

        /// The row's value (a queued change included), or null when the save has no such row.
        internal double? Value(string b, string q, string o = null)
        {
            Grp g; int r;
            if (!Find(b, q, o, out g, out r)) return null;
            KeyValuePair<KeyValuePair<Grp, int>, double> c;
            return changes.TryGetValue(K(g, r), out c) ? c.Value : Parse(g.Type, g.Val[r]);
        }

        /// The row's group type (int32, float, bool, ...), or null when the save has no such row.
        internal string TypeOf(string b, string q, string o = null)
        {
            Grp g; int r;
            return Find(b, q, o, out g, out r) ? g.Type : null;
        }

        /// Whether the row's value is written as a whole number in an int group (Python's type(x) is int).
        internal bool IsIntRow(string b, string q, string o = null)
        {
            Grp g; int r;
            return Find(b, q, o, out g, out r) && g.Type != "float" && g.Type != "bool" && SaveMore.IsInt(g.Val[r]);
        }

        /// Queue a change; false when the save has no such row (featurelib.Stats.set).
        internal bool Set(string b, string q, double v, string o = null)
        {
            Grp g; int r;
            if (!Find(b, q, o, out g, out r)) return false;
            if (g.Type == "float") v = (float)v;
            if (Same(g.Type, Parse(g.Type, g.Val[r]), v)) { changes.Remove(K(g, r)); return true; }
            changes[K(g, r)] = new KeyValuePair<KeyValuePair<Grp, int>, double>(new KeyValuePair<Grp, int>(g, r), v);
            return true;
        }

        internal bool Changed { get { return changes.Count > 0; } }

        static void Coerce(string type, double v)
        {
            if (type == "bool") { if (v != 0 && v != 1) throw new SaveException("a stat out of range; nothing written"); return; }
            double hi;
            switch (type)
            {
                case "int32": hi = int.MaxValue; break;
                case "u32": hi = uint.MaxValue; break;
                case "int64": hi = long.MaxValue; break;
                case "int16": hi = short.MaxValue; break;
                case "u8": hi = 127; break;
                default: hi = 1e12; break;
            }
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0 || v > hi || (type != "float" && v != Math.Floor(v))) throw new SaveException("a stat out of range; nothing written");
        }

        static string Fmt(string type, double v)
        {
            if (type == "bool") return v != 0 ? "true" : "false";
            if (type == "float") return F6(v);
            return ((long)v).ToString(CultureInfo.InvariantCulture);
        }

        /// The money stats money.py keeps in step (money_bases and stash_base): never written here.
        List<long> MoneyBases()
        {
            var o = new List<long>();
            var names = new[] { "moneyownednowpocket", "moneyownednowbank", "moneyownednow", "moneyownednowsavings", "moneyownednowstash" };
            var usual = new[] { 265, 262, 274, 275, 266 };
            for (int i = 0; i < names.Length; i++)
            {
                int at = A.IndexOf(SaveCodec.Joaat(names[i]));
                if (at >= 0) o.Add(at); else if (usual[i] >= A.Count) o.Add(usual[i]);
            }
            return o;
        }

        /// Write the queued changes (with the owner-0 totals that follow) and read them back.
        internal byte[] Write(byte[] jsav)
        {
            if (changes.Count == 0) return jsav;
            var final = new Dictionary<string, KeyValuePair<KeyValuePair<Grp, int>, double>>();
            var explicitTotal = new HashSet<string>();
            var prot = MoneyBases();
            foreach (var kv in changes)
            {
                Grp g = kv.Value.Key.Key; int r = kv.Value.Key.Value;
                if (g.Key == MoneyGroup && prot.Contains(g.B[r])) throw new SaveException("a money stat would change; nothing written");
                if (A[(int)g.B[r]] == SaveCodec.Joaat("lifetimemoneyearned")) throw new SaveException("a money stat would change; nothing written");
                Coerce(g.Type, kv.Value.Value);
                final[kv.Key] = kv.Value;
                if (g.O[r] == 0) explicitTotal.Add(kv.Key);
            }
            foreach (var c in final.Values.ToList())
            {
                Grp g = c.Key.Key; int row = c.Key.Value;
                if (g.Type == "bool" || (g.O[row] != 1 && g.O[row] != 2)) continue;
                int r0 = -1, r1 = -1, r2 = -1;
                for (int r = 0; r < g.Val.Count; r++)                 // the last row of each owner, as savedit's dict keeps it
                {
                    if (g.B[r] != g.B[row] || g.Qi[r] != g.Qi[row]) continue;
                    if (g.O[r] == 0) r0 = r; else if (g.O[r] == 1) r1 = r; else if (g.O[r] == 2) r2 = r;
                }
                if (r0 < 0 || r1 < 0 || r2 < 0 || explicitTotal.Contains(K(g, r0))) continue;
                double v0 = Parse(g.Type, g.Val[r0]), v1 = Parse(g.Type, g.Val[r1]), v2 = Parse(g.Type, g.Val[r2]);
                if (!Same(g.Type, v0, v1 + v2)) continue;
                KeyValuePair<KeyValuePair<Grp, int>, double> c1, c2;
                double total = (final.TryGetValue(K(g, r1), out c1) ? c1.Value : v1) + (final.TryGetValue(K(g, r2), out c2) ? c2.Value : v2);
                Coerce(g.Type, total);
                if (!Same(g.Type, total, v0)) final[K(g, r0)] = new KeyValuePair<KeyValuePair<Grp, int>, double>(new KeyValuePair<Grp, int>(g, r0), total);
            }
            string expect = text;
            var o = SaveMore.Edit(jsav, SecStat, (t, root) =>
            {
                if (t != expect) throw new SaveException("the stats changed under the editor; nothing written");
                return final.Values.Select(c => SaveMore.Set(c.Key.Key.Val[c.Key.Value], Fmt(c.Key.Key.Type, c.Value))).ToList();
            });
            var back = Load(o);
            foreach (var c in final.Values)
            {
                var g = back.groups.FirstOrDefault(x => x.Key == c.Key.Key.Key);
                int r = c.Key.Value;
                if (g == null || r >= g.Val.Count || !Same(g.Type, Parse(g.Type, g.Val[r]), c.Value) || Fmt(g.Type, c.Value) != g.Val[r].Num)
                    throw new SaveException("a stat did not read back as written; nothing written");
            }
            return o;
        }

        /// float32(min(count, total) / total) * 100 in float32 (featurelib.pct32).
        internal static double Pct32(double count, double total)
        {
            if (total == 0) return 0;
            float a = (float)(Math.Min(count, total) / total);
            return (float)((double)a * 100.0);
        }

        /// A float as the stats hold it: float32, printed "%.6f" with exact rounding (half to even).
        internal static string F6(double d)
        {
            double v = (float)d;
            bool neg = v < 0;
            if (neg) v = -v;
            long bits = BitConverter.DoubleToInt64Bits(v);
            int ex = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (ex == 0 && man == 0) return (neg ? "-" : "") + "0.000000";
            if (ex == 0) ex = 1; else man |= 1L << 52;
            int e2 = ex - 1075;
            while ((man & 1) == 0) { man >>= 1; e2++; }
            long n = man * 1000000L, q;
            if (e2 >= 0) q = n << e2;
            else
            {
                int k = -e2;
                if (k > 62) q = 0;
                else
                {
                    q = n >> k;
                    long r = n - (q << k), half = 1L << (k - 1);
                    if (r > half || (r == half && (q & 1) == 1)) q++;
                }
            }
            return (neg ? "-" : "") + (q / 1000000).ToString(CultureInfo.InvariantCulture) + "." + (q % 1000000).ToString("D6", CultureInfo.InvariantCulture);
        }
    }

    /// Save Garage's gun, ammo and compendium tables, GENERATED from engine/gundata.py, gunvariants.py, itemcatalog.py,
    /// compendium.py, checklist.py, savedit.py, itemnames.py, statnames.py and gamelabels.py (GPL-3.0 with the additional
    /// terms in its NOTICE), read as data only; do not edit by hand. Hashes are 32-bit joaat values written in hex.
    static class WeaponsData
    {
        /// Every gun recipe (gundata.RECIPES, EXPERIMENTAL_RECIPES and gunvariants.RECIPES, the later winning):
        /// spec|kit|kit slot|part,slot;...(in the order the rows are written)|thrown ammo item|thrown amount|label|kind.
        internal static readonly string[] Recipes =
        {
            "weaponspec_autorifle_assault_default|74890579|055baf0c|145b6bbb,e235ac22;30e2574a,5630957f;68f95d4f,39adfa62;847c8e67,b007e560;9ea65f52,ca0e029f;a3c8248d,2015fc8a;a6845d23,86e3a25b;aaed2f06,fa402287;d34cb9ca,a06e8236;e4f12915,b422cfec||0|Kozlov KZ-59|Assault rifle",
            "weaponspec_autorifle_assault_short|7b0b69c1|20cbedc5|30e2574a,5630957f;3a32a110,75755b8b;847c8e67,b007e560;9ea65f52,ca0e029f;a3c8248d,910d7bb4;cdba5e7a,d9d57ad7;d34cb9ca,a06e8236;e4f12915,b422cfec;f4bac2a0,972acd59;fda206a2,a0ff9c8c||0|Kozlov Hind|Assault rifle (short)",
            "weaponspec_autorifle_battle_default|6b9f99fb|ce7b3dbb|02b6274c,9592a4ef;3ada1b5b,866a777a;472885b2,d7e3f96b;805f48bb,3a1c76f6;b06bfba8,57cad568;befba407,101fe2be;c9d3ce77,4469d777;e491431a,c61bf458;e9fa5ac4,399d4bf8;ea7a6369,04e63784;fb5ee0d6,8f2bfa46||0|AdB FRA|Battle rifle",
            "weaponspec_autorifle_bullpup_default|1cdb2cbb|a4dbd8ca|||0|Bullpup rifle|",
            "weaponspec_autorifle_carbine_default|ca5732be|57d30765|03aafbf3,eefa72f4;1a00c241,11450f3a;276d19eb,d63df56e;2b2bf784,dfc84584;39c3a142,8b1087b1;456f700d,a6768e58;87b76fad,0b2c9ad2;9ba8a4f5,9d37d1a6;bffa971c,19164e97;d4afb193,15cebad3||0|Duke 556|Carbine rifle",
            "weaponspec_autorifle_special_default|5c7b1989|28c55020|33bc7b8f,92858074;4a0639b1,f7e63d5e;6a573ddb,ff1a8f7c;8fcac482,ce55c9b8;98ae8990,07ef6cf5;9b083a9c,bd53ed9a;a6a4624e,98a9842b;cfcd58d8,eff157ab;e7be1115,fc830a40;ea18e520,eb26e538||0|Vom Feuer VF-G1|Special rifle",
            "weaponspec_heavy_combatmg_default|25a22ed2|1783a519|088f0988,b0766b76;25e097c5,75c60257;4a54c2bb,893952cc;71014384,2b1966cd;7bfd7eb5,5a2d7964;8f931b3a,ade234a7;9902b80a,dfbc64db;cbe5b845,9bfb7d4e;d24b3aa5,5bf461bd;ed3600d8,283b4464||0|AdB M350|Combat MG",
            "weaponspec_heavy_gpmg_default|9c1bf672|44fdad6b|||0|Goodwin LMG 6|GPMG",
            "weaponspec_launched_compactgl_default|28dbdbe2|6db9c4ee|022b6ee0,69ce2add;6352131d,5e8e4dcf;9a68249d,499d1b91;ca8e5634,a52b7c33||0|Compactgl launcher|",
            "weaponspec_launched_speargun_default|||||0|Speargun launcher|",
            "weaponspec_melee_bat_default|||||0|BASEBALL BAT|",
            "weaponspec_melee_bat_metal|65761b58|733bbff2|||0|Aluminum Bat|",
            "weaponspec_melee_baton_default|85e61d93|0713fd51|||0|Baton|",
            "weaponspec_melee_knife_default|c3885855|71213e59|||0|Hunting Knife|",
            "weaponspec_melee_knife_diver|fc8cdca8|c42b23af|||0|Diving Knife|",
            "weaponspec_melee_knife_edc|fa4d6775|07258db8|||0|EDC Knife|",
            "weaponspec_melee_knife_fixed|d14de608|4e4e82c8|||0|Bushcraft Knife|",
            "weaponspec_melee_knuckle_default|||||0|Knuckle|",
            "weaponspec_melee_machete_default|||||0|Machete|",
            "weaponspec_melee_spade_01a|||||0|Spade|",
            "weaponspec_melee_spade_02a|||||0|Spade (02a)|",
            "weaponspec_pistol_civilian_default|b4728725|f9c2df2e|007cc8a4,c771068f;2367dc88,d2f8cc54;2d2be48e,9649f2df;36d1dba0,67aa8e9c;6a89a4d9,e4698365;a73204b2,d2d947ae;fa32dec2,8a374cc4||0|Scorpio Nipper .38|Civilian pistol",
            "weaponspec_pistol_fiftycal_default|f953c2db|e21f83c8|138eece5,fe360a25;29967947,9bf158ba;2c987931,59beeb31;38326df1,2cbbead1;53aee98b,90c49724;896cea4d,c2ce5bcb;9fada6fd,09195d59;fdd6db0f,098627d6||0|Fairview Kalinga .50|",
            "weaponspec_pistol_military_burst|ab657cd9|8dd79903|||0|Military pistol (burst)|",
            "weaponspec_pistol_military_default|c4eef685|8fc3c407|2ae4a682,add6759e;3c7fcab1,155872eb;505e4b62,741525ab;629f205a,fcd39fe0;67d95084,747eb7eb;8e5fdf83,d819b52f;ee48726a,e5120b4e||0|Girardi ES9|Military pistol",
            "weaponspec_pistol_polymer_default|8926a49b|be0ca251|1f1e807f,b580ddab;2c5f7133,ac2fa8cb;3bff743d,a22589b9;5ff0d82f,0a8f7d14;82896332,d1a2baf4;fd17e8ea,cfe1986b||0|Klose K17|Polymer pistol",
            "weaponspec_pistol_service_default|3ca840bd|5ea59a44|08ac41c7,c5b5bc6f;49eea88b,a0372eec;5bee4058,907f4f9e;9b92b564,2c3af0a6;a500eb8e,c2ecd281;c08d9253,9f76b69d;f1eef8f5,f14eb819||0|Duke 1922|Service pistol",
            "weaponspec_pistol_tactical_default|b20f551e|8f9ed57c|1f865c42,73104416;4b27e3b3,835411ac;54b980cf,567ab941;9c0b07ad,908964cb;aefa0506,7337715e;ba33c783,4a23a3b0||0|Schlamm DRX|Tactical pistol",
            "weaponspec_revolver_civilian_default|7ddb40fe|27608c92|33369e6d,68ce64da;6488ccea,5c1e8587;7345a6a8,2be9c133;98063d05,e95ff760;dbef5706,b54315c0||0|Hawk & Little .38|Civilian revolver",
            "weaponspec_revolver_compact_default|a286d3ba|a87ea342|58b67d62,d0a57453;64a178f1,11ff9864;6ff713cd,a77d22e8;b299b8b0,d243d714;e32c96e1,a1471386||0|Wortham WCR1|Compact revolver",
            "weaponspec_revolver_heavy_default|cfe4614a|2522b031|||0|Heavy revolver|",
            "weaponspec_revolver_long_default|0c7ed785|ccda8282|0b9eb95c,50a2b0dd;37d996e1,a9c24858;3db9c836,547c6158;3f69a34e,f7fbd35c;481d1e00,5192b405;f40c4569,ce4eccf2||0|Hawk & Little Morgan|Long revolver",
            "weaponspec_revolver_magnum_default|bcd9891e|31f89f84|2337edd4,9b4ac63a;3d1f543f,d59b93a7;6761281d,0fe78176;6f9bd0bc,42ff17f1;db385b42,ac694091||0|Duke Mustang .357|Magnum revolver",
            "weaponspec_shotgun_assault_default|a634a68b|6d6a06cf|||0|Assault shotgun|",
            "weaponspec_shotgun_auto_default|79e5735b|55c29e75|||0|Auto shotgun|",
            "weaponspec_shotgun_combat_default|4bca61cf|2026ebbb|3256321f,e70cc3bc;4c8209b3,3e61bddb;4f9d0373,0478ddf5;8db69623,e57b42c9;b82af9a0,a58ed36f;be1ce184,f1a766e4;bf435c48,c5b7b773;d964e748,e5cac313;ee5bb9ff,95ce4cb2||0|Girardi Super400|Combat shotgun",
            "weaponspec_shotgun_double_default|20e33e89|9f690bd6|00c691a4,7d657720;3b9e8aee,a8cef847;78a77df0,0c0567ae;939011a3,904b2244;c2986655,c129d692||0|Mason & Keen Longshot|Double shotgun",
            "weaponspec_shotgun_double_short|6264c1df|ab6e01bd|00c691a4,7d657720;47ea7db1,2c67cef6;c2986655,c129d692;d0095c5c,962c3979||0|Mason & Keen Shortstraw|Double shotgun (short)",
            "weaponspec_shotgun_pumpaction_default|5e3316e5|8840974a|07ca98b8,13b596cf;5cb1da92,c80b4e88;c0c11257,7bed779f;c470ae9d,c52da6a6;d1f4b261,f54b0e11;f379b22a,c87fccde;f91500eb,54f84ee0;fb6607a7,dae7139a;fc8e4daf,dc56f5a2||0|Fortune & Son Moreland 850|Pump-action shotgun",
            "weaponspec_shotgun_pumpaction_short|33a00291|04603bfb|07ca98b8,78e73dd0;5cb1da92,c80b4e88;9102221d,30472525;c0c11257,7bed779f;d1f4b261,f54b0e11;dc6f5e9a,181ea60f;f379b22a,c87fccde;f91500eb,54f84ee0;fc8e4daf,dc56f5a2||0|Fortune & Son Gorse 425|Pump-action shotgun (short)",
            "weaponspec_shotgun_sbs_default|e05085ec|f21bd861|45d2dda5,f9b1712a;5c4171d6,807817cd;69e99ebb,bc3a3488;9adac390,a942a8e4;fd7f40e7,6ccf0699||0|Shrewsbury Drifter|Short-barrel shotgun",
            "weaponspec_shotgun_sbs_short|d9140c1b|b0516924|5c4171d6,807817cd;e45a9c68,fd961ec4;f3a33959,79440892;fd7f40e7,4149810c||0|Shrewsbury Hobo|Short-barrel shotgun",
            "weaponspec_shotgun_semiauto_default|afc4ab95|8272885d|133f2640,08666f6b;253e19b9,5a55e8e9;40059eff,c5e7243d;9a6a41bf,7d6dc864;af353fb4,c745b43a;b139ca1c,456c2f82;b7b07b91,5155be97;ddc9a6ab,622b3526;faab9e05,700de90d||0|Girardi AZ1200|Semiauto shotgun",
            "weaponspec_shotgun_semiauto_short|14d0f57d|36f489ad|133f2640,08666f6b;22a082d6,760574e6;253e19b9,5a55e8e9;40059eff,c5e7243d;8550178b,8fec1282;96728c19,20e28791;af353fb4,c745b43a;b139ca1c,456c2f82;b7b07b91,5155be97||0|Girardi Verro|Semiauto shotgun (short)",
            "weaponspec_smg_combatpdw_default|22b49bd0|da649db4|3cff68a3,0a2fbfbf;4ccbd616,b51271a3;522c1f88,62d1d25b;644e96cb,55f8e085;714b5153,361267d8;e5283e1e,3f4a106c;e961e031,94972206;f70beed4,42d8c40d||0|Schlamm DW-9|Combat PDW SMG",
            "weaponspec_smg_compact_default|7cbc35a1|a67d2c84|2457d75e,94371c67;4e2d2c4c,7916d777;4e61a277,04f5e469;899b9e02,8e2a190e;b1907884,019d465d;bbd88cdb,0bd4da2f;c29f75cd,3b353f5e;d8153d4c,b2e1e28f;fa3c2134,9ed73a92||0|Vom Feuer VF5|Compact SMG",
            "weaponspec_smg_compact_short|7d2c4648|b548f796|d8153d4c,b2e1e28f;c29f75cd,3b353f5e;fa3c2134,9ed73a92;4e61a277,04f5e469;bbd88cdb,0bd4da2f;899b9e02,8e2a190e||0|Vom Feuer VF5C|Compact SMG (short)",
            "weaponspec_smg_heavy_default|e3124708|7fd4b26a|242be9f9,30cf1788;2675cbce,5c9c0f40;36d3fbc8,ac1dba19;391e558f,2addcb32;8b1fc4ec,69b0600c;b4331dce,7f55cbdf;b6f760c8,5ce0481a;e7c6e159,017ab80b;fa88db8a,369f6322||0|BZI Vatra|Heavy SMG",
            "weaponspec_smg_machine_default|37997652|9aaba63a|337a2262,ba02e018;489b0de0,838cabce;49162828,aef16385;4b1e4104,93ee22b5;b3d32870,aa706eb4;f88a2d13,397d4a02||0|Zhang Wu Type 9|Machine SMG",
            "weaponspec_smg_micro_default|d01bfe8c|fe5d2084|06cacffe,6ba562d4;12706346,6a73547b;136b939b,453e6ecd;1878be48,f3be9dab;9b4bd939,bdd96fbd;cd059395,867cce97;f03f917d,9bae6e9d||0|Wortham W-10|Micro SMG",
            "weaponspec_smg_tactical_default|75c8891d|7ac9b65d|297672f9,bca99c60;442d530e,19b16714;545a541e,38d5cdef;94d17b46,75f4e212;998f165b,943031fa;b37607a3,01d7e02b;f8463d1c,d753f217||0|Deever Tech DSG|Tactical SMG",
            "weaponspec_sniper_country_default|d7979509|6a05d6bc|3968c3fa,5c17da18;47e8b229,1fad91bb;6a28ed32,1fbdd9e9;c7bf6a77,b495b78c;c9a22553,1360b058;eac8528e,7dc15439||0|Fortune & Son Laird 350|Country sniper rifle",
            "weaponspec_sniper_heavy_default|811509a3|3339b2cd|||0|Heavy sniper rifle|",
            "weaponspec_sniper_hunter_adv|9ba43839|e865fab8|||0|Hunting sniper rifle (adv)|",
            "weaponspec_sniper_hunter_default|cf5303f3|e6700882|0cdf0a9f,65c4047b;aeeeb143,17e5a82d;dfb3d1e8,b15a34ad;f3419d2e,4760bda4||0|Shrewsbury SM-69|Hunting sniper rifle",
            "weaponspec_sniper_service_default|a10ab209|a09e1e6f|138c3d93,b4431906;41559ec9,100cb60c;5422752c,65f2f6a6;917cb083,cbb11597;a33f1243,31913486;b01af741,12534970;b378a065,ceea7c88;ba61feee,c5670fd7;dc1e3e4b,56270167;fe38a51e,8aaa16cb||0|Service sniper rifle|",
            "weaponspec_special_flaregun_default|||||0|Flaregun|",
            "weaponspec_special_stungun_default|||||0|Stungun|",
            "weaponspec_tacrifle_carbine_default|b5704d02|96fac192|33de51d5,4bb3131c;4894c49f,932f7752;4f824592,ae14354a;8d09838f,7538b8b6;a563f4ed,39016e3e;c23e8518,3c167aba;ec3edf2a,9c36260f;f51c614f,bb4493fa;fef2b284,f81c2155||0|Hawk & Little Mediator|Carbine tactical rifle",
            "weaponspec_tacrifle_hunting_default|7334ba7d|6afffcd6|2b8a2b51,c27c62ad;2eaca2cb,d61f8dec;47a601a0,28907d1a;70cb9af5,10e9a31d;8897b326,72981edb;af5be94f,857f8693;b8bf7f9e,f29b5a6d;d083dfc2,25fad758;dc950c9c,f3be7eca;e6285436,16bcd734||0|Wortham W-14|Hunting tactical rifle",
            "weaponspec_tacrifle_marksman_adv|d6856f41|15cab0cf|||0|Marksman tactical rifle (adv)|",
            "weaponspec_tacrifle_sporting_default|ce281f65|cc276ee2|1824ee89,bd834054;2478a314,3f68abfd;470b460a,3d7ce30b;bfe5b607,62df0d38;c012f70d,373e2346;d7c86cc8,2e1de535;eef59e8f,8d3765fe||0|Wortham W-22|Sporting tactical rifle",
            "weaponspec_thrown_bomb_default||||f84b15c2|4|Sticky Bomb|",
            "weaponspec_thrown_grenade_default||||2144350e|5|Frag Grenade|",
        };

        /// The guns offered as verified to Lucia and to Jason (gundata.LUCIA, gundata.JASON), in that order.
        internal static readonly string[][] Verified =
        {
            new[] { "weaponspec_melee_knife_default", "weaponspec_melee_knife_diver", "weaponspec_melee_knife_edc", "weaponspec_melee_knife_fixed", "weaponspec_pistol_service_default", "weaponspec_pistol_tactical_default", "weaponspec_revolver_compact_default", "weaponspec_shotgun_combat_default", "weaponspec_shotgun_double_default", "weaponspec_shotgun_sbs_default", "weaponspec_shotgun_semiauto_default", "weaponspec_smg_combatpdw_default", "weaponspec_smg_compact_default", "weaponspec_smg_heavy_default", "weaponspec_smg_machine_default", "weaponspec_thrown_bomb_default", "weaponspec_thrown_grenade_default" },
            new[] { "weaponspec_melee_knife_default", "weaponspec_melee_knife_diver", "weaponspec_melee_knife_edc", "weaponspec_melee_knife_fixed", "weaponspec_pistol_civilian_default", "weaponspec_pistol_service_default", "weaponspec_pistol_tactical_default", "weaponspec_revolver_compact_default", "weaponspec_shotgun_combat_default", "weaponspec_shotgun_double_default", "weaponspec_shotgun_sbs_default", "weaponspec_shotgun_semiauto_default", "weaponspec_smg_combatpdw_default", "weaponspec_smg_compact_default", "weaponspec_smg_heavy_default", "weaponspec_smg_machine_default" },
        };

        /// The guns offered as experimental (guns.EXPERIMENTAL), sorted by name.
        internal static readonly string[][] Experimental =
        {
            new[] { "weaponspec_autorifle_assault_default", "weaponspec_autorifle_assault_short", "weaponspec_autorifle_battle_default", "weaponspec_autorifle_bullpup_default", "weaponspec_autorifle_carbine_default", "weaponspec_autorifle_special_default", "weaponspec_heavy_combatmg_default", "weaponspec_heavy_gpmg_default", "weaponspec_launched_compactgl_default", "weaponspec_launched_speargun_default", "weaponspec_melee_bat_default", "weaponspec_melee_bat_metal", "weaponspec_melee_baton_default", "weaponspec_melee_knuckle_default", "weaponspec_melee_machete_default", "weaponspec_melee_spade_01a", "weaponspec_melee_spade_02a", "weaponspec_pistol_civilian_default", "weaponspec_pistol_fiftycal_default", "weaponspec_pistol_military_burst", "weaponspec_pistol_military_default", "weaponspec_pistol_polymer_default", "weaponspec_revolver_civilian_default", "weaponspec_revolver_heavy_default", "weaponspec_revolver_long_default", "weaponspec_revolver_magnum_default", "weaponspec_shotgun_assault_default", "weaponspec_shotgun_auto_default", "weaponspec_shotgun_double_short", "weaponspec_shotgun_pumpaction_default", "weaponspec_shotgun_pumpaction_short", "weaponspec_shotgun_sbs_short", "weaponspec_shotgun_semiauto_short", "weaponspec_smg_compact_short", "weaponspec_smg_micro_default", "weaponspec_smg_tactical_default", "weaponspec_sniper_country_default", "weaponspec_sniper_heavy_default", "weaponspec_sniper_hunter_adv", "weaponspec_sniper_hunter_default", "weaponspec_sniper_service_default", "weaponspec_special_flaregun_default", "weaponspec_special_stungun_default", "weaponspec_tacrifle_carbine_default", "weaponspec_tacrifle_hunting_default", "weaponspec_tacrifle_marksman_adv", "weaponspec_tacrifle_sporting_default" },
            new[] { "weaponspec_autorifle_assault_default", "weaponspec_autorifle_assault_short", "weaponspec_autorifle_battle_default", "weaponspec_autorifle_bullpup_default", "weaponspec_autorifle_carbine_default", "weaponspec_autorifle_special_default", "weaponspec_heavy_combatmg_default", "weaponspec_heavy_gpmg_default", "weaponspec_launched_compactgl_default", "weaponspec_launched_speargun_default", "weaponspec_melee_bat_default", "weaponspec_melee_bat_metal", "weaponspec_melee_baton_default", "weaponspec_melee_knuckle_default", "weaponspec_melee_machete_default", "weaponspec_melee_spade_01a", "weaponspec_melee_spade_02a", "weaponspec_pistol_fiftycal_default", "weaponspec_pistol_military_burst", "weaponspec_pistol_military_default", "weaponspec_pistol_polymer_default", "weaponspec_revolver_civilian_default", "weaponspec_revolver_heavy_default", "weaponspec_revolver_long_default", "weaponspec_revolver_magnum_default", "weaponspec_shotgun_assault_default", "weaponspec_shotgun_auto_default", "weaponspec_shotgun_double_short", "weaponspec_shotgun_pumpaction_default", "weaponspec_shotgun_pumpaction_short", "weaponspec_shotgun_sbs_short", "weaponspec_shotgun_semiauto_short", "weaponspec_smg_compact_short", "weaponspec_smg_micro_default", "weaponspec_smg_tactical_default", "weaponspec_sniper_country_default", "weaponspec_sniper_heavy_default", "weaponspec_sniper_hunter_adv", "weaponspec_sniper_hunter_default", "weaponspec_sniper_service_default", "weaponspec_special_flaregun_default", "weaponspec_special_stungun_default", "weaponspec_tacrifle_carbine_default", "weaponspec_tacrifle_hunting_default", "weaponspec_tacrifle_marksman_adv", "weaponspec_tacrifle_sporting_default", "weaponspec_thrown_bomb_default", "weaponspec_thrown_grenade_default" },
        };

        /// Guns each character had in a game save that have no recipe (gundata.NOT_OFFERED): label|kind|id.
        internal static readonly string[][] NotOffered =
        {
            new[] { "Goodwin LMG 6|GPMG|f2fb85f4", "Aluminum Bat||a856495a" },
            new[] { "AdB M350|Combat MG|d1882243", "Goodwin LMG 6|GPMG|f2fb85f4", "BASEBALL BAT||29e48687", "Aluminum Bat||a856495a", "Vom Feuer VF5C|Compact SMG (short)|edda1bf8" },
        };

        /// gun|kit slot (gunvariants.KIT_SLOT).
        internal static readonly string[] KitSlot = { "01b42dd9|20cbedc5", "13a8dc79|6a05d6bc", "1cdd313e|a4dbd8ca", "1fef3cbd|d0685340", "218cbd7d|36f489ad", "241c85a2|fe5d2084", "298d4e30|57d30765", "29eb8ae0|e21f83c8", "2e40179c|8272885d", "2f824957|a09e1e6f", "304358ed|0713fd51", "362c337e|8fc3c407", "3a7f4de1|f21bd861", "3b209582|7ac9b65d", "3db03763|e6700882", "40c2bfb8|a87ea342", "42a2194a|da649db4", "5694b416|cc276ee2", "5875b5dc|be0ca251", "58a6daa2|7e3a4ebe", "5dd5e66d|055baf0c", "5ea6e528|7fd4b26a", "62315124|55c29e75", "63701876|5ea59a44", "63900e61|31f89f84", "6b992eee|71213e59", "6ee185ac|9f690bd6", "7115d13a|db6f4fa0", "73c0e6bd|04603bfb", "77080f3e|6afffcd6", "78f78bad|240e43d6", "796a1f2a|ccda8282", "817f229b|9aaba63a", "8a47693c|6d6a06cf", "8d6185fc|4e4e82c8", "9a605b86|6db9c4ee", "9b877501|a67d2c84", "9fcad864|8f9ed57c", "a0f6d6a7|f9c2df2e", "a4c51aae|2026ebbb", "a856495a|733bbff2", "a96d4140|2522b031", "acbf3e81|79eacd20", "b0942fb7|27608c92", "b371b958|28c55020", "b46f4efe|8dd79903", "bb98e9a9|07258db8", "c4e9d4ed|e865fab8", "cf339c0d|15cab0cf", "d1882243|1783a519", "d20c3144|ce7b3dbb", "dd26fa33|ab6e01bd", "e685e32f|96fac192", "ec26da4a|c42b23af", "edda1bf8|b548f796", "f238661c|8840974a", "f2fb85f4|44fdad6b", "f6a49c8c|b0516924", "f6f083a9|3339b2cd" };

        /// gun|finish,finish,... seen under that gun in a game save (gunvariants.VARIANTS).
        internal static readonly string[] Finishes =
        {
            "01b42dd9|dae3171d",
            "13a8dc79|0369e5c7,50b817d4,639ca278,9d587f85,b042ca80",
            "1cdd313e|1cdb2cbb,4cd636ac",
            "218cbd7d|92ac39dc",
            "241c85a2|38065d83,71500633,71ce2f14,7334a196,9b775a81",
            "298d4e30|00e292b5,2d4b3165,2f1c94e7,60daf863,62dd0d81,8af6ecb7,d127a8df",
            "29eb8ae0|64572c77,9d09b5d0",
            "2e40179c|fe7650ac",
            "304358ed|85e61d93",
            "362c337e|026f10c5,599a84fe,f823d5f4",
            "3a7f4de1|80cdcb78",
            "3b209582|0bfab262",
            "3db03763|d1f59b29,f2abae5d",
            "40c2bfb8|3761eb13",
            "42a2194a|53371ed1,879291fc",
            "5694b416|0cb1ac53",
            "5875b5dc|4e1ccd51,64c5a615,818f19bc,97e22c2f,c8db537a",
            "5dd5e66d|2c65966e,6ff3db61,c487db86,e4e24e72",
            "5ea6e528|0a9f3c6b,2734929a,7ac01354",
            "62315124|79e5735b",
            "63701876|5a297b68,e60b1c1f",
            "63900e61|1fff4d15,56d31b70",
            "6ee185ac|d93f5080",
            "73c0e6bd|6dbbea37,f1652289",
            "77080f3e|6980d289",
            "817f229b|4c727943,f7d3f9b2,ffb3151d",
            "8a47693c|a634a68b,ec552a26",
            "9b877501|6856d78e",
            "9fcad864|20f85842,fa45f3cf",
            "a0f6d6a7|3a6bbcfc,b1ac303b,e467d276",
            "a4c51aae|0d6f81ae,4024a027",
            "a856495a|65761b58,db02c2bc",
            "a96d4140|4b9fc780,cfe4614a",
            "b0942fb7|d6587a06,dd6a1fb3,e7a27cdf",
            "b371b958|9f65abb0",
            "b46f4efe|ab657cd9",
            "c4e9d4ed|9ba43839",
            "cf339c0d|d6856f41",
            "d20c3144|e2d331af",
            "dd26fa33|e6e3a4e2",
            "e685e32f|0616263a",
            "edda1bf8|e2e00556",
            "f238661c|a0bb0fa6",
            "f2fb85f4|9c1bf672",
            "f6a49c8c|d7979f08",
            "f6f083a9|811509a3",
        };

        /// gun|default kit|part,slot;... owned in some game save beyond the default parts (gunvariants.EXTRA_MODS).
        internal static readonly string[] ExtraParts =
        {
            "01b42dd9|7b0b69c1|5376ee76,a06e8236;6b2c94e0,4d35fa02;d91fd546,5d7ce839",
            "13a8dc79|d7979509|1c9e3639,7dc15439;3391b84c,5c17da18;3bae99b5,1fad91bb;6056294b,79f7931e;6bfd15e7,06ff21b4;962344d2,45302dec;d79da045,cb1baf9f;eda7df36,3dad1679;ee29ef74,aa5f82d3;eead0309,3272eedb;f4e5e1e4,e52c5697",
            "298d4e30|ca5732be|0c05c5c7,8b1087b1;0d4e3df8,a6768e58;0d9ee64f,d63df56e;1d5511e3,c312a58a;2f384f1f,15cebad3;36122a02,06ff21b4;390b62c5,15cebad3;3bf0c2f2,d63df56e;4482f9b0,15cebad3;468e5a36,dfc84584;5242f7d1,a6768e58;53f74b88,57515b88;799a1cb0,a801cf6d;885f0f4f,aa5f82d3;8d265c55,908fd4ae;8d379dbb,a801cf6d;acbd5fb5,3dad1679;b5d0133d,9d70dbeb;c6b28a46,b7cbacf8;c954d7d0,06ff21b4;c9ff5c90,908fd4ae;ce3d33a1,19164e97;d102823e,0b2c9ad2;d5149c20,dfc84584;d56c1f76,eefa72f4;dbb90284,d63df56e;dcc9b6e9,9d37d1a6;e353389d,dfc84584;e5185264,15cebad3;f4e5e1e4,e52c5697",
            "29eb8ae0|f953c2db|04d04f68,fe360a25;4c6fb916,06ff21b4;4f279f29,acf86385;51d00b43,09195d59;91aeaf8f,cf468d2a;b66585b2,8d89d952;bc5baad3,59beeb31;f4e5e1e4,e52c5697;f7ba4217,73103fb5",
            "2f824957|a10ab209|17423c6e,3dad1679;33c9ba59,79f7931e;3923660b,cbb11597;44af4105,6c9aa1b6;4b70cabc,1bd14adc;4c6fb916,06ff21b4;5746bc56,c312a58a;66c46719,9d70dbeb;c434f4e4,100cb60c;e94e89f3,cb1baf9f;f4e5e1e4,e52c5697",
            "362c337e|c4eef685|01f12461,669aeeee;03b35814,add6759e;04443666,45302dec;08ebce6b,8cf182e6;1032c0e4,669aeeee;36122a02,06ff21b4;4584c959,cb1baf9f;4c6fb916,06ff21b4;4fe8e2df,79f7931e;50c0e27c,386173cc;5987eb56,d819b52f;5f5bc59f,155872eb;798cf3eb,747eb7eb;7c395aec,9d70dbeb;8355a9a7,02474cd2;86868bac,6c9aa1b6;8db9ecc6,7e6ac7cc;92dbc9d2,7e6ac7cc;97083091,6caaf425;bc3998ef,197d1eb0;be8a71bb,aa5f82d3;ce4986d4,c312a58a;d9e83dc4,fcd39fe0;eda7df36,3dad1679;eec89f67,741525ab;f4e5e1e4,e52c5697;fdd8b912,39a25e94",
            "42a2194a|22b49bd0|0a128596,9858187f;114bdf5f,0d6177da;49e0c731,039023fe;d2943d8a,1bfc5d88",
            "5875b5dc|8926a49b|00f483a4,1d0eff0c;17423c6e,3dad1679;1e2cd4ce,ac2fa8cb;33c9ba59,79f7931e;4c6fb916,06ff21b4;4cdd20b8,548c62f1;4d521c5e,1d0eff0c;55e4ee0b,b580ddab;5746bc56,c312a58a;66c46719,9d70dbeb;8a9e6ff7,0a8f7d14;8d899919,2bed60df;8e1fb9a2,d1a2baf4;91aeaf8f,cf468d2a;b66585b2,8d89d952;c341b5d9,d1a2baf4;da1da920,35951902;dab26dd0,a22589b9;e94e89f3,cb1baf9f;ef4d4d55,cfe1986b;f4e5e1e4,e52c5697",
            "5dd5e66d|74890579|173639ca,39adfa62;2b816636,8cf182e6;327f35e0,86e3a25b;6b690cfa,197d1eb0;8c30ab93,a06e8236;8dddfaf8,b422cfec;9b29fe0b,a06e8236;d12abbb8,b422cfec;d92e72fa,86e3a25b;e1e506cf,e235ac22",
            "5ea6e528|e3124708|63d01389,69b0600c;d2b0e851,8cf182e6",
            "63701876|3ca840bd|134e29fe,c81b0d17;1ff63d70,45302dec;2f54897f,f14eb819;2f68482c,c5b5bc6f;36122a02,06ff21b4;40fa16b8,f7503ae7;4eb1a5df,907f4f9e;669a40e5,e31b4727;68553697,f7503ae7;6ab4b4ad,da4a8058;6f27ddd5,c5b5bc6f;847eabeb,2c3af0a6;895df602,e31b4727;8cff983e,2c3af0a6;90b6c3d3,cb1baf9f;9ba8cbfe,a0372eec;ae2d52d1,79f7931e;d2e336fe,9f76b69d;de512f86,06ff21b4;e5c06049,c2ecd281;f4e5e1e4,e52c5697",
            "6ee185ac|20e33e89|48663c0c,904b2244;57ede785,45302dec;77250ecf,a8cef847;92b61a2a,aa5f82d3;a59f591a,06ff21b4;b3e64c55,02474cd2;b8508683,7d657720;d31f8092,6c9aa1b6;d79da045,cb1baf9f;eda7df36,3dad1679;f4e5e1e4,e52c5697",
            "73c0e6bd|33a00291|2c2966c9,f54b0e11;697b255f,8cf182e6;7e6c9ba8,7bed779f",
            "796a1f2a|0c7ed785|0574a516,f7fbd35c;56481c72,ce4eccf2;d9ac85a8,a9c24858;f542ffdd,e6dba98b",
            "817f229b|37997652|409c5e6d,a0fa1d37;5d73b76b,838cabce;724fb99d,3102ce2a;c81450e7,5bcc2e89;e90aa12f,3d816315;e95f8ebe,397d4a02",
            "9a605b86|28dbdbe2|5c7f1241,69ce2add;65b51de1,499d1b91;6efc306f,499d1b91;e3951ccb,43062157",
            "9b877501|7cbc35a1|17423c6e,3dad1679;1d930fcf,8e2a190e;33c9ba59,79f7931e;43add3e3,ff43f038;44ec8f8d,04f5e469;4c6fb916,06ff21b4;5746bc56,c312a58a;66c46719,9d70dbeb;7dcde75b,ff43f038;8890f5ad,8d89d952;8c4b46b0,cf468d2a;9c85ada2,a13895f5;a093831e,019d465d;dec7852c,3bf0f8d3;e08cc7d5,b77890ee;e94e89f3,cb1baf9f;f111bdc7,9ed73a92;f3a382f8,3bf0f8d3;f4e5e1e4,e52c5697;ff378d1e,94371c67",
            "9fcad864|b20f551e|0d116d3d,4a23a3b0;2cab0800,4bfdee3a;3807ce70,79f7931e;4584c959,cb1baf9f;4c6fb916,06ff21b4;5c76b3ad,835411ac;700223c8,45302dec;783c72b1,aa5f82d3;8c4b46b0,cf468d2a;acbd5fb5,3dad1679;b88e0972,ffa045cd;ba4691c4,73104416;bd2c032c,cd6d48b3;d1e4afc3,567ab941;d87983c7,b4e331e4;e5d8ced5,8d89d952;f4e5e1e4,e52c5697",
            "a0f6d6a7|b4728725|060d3680,02474cd2;1d5511e3,c312a58a;37290385,72b78039;42259a07,d2f8cc54;4802a538,72b78039;5076dd80,8cf182e6;510e465f,13588bf1;51459cb0,45302dec;801f8162,72b78039;80d5437c,13588bf1;8d410361,9649f2df;9dd9d172,d2f8cc54;b389ba23,c771068f;b652edc8,72b78039;bb6217a4,e4698365;bde03d91,13588bf1;cbaad926,13588bf1;d31f8092,6c9aa1b6;d65eec71,8a374cc4;d79da045,cb1baf9f;d8d1a801,d2d947ae;eda7df36,3dad1679;ee29ef74,aa5f82d3;f02b3285,c771068f;f1e22b6f,c771068f;fa5b17cf,9d70dbeb;fac599cf,13588bf1",
            "a4c51aae|4bca61cf|2b787839,ba065fbc;a2f43154,d76422f8;f3264b96,f1a766e4",
            "b371b958|5c7b1989|1a860e8d,ff1a8f7c;246ba571,0762cae7;2ccaa71e,bd53ed9a;4c6fb916,06ff21b4;57fb9924,ff1a8f7c;59ffcff5,eff157ab;604f6643,f7e63d5e;a774730f,f208c2f0;b1157c25,4c3512cf;b4f613bd,eff157ab;cbd9d028,bd53ed9a;d1b184c9,eb26e538;e54f4802,c1c76271;f4e5e1e4,e52c5697",
            "d1882243|25a22ed2|09f9d96c,5bf461bd;17423c6e,3dad1679;33c9ba59,79f7931e;44af4105,6c9aa1b6;499f8c76,129e6131;4c6fb916,06ff21b4;5746bc56,c312a58a;66c46719,9d70dbeb;83f1190e,23670bae;94602d95,c1e239d1;95b43716,d84dcc82;c0bdd838,23670bae;d86ff228,5a2d7964;e94e89f3,cb1baf9f;f4e5e1e4,e52c5697",
            "d20c3144|6b9f99fb|1686aebf,b610ad61;37b0cc57,8f2bfa46;4c6fb916,06ff21b4;6c462cee,2dfe0234;77a8aa12,4469d777;7ab68482,565486d5;7eecc10b,d7e3f96b;ab6499dc,101fe2be;bb61e330,4469d777;c2a9a855,c61bf458;ce2cc1fe,866a777a;f4e5e1e4,e52c5697",
            "e685e32f|b5704d02|d600518e,bb4493fa",
            "edda1bf8|7d2c4648|1ae3c596,b6760ecd;1f587e2c,c312a58a;44ec8f8d,04f5e469;4584c959,cb1baf9f;5ed6296c,ff43f038;60c8af3e,9d70dbeb;700223c8,45302dec;783c72b1,aa5f82d3;8c4b46b0,cf468d2a;935a2d71,b77890ee;acbd5fb5,3dad1679;bb150cd0,8bc7f872;deea4961,8bc7f872;e5d8ced5,8d89d952;e8f5609a,15336ab2;f4e5e1e4,e52c5697",
            "f238661c|5e3316e5|0fc49ed1,dae7139a;3187151c,13b596cf;3331a592,91d5115b;56a8bbcb,f54b0e11;7e6c9ba8,7bed779f;8aa88651,8dc06053",
        };

        /// Guns no compendium lists (guns.UNLISTED).
        internal static readonly uint[] Unlisted = { 0x304358ed, 0x44b3e022, 0x9c7767fe, 0xcd41efd4, 0xcecd88ab, 0xf591e1d5 };

        /// Weapon kits that are not a gun's base kit (weaponunlocks.VARIANT_KITS).
        internal static readonly uint[] VariantKits =
        {
            0x0094be96, 0x00e292b5, 0x017f9fed, 0x02679e44, 0x026f10c5, 0x0369e5c7, 0x0616263a, 0x0a9f3c6b, 0x0bfab262, 0x0cb1ac53,
            0x0d6f81ae, 0x0dcc553c, 0x0eb9aede, 0x11a1b24a, 0x1cdb2cbb, 0x1d0118bb, 0x1eac0ce3, 0x1fff4d15, 0x20f85842, 0x21c5830f,
            0x24708d4a, 0x2734929a, 0x2c65966e, 0x2d4b3165, 0x2f1c94e7, 0x3761eb13, 0x38065d83, 0x3a6bbcfc, 0x4024a027, 0x4b76ed28,
            0x4b9fc780, 0x4c727943, 0x4cd636ac, 0x4e1ccd51, 0x50b817d4, 0x50f88a6e, 0x51d3a2e9, 0x520e3438, 0x53371ed1, 0x555e2464,
            0x56d31b70, 0x599a84fe, 0x5a297b68, 0x5e50e4e2, 0x5f754aa1, 0x60daf863, 0x619a96e0, 0x62dd0d81, 0x639ca278, 0x64572c77,
            0x64c5a615, 0x65761b58, 0x6856d78e, 0x6980d289, 0x6dbbea37, 0x6e8770ba, 0x6ff3db61, 0x70c4d65d, 0x71500633, 0x71ce2f14,
            0x73196453, 0x7334a196, 0x79e5735b, 0x7ac01354, 0x80cdcb78, 0x811509a3, 0x818f19bc, 0x83c4ecc5, 0x879291fc, 0x8af6ecb7,
            0x8be3aa44, 0x8d73e454, 0x92ac39dc, 0x95587c52, 0x95ce7b6c, 0x97e22c2f, 0x9b775a81, 0x9ba43839, 0x9c1bf672, 0x9d09b5d0,
            0x9d587f85, 0x9da186b7, 0x9e7557a0, 0x9f65abb0, 0xa0bb0fa6, 0xa634a68b, 0xa8151ff9, 0xa9d4522f, 0xab657cd9, 0xb042ca80,
            0xb1ac303b, 0xb45b016e, 0xb8c92e0f, 0xc40f3ec4, 0xc487db86, 0xc8db537a, 0xcfe4614a, 0xd127a8df, 0xd1f59b29, 0xd6587a06,
            0xd6856f41, 0xd7979f08, 0xd93f5080, 0xda248785, 0xdae3171d, 0xdb02c2bc, 0xdbcadd80, 0xdd6a1fb3, 0xe0fb4976, 0xe2d331af,
            0xe2e00556, 0xe467d276, 0xe4e24e72, 0xe60b1c1f, 0xe6e3a4e2, 0xe7a27cdf, 0xe96513dc, 0xec0bdc6a, 0xec552a26, 0xf1652289,
            0xf2abae5d, 0xf71dd6de, 0xf7d3f9b2, 0xf80bfc1e, 0xf823d5f4, 0xfa12e791, 0xfa45f3cf, 0xfc3c459d, 0xfe7650ac, 0xffb3151d,
        };

        /// The compendium's weapon candidates in compendium.CANDIDATES order: hash, s (seen in a game list) or n (named only),
        /// then what it counts: 0 nothing, 1 studied.weapons, 2 studied.weapons and the standard-issue counter.
        internal static readonly string[] Candidates =
        {
            "2c65966es1", "ec0bdc6as1", "c487db86s1", "6ff3db61s1", "e4e24e72s1", "619a96e0n1", "dae3171ds1", "e2d331afs1",
            "4cd636acs1", "1cdb2cbbs1", "2d4b3165s1", "8af6ecb7s1", "d127a8dfs1", "62dd0d81n1", "00e292b5s1", "2f1c94e7s1",
            "60daf863s1", "5f754aa1s1", "9f65abb0s1", "9c1bf672s1", "0dcc553cn1", "65761b58s1", "db02c2bcs1", "6267136cn1",
            "6e8770ban1", "02679e44n1", "8d73e454n1", "50f88a6en1", "b8c92e0fn1", "83c4ecc5n1", "f71dd6den1", "e467d276s1",
            "b1ac303bs1", "4b76ed28n1", "3a6bbcfcs1", "64572c77s1", "51d3a2e9n1", "9d09b5d0s1", "599a84fes1", "ab657cd9s1",
            "f823d5f4s1", "026f10c5s1", "0eb9aeden1", "9e7557a0n1", "818f19bcs1", "520e3438n1", "4e1ccd51s1", "97e22c2fs1",
            "c8db537as1", "64c5a615s1", "da248785n1", "95587c52s1", "70c4d65dn1", "5a297b68n1", "e60b1c1fn1", "a8151ff9n1",
            "95ce7b6cn1", "017f9fedn1", "0094be96s1", "fa45f3cfs1", "20f85842s1", "d6587a06s1", "24708d4an1", "b45b016en1",
            "dd6a1fb3s1", "e7a27cdfs1", "3761eb13s1", "4b9fc780s1", "cfe4614as1", "56d31b70s1", "1fff4d15s1", "a634a68bs1",
            "ec552a26n1", "79e5735bs1", "0d6f81aes1", "4024a027s1", "d93f5080s1", "e6e3a4e2s1", "a0bb0fa6s1", "a9d4522fs1",
            "fc3c459ds1", "f1652289s1", "1eac0ce3n1", "6dbbea37s1", "80cdcb78s1", "d7979f08s1", "8be3aa44s1", "11a1b24an1",
            "fe7650acs1", "92ac39dcs1", "879291fcs1", "53371ed1s1", "9da186b7s1", "e0fb4976n1", "6856d78es1", "e2e00556s1",
            "7ac01354s1", "c40f3ec4n1", "2734929as1", "0a9f3c6bs1", "f7d3f9b2s1", "ffb3151ds1", "4c727943s1", "71500633s1",
            "9b775a81s1", "71ce2f14s1", "555e2464n1", "38065d83s1", "7334a196s1", "0bfab262s1", "21c5830fn1", "9d587f85s1",
            "b042ca80s1", "50b817d4s1", "639ca278s1", "0369e5c7s1", "811509a3s1", "f80bfc1en1", "9ba43839s1", "d1f59b29s1",
            "73196453n1", "f2abae5ds1", "1d0118bbn1", "e96513dcn1", "0616263as1", "5e50e4e2n1", "6980d289s1", "d6856f41s1",
            "dbcadd80n1", "0cb1ac53s1", "5dd5e66ds2", "01b42dd9s2", "d20c3144s2", "1cdd313es2", "298d4e30s2", "b371b958s2",
            "d1882243s2", "f2fb85f4s2", "9a605b86s2", "7115d13as2", "1fef3cbds2", "5ddf8e20s0", "9c7767fen2", "29e48687s2",
            "a856495as0", "304358edn2", "d39bacd9n0", "673fe88as2", "dfd9e0bas2", "6b992eees2", "ec26da4as0", "bb98e9a9s0",
            "8d6185fcs0", "e9578d10s2", "ed6e6008s2", "e107d85as2", "25dcbaccs2", "fb1f3128n0", "57df654fn0", "027df103n0",
            "44b3e022n0", "cd41efd4n0", "f575ff13n2", "a0f6d6a7s2", "29eb8ae0s2", "b46f4efes2", "362c337es2", "58a6daa2s2",
            "5875b5dcs2", "63701876s2", "9fcad864s2", "b6bbbe49n2", "b0942fb7s2", "40c2bfb8s2", "a96d4140s2", "796a1f2as2",
            "63900e61s2", "8a47693cs2", "62315124s2", "a4c51aaes2", "6ee185acs2", "dd26fa33s2", "f238661cs2", "73c0e6bds2",
            "3a7f4de1s2", "f6a49c8cs2", "2e40179cs2", "218cbd7ds2", "78f78bads2", "42a2194as2", "9b877501s2", "edda1bf8s2",
            "5ea6e528s2", "817f229bs2", "241c85a2s2", "3b209582s2", "13a8dc79s2", "f6f083a9s2", "c4e9d4eds2", "3db03763s2",
            "2f824957s2", "cecd88abn2", "f591e1d5n2", "e685e32fs2", "77080f3es2", "cf339c0ds2", "acbf3e81s2", "5694b416s2",
            "25eae03cs2", "82ace2d4s2", "c24e18bfs2", "517ab3f0s2", "f59f9d17s0", "4969611cs0", "0208ac5fs0", "2ada4ba0s0",
            "2edafb4bs0", "3def9f33s0", "573fe73as0", "6531e559s0", "6d3c24f6s0", "72e7b75cs0", "74fbf8d2s0", "92b24a47s0",
            "a17b7528s0", "c64cc482s0", "d5b28de0s0", "dc972f17s0",
        };

        /// Weapon names the game uses (itemnames.ITEM_NAMES, weaponspec_*): hash|name|label|kind.
        internal static readonly string[] WeaponNames =
        {
            "01b42dd9|weaponspec_autorifle_assault_short|Kozlov Hind|Assault rifle (short)",
            "13a8dc79|weaponspec_sniper_country_default|Fortune & Son Laird 350|Country sniper rifle",
            "218cbd7d|weaponspec_shotgun_semiauto_short|Girardi Verro|Semiauto shotgun (short)",
            "241c85a2|weaponspec_smg_micro_default|Wortham W-10|Micro SMG",
            "25eae03c|weaponspec_thrown_bomb_default|Sticky Bomb|",
            "298d4e30|weaponspec_autorifle_carbine_default|Duke 556|Carbine rifle",
            "29e48687|weaponspec_melee_bat_default|BASEBALL BAT|",
            "29eb8ae0|weaponspec_pistol_fiftycal_default|Fairview Kalinga .50|",
            "2e40179c|weaponspec_shotgun_semiauto_default|Girardi AZ1200|Semiauto shotgun",
            "362c337e|weaponspec_pistol_military_default|Girardi ES9|Military pistol",
            "3a7f4de1|weaponspec_shotgun_sbs_default|Shrewsbury Drifter|Short-barrel shotgun",
            "3b209582|weaponspec_smg_tactical_default|Deever Tech DSG|Tactical SMG",
            "3db03763|weaponspec_sniper_hunter_default|Shrewsbury SM-69|Hunting sniper rifle",
            "40c2bfb8|weaponspec_revolver_compact_default|Wortham WCR1|Compact revolver",
            "42a2194a|weaponspec_smg_combatpdw_default|Schlamm DW-9|Combat PDW SMG",
            "5595784f|weaponspec_unarmed_default|Unarmed|Fists",
            "5694b416|weaponspec_tacrifle_sporting_default|Wortham W-22|Sporting tactical rifle",
            "5875b5dc|weaponspec_pistol_polymer_default|Klose K17|Polymer pistol",
            "5dd5e66d|weaponspec_autorifle_assault_default|Kozlov KZ-59|Assault rifle",
            "5ea6e528|weaponspec_smg_heavy_default|BZI Vatra|Heavy SMG",
            "63701876|weaponspec_pistol_service_default|Duke 1922|Service pistol",
            "63900e61|weaponspec_revolver_magnum_default|Duke Mustang .357|Magnum revolver",
            "6b992eee|weaponspec_melee_knife_default|Hunting Knife|",
            "6ee185ac|weaponspec_shotgun_double_default|Mason & Keen Longshot|Double shotgun",
            "73c0e6bd|weaponspec_shotgun_pumpaction_short|Fortune & Son Gorse 425|Pump-action shotgun (short)",
            "77080f3e|weaponspec_tacrifle_hunting_default|Wortham W-14|Hunting tactical rifle",
            "796a1f2a|weaponspec_revolver_long_default|Hawk & Little Morgan|Long revolver",
            "817f229b|weaponspec_smg_machine_default|Zhang Wu Type 9|Machine SMG",
            "8d6185fc|weaponspec_melee_knife_fixed|Bushcraft Knife|",
            "9b877501|weaponspec_smg_compact_default|Vom Feuer VF5|Compact SMG",
            "9fcad864|weaponspec_pistol_tactical_default|Schlamm DRX|Tactical pistol",
            "a0f6d6a7|weaponspec_pistol_civilian_default|Scorpio Nipper .38|Civilian pistol",
            "a120af7b|weaponspec_tool_binoculars_hightech|Binoculars (hightech)|",
            "a4c51aae|weaponspec_shotgun_combat_default|Girardi Super400|Combat shotgun",
            "a856495a|weaponspec_melee_bat_metal|Aluminum Bat|",
            "b0942fb7|weaponspec_revolver_civilian_default|Hawk & Little .38|Civilian revolver",
            "b371b958|weaponspec_autorifle_special_default|Vom Feuer VF-G1|Special rifle",
            "bb98e9a9|weaponspec_melee_knife_edc|EDC Knife|",
            "c24e18bf|weaponspec_thrown_grenade_default|Frag Grenade|",
            "ccca787d|weaponspec_sports_fishingrod_default|Fishing Rod|",
            "d1882243|weaponspec_heavy_combatmg_default|AdB M350|Combat MG",
            "d20c3144|weaponspec_autorifle_battle_default|AdB FRA|Battle rifle",
            "dd26fa33|weaponspec_shotgun_double_short|Mason & Keen Shortstraw|Double shotgun (short)",
            "e685e32f|weaponspec_tacrifle_carbine_default|Hawk & Little Mediator|Carbine tactical rifle",
            "eba4bbde|weaponspec_tool_flashlight_default|Flashlight|",
            "ec26da4a|weaponspec_melee_knife_diver|Diving Knife|",
            "edda1bf8|weaponspec_smg_compact_short|Vom Feuer VF5C|Compact SMG (short)",
            "f238661c|weaponspec_shotgun_pumpaction_default|Fortune & Son Moreland 850|Pump-action shotgun",
            "f2fb85f4|weaponspec_heavy_gpmg_default|Goodwin LMG 6|GPMG",
            "f6a49c8c|weaponspec_shotgun_sbs_short|Shrewsbury Hobo|Short-barrel shotgun",
        };

        /// Labels of items whose name is not known (itemnames.ITEM_LABELS): hash|label.
        internal static readonly string[] UnnamedLabels =
        {
            "0f893530|Dark Chestnut Brown",
            "3adcab33|Painkillers",
            "4c6fb916|Transparent Tropical",
            "61a1131a|Gray",
            "6eab07b0|Leroy Rook - Silver",
            "7521f812|Restore Bodywork",
            "78830409|Anthony Herndon - Silver",
            "7e417c7c|Restore Tires",
            "83675bce|Hairy Chest",
            "9b13bceb|Restore Wheels",
            "a5e222d4|Crosstown Garage",
            "c954d7d0|Rugged Geometry",
            "d43ad209|Restore Interior",
            "dc2dcd96|General Surgeon - Pink",
            "e3c07ceb|Bathrobe",
            "f6d8fc32|Restore Exhaust",
            "f976a238|Restore Engine",
            "fbc312fd|Vapid Dominator Buggy",
            "fdc63d86|Venturas BLVD Elegy",
        };

        /// Ammo types (savedit.AMMO_TYPES and the speargun's): item, type, what the game calls it, full load (0 not known).
        internal static readonly uint[] AmmoItem = { 0x743d4f54, 0x64356159, 0x6c7d23b8, 0x0d05319f, 0x90083d3b, 0x4c98087b, 0x7bcb8955, 0x6aa1343f, 0x9fc5c882, 0x0fbfda6f, 0x2144350e, 0xf84b15c2, 0x96a68870, 0x785b097b };
        internal static readonly string[] AmmoType = { "pistol", "revolver", "smg", "rifle", "shotgun", "sniper", "marksman", "mg", "minigun", "sporting", "thrown_grenade", "thrown_bomb", "launched_rpg", "speargun" };
        internal static readonly string[] AmmoLabel = { "Pistol ammo", "Revolver ammo", "SMG ammo", "Assault rifle ammo", "Shotgun ammo", "Sniper rifle ammo", "Tactical rifle ammo", "Machine gun ammo", "Minigun ammo", "Small game rifle ammo", "Frag grenade", "Sticky bomb", "RPG ammo", "Speargun ammo" };
        internal static readonly int[] AmmoFull = { 100, 100, 300, 300, 100, 80, 120, 200, 300, 200, 0, 0, 0, 0 };

        /// checklist.LINES: each line's cached percentage (totalprogressmade.<qualifier>) and weight, in screen order.
        internal static readonly uint[] LineQual = { 0xae6e9c22, 0x9cf7e52d, 0x336165a1, 0xff8e60ab, 0x394a10cc, 0x03db1ca3, 0x9fd5c77f, 0x986f9d9b, 0x830d57d1, 0xf2100f6e, 0x7aee1fa5, 0x45d2d4c4, 0x064b814a, 0x09055145, 0x3854e2d1, 0x3c1ff692, 0xa224761e, 0xe07dddc2, 0x66d7b9dd, 0x69ed6abb, 0x8b41af94, 0xd70bb3fc, 0x785b43aa, 0x3568f5fe, 0xe92206e3, 0xda956bab, 0xef2d00a2, 0x57682bab, 0xed95c41d, 0x0a1a8fe7, 0xa1a4b648, 0xa49f352b, 0x7fdaf325, 0x7f85cc27, 0xe759c3f0 };
        internal static readonly int[] LineWeight = { 50, 6, 3, 2, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
    }
}
