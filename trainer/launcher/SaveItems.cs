// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's wardrobe options: clothes and accessories (by category or all of them), piercings and phone mods
// added to Lucia's or Jason's inventory; the bundled saved outfits copied into their outfit slots (and outfit slots
// cleared); and the pocket consumables filled to the most the game carries, a row added where a character has none.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which rows and records
// the game writes, and every check made before and after writing are as Save Garage found them on game-written saves
// (engine/items.py, itemcatalog.py, outfits.py, outfitdata.py, consumables.py and the guns.py inventory checks they
// use, GPL-3.0 with the additional terms in its NOTICE). This is a modified version, not Save Garage, and NotHGM does
// not make, check or support it. Like SaveMoney, the section's text is changed in place: new rows are appended column
// by column, a record is replaced by its exact text, nothing else of the save is written again; the result is read
// back and refused unless it is exactly the old one plus what was planned.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    /// One item of the catalogue the editor can add.
    public sealed class ItemsCatalogItem
    {
        public string Id;          // 8 hex digits (the item hash, as the inventory's ItemIds)
        public string Category;    // tops, shoes, bottoms, underwear, hats, glasses, jewellery, other, bags, phone, piercings
        public string Kind;        // clothing, piercing, phone_case, phone_tint, phone_wallpaper, phone_ringtone
        public bool Lucia, Jason;  // who may get it
        public bool Game;          // seen in a game-written save (false: only in edited saves, the game may drop it)
        public bool Wardrobe;      // a wardrobe-list garment (what "all" adds)
        public string Name;        // the game's internal name, or null where unknown
        public string Label;       // a readable label made from it
    }

    /// How many of a category's items a character has.
    public sealed class ItemsCategory
    {
        public string Key;
        public int Total, Owned;           // every offered item
        public int GameTotal, GameOwned;   // only those seen in game-written saves
    }

    /// A bundled saved outfit, as it stands in a save.
    public sealed class ItemsOutfit
    {
        public string Id;          // e.g. "l-563e915a", "j-e251a9c6-m", "l-9c0b9d3b-ps5"
        public string Name;        // the game's text for its label; null for the generic "Outfit" label
        public string Variant;     // hood_up / hood_down where two share a name, else null
        public int Number;         // 1-based among the character's outfits
        public string Source;      // both, mega, modded, leonida
        public bool Tested;        // leonida: captured and tested on a PS5 in the slot it comes with
        public string Slot;        // its own slot (8 hex)
        public string State;       // add (an outfit slot is empty), has (a slot holds it, see At), slot_in_use; null if unreadable
        public string At;          // the slot holding it, or null
        public int Garments;       // kits in it
        public int CatalogGarments;// of which clothing the editor can add for this character
        public int OwnedGarments;  // of those, in the inventory now (-1 when the inventory can't be read)
    }

    public sealed class ItemsOutfitSlot
    {
        public string Slot;        // 8 hex
        public bool Empty;
        public string Has;         // id of the bundled outfit in it, or null
    }

    public sealed class ItemsConsumable
    {
        public string Key, Label;
        public long Value;         // carried now (0 without a row)
        public int Max;            // the most the game writes
        public string State;       // add (no row), raise, full, over (above the most: left alone)
    }

    /// What the options read from a save; per character [0 Lucia, 1 Jason]. -1 / null / a problem string where missing.
    public sealed class ItemsState
    {
        public string[] Problem = new string[2];               // the inventory can't take items (no item option for them)
        public int[] Items = { -1, -1 };                        // Items entries now
        public int[] ItemsFree = { -1, -1 };                    // left under SaveItems.ItemMax
        public bool[] HasWardrobe = new bool[2], HasPhone = new bool[2];   // the containers clothing / phone mods go under
        public List<ItemsCategory>[] Categories = { new List<ItemsCategory>(), new List<ItemsCategory>() };
        public int[] WardrobeTotal = { -1, -1 }, WardrobeOwned = { -1, -1 };   // what "all" covers
        public string[] OutfitsProblem = new string[2];
        public List<ItemsOutfit>[] Outfits = { new List<ItemsOutfit>(), new List<ItemsOutfit>() };
        public List<ItemsOutfitSlot>[] OutfitSlots = { new List<ItemsOutfitSlot>(), new List<ItemsOutfitSlot>() };
        public int[] OutfitSlotsFree = { -1, -1 }, OutfitSlotsInUse = { -1, -1 };
        public string[] ConsumablesProblem = new string[2];
        public List<ItemsConsumable>[] Consumables = { new List<ItemsConsumable>(), new List<ItemsConsumable>() };
    }

    /// The changes asked for, per character [0 Lucia, 1 Jason]; null leaves that part as it is.
    public sealed class ItemsEdit
    {
        public string[][] Categories = new string[2][];         // "all" (every wardrobe garment) and/or category keys
        public bool GameOnly;                                   // with Categories: only items seen in game-written saves
        public string[][] Items = new string[2][];              // catalogue ids (8 hex) to add
        public string[][] Outfits = new string[2][];            // outfit ids to add, or "all"
        public string[][] ClearOutfitSlots = new string[2][];   // outfit slots (8 hex) to empty first
        public Dictionary<string, string>[] PlaceOutfits = new Dictionary<string, string>[2];  // outfit id -> slot
        public string[][] Consumables = new string[2][];        // consumable keys, or "all"

        public bool Any
        {
            get
            {
                for (int c = 0; c < 2; c++)
                    if (Categories[c] != null || Items[c] != null || Outfits[c] != null || ClearOutfitSlots[c] != null
                        || PlaceOutfits[c] != null || Consumables[c] != null) return true;
                return false;
            }
        }
    }

    public static class SaveItems
    {
        public const int ItemLimit = 4095, ItemMax = 4422;
        public const string Risk = "experimental";
        const uint SecInv = 0xd3f59a5e, SecLooks = 0x9653b39d;
        const string KInvs = "$0x789bdd41", KInvId = "$0x3e226822", KItems = "$0xabb1e011", KParents = "$0xd558e4da", KHistory = "$0x62edb0ef";
        const string G = "$0xb4bfeab1", P = "$0xc5730137", I = "$0xbe8e255c", S = "$0x12ae4287", Q = "$0xe3fead7a", F = "$0x63b44f39", KWear = "$0x9dac6294";
        static readonly string[] Lists = { "$0xfc8f2620", "$0x6ebbccb1", "$0xc500ddf4", "$0x9098d12e", "$0x1085013f" };   // lists 1 to 5
        static readonly string[] MainColumns = { G, P, I, S, Q, F };
        static readonly string[] WeaponColumns = { G, P, I, S, Q, F, "$0x4b22373a", "$0xc0251e62", "$0x73d707b5", "$0xce559722", "$0x37cd3fc1", "$0xc84eb3e9", "$0x0882cd47", "$0x590ad213" };
        static readonly string[] WardrobeColumns = { G, P, I, S, Q, F, KWear };
        static readonly HashSet<string> BoolColumns = new HashSet<string> { F, "$0xc84eb3e9", "$0x0882cd47", "$0x590ad213" };
        static readonly uint[] InventoryId = { 0xc0000002, 0xc0000003 };
        static readonly uint RootItem = SaveCodec.Joaat("character");
        static readonly uint[] RootSlot = { SaveCodec.Joaat("slotid_character_0"), SaveCodec.Joaat("slotid_character_1") };
        static readonly uint WeaponContainer = SaveCodec.Joaat("weapon_container"), WeaponContainerSlot = SaveCodec.Joaat("slotid_weapon_container");
        static readonly uint WardrobeItem = SaveCodec.Joaat("wardrobe"), WardrobeSlot = SaveCodec.Joaat("slotid_wardrobe");
        static readonly uint PhoneItem = SaveCodec.Joaat("phone_mod_container"), PhoneSlot = SaveCodec.Joaat("slotid_phone_mods");
        static readonly uint PocketSlot = SaveCodec.Joaat("slotid_pocket");
        static readonly Regex HistEntry = new Regex(@"\A0x[0-9a-f]{8}\z", RegexOptions.CultureInvariant);

        // ---- the catalogue (SaveItemsData) ----

        sealed class Cat
        {
            public uint Id; public string Hex; public bool L, J; public int Category, List, Kind; public uint Slot; public bool Game; public string Name;
        }

        static List<Cat> cat;
        static Dictionary<uint, Cat> catById;
        static Dictionary<string, string> types;

        static void LoadCatalog()
        {
            if (cat != null) return;
            var l = new List<Cat>();
            var d = new Dictionary<uint, Cat>();
            foreach (var line in SaveItemsData.Items)
            {
                var f = line.Split('|');
                var c = new Cat
                {
                    Hex = f[0], Id = uint.Parse(f[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    L = f[1] == "L" || f[1] == "B", J = f[1] == "J" || f[1] == "B",
                    Category = int.Parse(f[2], CultureInfo.InvariantCulture), List = int.Parse(f[3], CultureInfo.InvariantCulture),
                    Slot = uint.Parse(SaveItemsData.Slots[int.Parse(f[4], CultureInfo.InvariantCulture)], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    Kind = int.Parse(f[5], CultureInfo.InvariantCulture), Game = f[6] == "g",
                    Name = f[7].Length == 0 ? null : (f[7][0] == '*' ? "garment_s01_" + f[7].Substring(1) : f[7]),
                };
                l.Add(c);
                d[c.Id] = c;
            }
            var t = new Dictionary<string, string>();
            foreach (var x in SaveItemsData.Types) { int k = x.IndexOf('|'); t[x.Substring(0, k)] = x.Substring(k + 1); }
            types = t;
            catById = d;
            cat = l;
        }

        static bool For(Cat c, int who) { return who == 0 ? c.L : c.J; }
        static bool IsPhone(Cat c) { return c.Kind >= 2; }

        /// A readable label for an item or garment: "T-shirt crew neck 012/099", the internal name, or its id.
        public static string Label(string id)
        {
            LoadCatalog();
            uint h;
            if (id == null || !uint.TryParse(id.StartsWith("0x") ? id.Substring(2) : id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h)) return id;
            Cat c;
            string name = catById.TryGetValue(h, out c) ? c.Name : null;
            if (name == null)
                foreach (var x in SaveItemsData.GarmentNames)
                    if (x.StartsWith(h.ToString("x8") + "|")) name = x.Substring(9);
            return LabelOf(name, h);
        }

        static string LabelOf(string name, uint h)
        {
            if (name == null) return "Item " + h.ToString("x8");
            if (name.StartsWith("garment_s01_"))
            {
                var p = name.Substring(12).Split('_');
                string words;
                if (p.Length >= 4 && types.TryGetValue(p[0], out words)) return words + " " + p[p.Length - 2] + "/" + p[p.Length - 1];
            }
            return name;
        }

        /// Every item the editor can add, in the catalogue's order.
        public static List<ItemsCatalogItem> Catalog()
        {
            LoadCatalog();
            return cat.Select(c => new ItemsCatalogItem
            {
                Id = c.Hex, Category = SaveItemsData.Categories[c.Category], Kind = SaveItemsData.Kinds[c.Kind], Lucia = c.L, Jason = c.J,
                Game = c.Game, Wardrobe = c.List == 4, Name = c.Name, Label = LabelOf(c.Name, c.Id),
            }).ToList();
        }

        public static string[] CategoryKeys { get { return (string[])SaveItemsData.Categories.Clone(); } }

        // ---- reading JSON text ----

        static SaveException Err(string why) { return new SaveException(why); }
        const string InvLayout = "the inventory is not laid out as the editor expects; nothing written";
        const string Damaged = "this save's inventory already breaks a rule the game keeps; nothing written";
        const string Verify = "the edit did not read back exactly as planned; nothing written";

        static void Ws(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        /// An object's members in the order written (duplicates kept, so they can be refused).
        static List<KeyValuePair<string, JNode>> Members(string t, JNode o, string bad)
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

        /// The values of a column for counting and GUIDs: a list, or a typed array's $data, else empty.
        static List<JNode> Loose(JNode x)
        {
            if (x == null) return new List<JNode>();
            if (x.Arr != null) return x.Arr;
            var d = x["$data"];
            return d != null && d.Arr != null ? d.Arr : new List<JNode>();
        }

        // ---- one character's inventory, checked with Save Garage's rules (guns._view, items._State) ----

        sealed class Row { public int List, Pos, Parent; public long Guid, ParentGuid; public uint Item, Slot; }

        sealed class View
        {
            public JNode Inv;
            public List<KeyValuePair<string, JNode>> Mem;
            public Dictionary<string, List<KeyValuePair<string, JNode>>> ListMem = new Dictionary<string, List<KeyValuePair<string, JNode>>>();
            public List<Row> Rows = new List<Row>();
            public List<long> Items = new List<long>(), Parents = new List<long>();
            public long Root, Container;
            public HashSet<uint> Have = new HashSet<uint>();
            public long Wardrobe, Phone;
            public bool HasWardrobe, HasPhone;
            public List<JNode> MainQty;
        }

        static View Check(string t, JNode inv, int who) { return Check(t, inv, who, true); }

        /// wardrobe false: guns._view's rules only, as consumables._State checks (not the wardrobe list's columns).
        static View Check(string t, JNode inv, int who, bool wardrobe)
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
                var obj = inv[Lists[li - 1]];
                var mem = Members(t, obj, bad);
                var ck = Keys(mem);
                if (ck.Distinct().Count() != ck.Length || MainColumns.Any(k => !ck.Contains(k))) throw Err(bad);
                if ((li == 1 && !ck.SequenceEqual(MainColumns)) || (li == 3 && !ck.SequenceEqual(WeaponColumns))) throw Err(bad);
                v.ListMem[Lists[li - 1]] = mem;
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
                if (li == 1) v.MainQty = cols[Q];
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
            var conts = v.Rows.Where(r => r.List == 1 && r.Item == WeaponContainer && r.Slot == WeaponContainerSlot).ToList();
            if (conts.Count != 1 || conts[0].ParentGuid != v.Root) throw Err(bad);
            v.Container = conts[0].Guid;
            var hist = inv[KHistory];
            if (hist == null || hist.Arr == null) throw Err(bad);
            var hv = new List<uint>();
            foreach (var x in hist.Arr)
            {
                if (x.Obj == null || x.Obj.Count != 1 || x["$data"] == null || x["$data"].Str == null || !HistEntry.IsMatch(x["$data"].Str)) throw Err(bad);
                hv.Add(uint.Parse(x["$data"].Str.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            for (int i = 1; i < hv.Count; i++) if (hv[i] <= hv[i - 1]) throw Err(bad);
            foreach (var r in v.Rows) v.Have.Add(r.Item);
            // items._State: the wardrobe list's columns, and the containers items go under
            if (wardrobe)
            {
                var wl = v.ListMem[Lists[3]];
                if (!Keys(wl).SequenceEqual(WardrobeColumns)) throw Err(bad);
                foreach (var kv in wl) Column(kv.Value, kv.Key == F, bad);
            }
            var ward = v.Rows.Where(r => r.ParentGuid == v.Root && r.ParentGuid != r.Guid && r.List == 1 && r.Item == WardrobeItem && r.Slot == WardrobeSlot).ToList();
            var phone = v.Rows.Where(r => r.ParentGuid == v.Root && r.ParentGuid != r.Guid && r.List == 1 && r.Item == PhoneItem && r.Slot == PhoneSlot).ToList();
            if (ward.Count == 1) { v.HasWardrobe = true; v.Wardrobe = ward[0].Guid; }
            if (phone.Count == 1) { v.HasPhone = true; v.Phone = phone[0].Guid; }
            return v;
        }

        /// The inventories of the section (at least two), or refused.
        static List<JNode> Invs(JNode root)
        {
            var list = SaveMoney.Path(root, SaveMore.Code, "$0xd3f59a5e", KInvs);
            if (list == null || list.Arr == null || list.Arr.Count < 2) throw Err(InvLayout);
            return list.Arr;
        }

        // ---- new rows ----

        sealed class NewRow { public int List; public uint Item, Slot; public long Parent; public int ParentNew = -1; public long Qty = 1; public bool Wear; }

        /// The planned rows of one inventory laid out: the tokens appended to each list's columns, ParentGuids, Items.
        sealed class Laid
        {
            public Dictionary<string, Dictionary<string, List<string>>> Cols = new Dictionary<string, Dictionary<string, List<string>>>();
            public List<string> NewParents = new List<string>(), NewItems = new List<string>();
            public int Rows;
        }

        /// The console's GUIDs as items._console finds them: (high 32 bits of sp_player's GUID, every GUID in use, the
        /// highest low part of that console's GUIDs); next gives the following free one.
        sealed class Guids
        {
            ulong high, low;
            HashSet<ulong> used = new HashSet<ulong>();

            public Guids(List<JNode> invs)
            {
                bool found = false;
                ulong root = 0;
                for (int k = 0; k < 2 && !found; k++)
                {
                    var parents = Loose(invs[k][KParents]).Select(x => Lg(x, InvLayout)).ToList();
                    foreach (var L in Lists)
                    {
                        var cols = invs[k][L];
                        if (cols == null) continue;
                        var gs = Loose(cols[G]); var ps = Loose(cols[P]);
                        for (int i = 0; i < gs.Count && i < ps.Count; i++)
                        {
                            long g = Lg(gs[i], InvLayout), p = Lg(ps[i], InvLayout);
                            if (p >= 0 && p < parents.Count && parents[(int)p] == g) { root = (ulong)g; found = true; break; }
                        }
                        if (found) break;
                    }
                }
                if (!found) throw Err(InvLayout);
                high = root >> 32;
                foreach (var inv in invs)
                {
                    if (inv.Obj == null) continue;
                    foreach (var L in Lists)
                    {
                        var cols = inv[L];
                        if (cols == null) continue;
                        foreach (var g in Loose(cols[G])) used.Add((ulong)Lg(g, InvLayout));
                    }
                    foreach (var g in Loose(inv[KParents])) used.Add((ulong)Lg(g, InvLayout));
                }
                foreach (var u in used) if (u >> 32 == high) low = Math.Max(low, u & 0xffffffff);
            }

            public long Next()
            {
                while (true)
                {
                    low++;
                    if (low > 0xffffffff) throw Err("no GUIDs left for new rows on this console; nothing written");
                    ulong u = (high << 32) | low;
                    if (used.Add(u)) return (long)u;
                }
            }
        }

        static Laid Layout(View v, List<NewRow> rows, Guids next)
        {
            var o = new Laid { Rows = rows.Count };
            var index = new Dictionary<long, int>();
            for (int i = 0; i < v.Parents.Count; i++) index[v.Parents[i]] = i;
            int nParents = v.Parents.Count;
            var counts = new int[6];
            for (int li = 1; li <= 5; li++) counts[li] = v.Rows.Count(r => r.List == li);
            var guids = rows.Select(r => next.Next()).ToList();
            for (int n = 0; n < rows.Count; n++)
            {
                var r = rows[n];
                long pg = r.ParentNew >= 0 ? guids[r.ParentNew] : r.Parent;
                if (!index.ContainsKey(pg)) { index[pg] = nParents++; o.NewParents.Add(SaveMore.Fmt(pg)); }
                var L = Lists[r.List - 1];
                Dictionary<string, List<string>> cols;
                if (!o.Cols.TryGetValue(L, out cols)) { cols = new Dictionary<string, List<string>>(); o.Cols[L] = cols; }
                Action<string, string> add = (k, tok) => { List<string> l; if (!cols.TryGetValue(k, out l)) { l = new List<string>(); cols[k] = l; } l.Add(tok); };
                add(G, SaveMore.Fmt(guids[n]));
                add(P, SaveMore.Fmt((long)index[pg]));
                add(I, SaveMore.Fmt((long)r.Item));
                add(S, SaveMore.Fmt((long)r.Slot));
                add(Q, SaveMore.Fmt(r.Qty));
                add(F, "false");
                if (r.Wear) add(KWear, "0");
                o.NewItems.Add(SaveMore.Fmt((long)counts[r.List] * 16 + r.List));
                counts[r.List]++;
            }
            return o;
        }

        /// The edit appending `tokens` to a column: a typed array object (with "$data" added when it has none) or a
        /// bare true/false list.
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

        static List<SaveMore.Ed> Edits(View v, Laid laid)
        {
            var ed = new List<SaveMore.Ed>();
            foreach (var kv in laid.Cols)
            {
                var mem = v.ListMem[kv.Key];
                var have = new HashSet<string>(Keys(mem));
                if (!have.SetEquals(kv.Value.Keys)) throw Err(InvLayout);   // every column of the list gets its value
                foreach (var c in mem) ed.Add(Append(c.Value, kv.Value[c.Key]));
            }
            if (laid.NewParents.Count > 0) ed.Add(Append(v.Inv[KParents], laid.NewParents));
            if (laid.NewItems.Count > 0) ed.Add(Append(v.Inv[KItems], laid.NewItems));
            return ed;
        }

        static List<string> Tokens(JNode col)
        {
            if (col.Arr != null) return col.Arr.Select(x => x.Num ?? "").ToList();
            var d = col["$data"];
            return d != null && d.Arr != null ? d.Arr.Select(x => x.Num ?? "").ToList() : new List<string>();
        }

        static string Content(JNode col) { return col.Obj != null && col["$content"] != null ? col["$content"].Str : null; }

        /// The section read back: everything outside Lucia's and Jason's inventories byte for byte as it was; an inventory
        /// with nothing planned byte for byte; the others the old ones with exactly the planned tokens appended (laid) and
        /// main-list quantities changed (qty: row -> token), every rule of Check still holding.
        static void ReadBack(string ot, string nt, Laid[] laid, Dictionary<int, string>[] qty, bool wardrobe)
        {
            int p = 0;
            var oi = Invs(JNode.Parse(ot, ref p));
            p = 0;
            var ni = Invs(JNode.Parse(nt, ref p));
            if (oi.Count != ni.Count) throw Err(Verify);
            JNode o0 = oi[0], o1 = oi[1], n0 = ni[0], n1 = ni[1];
            if (o0.Start != n0.Start || ot.Substring(0, o0.Start) != nt.Substring(0, n0.Start)
                || ot.Substring(o0.End, o1.Start - o0.End) != nt.Substring(n0.End, n1.Start - n0.End)
                || ot.Substring(o1.End) != nt.Substring(n1.End)) throw Err(Verify);
            for (int c = 0; c < 2; c++)
            {
                JNode a = oi[c], z = ni[c];
                bool any = (laid[c] != null && laid[c].Rows > 0) || (qty[c] != null && qty[c].Count > 0);
                if (!any) { if (Raw(ot, a) != Raw(nt, z)) throw Err(Verify); continue; }
                var am = Members(ot, a, Verify); var zm = Members(nt, z, Verify);
                if (!Keys(am).SequenceEqual(Keys(zm))) throw Err(Verify);
                for (int k = 0; k < am.Count; k++)
                {
                    string key = am[k].Key;
                    JNode av = am[k].Value, zv = zm[k].Value;
                    if (key == KItems || key == KParents)
                    {
                        var add = laid[c] == null ? new List<string>() : key == KItems ? laid[c].NewItems : laid[c].NewParents;
                        if (Content(av) != Content(zv) || !Tokens(zv).SequenceEqual(Tokens(av).Concat(add))) throw Err(Verify);
                    }
                    else if (Array.IndexOf(Lists, key) >= 0)
                    {
                        var acm = Members(ot, av, Verify); var zcm = Members(nt, zv, Verify);
                        if (!Keys(acm).SequenceEqual(Keys(zcm))) throw Err(Verify);
                        Dictionary<string, List<string>> plan = null;
                        if (laid[c] != null) laid[c].Cols.TryGetValue(key, out plan);
                        for (int m = 0; m < acm.Count; m++)
                        {
                            JNode ac = acm[m].Value, zc = zcm[m].Value;
                            if ((ac.Arr != null) != (zc.Arr != null) || Content(ac) != Content(zc)) throw Err(Verify);
                            var at = Tokens(ac);
                            if (key == Lists[0] && acm[m].Key == Q && qty[c] != null)
                                foreach (var kv in qty[c]) at[kv.Key] = kv.Value;
                            List<string> add = null;
                            if (plan != null) plan.TryGetValue(acm[m].Key, out add);
                            if (!Tokens(zc).SequenceEqual(at.Concat(add ?? new List<string>()))) throw Err(Verify);
                        }
                    }
                    else if (Raw(ot, av) != Raw(nt, zv)) throw Err(Verify);
                }
                Check(nt, z, c, wardrobe);                        // every rule the game keeps still holds
            }
        }

        // ---- adding catalogue items ----

        /// Adds catalogue items: per character the ids in order (each once); what a character has is skipped.
        /// counts[c] = (added, had) is filled in.
        static byte[] AddItems(byte[] jsav, List<uint>[] want, int[][] counts)
        {
            LoadCatalog();
            for (int c = 0; c < 2; c++)
            {
                counts[c] = new[] { 0, 0 };
                if (want[c] == null) continue;
                foreach (var h in want[c])
                {
                    Cat e;
                    if (!catById.TryGetValue(h, out e) || !For(e, c)) throw Err("item " + h.ToString("x8") + " is not offered for " + SaveMoney.Who[c]);
                }
            }
            if (want.All(w => w == null || w.Count == 0)) return jsav;
            var laid = new Laid[2];
            string before = null;
            var o = SaveMore.Edit(jsav, SecInv, (t, root) =>
            {
                before = t;
                var invs = Invs(root);
                var views = new View[2];
                var rows = new List<NewRow>[2];
                for (int c = 0; c < 2; c++)
                {
                    if (want[c] == null || want[c].Count == 0) continue;
                    var v = Check(t, invs[c], c);
                    views[c] = v;
                    var seen = new HashSet<uint>();
                    rows[c] = new List<NewRow>();
                    foreach (var h in want[c])
                    {
                        if (!seen.Add(h)) continue;
                        var e = catById[h];
                        if (v.Have.Contains(h)) { counts[c][1]++; continue; }
                        if (IsPhone(e) ? !v.HasPhone : !v.HasWardrobe) throw Err(InvLayout);
                        rows[c].Add(new NewRow { List = e.List, Item = h, Slot = e.Slot, Parent = IsPhone(e) ? v.Phone : v.Wardrobe, Wear = e.List == 4 });
                        counts[c][0]++;
                    }
                    if (rows[c].Count == 0) continue;
                    if (v.Items.Count + rows[c].Count > ItemMax)
                        throw Err(SaveMoney.Who[c] + "'s inventory would pass " + ItemMax.ToString("N0", CultureInfo.InvariantCulture) + " entries (the most the game is known to write); pick fewer items");
                }
                if (rows.All(r => r == null || r.Count == 0)) return null;
                var next = new Guids(invs);
                for (int c = 0; c < 2; c++) if (rows[c] != null && rows[c].Count > 0) laid[c] = Layout(views[c], rows[c], next);   // Lucia's GUIDs first
                var ed = new List<SaveMore.Ed>();
                for (int c = 0; c < 2; c++) if (laid[c] != null) ed.AddRange(Edits(views[c], laid[c]));
                return ed;
            });
            if (o == jsav) return jsav;
            ReadBack(before, SectionText(o, SecInv), laid, new Dictionary<int, string>[2], true);
            for (int c = 0; c < 2; c++)
            {
                if (laid[c] == null) continue;
                // read again: every planned item is now there
                var j = SaveMoney.Load(o);
                string t;
                var v = Check(t = SaveMoney.Text(j, SaveMoney.Section(j, SecInv)), Invs(RootOf(t))[c], c);
                if (want[c].Any(h => !v.Have.Contains(h))) throw Err(Verify);
            }
            return o;
        }

        static JNode RootOf(string t) { int p = 0; return JNode.Parse(t, ref p); }
        static string SectionText(byte[] jsav, uint sec) { var j = SaveMoney.Load(jsav); return SaveMoney.Text(j, SaveMoney.Section(j, sec)); }

        static List<uint> Choose(string[] cats, bool gameOnly, string[] ids, int c)
        {
            LoadCatalog();
            var o = new List<uint>();
            if (cats != null)
            {
                bool all = cats.Contains("all");
                foreach (var k in cats) if (k != "all" && Array.IndexOf(SaveItemsData.Categories, k) < 0) throw Err("no item category '" + k + "'");
                foreach (var e in cat)
                    if (For(e, c) && (!gameOnly || e.Game) && ((all && e.List == 4) || cats.Contains(SaveItemsData.Categories[e.Category]))) o.Add(e.Id);
            }
            if (ids != null)
                foreach (var x in ids)
                {
                    uint h;
                    var s = x != null && x.StartsWith("0x") ? x.Substring(2) : x;
                    if (s == null || s.Length != 8 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h)) throw Err("an item id is 8 hex digits");
                    o.Add(h);
                }
            var seen = new HashSet<uint>();
            return o.Where(h => seen.Add(h)).ToList();
        }

        // ---- saved outfits (PlayerAppearance 9653b39d / PlayerSavedOutfits) ----

        sealed class Outfit
        {
            public string Id, Who, Name, Variant, Src; public int Who01; public uint Slot, Label; public int Flag; public List<KeyValuePair<uint, uint>> Kits;
        }

        static List<Outfit> outfits;
        static uint[] slotOrder, outfitOrder;
        static HashSet<uint> outfitSlots;
        const string KPlayers = "$0x32fe6867", KOutfits = "$0x05d6ce7c";
        static readonly string[] EntryKeys = { "$key", KOutfits, "$0x6a7e136d", "$0x8272bc03", "$0x5e8a4ee1", "$0x65be54f8", "$0x80f2b967", "$0xcabbe057", "$0x86a96822", "$0xfb82c1d0", "$0x3d5b2169" };
        static readonly uint[] EntryKey = { 0x072b3ff4, 0xd058819f };     // the entries' order: player_jason, player_lucia
        static readonly int[] EntryOf = { 1, 0 };                         // character (0 Lucia, 1 Jason) -> entry
        const string KitRx = @"\{""\$0x65121749"":\{""\$data"":""0x[0-9a-f]{8}""\},""\$0x3eaddcd7"":\{""\$data"":""0x[0-9a-f]{8}""\}\}";
        static readonly Regex Record = new Regex(@"\A\{""\$key"":""0x([0-9a-f]{8})"",""\$0xfb5bb20d"":\[((?:" + KitRx + "(?:," + KitRx + @")*)?)\],""\$0x890aca98"":\[\],""\$0xce95106e"":\{""\$data"":""0x([0-9a-f]{8})""\},""\$0xd690d968"":([0-9]+)\}\z", RegexOptions.CultureInvariant);
        static readonly int KeyLen = "{\"$key\":\"0x00000000\"".Length;
        const string OutLayout = "the saved outfits are not laid out as the editor expects; nothing written";

        static uint Hx(string s) { return uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture); }

        static void LoadOutfits()
        {
            if (outfits != null) return;
            slotOrder = SaveItemsData.OutfitSlotOrder.Select(x => Hx(x)).ToArray();
            outfitSlots = new HashSet<uint>(SaveItemsData.OutfitSlots.Select(x => Hx(x)));
            outfitOrder = slotOrder.Where(s => outfitSlots.Contains(s)).ToArray();
            var l = new List<Outfit>();
            foreach (var line in SaveItemsData.Outfits)
            {
                var f = line.Split('|');
                l.Add(new Outfit
                {
                    Id = f[0], Who = f[1], Who01 = f[1] == "lucia" ? 0 : 1, Slot = Hx(f[2]), Label = Hx(f[3]), Flag = int.Parse(f[4], CultureInfo.InvariantCulture),
                    Src = f[5], Variant = f[6].Length > 0 ? f[6] : null, Name = f[8].Length > 0 ? f[8] : null,
                    Kits = f[7].Split(';').Select(k => new KeyValuePair<uint, uint>(Hx(k.Split(':')[0]), Hx(k.Split(':')[1]))).ToList(),
                });
            }
            outfits = l;
        }

        static string RecordText(uint slot, List<KeyValuePair<uint, uint>> kits, uint label, int flag)
        {
            var k = string.Join(",", kits.Select(x => "{\"$0x65121749\":{\"$data\":\"0x" + x.Key.ToString("x8") + "\"},\"$0x3eaddcd7\":{\"$data\":\"0x" + x.Value.ToString("x8") + "\"}}"));
            return "{\"$key\":\"0x" + slot.ToString("x8") + "\",\"$0xfb5bb20d\":[" + k + "],\"$0x890aca98\":[],\"$0xce95106e\":{\"$data\":\"0x" + label.ToString("x8") + "\"},\"$0xd690d968\":" + flag.ToString(CultureInfo.InvariantCulture) + "}";
        }

        static string EmptyText(uint slot) { return RecordText(slot, new List<KeyValuePair<uint, uint>>(), 0, 0); }
        static string OutfitText(Outfit o, uint slot) { return RecordText(slot, o.Kits, o.Label, o.Flag); }
        static string OutfitText(Outfit o) { return OutfitText(o, o.Slot); }
        static string Body(string rec) { return rec.Substring(KeyLen); }

        /// Per character, slot -> the span of its record, after every check of outfits._layout.
        static Dictionary<uint, JNode>[] OutfitLayout(string t, JNode root)
        {
            LoadOutfits();
            try
            {
                var list = SaveMoney.Path(root, SaveMore.Code, "$0x9653b39d", KPlayers);
                if (list == null || list.Arr == null || list.Arr.Count != 2) throw Err(OutLayout);
                var o = new Dictionary<uint, JNode>[2];
                for (int e = 0; e < 2; e++)
                {
                    var mem = Members(t, list.Arr[e], OutLayout);
                    if (!Keys(mem).SequenceEqual(EntryKeys) || Raw(t, mem[0].Value) != "\"0x" + EntryKey[e].ToString("x8") + "\"") throw Err(OutLayout);
                    var recs = mem[1].Value.Arr;
                    if (recs == null || recs.Count != slotOrder.Length) throw Err(OutLayout);
                    var spans = new Dictionary<uint, JNode>();
                    for (int i = 0; i < recs.Count; i++)
                    {
                        uint slot = slotOrder[i];
                        var m = Record.Match(Raw(t, recs[i]));
                        if (!m.Success || Hx(m.Groups[1].Value) != slot) throw Err(OutLayout);
                        bool kits = m.Groups[2].Value.Length > 0, named = m.Groups[3].Value != "00000000";
                        if ((outfitSlots.Contains(slot) && kits != named) || (!outfitSlots.Contains(slot) && named) || (!kits && m.Groups[4].Value != "0")) throw Err(OutLayout);
                        spans[slot] = recs[i];
                    }
                    o[EntryOf.ToList().IndexOf(e)] = spans;
                }
                return o;
            }
            catch (SaveException) { throw Err(OutLayout); }
            catch (Exception) { throw Err(OutLayout); }
        }

        static Dictionary<uint, string> SlotsOf(string t, Dictionary<uint, JNode> spans)
        {
            var d = new Dictionary<uint, string>();
            foreach (var s in outfitOrder) d[s] = Raw(t, spans[s]);
            return d;
        }

        static uint? At(Dictionary<uint, string> recs, Outfit o)
        {
            var body = Body(OutfitText(o));
            foreach (var s in outfitOrder) if (Body(recs[s]) == body) return s;
            return null;
        }

        static string StateOf(Dictionary<uint, string> recs, Outfit o)
        {
            if (At(recs, o) != null) return "has";
            return recs.Any(kv => kv.Value == EmptyText(kv.Key)) ? "add" : "slot_in_use";
        }

        /// outfits._plan: where one character's outfits go. Returns slot -> the record it should hold.
        static Dictionary<uint, string> Plan(Dictionary<uint, string> recs, List<string> adds, List<uint> clears, Dictionary<string, uint> places,
                                             Dictionary<string, string> states, Dictionary<string, uint> where)
        {
            var byId = outfits.ToDictionary(x => x.Id);
            var target = new Dictionary<uint, string>();
            foreach (var s in clears) target[s] = EmptyText(s);
            var free = outfitOrder.Where(s => clears.Contains(s) || recs[s] == EmptyText(s)).ToList();
            var held = new HashSet<string>(recs.Where(kv => !clears.Contains(kv.Key) && kv.Value != EmptyText(kv.Key)).Select(kv => Body(kv.Value)));
            var chosen = new HashSet<uint>(places.Values);
            Action<string, uint> put = (i, slot) =>
            {
                var o = byId[i];
                free.Remove(slot);
                held.Add(Body(OutfitText(o)));
                target[slot] = OutfitText(o, slot);
                states[i] = "add"; where[i] = slot;
            };
            foreach (var i in adds.Where(x => places.ContainsKey(x)))          // 1. the player's places
            {
                if (held.Contains(Body(OutfitText(byId[i])))) states[i] = "has";
                else if (free.Contains(places[i])) put(i, places[i]);
                else states[i] = "slot_in_use";
            }
            var auto = adds.Where(x => !places.ContainsKey(x)).ToList();
            foreach (var i in auto)                                            // 2. into its own slot
            {
                uint own = byId[i].Slot;
                if (held.Contains(Body(OutfitText(byId[i])))) states[i] = "has";
                else if (free.Contains(own) && !chosen.Contains(own)) put(i, own);
            }
            foreach (var i in auto)                                            // 3. into the first free slot
            {
                if (states.ContainsKey(i)) continue;
                var avail = free.Where(s => !chosen.Contains(s)).ToList();
                if (avail.Count > 0) put(i, avail[0]);
                else states[i] = "slot_in_use";
            }
            return target;
        }

        static uint SlotKey(string sk)
        {
            uint si;
            var s = sk != null && sk.StartsWith("0x") ? sk.Substring(2) : sk;
            if (s == null || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out si)) throw Err("an outfit slot is 8 hex digits");
            if (!outfitSlots.Contains(si)) throw Err("slot " + s + " is not a saved-outfit slot");
            return si;
        }

        static byte[] ApplyOutfits(byte[] jsav, ItemsEdit e, List<string> log)
        {
            LoadOutfits();
            var adds = new List<string>[2]; var clears = new List<uint>[2]; var places = new Dictionary<string, uint>[2];
            for (int c = 0; c < 2; c++)
            {
                string who = c == 0 ? "lucia" : "jason";
                var order = outfits.Where(o => o.Who == who).Select(o => o.Id).ToList();
                adds[c] = new List<string>();
                if (e.Outfits[c] != null)
                {
                    if (e.Outfits[c].Contains("all")) adds[c] = order;
                    else
                    {
                        foreach (var x in e.Outfits[c]) if (!order.Contains(x)) throw Err("outfit " + x + " is not offered for " + SaveMoney.Who[c]);
                        adds[c] = order.Where(x => e.Outfits[c].Contains(x)).ToList();
                    }
                }
                clears[c] = new List<uint>();
                if (e.ClearOutfitSlots[c] != null)
                    clears[c] = e.ClearOutfitSlots[c].Select(x => SlotKey(x)).Distinct().OrderBy(s => Array.IndexOf(outfitOrder, s)).ToList();
                places[c] = new Dictionary<string, uint>();
                if (e.PlaceOutfits[c] != null)
                {
                    foreach (var kv in e.PlaceOutfits[c]) places[c][kv.Key] = SlotKey(kv.Value);
                    if (places[c].Keys.Any(x => !adds[c].Contains(x)) || places[c].Values.Distinct().Count() != places[c].Count)
                        throw Err("each placed outfit must be one being added, one to a slot");
                }
            }
            if (adds.All(x => x.Count == 0) && clears.All(x => x.Count == 0)) return jsav;
            var byId = outfits.ToDictionary(x => x.Id);
            var t0 = SectionText(jsav, SecLooks);
            var spans0 = OutfitLayout(t0, RootOf(t0));
            var writes = new Dictionary<uint, string>[2];
            var added = new List<KeyValuePair<string, uint>>[2];
            for (int c = 0; c < 2; c++)
            {
                writes[c] = new Dictionary<uint, string>(); added[c] = new List<KeyValuePair<string, uint>>();
                if (adds[c].Count == 0 && clears[c].Count == 0) continue;
                var recs = SlotsOf(t0, spans0[c]);
                var states = new Dictionary<string, string>(); var where = new Dictionary<string, uint>();
                var target = Plan(recs, adds[c], clears[c], places[c], states, where);
                foreach (var kv in target) if (kv.Value != recs[kv.Key]) writes[c][kv.Key] = kv.Value;
                foreach (var i in adds[c]) { uint s; if (where.TryGetValue(i, out s) && target[s] != recs[s]) added[c].Add(new KeyValuePair<string, uint>(i, s)); }
                int skipped = adds[c].Count(i => !where.ContainsKey(i) && states.ContainsKey(i) && states[i] == "slot_in_use");
                if (skipped > 0) log.Add(SaveMoney.Who[c] + ": " + skipped + " saved outfits skipped (no empty outfit slot left)");
            }
            if (writes.All(w => w.Count == 0)) return jsav;
            // 1. the catalogue garments of the outfits being written that the character lacks, through the items' own add path
            LoadCatalog();
            var need = new List<uint>[2];
            for (int c = 0; c < 2; c++)
            {
                need[c] = new List<uint>();
                foreach (var a in added[c])
                    foreach (var k in byId[a.Key].Kits)
                    {
                        Cat ce;
                        if (catById.TryGetValue(k.Key, out ce) && For(ce, c) && !need[c].Contains(k.Key)) need[c].Add(k.Key);
                    }
            }
            var b1 = jsav;
            var gcount = new int[2][];
            if (need.Any(x => x.Count > 0))
            {
                b1 = AddItems(jsav, need, gcount);
                for (int c = 0; c < 2; c++) if (gcount[c] != null && gcount[c][0] > 0) log.Add(SaveMoney.Who[c] + ": " + gcount[c][0] + " garments added for saved outfits");
            }
            // 2. the records, each replaced by its exact text
            string before = null;
            var o2 = SaveMore.Edit(b1, SecLooks, (t, root) =>
            {
                if (t != t0) throw Err(Verify);
                before = t;
                var spans = OutfitLayout(t, root);
                var ed = new List<SaveMore.Ed>();
                for (int c = 0; c < 2; c++)
                    foreach (var kv in writes[c]) ed.Add(SaveMore.Set(spans[c][kv.Key], kv.Value));
                return ed;
            });
            // read back: laid out as before, exactly the planned records replaced, the rest byte for byte
            var t2 = SectionText(o2, SecLooks);
            var n = OutfitLayout(t2, RootOf(t2));
            var ol = SaveMoney.Path(RootOf(before), SaveMore.Code, "$0x9653b39d", KPlayers);
            var nl = SaveMoney.Path(RootOf(t2), SaveMore.Code, "$0x9653b39d", KPlayers);
            if (ol.Start != nl.Start || before.Substring(0, ol.Start) != t2.Substring(0, nl.Start) || before.Substring(ol.End) != t2.Substring(nl.End)) throw Err(Verify);
            var sb = new StringBuilder();
            var ob = new StringBuilder();
            for (int c = 0; c < 2; c++)
                foreach (var s in slotOrder)
                {
                    string want;
                    var old = Raw(before, spans0[c][s]);
                    if (!writes[c].TryGetValue(s, out want)) want = old;
                    if (Raw(t2, n[c][s]) != want) throw Err(Verify);
                }
            // and nothing between the records changed: the list's text is the old one with those records replaced
            var rebuilt = new StringBuilder(before.Substring(ol.Start, ol.End - ol.Start));
            var all = new List<KeyValuePair<JNode, string>>();
            for (int c = 0; c < 2; c++) foreach (var kv in writes[c]) all.Add(new KeyValuePair<JNode, string>(spans0[c][kv.Key], kv.Value));
            foreach (var kv in all.OrderByDescending(x => x.Key.Start)) { rebuilt.Remove(kv.Key.Start - ol.Start, kv.Key.End - kv.Key.Start); rebuilt.Insert(kv.Key.Start - ol.Start, kv.Value); }
            if (rebuilt.ToString() != t2.Substring(nl.Start, nl.End - nl.Start)) throw Err(Verify);
            for (int c = 0; c < 2; c++)
            {
                var cleared = writes[c].Where(kv => kv.Value == EmptyText(kv.Key)).Select(kv => kv.Key.ToString("x8")).OrderBy(x => x).ToList();
                if (cleared.Count > 0) log.Add(SaveMoney.Who[c] + ": saved outfit slots cleared: " + string.Join(", ", cleared));
                if (added[c].Count > 0)
                    log.Add(SaveMoney.Who[c] + ": saved outfits added: " + string.Join(", ", added[c].Select(a => OutfitName(byId[a.Key], c))));
            }
            return o2;
        }

        static string OutfitName(Outfit o, int c)
        {
            if (o.Name == null)
            {
                int n = outfits.Where(x => x.Who01 == c).ToList().IndexOf(o) + 1;
                return "Outfit " + n;
            }
            return o.Variant != null ? o.Name + " (" + o.Variant.Replace('_', ' ') + ")" : o.Name;
        }

        // ---- consumables (the pocket) ----

        static readonly string[] ConsKey = { "adrenaline", "zombix", "cigarettes", "cigar", "vape", "joint", "manifestick", "manifestick_pure" };
        static readonly string[] ConsItem =
        {
            "consumable_pocket_bullshark_001", "consumable_pocket_pills_001", "consumable_pocket_cigarettes_001", "consumable_pocket_cigars_001",
            "consumable_pocket_vape_001", "consumable_pocket_weed_420", "consumable_pocket_manifestick_001", "consumable_pocket_manifestick_002",
        };
        static readonly string[] ConsLabel = { "Adrenaline", "Zombix", "Cigarettes", "Macizo Cigar", "Driip Vape", "Joint", "Manifestick", "Manifestick Pure" };
        static readonly int[] ConsMost = { 3, 5, 40, 3, 2, 1, 5, 5 };
        const string ConsLayout = "the consumables are not laid out as the editor expects; nothing written";

        /// consumables._State: each consumable's pocket row (index -> (row position, quantity)).
        static Dictionary<int, KeyValuePair<int, long>> Pocket(View v)
        {
            var hashes = ConsItem.Select(x => SaveCodec.Joaat(x)).ToList();
            var o = new Dictionary<int, KeyValuePair<int, long>>();
            foreach (var r in v.Rows)
            {
                int k = hashes.IndexOf(r.Item);
                if (k < 0 || r.Slot != PocketSlot) continue;               // other items, and a consumable kept elsewhere
                if (r.List != 1 || r.ParentGuid != v.Root || o.ContainsKey(k)) throw Err(ConsLayout);
                long q = Lg(v.MainQty[r.Pos], ConsLayout);
                if (q < 1) throw Err(ConsLayout);
                o[k] = new KeyValuePair<int, long>(r.Pos, q);
            }
            return o;
        }

        static View ConsCheck(string t, JNode inv, int c)
        {
            try { return Check(t, inv, c, false); }                    // consumables._State: guns._view's rules only
            catch (SaveException x) { if (x.Message == InvLayout) throw Err(ConsLayout); throw; }
        }

        static byte[] ApplyConsumables(byte[] jsav, string[][] want, List<string> log)
        {
            var ks = new List<int>[2];
            for (int c = 0; c < 2; c++)
            {
                if (want[c] == null) continue;
                foreach (var x in want[c]) if (x != "all" && Array.IndexOf(ConsKey, x) < 0) throw Err("no consumable '" + x + "'");
                ks[c] = Enumerable.Range(0, ConsKey.Length).Where(k => want[c].Contains("all") || want[c].Contains(ConsKey[k])).ToList();
            }
            if (ks.All(x => x == null || x.Count == 0)) return jsav;
            var before = new Dictionary<int, KeyValuePair<int, long>>[2];
            var raise = new Dictionary<int, string>[2];
            var add = new List<int>[2];
            string t0 = null;
            // 1. the quantities of the rows the characters have, in place
            var o = SaveMore.Edit(jsav, SecInv, (t, root) =>
            {
                t0 = t;
                var invs = Invs(root);
                var ed = new List<SaveMore.Ed>();
                for (int c = 0; c < 2; c++)
                {
                    if (ks[c] == null || ks[c].Count == 0) continue;
                    var v = ConsCheck(t, invs[c], c);
                    var pocket = Pocket(v);
                    before[c] = pocket;
                    raise[c] = new Dictionary<int, string>(); add[c] = new List<int>();
                    foreach (var k in ks[c])
                    {
                        KeyValuePair<int, long> row;
                        if (!pocket.TryGetValue(k, out row)) add[c].Add(k);
                        else if (row.Value < ConsMost[k])
                        {
                            var q = v.MainQty[row.Key];
                            if (q.Num != SaveMore.Fmt(row.Value)) throw Err(Verify);
                            raise[c][row.Key] = SaveMore.Fmt((long)ConsMost[k]);
                            ed.Add(SaveMore.Set(q, SaveMore.Fmt((long)ConsMost[k])));
                        }
                    }
                    if ((add[c].Count > 0 || raise[c].Count > 0) && v.Items.Count + add[c].Count > ItemMax)   // consumables.apply: item_limit
                        throw Err(SaveMoney.Who[c] + "'s inventory would pass " + ItemMax.ToString("N0", CultureInfo.InvariantCulture) + " entries");
                }
                return ed;
            });
            if (o != jsav) ReadBack(t0, SectionText(o, SecInv), new Laid[2], raise, false);
            // 2. the new rows, appended as the items are (Lucia's GUIDs first, then Jason's)
            var laid = new Laid[2];
            string t1 = null;
            if (add.Any(x => x != null && x.Count > 0))
            {
                var o2 = SaveMore.Edit(o, SecInv, (t, root) =>
                {
                    t1 = t;
                    var invs = Invs(root);
                    var next = new Guids(invs);
                    var ed = new List<SaveMore.Ed>();
                    for (int c = 0; c < 2; c++)
                    {
                        if (add[c] == null || add[c].Count == 0) continue;
                        var v = ConsCheck(t, invs[c], c);
                        var rows = add[c].Select(k => new NewRow { List = 1, Item = SaveCodec.Joaat(ConsItem[k]), Slot = PocketSlot, Parent = v.Root, Qty = ConsMost[k] }).ToList();
                        laid[c] = Layout(v, rows, next);
                        ed.AddRange(Edits(v, laid[c]));
                    }
                    return ed;
                });
                ReadBack(t1, SectionText(o2, SecInv), laid, new Dictionary<int, string>[2], false);
                o = o2;
            }
            // read again: each chosen consumable at the most now, or as it was above it
            var tt = SectionText(o, SecInv);
            var iv = Invs(RootOf(tt));
            for (int c = 0; c < 2; c++)
            {
                if (ks[c] == null || ks[c].Count == 0) continue;
                var after = Pocket(ConsCheck(tt, iv[c], c));
                foreach (var k in ks[c])
                {
                    KeyValuePair<int, long> a, b;
                    long was = before[c].TryGetValue(k, out b) ? b.Value : 0;
                    if (!after.TryGetValue(k, out a) || a.Value != Math.Max(was, ConsMost[k])) throw Err(Verify);
                    if (was < ConsMost[k]) log.Add(SaveMoney.Who[c] + " " + ConsLabel[k] + ": " + was + " -> " + ConsMost[k] + (was == 0 && !before[c].ContainsKey(k) ? " (row added)" : ""));
                }
            }
            return o;
        }

        // ---- read ----

        public static ItemsState Read(byte[] jsav)
        {
            var s = new ItemsState();
            SaveMoney.Jsav j = null;
            try { j = SaveMoney.Load(jsav); } catch (Exception) { s.Problem[0] = s.Problem[1] = s.OutfitsProblem[0] = s.OutfitsProblem[1] = s.ConsumablesProblem[0] = s.ConsumablesProblem[1] = "not a save the editor can read"; return s; }
            var views = new View[2];
            string it = null;
            List<JNode> invs = null;
            try { it = SaveMoney.Text(j, SaveMoney.Section(j, SecInv)); invs = Invs(RootOf(it)); }
            catch (Exception) { s.Problem[0] = s.Problem[1] = InvLayout; }
            try { LoadCatalog(); LoadOutfits(); }
            catch (Exception) { s.Problem[0] = s.Problem[1] = "the item data did not load"; return s; }
            for (int c = 0; c < 2 && invs != null; c++)
            {
                try
                {
                    var v = Check(it, invs[c], c);
                    views[c] = v;
                    s.Items[c] = v.Items.Count;
                    s.ItemsFree[c] = Math.Max(0, ItemMax - v.Items.Count);
                    for (int k = 0; k < SaveItemsData.Categories.Length; k++)
                    {
                        var mine = cat.Where(e => e.Category == k && For(e, c)).ToList();
                        if (mine.Count == 0) continue;
                        s.Categories[c].Add(new ItemsCategory
                        {
                            Key = SaveItemsData.Categories[k], Total = mine.Count, Owned = mine.Count(e => v.Have.Contains(e.Id)),
                            GameTotal = mine.Count(e => e.Game), GameOwned = mine.Count(e => e.Game && v.Have.Contains(e.Id)),
                        });
                    }
                    var ward = cat.Where(e => e.List == 4 && For(e, c)).ToList();
                    s.WardrobeTotal[c] = ward.Count;
                    s.WardrobeOwned[c] = ward.Count(e => v.Have.Contains(e.Id));
                    s.HasWardrobe[c] = v.HasWardrobe; s.HasPhone[c] = v.HasPhone;
                    if (!v.HasWardrobe) s.Problem[c] = "no wardrobe container in " + SaveMoney.Who[c] + "'s inventory";
                }
                catch (Exception x) { s.Problem[c] = x is SaveException ? x.Message : InvLayout; }
                try
                {
                    var v = views[c] ?? ConsCheck(it, invs[c], c);
                    var pocket = Pocket(v);
                    for (int k = 0; k < ConsKey.Length; k++)
                    {
                        KeyValuePair<int, long> row;
                        bool has = pocket.TryGetValue(k, out row);
                        long val = has ? row.Value : 0;
                        s.Consumables[c].Add(new ItemsConsumable
                        {
                            Key = ConsKey[k], Label = ConsLabel[k], Value = val, Max = ConsMost[k],
                            State = !has ? "add" : val < ConsMost[k] ? "raise" : val == ConsMost[k] ? "full" : "over",
                        });
                    }
                }
                catch (Exception x) { s.ConsumablesProblem[c] = x is SaveException && x.Message != InvLayout ? x.Message : ConsLayout; s.Consumables[c].Clear(); }
            }
            if (invs == null) s.ConsumablesProblem[0] = s.ConsumablesProblem[1] = ConsLayout;
            try
            {
                var lt = SaveMoney.Text(j, SaveMoney.Section(j, SecLooks));
                var spans = OutfitLayout(lt, RootOf(lt));
                for (int c = 0; c < 2; c++)
                {
                    var recs = SlotsOf(lt, spans[c]);
                    var empty = new HashSet<uint>(recs.Where(kv => kv.Value == EmptyText(kv.Key)).Select(kv => kv.Key));
                    s.OutfitSlotsFree[c] = empty.Count;
                    s.OutfitSlotsInUse[c] = outfitSlots.Count - empty.Count;
                    int n = 0;
                    var hasBy = new Dictionary<uint, string>();
                    foreach (var o in outfits.Where(x => x.Who01 == c))
                    {
                        n++;
                        var at = At(recs, o);
                        if (at != null && !hasBy.ContainsKey(at.Value)) hasBy[at.Value] = o.Id;
                        var catG = o.Kits.Select(k => k.Key).Where(g => { Cat ce; return catById.TryGetValue(g, out ce) && For(ce, c); }).ToList();
                        s.Outfits[c].Add(new ItemsOutfit
                        {
                            Id = o.Id, Name = o.Name, Variant = o.Variant, Number = n, Source = o.Src, Tested = o.Src == "leonida",
                            Slot = o.Slot.ToString("x8"), State = StateOf(recs, o), At = at != null ? at.Value.ToString("x8") : null,
                            Garments = o.Kits.Count, CatalogGarments = catG.Count,
                            OwnedGarments = views[c] != null ? catG.Count(g => views[c].Have.Contains(g)) : -1,
                        });
                    }
                    foreach (var sl in outfitSlots.OrderBy(x => x))
                    {
                        string h;
                        s.OutfitSlots[c].Add(new ItemsOutfitSlot { Slot = sl.ToString("x8"), Empty = empty.Contains(sl), Has = hasBy.TryGetValue(sl, out h) ? h : null });
                    }
                }
            }
            catch (Exception x)
            {
                s.OutfitsProblem[0] = s.OutfitsProblem[1] = x is SaveException ? x.Message : OutLayout;
                s.Outfits[0].Clear(); s.Outfits[1].Clear(); s.OutfitSlots[0].Clear(); s.OutfitSlots[1].Clear();
            }
            return s;
        }

        // ---- write ----

        public static byte[] Apply(byte[] jsav, ItemsEdit e, List<string> log)
        {
            if (e == null || !e.Any) return jsav;
            try
            {
                var o = jsav;
                var want = new List<uint>[2];
                for (int c = 0; c < 2; c++)
                    if (e.Categories[c] != null || e.Items[c] != null) want[c] = Choose(e.Categories[c], e.GameOnly, e.Items[c], c);
                if (want.Any(w => w != null && w.Count > 0))
                {
                    var counts = new int[2][];
                    o = AddItems(o, want, counts);
                    for (int c = 0; c < 2; c++)
                        if (counts[c] != null && counts[c][0] > 0)
                            log.Add(SaveMoney.Who[c] + ": " + counts[c][0] + " items added" + (counts[c][1] > 0 ? " (" + counts[c][1] + " already there)" : ""));
                }
                // Save Garage's order (savedit.apply): the items, then the consumables, then the saved outfits (whose
                // garments are added last, so the new rows' GUIDs and Items entries come out as Save Garage writes them)
                if (e.Consumables.Any(x => x != null)) o = ApplyConsumables(o, e.Consumables, log);
                if (e.Outfits.Any(x => x != null) || e.ClearOutfitSlots.Any(x => x != null) || e.PlaceOutfits.Any(x => x != null)) o = ApplyOutfits(o, e, log);
                return o;
            }
            catch (SaveException) { throw; }
            catch (Exception) { throw new SaveException("the wardrobe is not laid out as the editor expects; nothing written"); }
        }
    }
}
