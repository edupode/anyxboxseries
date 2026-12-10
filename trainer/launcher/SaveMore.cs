// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's other options, beside the money: each character's strength, cardio and focus levels, skills and
// special meter, and the consumables they carry; health, armour, the time of day, the relationship and the map.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, and which values the
// game writes, are as Save Garage found them on game-written saves (engine/levels.py, player.py, world.py,
// consumables.py and fog.py, GPL-3.0 with the additional terms in its NOTICE). This is a modified version, not Save
// Garage, and NotHGM does not make, check or support it. Like SaveMoney, every value is changed in place in the text,
// its old token read first; nothing else of the save is written again.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    /// A consumable a character carries.
    public sealed class Consumable
    {
        public string Name;
        public long Qty;
        public int Most;
    }

    /// What the options read from a save; -1 (or null) where the save does not have it where expected.
    public sealed class MoreState
    {
        public int[][] Levels = new int[2][];          // [character][strength, cardio, focus], counted from 0
        public int[] Skills = { -1, -1 };              // the lowest of the skills
        public int[] Special = { -1, -1 };             // the special meter
        public List<Consumable>[] Carried = { new List<Consumable>(), new List<Consumable>() };
        public int Rel = -1, RelLow, RelCap;
        public bool RelLocked;
        public double Health = -1;
        public double Armour = -1, ArmourMax;
        public int Hour = -1, Minute;
        public int MapHave = -1, MapMissing;
        public double[] Start;                         // where the save loads the player: x, y, z (null if not found)
    }

    /// The changes asked for; what is left as it is stays as it was.
    public sealed class MoreEdit
    {
        public int[][] Levels = new int[2][];
        public bool[] Skills = new bool[2], Special = new bool[2], Consumables = new bool[2];
        public int Rel = -1;
        public double Health = -1;
        public bool Armour, Map;
        public int Hour = -1, Minute = -1;
        public double[] Start;                         // a new start point: x, y, z

        public bool Any
        {
            get
            {
                return Levels.Any(x => x != null) || Skills.Any(x => x) || Special.Any(x => x) || Consumables.Any(x => x)
                    || Rel >= 0 || Health >= 0 || Armour || Map || Hour >= 0 || Start != null;
            }
        }
    }

    public static class SaveMore
    {
        internal const string Code = "$0x7a47cb05", Script = "$0x24d043f2";
        const uint SecPhysique = 0x46f14889, SecStat = 0x0635cbd9, SecChar = 0x22a87829, SecLooks = 0x9653b39d,
                   SecPed = 0xe528fe31, SecSimple = 0x765fb4e3, SecPersist = 0x5399d3f4, SecSpawn = 0xec2a7ce9,
                   SecFog = 0x6ac593ca, SecInv = 0xd3f59a5e;

        // ScriptCharacterPhysique: one record per character, three level / points pairs, strength progress in quarters.
        static readonly string[] Record = { "$0x149f1b42", "$0x6e3c5198" };
        static readonly string[] LevelKey = { "$0x2c4379f2", "$0x381bd0ae", "$0xd3de8c6b" };
        static readonly string[] PointsKey = { "$0x6d5fdcac", "$0xbbacaf36", "$0x168792d9" };
        const string Progress = "$0x98a91935";
        public static readonly int[] LevelMax = { 4, 3, 3 };            // five strength levels, four of cardio and focus
        static readonly string[] StatAttr = { "muscle", "cardio", "focus" };
        static readonly string[] Owner = { "charlucia", "charjason" };

        // PlayerCharacter: an attribute set per character (by name), 37 ints; skills and the special meter in it.
        static readonly int[] SkillSlots = { 9, 10, 13, 14, 15, 19, 20, 35 };
        const int SpecialSlot = 24, SkillTop = 99, SpecialTop = 100;
        static readonly string[] CharName = { "lucia", "jason" };

        // The consumables a character carries in the pocket, each to the most the game has written on its own rows.
        static readonly string[] ConsumableItem =
        {
            "consumable_pocket_bullshark_001", "consumable_pocket_pills_001", "consumable_pocket_cigarettes_001",
            "consumable_pocket_cigars_001", "consumable_pocket_vape_001", "consumable_pocket_weed_420",
            "consumable_pocket_manifestick_001", "consumable_pocket_manifestick_002",
        };
        static readonly string[] ConsumableLabel = { "Adrenaline", "Zombix", "Cigarettes", "Macizo Cigar", "Driip Vape", "Joint", "Manifestick", "Manifestick Pure" };
        static readonly int[] ConsumableMost = { 3, 5, 40, 3, 2, 1, 5, 5 };

        public const double HealthMax = 250;
        public const int MapTotal = 889;

        internal sealed class Ed { public int Start, End; public string Value; }

        internal static string Fmt(long v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// A float the way the game writes it: "100.0", "165.440033".
        internal static string Fmt(double v)
        {
            return Math.Abs(v - Math.Round(v)) < 1e-9 ? Math.Round(v).ToString("0", CultureInfo.InvariantCulture) + ".0" : v.ToString("0.0#####", CultureInfo.InvariantCulture);
        }

        internal static double Dbl(JNode n) { return n != null && n.Num != null ? double.Parse(n.Num, CultureInfo.InvariantCulture) : double.NaN; }
        internal static bool IsInt(JNode n) { return n != null && n.Num != null && n.Num.Length > 0 && n.Num.All(c => c == '-' || char.IsDigit(c)); }

        internal static uint Hex(JNode n)
        {
            if (n == null) return 0;
            var s = n.Str ?? (n["$data"] != null ? n["$data"].Str : null);
            if (s == null) return n.Num != null ? (uint)(n.Long() & 0xffffffff) : 0;
            uint v;
            return s.StartsWith("0x") && uint.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        internal static JNode Root(SaveMoney.Jsav j, uint sec, out string text)
        {
            text = SaveMoney.Text(j, SaveMoney.Section(j, sec));
            int p = 0;
            return JNode.Parse(text, ref p);
        }

        /// Section `sec` changed by `make` (edits of its text); the whole section must still read after.
        internal static byte[] Edit(byte[] jsav, uint sec, Func<string, JNode, List<Ed>> make)
        {
            var j = SaveMoney.Load(jsav);
            int si = SaveMoney.Section(j, sec);
            var text = SaveMoney.Text(j, si);
            int p = 0;
            var root = JNode.Parse(text, ref p);
            var edits = make(text, root);
            if (edits == null || edits.Count == 0) return jsav;
            var sb = new StringBuilder(text);
            foreach (var e in edits.OrderByDescending(x => x.Start))
            {
                sb.Remove(e.Start, e.End - e.Start);
                sb.Insert(e.Start, e.Value);
            }
            var nt = sb.ToString();
            try { int q = 0; JNode.Parse(nt, ref q); }
            catch (Exception) { throw new SaveException("an edit left a section that does not read; nothing written"); }
            return SaveMoney.Replace(j, si, nt);
        }

        internal static Ed Set(JNode n, string v) { return new Ed { Start = n.Start, End = n.End, Value = v }; }

        // ---- stats (currentlevel and the level-up counters) ----

        /// The value node of a stat row: base name, qualifier and owner (1 Lucia, 2 Jason), in any of the stat groups.
        internal static JNode StatRow(JNode root, string name, string qual, int owner)
        {
            var st = SaveMoney.Path(root, Code, "$0x0635cbd9");
            if (st == null) return null;
            var names = st["$0x50983a95"] != null ? st["$0x50983a95"].Items().Select(x => SaveMoney.U(x)).ToList() : new List<uint>();
            var quals = st["$0x592f1d24"] != null ? st["$0x592f1d24"].Items().Select(x => SaveMoney.U(x)).ToList() : new List<uint>();
            int ni = names.IndexOf(SaveCodec.Joaat(name)), qi = quals.IndexOf(SaveCodec.Joaat(qual));
            if (ni < 0 || qi < 0) return null;
            foreach (var g in st.Obj.Values)
            {
                if (g.Obj == null || g["$0x92f37a48"] == null || g["$0x4d20ff5b"] == null || g["$0x46be9d78"] == null || g["$0x450ce2f0"] == null) continue;
                var ids = g["$0x92f37a48"].Items(); var qs = g["$0x4d20ff5b"].Items(); var ow = g["$0x46be9d78"].Items(); var vals = g["$0x450ce2f0"].Items();
                for (int r = 0; r < ids.Count && r < qs.Count && r < ow.Count && r < vals.Count; r++)
                    if (ids[r].Long() == ni && qs[r].Long() == qi && ow[r].Long() == owner) return vals[r];
            }
            return null;
        }

        // ---- read ----

        public static MoreState Read(byte[] jsav)
        {
            var s = new MoreState();
            var j = SaveMoney.Load(jsav);
            string t;
            Try(() =>
            {
                var ph = SaveMoney.Path(Root(j, SecPhysique, out t), Script, "$0x46f14889", "$0x45a134ec");
                for (int c = 0; c < 2; c++)
                {
                    var r = ph != null ? ph[Record[c]] : null;
                    if (r == null) continue;
                    var lv = new int[3];
                    bool ok = true;
                    for (int a = 0; a < 3; a++) { var n = r[LevelKey[a]]; if (!IsInt(n)) ok = false; else lv[a] = (int)n.Long(); }
                    if (ok) s.Levels[c] = lv;
                }
            });
            Try(() =>
            {
                var root = Root(j, SecChar, out t);
                var ch = SaveMoney.Path(root, Code, "$0x22a87829");
                for (int c = 0; c < 2; c++)
                {
                    var at = Attrs(ch, c);
                    if (at == null) continue;
                    s.Skills[c] = (int)SkillSlots.Min(i => at[i].Long());
                    s.Special[c] = (int)at[SpecialSlot].Long();
                }
                if (ch != null && IsInt(ch["$0xab1347a3"]) && IsInt(ch["$0xe32a3fbf"]) && IsInt(ch["$0x41319109"]))
                {
                    s.Rel = (int)ch["$0xab1347a3"].Long(); s.RelLow = (int)ch["$0xe32a3fbf"].Long(); s.RelCap = (int)ch["$0x41319109"].Long();
                    s.RelLocked = (ch["$0x5a51aa09"] != null && ch["$0x5a51aa09"].Num == "true") || (ch["$0xa166f47a"] != null && ch["$0xa166f47a"].Num == "true");
                }
            });
            Try(() =>
            {
                JNode ir; var invs = SaveMoney.Inventories(SaveMoney.Text(j, SaveMoney.Section(j, SecInv)), out ir);
                for (int c = 0; c < 2 && c < invs.Count; c++)
                {
                    if (invs[c] == null) continue;
                    foreach (var r in Pocket(invs[c]))
                        s.Carried[c].Add(new Consumable { Name = ConsumableLabel[r.Key], Qty = invs[c].Qty[r.Value].Long(), Most = ConsumableMost[r.Key] });
                }
            });
            Try(() =>
            {
                var h = SaveMoney.Path(Root(j, SecPed, out t), Code, "$0xe528fe31", "$0x0834e1d0");
                if (h != null && h.Num != null) s.Health = Dbl(h);
            });
            Try(() =>
            {
                double cur = 0, max = 0;
                foreach (var part in ArmourParts(Root(j, SecLooks, out t))) { cur += Dbl(part["$0x45b925e3"]); max += Dbl(part["$0x9f8e2fa0"]); }
                s.Armour = cur; s.ArmourMax = max;
            });
            Try(() =>
            {
                var sm = SaveMoney.Path(Root(j, SecSimple, out t), Code, "$0x765fb4e3");
                if (sm != null && IsInt(sm["$0xc8893d05"]) && IsInt(sm["$0xfb8c5018"])) { s.Hour = (int)sm["$0xc8893d05"].Long(); s.Minute = (int)sm["$0xfb8c5018"].Long(); }
            });
            Try(() =>
            {
                var have = Regions(Root(j, SecFog, out t));
                if (have == null) return;
                s.MapHave = have.Count;
                s.MapMissing = Known().Count(k => !have.Contains(k.Key));
            });
            Try(() =>
            {
                var p = StartPoint(Root(j, SecSpawn, out t));
                if (p != null) s.Start = new[] { Dbl(p["$x"]), Dbl(p["$y"]), Dbl(p["$z"]) };
            });
            return s;
        }

        /// The start section's point (x, y, z), or null when it is not as expected.
        static JNode StartPoint(JNode root)
        {
            var p = SaveMoney.Path(root, Script, "$0xec2a7ce9", "$0x45a134ec", "$0xdee94c27", "$0x2118c848");
            return p != null && new[] { "$x", "$y", "$z" }.All(k => p[k] != null && p[k].Num != null) ? p : null;
        }

        /// The place a start point may be put: the map's extent with room, and from under the sea to high up.
        public static bool StartAllowed(double x, double y, double z)
        {
            return !double.IsNaN(x) && !double.IsNaN(y) && !double.IsNaN(z) && Math.Abs(x) <= 12000 && Math.Abs(y) <= 12000 && z >= -100 && z <= 2500;
        }

        /// A coordinate the way the game writes them in this section: six decimals ("-1841.139038").
        static string Coord(double v) { return v.ToString("0.000000", CultureInfo.InvariantCulture); }

        static void Try(Action a) { try { a(); } catch (SaveException) { } catch (Exception) { } }

        /// A character's 37 attributes, or null.
        static List<JNode> Attrs(JNode ch, int c)
        {
            var sets = ch != null ? ch["$0xdad204f6"] : null;
            if (sets == null) return null;
            var mine = sets.Items().Where(x => x.Obj != null && Hex(x["$0xacec22be"]) == SaveCodec.Joaat(CharName[c])).ToList();
            if (mine.Count != 1) return null;
            var at = mine[0]["$0x749dbb9e"];
            var list = at != null ? at.Items() : null;
            return list != null && list.Count == 37 && list.All(IsInt) ? list : null;
        }

        static IEnumerable<JNode> ArmourParts(JNode root)
        {
            var outfits = SaveMoney.Path(root, Code, "$0x9653b39d", "$0x32fe6867");
            if (outfits == null) yield break;
            foreach (var o in outfits.Items())
            {
                var parts = o["$0x5e8a4ee1"];
                if (parts == null) continue;
                foreach (var p in parts.Items())
                    if (p.Obj != null && p["$0x45b925e3"] != null && p["$0x9f8e2fa0"] != null && p["$0x45b925e3"].Num != null && p["$0x9f8e2fa0"].Num != null) yield return p;
            }
        }

        /// The consumables in a character's pocket: (which, row).
        static List<KeyValuePair<int, int>> Pocket(SaveMoney.Inv v)
        {
            var o = new List<KeyValuePair<int, int>>();
            uint pocket = SaveCodec.Joaat("slotid_pocket");
            var hashes = ConsumableItem.Select(x => SaveCodec.Joaat(x)).ToList();
            int n = Math.Min(v.Item.Count, Math.Min(v.Slot.Count, v.Qty.Count));
            for (int r = 0; r < n; r++)
            {
                int k = hashes.IndexOf(SaveMoney.U(v.Item[r]));
                if (k >= 0 && SaveMoney.U(v.Slot[r]) == pocket && IsInt(v.Qty[r])) o.Add(new KeyValuePair<int, int>(k, r));
            }
            return o;
        }

        /// The map's regions Save Garage lists: id -> type (2 named, 1 a cell).
        static Dictionary<uint, int> Known()
        {
            var d = new Dictionary<uint, int>();
            foreach (var n in SaveMapData.Named) d[SaveCodec.Joaat(n)] = 2;
            foreach (var c in SaveMapData.Cells) d[c] = 1;
            return d;
        }

        /// The regions the save has revealed, or null when the section is not as expected.
        static HashSet<uint> Regions(JNode root)
        {
            var fog = SaveMoney.Path(root, Code, "$0x6ac593ca");
            if (fog == null || fog["$0x3521b964"] == null || fog["$0x3521b964"].Num != "9" || fog["$0x31bfd061"] == null || fog["$0x31bfd061"].Arr == null) return null;
            var have = new HashSet<uint>();
            foreach (var e in fog["$0x31bfd061"].Arr)
            {
                if (e.Obj == null || e.Obj.Count != 2 || !IsInt(e["$0xbf2c8a79"]) || !IsInt(e["$0x9e96c714"])) return null;
                have.Add((uint)e["$0xbf2c8a79"].Long());
            }
            return have;
        }

        // ---- write ----

        public static byte[] Apply(byte[] jsav, MoreEdit e, List<string> log)
        {
            var o = jsav;
            for (int c = 0; c < 2; c++) if (e.Levels[c] != null) o = SetLevels(o, c, e.Levels[c], log);
            if (e.Skills.Any(x => x) || e.Special.Any(x => x) || e.Rel >= 0) o = SetChar(o, e, log);
            if (e.Consumables.Any(x => x)) o = FillConsumables(o, e.Consumables, log);
            if (e.Health >= 0)
            {
                if (e.Health < 1 || e.Health > HealthMax) throw new SaveException("health from 1 to 250");
                o = Edit(o, SecPed, (t, root) =>
                {
                    var h = SaveMoney.Path(root, Code, "$0xe528fe31", "$0x0834e1d0");
                    if (h == null || h.Num == null) throw new SaveException("health is not where the editor expects it");
                    if (Math.Abs(Dbl(h) - e.Health) < 1e-6) return null;
                    log.Add("health: " + h.Num + " -> " + Fmt(e.Health));
                    return new List<Ed> { Set(h, Fmt(e.Health)) };
                });
            }
            if (e.Armour)
                o = Edit(o, SecLooks, (t, root) =>
                {
                    var ed = new List<Ed>();
                    foreach (var p in ArmourParts(root))
                    {
                        double cur = Dbl(p["$0x45b925e3"]), max = Dbl(p["$0x9f8e2fa0"]);
                        if (max > cur) ed.Add(Set(p["$0x45b925e3"], p["$0x9f8e2fa0"].Num));
                    }
                    if (ed.Count > 0) log.Add("armour filled (" + ed.Count + " parts)");
                    return ed;
                });
            if (e.Hour >= 0) o = SetTime(o, e.Hour, e.Minute, log);
            if (e.Map) o = RevealMap(o, log);
            if (e.Start != null) o = SetStart(o, e.Start, log);
            return o;
        }

        /// Where the save loads the player, in both places the game keeps it: the start section's point and the
        /// player's own position (the same three numbers in game-written saves). Nothing else of either changes.
        static byte[] SetStart(byte[] jsav, double[] at, List<string> log)
        {
            if (at.Length != 3 || !StartAllowed(at[0], at[1], at[2])) throw new SaveException("a start point within the map: x and y up to 12000 either way, z from -100 to 2500");
            string was = null;
            var o = Edit(jsav, SecSpawn, (t, root) =>
            {
                var p = StartPoint(root);
                if (p == null) throw new SaveException("the start point is not where the editor expects it");
                was = p["$x"].Num + ", " + p["$y"].Num + ", " + p["$z"].Num;
                return new List<Ed> { Set(p["$x"], Coord(at[0])), Set(p["$y"], Coord(at[1])), Set(p["$z"], Coord(at[2])) };
            });
            o = Edit(o, SecPed, (t, root) =>
            {
                var p = SaveMoney.Path(root, Code, "$0xe528fe31", "$0x0c928991");
                if (p == null || new[] { "$x", "$y", "$z" }.Any(k => p[k] == null || p[k].Num == null)) return null;   // older saves: the start section alone
                return new List<Ed> { Set(p["$x"], Coord(at[0])), Set(p["$y"], Coord(at[1])), Set(p["$z"], Coord(at[2])) };
            });
            log.Add("start point: " + was + " -> " + Coord(at[0]) + ", " + Coord(at[1]) + ", " + Coord(at[2]));
            return o;
        }

        static byte[] SetLevels(byte[] jsav, int c, int[] want, List<string> log)
        {
            for (int a = 0; a < 3; a++) if (want[a] < 0 || want[a] > LevelMax[a]) throw new SaveException("a level out of range");
            int[] now = null;
            var o = Edit(jsav, SecPhysique, (t, root) =>
            {
                var r = SaveMoney.Path(root, Script, "$0x46f14889", "$0x45a134ec", Record[c]);
                if (r == null) throw new SaveException("the levels are not where the editor expects them");
                var ed = new List<Ed>();
                now = new int[3];
                for (int a = 0; a < 3; a++)
                {
                    JNode lv = r[LevelKey[a]], pt = r[PointsKey[a]];
                    if (!IsInt(lv) || !IsInt(pt)) throw new SaveException("the levels are not where the editor expects them");
                    now[a] = (int)lv.Long();
                    if (now[a] != want[a])
                    {
                        ed.Add(Set(lv, Fmt(want[a])));
                        if (pt.Long() != 0) ed.Add(Set(pt, "0"));                   // the start of the level, as after a level-up
                    }
                    if (a == 0)
                    {
                        var pr = r[Progress];
                        if (!IsInt(pr)) throw new SaveException("the levels are not where the editor expects them");
                        if (pr.Long() / 4 != want[0]) ed.Add(Set(pr, Fmt(4L * want[0])));
                    }
                }
                return ed;
            });
            // The stats' copy: currentlevel, and for cardio and focus numlevelups so that ups - downs = the level.
            o = Edit(o, SecStat, (t, root) =>
            {
                var ed = new List<Ed>();
                for (int a = 0; a < 3; a++)
                {
                    var cur = StatRow(root, "currentlevel", StatAttr[a], c + 1);
                    if (cur == null) throw new SaveException("the level stats are not where the editor expects them");
                    if (cur.Long() != want[a]) ed.Add(Set(cur, Fmt(want[a])));
                    if (a == 0) continue;
                    JNode ups = StatRow(root, "numlevelups", StatAttr[a], c + 1), downs = StatRow(root, "numleveldowns", StatAttr[a], c + 1);
                    if (ups != null && downs != null && ups.Long() - downs.Long() != want[a]) ed.Add(Set(ups, Fmt(want[a] + downs.Long())));
                }
                return ed;
            });
            if (now != null)
                for (int a = 0; a < 3; a++)
                    if (now[a] != want[a]) log.Add(SaveMoney.Who[c] + " " + StatAttr[a] + " level: " + (now[a] + 1) + " -> " + (want[a] + 1));
            return o;
        }

        static byte[] SetChar(byte[] jsav, MoreEdit e, List<string> log)
        {
            return Edit(jsav, SecChar, (t, root) =>
            {
                var ch = SaveMoney.Path(root, Code, "$0x22a87829");
                var ed = new List<Ed>();
                for (int c = 0; c < 2; c++)
                {
                    if (!e.Skills[c] && !e.Special[c]) continue;
                    var at = Attrs(ch, c);
                    if (at == null) throw new SaveException("the skills are not where the editor expects them");
                    int raised = 0;
                    if (e.Skills[c])
                        foreach (var i in SkillSlots) if (at[i].Long() < SkillTop) { ed.Add(Set(at[i], Fmt(SkillTop))); raised++; }
                    if (raised > 0) log.Add(SaveMoney.Who[c] + ": " + raised + " skills to " + SkillTop);
                    if (e.Special[c] && at[SpecialSlot].Long() < SpecialTop) { ed.Add(Set(at[SpecialSlot], Fmt(SpecialTop))); log.Add(SaveMoney.Who[c] + ": special meter to " + SpecialTop); }
                }
                if (e.Rel >= 0)
                {
                    JNode rel = ch != null ? ch["$0xab1347a3"] : null, low = ch != null ? ch["$0xe32a3fbf"] : null, cap = ch != null ? ch["$0x41319109"] : null;
                    if (!IsInt(rel) || !IsInt(low) || !IsInt(cap)) throw new SaveException("the relationship is not where the editor expects it");
                    bool locked = (ch["$0x5a51aa09"] != null && ch["$0x5a51aa09"].Num == "true") || (ch["$0xa166f47a"] != null && ch["$0xa166f47a"].Num == "true");
                    if (locked) throw new SaveException("the story has locked the relationship in this save");
                    if (e.Rel < low.Long() || e.Rel > cap.Long()) throw new SaveException("the relationship from " + low.Long() + " to " + cap.Long() + " in this save");
                    if (rel.Long() != e.Rel) { ed.Add(Set(rel, Fmt(e.Rel))); log.Add("relationship: " + rel.Long() + " -> " + e.Rel); }
                }
                return ed;
            });
        }

        static byte[] FillConsumables(byte[] jsav, bool[] who, List<string> log)
        {
            return Edit(jsav, SecInv, (t, root) =>
            {
                JNode r2;
                var invs = SaveMoney.Inventories(t, out r2);
                var ed = new List<Ed>();
                for (int c = 0; c < 2 && c < invs.Count; c++)
                {
                    if (!who[c] || invs[c] == null) continue;
                    foreach (var r in Pocket(invs[c]))
                    {
                        var q = invs[c].Qty[r.Value];
                        if (q.Long() < ConsumableMost[r.Key])
                        {
                            ed.Add(Set(q, Fmt(ConsumableMost[r.Key])));
                            log.Add(SaveMoney.Who[c] + " " + ConsumableLabel[r.Key] + ": " + q.Long() + " -> " + ConsumableMost[r.Key]);
                        }
                    }
                }
                return ed;
            });
        }

        /// The clock in SimpleVariables and its copy in Persistence, and ScriptInitialSpawn's LastTimeOfDay (seconds
        /// since 1970 of the game's date): the hour and minute change, the date stays.
        static byte[] SetTime(byte[] jsav, int hour, int minute, List<string> log)
        {
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59) throw new SaveException("a time from 00:00 to 23:59");
            int y = 0, mo = 0, d = 0, oh = 0, om = 0;
            var o = Edit(jsav, SecSimple, (t, root) =>
            {
                var sm = SaveMoney.Path(root, Code, "$0x765fb4e3");
                string[] k = { "$0xc8893d05", "$0xfb8c5018", "$0xae65d6cb", "$0x9ebbbabf", "$0xbb64a995", "$0xdbcb068b" };
                if (sm == null || k.Any(x => !IsInt(sm[x]))) throw new SaveException("the clock is not where the editor expects it");
                oh = (int)sm[k[0]].Long(); om = (int)sm[k[1]].Long();
                y = (int)sm[k[3]].Long(); mo = (int)sm[k[4]].Long(); d = (int)sm[k[5]].Long();
                return new List<Ed> { Set(sm[k[0]], Fmt(hour)), Set(sm[k[1]], Fmt(minute)), Set(sm[k[2]], "0") };
            });
            o = Edit(o, SecPersist, (t, root) =>
            {
                var pm = SaveMoney.Path(root, Code, "$0x5399d3f4");
                string[] k = { "$0xc8893d05", "$0xfb8c5018", "$0xae65d6cb" };
                if (pm == null || k.Any(x => !IsInt(pm[x]))) throw new SaveException("the clock's copy is not where the editor expects it");
                return new List<Ed> { Set(pm[k[0]], Fmt(hour)), Set(pm[k[1]], Fmt(minute)), Set(pm[k[2]], "0") };
            });
            o = Edit(o, SecSpawn, (t, root) =>
            {
                var last = SaveMoney.Path(root, Script, "$0xec2a7ce9", "$0x45a134ec", "$0xdee94c27", "$0x98775f68");
                if (!IsInt(last)) throw new SaveException("the spawn clock is not where the editor expects it");
                var when = new DateTime(Math.Max(1970, y), Math.Min(12, mo + 1), Math.Max(1, d), hour, minute, 0, DateTimeKind.Utc);
                long epoch = (long)(when - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                return new List<Ed> { Set(last, Fmt(epoch)) };
            });
            log.Add("time of day: " + oh.ToString("00") + ":" + om.ToString("00") + " -> " + hour.ToString("00") + ":" + minute.ToString("00"));
            return o;
        }

        /// Every region the save lacks appended to the fog-of-war list, as the game writes an entry; the ones it has
        /// stay as they are, where they are.
        static byte[] RevealMap(byte[] jsav, List<string> log)
        {
            return Edit(jsav, SecFog, (t, root) =>
            {
                var have = Regions(root);
                if (have == null) throw new SaveException("the map is not where the editor expects it");
                var list = SaveMoney.Path(root, Code, "$0x6ac593ca", "$0x31bfd061");
                var known = Known();
                var add = SaveMapData.Named.Select(x => SaveCodec.Joaat(x)).Concat(SaveMapData.Cells).Where(i => !have.Contains(i)).ToList();
                if (add.Count == 0) return null;
                var text = string.Join(",", add.Select(i => "{\"$0xbf2c8a79\":" + Fmt((long)i) + ",\"$0x9e96c714\":" + known[i] + "}"));
                int close = list.End - 1;                                         // the list's ']'
                log.Add("map: " + have.Count + " -> " + (have.Count + add.Count) + " regions");
                return new List<Ed> { new Ed { Start = close, End = close, Value = (have.Count > 0 ? "," : "") + text } };
            });
        }
    }
}
