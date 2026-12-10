// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's progress options: the 100% checklist and its overall figure, the story missions and optional tasks
// (read), the menu challenges and the profile awards, the stunts, the meditation spots, the activity lines (video
// games, races, race challenges, shooting ranges, pool, mini golf, drones, Bret's decks), the story-mode cheats' unlock
// states and the trophy list.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which values the game
// writes and what is refused are as Save Garage found them on game-written saves (engine/checklist.py, tasks.py,
// challenges.py, activities.py, activities2.py, completiondata.py with savedit.stunt_edits, cheatdata.py and
// trophydata.py, GPL-3.0 with the additional terms in its NOTICE). The cheat mapping is EizoVoid's
// (github.com/Eizovoid/GTA-VI-61-CheatCodes-Unlocker, GPL-3.0), as Save Garage credits it. This is a modified version,
// not Save Garage, and NotHGM does not make, check or support it. Like SaveMoney and SaveMore, every value is changed in
// place in the text, its old token read first; nothing else of the save is written again.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    /// One line of the game's 100% checklist (PROGRESS / STATS / GENERAL / 100% Completion), in screen order.
    public sealed class ProgressLine
    {
        public string Key, Label, Section;
        public double Value = -1;        // the counter (or, without a known counter, the count worked out from the percentage); -1 unknown
        public double Shown = -1;        // Value capped at Of, as the screen shows it
        public int Of = -1;              // the game's total for the line (-1 none: story is a percentage)
        public double Percent = -1;      // the cached percentage the overall figure is made of, 0..100; -1 no row
        public int Weight;               // its weight in the overall figure (they sum to 100)
        public string Unit;              // "count", "dollars" or "percent"
        public string Source;            // "counter" or "percent"
        public bool Done;                // Percent >= 100
        public int CounterMatchesPercent = -1;   // 1 yes, 0 no, -1 cannot tell
        public string Grade;             // Save Garage's grade: a (a module completes it), b, c (not from the save), done, partial
        public string SetBy;             // which ProgressEdit option completes it here, or null
    }

    /// A completion record, a mission with stats rows, or a side mission.
    public sealed class ProgressMission
    {
        public string Id;                // the content id or stats owner, 8 hex digits
        public string Title;             // the game's title, or null when not known
        public string Mission;           // the mission id (stats owner name), or null
        public string State;             // records: "story", "optional", "story and optional"; missions: "passed", "not passed"; side missions: "done (...)", "passed (medal n), no record under this id", "not done"
        public int Medal = -1;           // highestmedal: 0 none, 1 passed, 2 bronze, 3 silver, 4 gold; -1 no row
        public string Note;              // what the guides make of it (counts as an optional task, a story mission...), or null
    }

    public sealed class ProgressChallenge
    {
        public string Id;                // 8 hex digits, what ProgressEdit.Challenges takes
        public int N;                    // 1..10 in the menu
        public string Title, Description;
        public bool Done;
    }

    /// A CHALLENGES menu category.
    public sealed class ProgressCategory
    {
        public string Key, Label;        // combat, criminal, exploration, fitness, shopping, sports, survival, vehicle
        public int Done, Of;
        public long Counter = -1;        // challengescompleted.<category>/story000
        public string[] Rewards;         // the vehicle spawns for 5 and for all 10 (the game gives them, not the editor)
        public List<ProgressChallenge> Challenges = new List<ProgressChallenge>();
    }

    public sealed class ProgressStunts
    {
        public string Key, Label;        // jumps, base, bridges
        public int Done, Count, GameTotal;   // completed, rows in this save, the game's total
    }

    /// An activity line of the checklist (activities2.py).
    public sealed class ProgressActivity
    {
        public string Key, Label;        // videogames, races, racechallenges, shootingranges, pool, minigolf, drones, bret
        public long Counter = -1;        // the checklist counter, -1 no row
        public int Of;                   // the checklist's total
        public int Items = -1, ItemsTotal;   // items done (games started, races won, golds, flags...), out of the items in the save
        public double Percent = -1;
        public string Confidence;        // verified, inferred, counter_only
        public bool Consistent;          // the counter equals the items
        public bool FullOffered;         // whether level 2 (full) is offered (bret: counter only)
    }

    /// A story-mode cheat: its unlock state in the save's unlock lists and its challenge tracker.
    public sealed class ProgressCheat
    {
        public string Name;              // the game's name for the cheat (vehicle spawns by the vehicle)
        public string Id, Tracker;       // unlock id and tracker id, 8 hex digits; either is what ProgressEdit.Cheats takes
        public string Buttons;           // the D-pad sequence ("UP RIGHT DOWN ..."): phone out, hold LB + RB, press it
        public int State;                // the unlock state, 0..255; bit 2 = unlocked
        public bool Unlocked, TrackerDone;
    }

    public sealed class ProgressTrophy
    {
        public string Id, Name, Grade, Requirement;
        public bool Hidden, Settable;
        public string SetBy;             // the option that sets it: "activity:<key>", "challenges", "meditation", "stunts", "SaveMore.Levels", "SaveMore.Map", or another module ("collectibles", "robberies", "fencing", "vehicles")
        public string Reason;            // why it can't be set: story, platinum, hundred, oneoff, money, waink, gangs, mirror
        public string State;             // done, partial, none, unknown
        public double Value = -1, Need = -1;
    }

    /// What the progress options read from a save; -1 (or null) where the save does not have it where expected.
    public sealed class ProgressState
    {
        public double Overall = -1;          // the stored 100% COMPLETION figure
        public double OverallComputed = -1;  // what the game's formula gives from the line percentages
        public List<ProgressLine> Lines = new List<ProgressLine>();
        public int StoryRecords = -1;        // ScriptGameCompletion records of story missions (type 1 + 3)
        public int OptionalRecords = -1;     // optional tasks recorded (type 2 + 3)
        public int OptionalCounter = -1;     // sidetaskscompleted/story000, what the screen shows (x / 100)
        public int OptionalLeft = -1;        // tasks still needed for the full 6 points (102 in all)
        public List<ProgressMission> Records = new List<ProgressMission>();      // every completion record
        public List<ProgressMission> Missions = new List<ProgressMission>();     // missions with stats rows, passed or not
        public List<ProgressMission> SideMissions = new List<ProgressMission>(); // side missions known before they are played
        public List<ProgressMission> KnownMissing = new List<ProgressMission>(); // optional tasks seen in other saves, not done here
        public List<ProgressCategory> Challenges = new List<ProgressCategory>();
        public int ChallengesDone = -1;      // of 80 (70 needed)
        public long ChallengesCounter = -1;
        public int AwardsDone = -1, AwardsOf = 54;
        public List<ProgressStunts> Stunts = new List<ProgressStunts>();
        public long StuntsUnique = -1;       // uniquestuntscompleted.totalstunts (300 needed)
        public int MeditationDone = -1, MeditationSpots = 18;
        public long MeditationCounter = -1;  // uniquemeditations (15 needed)
        public List<ProgressActivity> Activities = new List<ProgressActivity>();
        public List<ProgressTrophy> Trophies = new List<ProgressTrophy>();
        public List<ProgressCheat> Cheats = new List<ProgressCheat>();    // the 62 cheats (empty when the lists can't be read)
        public int CheatsUnlocked = -1;      // of 62
        public int CheatsStoryFlag = -1;     // 1 when the story marker lets cheats be used before the story ends, 0 not, -1 unknown
        public List<string> Problems = new List<string>();   // parts that could not be read, and why
    }

    /// The changes asked for; what is left as it is stays as it was.
    public sealed class ProgressEdit
    {
        public bool Overall;                     // recompute the 100% figure (done anyway after any other change)
        public bool[] ChallengeCategories = new bool[8];   // complete every challenge of a category (order of SaveProgress.Categories)
        public List<string> Challenges = new List<string>(); // or single challenges by id (8 hex digits)
        public bool Awards;                      // the 54 profile awards complete
        public bool[] Stunts = new bool[3];      // jumps, base jumps, under the bridge and knife flights
        public bool Meditation;                  // every meditation spot
        public int MeditationCharacter;          // whose solo meditations they count as: 0 Lucia, 1 Jason
        public int[] Activity = new int[8];      // per activity line (order of SaveProgress.ActivityKeys): 0 leave, 1 counter only, 2 full
        public bool Unverified;                  // allow the options Save Garage marks unverified (full on inferred lines, Bret)
        public bool OptionalTasksCounter;        // counter-only experiment: OPTIONAL TASKS 102 / 100
        public bool CheatsAll;                   // unlock all 62 cheats
        public List<string> Cheats = new List<string>();   // or single cheats by unlock or tracker id (8 hex digits)
        public bool CheatsStoryFlag;             // also let the cheats be used before the story ends (the shared story marker)

        public bool Any
        {
            get
            {
                // null-safe; a level other than 0 (also a bad one) counts, so Apply checks it rather than ignoring it
                return Overall || (ChallengeCategories != null && ChallengeCategories.Any(x => x)) || (Challenges != null && Challenges.Count > 0) || Awards
                    || (Stunts != null && Stunts.Any(x => x)) || Meditation || (Activity != null && Activity.Any(x => x != 0)) || OptionalTasksCounter || CheatsAll
                    || (Cheats != null && Cheats.Count > 0) || CheatsStoryFlag;
            }
        }
    }

    public static class SaveProgress
    {
        const uint SecStat = 0x0635cbd9, SecChallenges = 0x3000010d, SecCompletion = 0x5299e475;
        const string Story = "story000", TP = "totalprogressmade";

        // ================================================================ stats (featurelib.Stats, savedit._apply_stats)

        static readonly Dictionary<string, string> GroupTypes = new Dictionary<string, string>
        {
            { "$0x085ee24c", "int32" }, { "$0x0d49085d", "float" }, { "$0x77096582", "bool" }, { "$0x21b27639", "bool" },
            { "$0x456ae73c", "u8" }, { "$0xa17a2c2b", "int16" }, { "$0x40ee3695", "u32" }, { "$0x97232209", "int64" }, { "$0x35e4daa8", "int64" },
        };
        const string KBase = "$0x92f37a48", KQual = "$0x4d20ff5b", KOwner = "$0x46be9d78", KVal = "$0x450ce2f0",
                     TBase = "$0x50983a95", TQual = "$0x592f1d24", TOwner = "$0xe93457ea";
        // rows the money editor keeps in step: never touched here
        static readonly uint[] Untouchable = new[] { "moneyownednow", "moneyownednowpocket", "moneyownednowbank", "moneyownednowsavings",
                                                     "moneyownednowstash", "lifetimemoneyearned" }.Select(x => SaveCodec.Joaat(x)).ToArray();

        /// A name (joaat, lower case as the game's stat names are), "0x..." for a hash not cracked, or null / "" for none.
        internal static uint H(string x)
        {
            if (string.IsNullOrEmpty(x)) return 0;
            if (x.StartsWith("0x")) return uint.Parse(x.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return SaveCodec.Joaat(x);
        }

        /// The exact-case joaat Save Garage uses for key names ("savedChallengeSets").
        internal static string Key(string name)
        {
            uint h = 0;
            foreach (char c in name)
            {
                h += (byte)c; h += h << 10; h ^= h >> 6;
            }
            h += h << 3; h ^= h >> 11; h += h << 15;
            return "$0x" + h.ToString("x8");
        }

        static float F32(double x) { return (float)x; }

        /// float32(min(count, total) / total) * 100 in float32 (featurelib.pct32).
        internal static double Pct32(double count, double total)
        {
            if (total == 0) return 0;
            float a = F32(Math.Min(count, total) / total);
            return F32((double)a * 100.0);
        }

        /// A float as the stats hold it: float32, printed "%.6f" with exact rounding (half to even).
        internal static string F6(double d)
        {
            double v = F32(d);
            bool neg = v < 0;
            if (neg) v = -v;
            long bits = BitConverter.DoubleToInt64Bits(v);
            int ex = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (ex == 0 && man == 0) return (neg ? "-" : "") + "0.000000";
            if (ex == 0) ex = 1; else man |= 1L << 52;
            int e2 = ex - 1075;
            while ((man & 1) == 0) { man >>= 1; e2++; }
            long n = man * 1000000L, q;           // man < 2^24 for a float32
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

        internal sealed class Group
        {
            public string Key, Type;
            public List<JNode> Base, Qual, Owner, Val;
        }

        sealed class Change { public Group G; public int Row; public double Old, New; }

        /// The stats section: rows by (base, qualifier, owner) and the changes queued on them.
        internal sealed class Stats
        {
            public List<uint> A, Q, O;
            public List<Group> Groups = new List<Group>();
            public Dictionary<string, KeyValuePair<Group, int>> Where = new Dictionary<string, KeyValuePair<Group, int>>();
            readonly Dictionary<string, Change> changes = new Dictionary<string, Change>();

            public Stats(JNode root)
            {
                var st = SaveMoney.Path(root, SaveMore.Code, "$0x0635cbd9");
                if (st == null || st.Obj == null) throw new SaveException("the stats are not where the editor expects them");
                Func<string, List<uint>> table = k => st[k] != null ? st[k].Items().Select(x => SaveMoney.U(x)).ToList() : new List<uint>();
                A = table(TBase); Q = table(TQual); O = table(TOwner);
                foreach (var kv in GroupTypes)
                {
                    var v = st[kv.Key];
                    if (v == null || v.Obj == null) continue;
                    var g = new Group
                    {
                        Key = kv.Key, Type = kv.Value,
                        Base = v[KBase] != null ? v[KBase].Items() : new List<JNode>(),
                        Qual = v[KQual] != null ? v[KQual].Items() : new List<JNode>(),
                        Owner = v[KOwner] != null ? v[KOwner].Items() : new List<JNode>(),
                        Val = v[KVal] != null ? v[KVal].Items() : new List<JNode>(),
                    };
                    int n = g.Val.Count;
                    if (g.Base.Count != n || g.Qual.Count != n || g.Owner.Count != n) throw new SaveException("the stats are not laid out as the editor expects");
                    Groups.Add(g);
                    for (int r = 0; r < n; r++)
                    {
                        int b = (int)g.Base[r].Long(), q = (int)g.Qual[r].Long(), o = (int)g.Owner[r].Long();
                        if (b < 0 || b >= A.Count || q < 0 || q >= Q.Count || o < 0 || o >= O.Count) throw new SaveException("the stats are not laid out as the editor expects");
                        Where[K(A[b], Q[q], O[o])] = new KeyValuePair<Group, int>(g, r);
                    }
                }
            }

            static string K(uint b, uint q, uint o) { return b.ToString("x8") + "/" + q.ToString("x8") + "/" + o.ToString("x8"); }
            static string K(Group g, int r) { return g.Key + "#" + r; }

            public bool Find(string b, string q, string o, out Group g, out int r)
            {
                KeyValuePair<Group, int> at;
                if (Where.TryGetValue(K(H(b), H(q), H(o ?? Story)), out at)) { g = at.Key; r = at.Value; return true; }
                g = null; r = -1; return false;
            }

            public double Orig(Group g, int r) { return Parse(g.Type, g.Val[r]); }

            /// The row's value (a change queued included), or null when the save has no such row. Bools are 1 / 0.
            public double? Value(string b, string q = null, string o = null)
            {
                Group g; int r;
                if (!Find(b, q, o, out g, out r)) return null;
                Change c;
                return changes.TryGetValue(K(g, r), out c) ? c.New : Orig(g, r);
            }

            public string TypeOf(string b, string q = null, string o = null)
            {
                Group g; int r;
                return Find(b, q, o, out g, out r) ? g.Type : null;
            }

            /// Queue a change; false when the row does not exist (as Save Garage's Stats.set).
            public bool Set(string b, string q, string o, double v)
            {
                Group g; int r;
                if (!Find(b, q, o, out g, out r)) return false;
                if (g.Type == "float") v = F32(v);
                double old = Orig(g, r);
                if (Same(g.Type, old, v)) { changes.Remove(K(g, r)); return true; }
                changes[K(g, r)] = new Change { G = g, Row = r, Old = old, New = v };
                return true;
            }

            public bool Changed { get { return changes.Count > 0; } }

            /// The text edits, with the game-wide total (owner 0) kept equal to Lucia + Jason where it was before.
            public List<SaveMore.Ed> Edits(out Dictionary<string, double> planned)
            {
                var final = new Dictionary<string, Change>();
                var explicitTotal = new HashSet<string>();
                foreach (var kv in changes)
                {
                    var c = kv.Value;
                    uint baseHash = A[(int)c.G.Base[c.Row].Long()];
                    if (Untouchable.Contains(baseHash)) throw new SaveException("a money stat would change; nothing written");
                    Coerce(c.G.Type, c.New);
                    final[kv.Key] = c;
                    if (c.G.Owner[c.Row].Long() == 0) explicitTotal.Add(kv.Key);
                }
                foreach (var c in final.Values.ToList())
                {
                    var g = c.G;
                    long ow = g.Owner[c.Row].Long();
                    if (g.Type == "bool" || (ow != 1 && ow != 2)) continue;
                    long b = g.Base[c.Row].Long(), q = g.Qual[c.Row].Long();
                    int r0 = -1, r1 = -1, r2 = -1;
                    for (int r = 0; r < g.Val.Count; r++)
                    {
                        if (g.Base[r].Long() != b || g.Qual[r].Long() != q) continue;
                        long o = g.Owner[r].Long();
                        if (o == 0) r0 = r; else if (o == 1) r1 = r; else if (o == 2) r2 = r;
                    }
                    if (r0 < 0 || r1 < 0 || r2 < 0 || explicitTotal.Contains(K(g, r0))) continue;
                    double v0 = Orig(g, r0), v1 = Orig(g, r1), v2 = Orig(g, r2);
                    if (!Same(g.Type, v0, v1 + v2)) continue;
                    Change c1, c2;
                    double total = (final.TryGetValue(K(g, r1), out c1) ? c1.New : v1) + (final.TryGetValue(K(g, r2), out c2) ? c2.New : v2);
                    Coerce(g.Type, total);
                    if (!Same(g.Type, total, v0)) final[K(g, r0)] = new Change { G = g, Row = r0, Old = v0, New = total };
                }
                planned = new Dictionary<string, double>();
                var eds = new List<SaveMore.Ed>();
                foreach (var kv in final)
                {
                    var c = kv.Value;
                    if (!Same(c.G.Type, Parse(c.G.Type, c.G.Val[c.Row]), c.Old)) throw new SaveException("a stat is not what was read; nothing written");
                    eds.Add(SaveMore.Set(c.G.Val[c.Row], Fmt(c.G.Type, c.New)));
                    planned[kv.Key] = c.New;
                }
                return eds;
            }

            /// After writing: every planned row holds its new value.
            public static void Verify(byte[] jsav, Dictionary<string, double> planned)
            {
                string t;
                var st = new Stats(SaveMore.Root(SaveMoney.Load(jsav), SecStat, out t));
                foreach (var kv in planned)
                {
                    var parts = kv.Key.Split('#');
                    var g = st.Groups.FirstOrDefault(x => x.Key == parts[0]);
                    int r = int.Parse(parts[1], CultureInfo.InvariantCulture);
                    if (g == null || r >= g.Val.Count || !Same(g.Type, st.Orig(g, r), kv.Value)) throw new SaveException("a stat did not read back as written");
                }
            }
        }

        static double Parse(string type, JNode n)
        {
            if (n == null || n.Num == null) throw new SaveException("a stat is not a value");
            if (type == "bool")
            {
                if (n.Num == "true") return 1;
                if (n.Num == "false") return 0;
                throw new SaveException("a stat is not a value");
            }
            if (type != "float" && !SaveMore.IsInt(n)) throw new SaveException("a stat is not a value");
            return double.Parse(n.Num, CultureInfo.InvariantCulture);
        }

        static bool Same(string type, double a, double b)
        {
            if (type == "bool") return (a != 0) == (b != 0);
            if (type == "float") return Math.Abs(a - b) <= Math.Max(1e-6, Math.Abs(b) * 1e-6);
            return (long)a == (long)b;
        }

        static void Coerce(string type, double v)
        {
            if (type == "bool") { if (v != 0 && v != 1) throw new SaveException("a value out of range"); return; }
            double lo = 0, hi;
            switch (type)
            {
                case "int32": hi = int.MaxValue; break;
                case "u32": hi = uint.MaxValue; break;
                case "int64": hi = long.MaxValue; break;
                case "int16": hi = short.MaxValue; break;
                case "u8": hi = 127; break;
                default: hi = 1e12; break;
            }
            if (double.IsNaN(v) || double.IsInfinity(v) || v < lo || v > hi) throw new SaveException("a value out of range");
            if (type != "float" && v != Math.Floor(v)) throw new SaveException("a value out of range");
        }

        static string Fmt(string type, double v)
        {
            if (type == "bool") return v != 0 ? "true" : "false";
            if (type == "float") return F6(v);
            return ((long)v).ToString(CultureInfo.InvariantCulture);
        }

        static Stats LoadStats(byte[] jsav)
        {
            string t;
            return new Stats(SaveMore.Root(SaveMoney.Load(jsav), SecStat, out t));
        }

        /// Write the stats' queued changes; read back.
        static byte[] WriteStats(byte[] jsav, Stats st)
        {
            if (!st.Changed) return jsav;
            Dictionary<string, double> planned = null;
            var o = SaveMore.Edit(jsav, SecStat, (t, root) =>
            {
                // the spans st was read with must be the ones in the text being edited: same groups, same value tokens
                var fresh = new Stats(root);
                if (fresh.Groups.Count != st.Groups.Count) throw new SaveException("the stats changed under the editor");
                for (int gi = 0; gi < st.Groups.Count; gi++)
                {
                    var a = st.Groups[gi]; var b = fresh.Groups[gi];
                    if (a.Key != b.Key || a.Val.Count != b.Val.Count) throw new SaveException("the stats changed under the editor");
                    for (int r = 0; r < a.Val.Count; r++)
                        if (a.Val[r].Start != b.Val[r].Start || a.Val[r].End != b.Val[r].End || a.Val[r].Num != b.Val[r].Num)
                            throw new SaveException("the stats changed under the editor");
                }
                return st.Edits(out planned);
            });
            if (planned != null) Stats.Verify(o, planned);
            return o;
        }

        // ================================================================ checklist (checklist.py)

        sealed class LineDef
        {
            public string Key, Qual, Label, Section, CBase, CQual, COwner, Grade, Unit, SetBy;
            public int Of, Weight;
        }

        const string SStory = "STORY & TASKS", SExplore = "EXPLORATION & ACTIVITIES", SDiscovery = "DISCOVERY";

        static LineDef L(string key, string qual, string label, string section, int of, int weight, string cb, string cq, string co,
                         string grade, string setBy, string unit = "count")
        {
            return new LineDef { Key = key, Qual = qual, Label = label, Section = section, Of = of, Weight = weight, CBase = cb, CQual = cq,
                                 COwner = co, Grade = grade, SetBy = setBy, Unit = unit };
        }

        static readonly LineDef[] Lines =
        {
            L("story", "story", "STORY COMPLETION", SStory, -1, 50, null, null, null, "c", null, "percent"),
            L("optionaltasks", "optionaltasks", "OPTIONAL TASKS COMPLETED", SStory, 100, 6, "sidetaskscompleted", null, Story, "c", "OptionalTasksCounter"),
            L("gangs", "allgangs", "GANG OPERATIONS CLEARED", SStory, 39, 3, "ganglocationscleared", "allgangs", Story, "b", null),
            L("bankjobs", "bankrobbery", "BANK JOBS FULLY COMPLETED", SStory, 22, 2, "0x85209c63", "bankrobbery", Story, "a", null),
            L("paydayloans", "paydayloanrobbery", "PAYDAY LOAN JOBS FULLY COMPLETED", SStory, 7, 2, "0x85209c63", "paydayloanrobbery", Story, "a", null),
            L("smashngrabs", "smashngrabsrobbery", "SMASH 'N' GRABS FULLY COMPLETED", SStory, 34, 2, "0x85209c63", "smashngrabsrobbery", Story, "a", null),
            L("stickups", "holdupsrobbery", "STICK UPS FULLY COMPLETED", SStory, 50, 2, "0x85209c63", "holdupsrobbery", Story, "a", null),
            L("narcotics", "solddrugs", "NARCOTICS FENCED", SStory, 100000, 2, "lifetimemoneyearned", "solddrugs", Story, "a", null, "dollars"),
            L("jewelry", "soldjewelry", "JEWELRY FENCED", SStory, 100000, 2, "lifetimemoneyearned", "soldjewelry", Story, "a", null, "dollars"),
            L("markedbills", "soldcash", "MARKED BILLS FENCED", SStory, 250000, 2, "lifetimemoneyearned", "soldcash", Story, "a", null, "dollars"),
            L("vaults", "bankvaultrobbed", "VAULTS HIT", SStory, 8, 2, "robbedvaultsunique", null, Story, "a", null),
            L("vehiclesfenced", "soldvehicles", "VEHICLES FENCED", SStory, 200000, 2, "lifetimemoneyearned", "soldvehicles", Story, "a", null, "dollars"),
            L("kenton", "soldkentontreasures", "KENTON SETS COMPLETED", SExplore, 5, 1, "numcollected", "collectiblesetscompleted", Story, "c", null),
            L("cardsets", "soldsportscards", "COLLECTIBLE CARD SETS FOUND", SExplore, 15, 1, null, null, null, "a", null),
            L("waink", "wainklocations", "WAiNK LOCATIONS SCANNED", SExplore, 100, 1, null, null, null, "c", null),
            L("underwater", "0x3c1ff692", "UNDERWATER DISCOVERIES FOUND", SExplore, 33, 1, null, null, null, "c", null),
            L("magazines", "booksandmagazines", "MAGAZINES, BOOKS & COMICS FOUND", SExplore, 30, 1, null, null, null, "partial", null),
            L("meditation", "uniquemeditations", "MEDITATION SPOTS COMPLETED", SExplore, 15, 1, "uniquemeditations", null, Story, "a", "Meditation"),
            L("flamingos_or_playlists_1", "0x66d7b9dd", "COCAINE FLAMINGOS DESTROYED or UNIQUE PLAYLISTS COMPLETED", SExplore, -1, 1, null, null, null, "c", null),
            L("flamingos_or_playlists_2", "0x69ed6abb", "COCAINE FLAMINGOS DESTROYED or UNIQUE PLAYLISTS COMPLETED", SExplore, -1, 1, null, null, null, "c", null),
            L("styles", "styles", "DISCOVERED STYLES", SExplore, 70, 1, null, null, null, "partial", null),
            L("races", "uniqueraceswon", "UNIQUE RACES WON", SExplore, 30, 1, "uniqueraceswon", null, Story, "a", "Activity:races"),
            L("racechallenges", "racechallenges", "RACE CHALLENGE GOLD MEDALS", SExplore, 10, 1, "numgoldmedals", "racechallenges", Story, "a", "Activity:racechallenges"),
            L("shootingranges", "shootingrangegoldmedals", "SHOOTING RANGE GOLD MEDALS", SExplore, 42, 1, "shootingrangegoldmedals", null, Story, "a", "Activity:shootingranges"),
            L("videogames", "arcadegameany", "VIDEO GAMES PLAYED", SExplore, 4, 1, "0x40af8eca", null, "arcadegameany", "a", "Activity:videogames"),
            L("pool", "pool", "POOL OPPONENTS DEFEATED", SExplore, 5, 1, "opponentsdefeated", "pool", Story, "a", "Activity:pool"),
            L("minigolf", "golfcoursescompleted", "MINI GOLF LOCATIONS PLAYED", SExplore, 2, 1, "golfcoursescompleted", null, Story, "a", "Activity:minigolf"),
            L("hoops", "basketballhoopalllocations", "BASKETBALL HOOPS", SExplore, 90, 1, "hoopscored", "basketballhoopalllocations", Story, "a", null),
            L("drones", "droneracesroutescompleted", "DRONE TIME TRIALS COMPLETED", SExplore, 42, 1, "droneracesroutescompleted", null, Story, "a", "Activity:drones"),
            L("stunts", "totalstunts", "STUNTS COMPLETED", SExplore, 300, 1, "uniquestuntscompleted", "totalstunts", Story, "done", "Stunts"),
            L("challenges", "challengescompleted", "CHALLENGES COMPLETED", SExplore, 70, 1, "challengescompleted", null, Story, "done", "ChallengeCategories"),
            L("bret", "0xa49f352b", "BRET'S TARGET DECKS", SExplore, 15, 1, "0xa49f352b", "cs_bret_vogel", Story, "a", "Activity:bret"),
            L("vehicles", "vehiclesdiscovered", "BASE MODEL VEHICLES", SDiscovery, 200, 1, "studied", "0x2b12592f", Story, "a", null),
            L("weapons", "weaponsdiscovered", "STANDARD ISSUE WEAPONS", SDiscovery, 50, 1, "studied", "0x8dc8c123", Story, "done", null),
            L("animals", "animalsdiscovered", "ANIMALS", SDiscovery, 100, 1, "studied", "animals", Story, "done", null),
        };

        /// The optional tasks' percentage: min(100, f32(f32(f32(n / 100) * 0.99) * 100)) (tasks.percent_for).
        internal static double TasksPercent(double n)
        {
            float a = F32(n / 100.0);
            float b = F32((double)a * (double)F32(0.99));
            return Math.Min(100.0, F32((double)b * 100.0));
        }

        const int TasksThreshold = 102;          // 100 tasks show 100 / 100 but give 99%; 102 give the full 6 points

        static double PercentFor(LineDef ln, double count)
        {
            return ln.Key == "optionaltasks" ? TasksPercent(count) : Pct32(count, ln.Of);
        }

        /// The overall figure from the cached line percentages, as the game computes it (float32, screen order).
        static double OverallOf(Stats st)
        {
            float acc = 0;
            foreach (var ln in Lines)
            {
                double p = st.Value(TP, ln.Qual, Story) ?? 0.0;
                acc = F32((double)acc + (double)F32((double)F32(ln.Weight / 100.0) * (double)F32(p)));
            }
            return acc;
        }

        /// Queue the recomputed overall figure; null when the row is missing.
        static double[] RefreshOverall(Stats st)
        {
            var old = st.Value(TP, null, Story);
            if (old == null) return null;
            double nv = OverallOf(st);
            st.Set(TP, null, Story, nv);
            return new[] { old.Value, nv };
        }

        static List<ProgressLine> ReadLines(Stats st)
        {
            var o = new List<ProgressLine>();
            foreach (var ln in Lines)
            {
                var pct = st.Value(TP, ln.Qual, Story);
                double? cnt = null;
                if (ln.CBase != null && st.TypeOf(ln.CBase, ln.CQual, ln.COwner) != "bool") cnt = st.Value(ln.CBase, ln.CQual, ln.COwner);
                var p = new ProgressLine
                {
                    Key = ln.Key, Label = ln.Label, Section = ln.Section, Of = ln.Of, Weight = ln.Weight, Unit = ln.Unit, Grade = ln.Grade,
                    SetBy = ln.SetBy, Percent = pct ?? -1, Done = pct != null && pct.Value >= 100.0,
                };
                if (cnt != null) { p.Value = cnt.Value; p.Source = "counter"; }
                else if (pct != null && ln.Of > 0) { p.Value = Math.Round(pct.Value * ln.Of / 100.0, MidpointRounding.ToEven); p.Source = "percent"; }
                else { p.Value = pct ?? -1; p.Source = "percent"; }
                p.Shown = p.Source == "counter" && ln.Of > 0 ? Math.Min(p.Value, ln.Of) : p.Value;
                if (cnt != null && pct != null && ln.Of > 0)
                    p.CounterMatchesPercent = Math.Abs(PercentFor(ln, cnt.Value) - pct.Value) <= Math.Max(2e-6, Math.Abs(pct.Value) * 2e-7) ? 1 : 0;
                o.Add(p);
            }
            return o;
        }

        // ================================================================ story missions and optional tasks (tasks.py, read only)

        static readonly string[] RecordTypes = { null, "story", "optional", "story and optional" };
        static readonly HashSet<uint> ProfileOwners = new HashSet<uint>(new[] { "story000", "charlucia", "charjason", "withpartner", "withpartnerfreeroam" }.Select(x => SaveCodec.Joaat(x)));
        static readonly HashSet<uint> StoryMissionOwners = new HashSet<uint>(new[] { "cti_mech_stfc", "cti_show_hath", "cti_pil_rd_sh", "com_kbos_plndate", "air_cater", "air_final", "air_trstp" }.Select(x => SaveCodec.Joaat(x)));
        static readonly HashSet<uint> WeakIds = new HashSet<uint> { 0x5f4ae7b9, 0x4d084334, 0x0018a952 };

        static int S32(uint x) { return unchecked((int)x); }

        static Dictionary<uint, string> titlesCache, namesCache;

        static Dictionary<uint, string> Titles()
        {
            if (titlesCache != null) return titlesCache;
            var d = new Dictionary<uint, string>(ProgressData.OwnerLabels);
            foreach (var kv in ProgressData.StoryTitles) d[kv.Key] = kv.Value;
            foreach (var kv in ProgressData.KnownOptional) if (kv.Value[0] != null) d[kv.Key] = kv.Value[0];
            return titlesCache = d;
        }

        static Dictionary<uint, string> Names()
        {
            if (namesCache != null) return namesCache;
            var d = new Dictionary<uint, string>();
            foreach (var n in ProgressData.OwnerNames) d[SaveCodec.Joaat(n)] = n;
            return namesCache = d;
        }

        static string Hex8(uint x) { return x.ToString("x8"); }

        /// ScriptGameCompletion's records, (content id, CompletionType), in file order.
        static List<KeyValuePair<uint, int>> CompletionRecords(SaveMoney.Jsav j)
        {
            string t;
            var list = SaveMoney.Path(SaveMore.Root(j, SecCompletion, out t), SaveMore.Script, "$0x5299e475", "$0x45a134ec", "$0x7ed0c5af");
            if (list == null || list.Arr == null) throw new SaveException("the completion records are not where the editor expects them");
            var o = new List<KeyValuePair<uint, int>>();
            foreach (var e in list.Arr)
            {
                var id = e[ "$0xea0ddfb4"]; var ty = e[Key("CompletionType")];
                if (id == null || !SaveMore.IsInt(ty)) throw new SaveException("the completion records are not where the editor expects them");
                uint h = id.Num != null ? SaveMoney.U(id) : StrictHex(id);
                o.Add(new KeyValuePair<uint, int>(h, (int)ty.Long()));
            }
            return o;
        }

        static void ReadTasks(SaveMoney.Jsav j, Stats st, ProgressState s)
        {
            var list = CompletionRecords(j);
            var recs = new Dictionary<uint, int>();
            foreach (var kv in list) recs[kv.Key] = kv.Value;
            var titles = Titles(); var names = Names();
            s.StoryRecords = list.Count(x => x.Value == 1 || x.Value == 3);
            s.OptionalRecords = list.Count(x => x.Value == 2 || x.Value == 3);
            var counter = st.Value("sidetaskscompleted", null, Story);
            s.OptionalCounter = counter != null ? (int)counter.Value : -1;
            s.OptionalLeft = Math.Max(0, TasksThreshold - (counter.HasValue ? (int)counter.Value : 0));
            foreach (var kv in list)
            {
                string title, name;
                titles.TryGetValue(kv.Key, out title); names.TryGetValue(kv.Key, out name);
                string[] ko;
                if (ProgressData.KnownOptional.TryGetValue(kv.Key, out ko) && ko[1] != null) name = ko[1];
                s.Records.Add(new ProgressMission { Id = Hex8(kv.Key), Title = title, Mission = name, State = kv.Value >= 1 && kv.Value <= 3 ? RecordTypes[kv.Value] : kv.Value.ToString(CultureInfo.InvariantCulture) });
            }
            foreach (var h in ProgressData.KnownOptional.Keys.OrderBy(x => S32(x)))
            {
                int ty;
                if (recs.TryGetValue(h, out ty) && (ty == 2 || ty == 3)) continue;
                var ko = ProgressData.KnownOptional[h];
                s.KnownMissing.Add(new ProgressMission { Id = Hex8(h), Title = ko[0], Mission = ko[1], State = recs.ContainsKey(h) ? RecordTypes[Math.Min(3, Math.Max(1, recs[h]))] : "not done",
                                                         Note = h == 0xd6b633ab ? "seen in playthrough B of Save Garage's console" : "seen in another save" });
            }
            foreach (var kv in ProgressData.SideMissions)
            {
                int ty; var medal = st.Value("highestmedal", null, "0x" + Hex8(kv.Key));
                string state = recs.TryGetValue(kv.Key, out ty) ? "done (" + (ty >= 1 && ty <= 3 ? RecordTypes[ty] : ty.ToString(CultureInfo.InvariantCulture)) + ")"
                             : medal != null && medal.Value != 0 ? "passed (medal " + (int)medal.Value + "), no record under this id" : "not done";
                s.SideMissions.Add(new ProgressMission { Id = Hex8(kv.Key), Title = kv.Value[0], Mission = kv.Value[1], State = state, Medal = medal != null ? (int)medal.Value : -1,
                                                         Note = kv.Value[2] + (WeakIds.Contains(kv.Key) ? " (weak)" : " (likely an optional task)") });
            }
            // every mission with a highestmedal row (no qualifier), passed or not
            var doneTitles = new HashSet<string>(recs.Keys.Where(titles.ContainsKey).Select(x => titles[x]));
            uint medalHash = SaveCodec.Joaat("highestmedal");
            var rows = new List<KeyValuePair<uint, double>>();
            foreach (var kv in st.Where)
            {
                var p = kv.Key.Split('/');
                uint b = uint.Parse(p[0], NumberStyles.HexNumber), q = uint.Parse(p[1], NumberStyles.HexNumber), o = uint.Parse(p[2], NumberStyles.HexNumber);
                if (b != medalHash || q != 0 || ProfileOwners.Contains(o)) continue;
                rows.Add(new KeyValuePair<uint, double>(o, st.Orig(kv.Value.Key, kv.Value.Value)));
            }
            foreach (var kv in rows.OrderBy(x => names.ContainsKey(x.Key) ? names[x.Key] : "zz" + Hex8(x.Key), StringComparer.Ordinal))
            {
                uint o = kv.Key;
                string title, name; titles.TryGetValue(o, out title); names.TryGetValue(o, out name);
                string[] side; ProgressData.SideMissions.TryGetValue(o, out side);
                bool passed = kv.Value != 0 || recs.ContainsKey(o) || (title != null && doneTitles.Contains(title));
                s.Missions.Add(new ProgressMission
                {
                    Id = Hex8(o), Title = title ?? (side != null ? side[0] : null), Mission = name, Medal = (int)kv.Value,
                    State = passed ? "passed" : "not passed",
                    Note = side != null ? "optional task (" + (WeakIds.Contains(o) ? "weak" : "likely") + ": the guides count every side mission)"
                         : StoryMissionOwners.Contains(o) ? "story mission"
                         : name != null && name.StartsWith("ao_") ? "strand: each car or lab in it is its own optional task" : null,
                });
            }
        }

        // ================================================================ challenges (challenges.py)

        public static readonly string[] Categories = { "combat", "criminal", "exploration", "fitness", "shopping", "sports", "survival", "vehicle" };
        static readonly uint[] CategoryIds = { 0xf5d004cf, 0x073d2400, 0x8d42de3f, 0xb246908b, 0x10ee1f26, 0xc7cd04f0, 0xafab26e8, 0xfa3d2fd7 };
        static readonly string[] CategoryLabels = { "Combat", "Criminal", "Exploration", "Fitness", "Shopping", "Sports", "Survival", "Vehicle" };
        static readonly string[][] Rewards =
        {
            new[] { "Speeder 700 GT", "Bravado Banshee" }, new[] { "Maibatsu Sanchez", "Western Zombie Bobber" },
            new[] { "Nagasaki Sea Sparrow", "Nagasaki Carbon RS" }, new[] { "Tuff BMX", "'65 Vapid Dominator" },
            new[] { "Maibatsu Boomazoom", "Truffade Thrax" }, new[] { "Vapid Stanier G2 Taxi", "Brimstone Golfer" },
            new[] { "Airboat 09", "Hauners Rhino Tank" }, new[] { "Lapwing Mallard", "Progen Emerus" },
        };
        static readonly Dictionary<uint, string[]> KnownChallenges = new Dictionary<uint, string[]>
        {
            { 0x624b005d, new[] { "Speed Kills", "Kill 3 enemies in under 30 seconds." } },
            { 0x9cc2329b, new[] { "Mugging", "Rob 5 pedestrians." } },
            { 0x8244cf1e, new[] { "WAiNK Locations", "Scan any 4 landmarks, curiosities, or sculptures with WAiNK." } },
            { 0xd5dae49d, new[] { "Gym Member", "Become a member at any gym." } },
            { 0xc58c59c7, new[] { "Vehicle Modder", "Make 5 modifications to your vehicle using a mod shop." } },
            { 0xa3649639, new[] { "Basketball Rookie", "Score a basketball shot at 3 different hoops in a day." } },
            { 0x2621d002, new[] { "Alligator Kills", "Kill 3 wild alligators." } },
            { 0x450d7231, new[] { "Vehicle Discovery", "Examine or discover 6 different vehicles." } },
        };
        const uint AwardSet = 0x348d4be2;
        const int AwardCount = 54, ChallengesFor100 = 70, ChallengesTotal = 80;
        const string EmptyParam = "{\"$type\":\"0x209f39e2\"}";
        static readonly string[] Conditions = { "{\"$type\":3423802967,", "{\"$type\":4011723164," };

        sealed class Rec
        {
            public uint Set, Id;
            public int Index;
            public bool Done;
            public JNode Node, Param, DoneNode;
        }

        /// {"$data":"0x...."} -> its value, or refuse.
        static uint StrictHex(JNode n)
        {
            var d = n != null ? n["$data"] : null;
            uint v;
            if (d == null || d.Str == null || !d.Str.StartsWith("0x") || !uint.TryParse(d.Str.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                throw new SaveException("the challenges are not laid out as the editor expects");
            return v;
        }

        static List<Rec> Records(JNode root)
        {
            var sets = SaveMoney.Path(root, SaveMore.Code, "$0x3000010d", Key("savedChallengeSets"));
            if (sets == null || sets.Arr == null) throw new SaveException("the challenges are not where the editor expects them");
            var o = new List<Rec>();
            foreach (var set in sets.Arr)
            {
                if (set.Obj == null) throw new SaveException("the challenges are not laid out as the editor expects");
                uint sid = StrictHex(set[Key("challengeSetId")]);
                var list = set[Key("savedChallenges")];
                if (list == null || list.Arr == null) throw new SaveException("the challenges are not laid out as the editor expects");
                for (int i = 0; i < list.Arr.Count; i++)
                {
                    var r = list.Arr[i];
                    var done = r[Key("isComplete")]; var param = r[Key("pSaveParam")];
                    if (r.Obj == null || done == null || (done.Num != "true" && done.Num != "false") || param == null)
                        throw new SaveException("the challenges are not laid out as the editor expects");
                    o.Add(new Rec { Set = sid, Index = i, Id = StrictHex(r[Key("challengeId")]), Done = done.Num == "true", Node = r, Param = param, DoneNode = done });
                }
            }
            return o;
        }

        /// The scores inside a pSaveParam: (score node, (base, item, scope) of the stat it follows).
        static List<KeyValuePair<JNode, uint[]>> Scores(JNode p)
        {
            var o = new List<KeyValuePair<JNode, uint[]>>();
            if (p == null || p.Obj == null) return o;
            var sub = p[Key("saveParams")];
            if (sub != null)
            {
                if (sub.Arr == null) throw new SaveException("the challenges are not laid out as the editor expects");
                foreach (var x in sub.Arr) o.AddRange(Scores(x));
            }
            var score = p[Key("score")]; var src = p[Key("sourceId")];
            if (score != null && src != null && src.Obj != null && src[Key("BaseId")] != null)
                o.Add(new KeyValuePair<JNode, uint[]>(score, new[] { StrictHex(src[Key("BaseId")]), StrictHex(src[Key("ItemId")]), StrictHex(src[Key("Scope")]) }));
            return o;
        }

        static string Tok(string t, JNode n) { return t.Substring(n.Start, n.End - n.Start); }

        static string ChallengeTitle(Rec r)
        {
            string[] k;
            if (KnownChallenges.TryGetValue(r.Id, out k)) return k[0];
            int c = Array.IndexOf(CategoryIds, r.Set);
            return c >= 0 ? CategoryLabels[c] + " challenge " + (r.Index + 1) : "Challenge " + Hex8(r.Id);
        }

        static void ReadChallenges(SaveMoney.Jsav j, Stats st, ProgressState s)
        {
            string t;
            var recs = Records(SaveMore.Root(j, SecChallenges, out t));
            for (int c = 0; c < 8; c++)
            {
                var cat = new ProgressCategory { Key = Categories[c], Label = CategoryLabels[c], Rewards = Rewards[c] };
                foreach (var r in recs.Where(x => x.Set == CategoryIds[c]))
                {
                    string[] k; KnownChallenges.TryGetValue(r.Id, out k);
                    cat.Challenges.Add(new ProgressChallenge { Id = Hex8(r.Id), N = r.Index + 1, Title = ChallengeTitle(r), Description = k != null ? k[1] : null, Done = r.Done });
                }
                cat.Done = cat.Challenges.Count(x => x.Done); cat.Of = cat.Challenges.Count;
                var cnt = st.Value("challengescompleted", "0x" + Hex8(CategoryIds[c]), Story);
                cat.Counter = cnt != null ? (long)cnt.Value : -1;
                s.Challenges.Add(cat);
            }
            s.ChallengesDone = s.Challenges.Sum(x => x.Done);
            var total = st.Value("challengescompleted", null, Story);
            s.ChallengesCounter = total != null ? (long)total.Value : -1;
            try { s.AwardsDone = Awards(t, recs).Count(x => x.Done); }
            catch (SaveException e) { s.Problems.Add("awards: " + e.Message); }
        }

        /// The 54 profile awards, checked: a complete one holds the empty parameter, an incomplete one the empty parameter
        /// or one of the two progress shapes the game writes.
        static List<Rec> Awards(string t, List<Rec> recs)
        {
            var aw = recs.Where(r => r.Set == AwardSet).ToList();
            if (aw.Count != AwardCount || aw.Select(r => r.Id).Distinct().Count() != AwardCount) throw new SaveException("the profile awards are not the 54 the editor knows");
            foreach (var r in aw)
            {
                var p = Tok(t, r.Param);
                if (p == EmptyParam) continue;
                if (r.Done) throw new SaveException("a complete award holds a condition: not a layout the editor knows");
                if (!Conditions.Any(c => p.StartsWith(c))) throw new SaveException("an award holds a condition the editor does not know");
            }
            return aw;
        }

        static byte[] CompleteChallenges(byte[] jsav, ProgressEdit e, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            string t;
            var recs = Records(SaveMore.Root(j, SecChallenges, out t));
            var menu = recs.Where(r => Array.IndexOf(CategoryIds, r.Set) >= 0).ToList();
            var want = new HashSet<uint>();
            foreach (var x in e.Challenges ?? new List<string>())
            {
                uint v;
                var s = x.StartsWith("0x") ? x.Substring(2) : x;
                if (s.Length != 8 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) throw new SaveException("a challenge id the editor does not know");
                if (!recs.Any(r => r.Id == v)) throw new SaveException("a challenge id the editor does not know");
                if (recs.Any(r => r.Id == v && Array.IndexOf(CategoryIds, r.Set) < 0)) throw new SaveException("only the CHALLENGES menu can be completed this way");
                want.Add(v);
            }
            var targets = menu.Where(r => !r.Done && (want.Contains(r.Id) || e.ChallengeCategories[Array.IndexOf(CategoryIds, r.Set)])).ToList();
            if (targets.Count == 0) return jsav;
            var st = LoadStats(jsav);
            var newCounter = new Dictionary<uint, long[]>();
            foreach (var g in targets.GroupBy(r => r.Set))
            {
                var cur = st.Value("challengescompleted", "0x" + Hex8(g.Key), Story);
                if (cur == null) throw new SaveException("the challenge counters are not where the editor expects them");
                newCounter[g.Key] = new[] { (long)cur.Value, (long)cur.Value + g.Count() };
                st.Set("challengescompleted", "0x" + Hex8(g.Key), Story, cur.Value + g.Count());
            }
            var tot = st.Value("challengescompleted", null, Story);
            if (tot == null) throw new SaveException("the challenge counters are not where the editor expects them");
            newCounter[0] = new[] { (long)tot.Value, (long)tot.Value + targets.Count };
            st.Set("challengescompleted", null, Story, tot.Value + targets.Count);
            st.Set(TP, "challengescompleted", Story, Pct32(tot.Value + targets.Count, ChallengesFor100));
            // the records, then the trackers whose score mirrors a counter
            var ed = new List<SaveMore.Ed>();
            var doneIds = new HashSet<uint>(targets.Select(r => r.Id));
            foreach (var r in targets) { ed.Add(SaveMore.Set(r.DoneNode, "true")); ed.Add(SaveMore.Set(r.Param, EmptyParam)); }
            uint counterHash = SaveCodec.Joaat("challengescompleted"), story = SaveCodec.Joaat(Story);
            int mirrored = 0, kept = 0;
            var planned = new Dictionary<string, string>();
            foreach (var r in recs)
            {
                if (r.Done || doneIds.Contains(r.Id)) continue;
                var scores = Scores(r.Param);
                for (int i = 0; i < scores.Count; i++)
                {
                    var sc = scores[i];
                    if (sc.Value[0] != counterHash || sc.Value[2] != story || !newCounter.ContainsKey(sc.Value[1])) continue;
                    var nc = newCounter[sc.Value[1]];
                    if (Tok(t, sc.Key) != nc[0].ToString(CultureInfo.InvariantCulture)) { kept++; continue; }
                    var nv = nc[1].ToString(CultureInfo.InvariantCulture);
                    ed.Add(SaveMore.Set(sc.Key, nv)); mirrored++;
                    planned[ScoreKey(r, i)] = nv;
                }
            }
            CheckNoOverlap(ed);
            var o = SaveMore.Edit(jsav, SecChallenges, (tt, root) => ed);
            // read back: the mirrored scores as planned, every other score as it was (the completed records' are replaced)
            CheckScores(jsav, o, planned, new HashSet<string>(targets.Select(r => Hex8(r.Set) + "/" + r.Index)));
            o = WriteStats(o, st);
            string t2;
            var after = Records(SaveMore.Root(SaveMoney.Load(o), SecChallenges, out t2));
            foreach (var r in after.Where(x => doneIds.Contains(x.Id) && Array.IndexOf(CategoryIds, x.Set) >= 0))
                if (!r.Done || Tok(t2, r.Param) != EmptyParam) throw new SaveException("a challenge did not read back as completed");
            foreach (var g in targets.GroupBy(r => r.Set))
                log.Add("challenges: " + CategoryLabels[Array.IndexOf(CategoryIds, g.Key)] + " +" + g.Count() + " (" + newCounter[g.Key][0] + " -> " + newCounter[g.Key][1] + " of 10)");
            log.Add("challenges completed: " + newCounter[0][0] + " -> " + newCounter[0][1] + (mirrored > 0 ? ", " + mirrored + " tracker scores kept in step" : "") + (kept > 0 ? ", " + kept + " left as they were" : ""));
            return o;
        }

        /// A tracker score's place: its set, its position in the set and its position among the record's scores.
        static string ScoreKey(Rec r, int i) { return Hex8(r.Set) + "/" + r.Index + "#" + i; }

        /// Every tracker score's token, by ScoreKey, and the records' completion flags (by set/position).
        static Dictionary<string, string> ScoreTokens(byte[] jsav, Dictionary<string, bool> done)
        {
            string t;
            var o = new Dictionary<string, string>();
            foreach (var r in Records(SaveMore.Root(SaveMoney.Load(jsav), SecChallenges, out t)))
            {
                done[Hex8(r.Set) + "/" + r.Index] = r.Done;
                var scores = Scores(r.Param);
                for (int i = 0; i < scores.Count; i++) o[ScoreKey(r, i)] = Tok(t, scores[i].Key);
            }
            return o;
        }

        /// After mirroring: each planned score reads as planned and every other score, outside the records in `replaced`
        /// (set/position, whose parameter was replaced), is exactly as it was, as is every record's completion flag.
        static void CheckScores(byte[] before, byte[] after, Dictionary<string, string> planned, HashSet<string> replaced)
        {
            const string Bad = "a challenge tracker score did not read back as written";
            var d0 = new Dictionary<string, bool>(); var d1 = new Dictionary<string, bool>();
            var a = ScoreTokens(before, d0); var b = ScoreTokens(after, d1);
            if (d0.Count != d1.Count) throw new SaveException(Bad);
            foreach (var kv in d0)
            {
                bool v;
                if (!d1.TryGetValue(kv.Key, out v) || (!replaced.Contains(kv.Key) && v != kv.Value)) throw new SaveException(Bad);
            }
            foreach (var kv in a)
            {
                if (replaced.Contains(kv.Key.Substring(0, kv.Key.IndexOf('#')))) continue;
                string now, want;
                if (!b.TryGetValue(kv.Key, out now) || now != (planned.TryGetValue(kv.Key, out want) ? want : kv.Value)) throw new SaveException(Bad);
            }
            foreach (var k in b.Keys) if (!a.ContainsKey(k) && !replaced.Contains(k.Substring(0, k.IndexOf('#')))) throw new SaveException(Bad);
            if (planned.Keys.Any(k => !a.ContainsKey(k))) throw new SaveException(Bad);
        }

        static void CheckNoOverlap(List<SaveMore.Ed> ed)
        {
            var s = ed.OrderBy(x => x.Start).ToList();
            for (int i = 1; i < s.Count; i++) if (s[i].Start < s[i - 1].End) throw new SaveException("two edits overlap; nothing written");
        }

        static byte[] CompleteAwards(byte[] jsav, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            string t;
            var recs = Records(SaveMore.Root(j, SecChallenges, out t));
            var aw = Awards(t, recs);
            var targets = aw.Where(r => !r.Done).ToList();
            if (targets.Count == 0) return jsav;
            var ed = new List<SaveMore.Ed>();
            foreach (var r in targets) { ed.Add(SaveMore.Set(r.DoneNode, "true")); ed.Add(SaveMore.Set(r.Param, EmptyParam)); }
            var o = SaveMore.Edit(jsav, SecChallenges, (tt, root) => ed);
            string t2;
            var after = Awards(t2 = SaveMoney.Text(SaveMoney.Load(o), SaveMoney.Section(SaveMoney.Load(o), SecChallenges)), Records(SaveMore.Root(SaveMoney.Load(o), SecChallenges, out t2)));
            if (after.Count(r => r.Done) != AwardCount || after.Select(r => r.Id).Except(aw.Select(r => r.Id)).Any()) throw new SaveException("the awards did not read back as completed");
            log.Add("profile awards: " + (AwardCount - targets.Count) + " -> " + AwardCount + " of " + AwardCount);
            return o;
        }

        // ================================================================ cheats (challenges.read_cheats / apply_cheats, cheatdata.py)

        const uint CheatSet = 0xd6d53427;
        const string CheatLayout = "the cheat records or unlock lists are not laid out as the editor expects";
        static readonly string KUnlockIds = Key("UnlockItemHashArray"), KUnlockStates = Key("UnlockItemPackedDataArray");

        static uint HexId(string s) { return uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture); }

        /// The 62 cheat trackers by tracker id, after checking the set: exactly the 62 trackers, each record holding only
        /// the keys the game writes and an object for its parameter.
        static Dictionary<uint, Rec> CheatRecords(JNode root)
        {
            List<Rec> all;
            try { all = Records(root); }
            catch (SaveException) { throw new SaveException(CheatLayout); }
            var recs = all.Where(r => r.Set == CheatSet).ToList();
            var want = new HashSet<uint>(ProgressData.Cheats.Select(c => HexId(c[2])));
            if (recs.Count != ProgressData.Cheats.Length || !new HashSet<uint>(recs.Select(r => r.Id)).SetEquals(want)) throw new SaveException(CheatLayout);
            string[] keys = { "$type", Key("challengeId"), Key("isComplete"), Key("pSaveParam") };
            foreach (var r in recs)
                if (r.Node.Obj.Count != keys.Length || keys.Any(k => r.Node[k] == null) || r.Param.Obj == null) throw new SaveException(CheatLayout);
            return recs.ToDictionary(r => r.Id);
        }

        sealed class Unlock { public int Section, Pos, State; }

        /// A typed array {"$content": kind, "$data": [...]} with nothing else: its values (none when "$data" is left out).
        static List<JNode> Typed(JNode n, string kind)
        {
            if (n == null || n.Obj == null || n.Obj.Keys.Any(k => k != "$content" && k != "$data") || n["$content"] == null || n["$content"].Str != kind)
                throw new SaveException(CheatLayout);
            var d = n["$data"];
            if (d == null) return new List<JNode>();
            if (d.Arr == null) throw new SaveException(CheatLayout);
            return d.Arr;
        }

        static int Count(string s, string sub) { int n = 0, i = 0; while ((i = s.IndexOf(sub, i, StringComparison.Ordinal)) >= 0) { n++; i += sub.Length; } return n; }

        /// Where each cheat and the story marker sit in the unlock lists: every section naming either key holds both, once
        /// each, at the top of its code block, as an int_array and a char_array of the same length; each of the 62 ids and
        /// the marker is there exactly once with a state from 0 to 255. `lists` gets the sections that hold the lists.
        static Dictionary<uint, Unlock> UnlockLists(SaveMoney.Jsav j, out HashSet<int> lists)
        {
            var want = new HashSet<uint>(ProgressData.Cheats.Select(c => HexId(c[1]))) { ProgressData.CheatStoryMarker };
            var found = new Dictionary<uint, Unlock>();
            lists = new HashSet<int>();
            string ki = "\"" + KUnlockIds + "\"", ks = "\"" + KUnlockStates + "\"";
            for (int n = 0; n < j.Count; n++)
            {
                var t = SaveMoney.Text(j, n);
                if (t.IndexOf(ki, StringComparison.Ordinal) < 0 && t.IndexOf(ks, StringComparison.Ordinal) < 0) continue;
                if (Count(t, ki) != 1 || Count(t, ks) != 1) throw new SaveException(CheatLayout);
                JNode root;
                try { int p = 0; root = JNode.Parse(t, ref p); }
                catch (Exception) { throw new SaveException(CheatLayout); }
                var pay = SaveMoney.Path(root, SaveMore.Code, "$0x" + j.Ents[n][0].ToString("x8"));
                if (pay == null || pay.Obj == null) throw new SaveException(CheatLayout);
                var ids = Typed(pay[KUnlockIds], "int_array");
                var states = Typed(pay[KUnlockStates], "char_array");
                if (ids.Count != states.Count) throw new SaveException(CheatLayout);
                for (int i = 0; i < ids.Count; i++)
                {
                    var tok = ids[i].Num;
                    long v;
                    if (tok == null || !IsInteger(tok) || !long.TryParse(tok, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)
                        || v < -0x80000000L || v > 0xffffffffL) throw new SaveException(CheatLayout);
                    uint u = (uint)(v & 0xffffffff);
                    if (!want.Contains(u)) continue;
                    var st = states[i].Num;
                    if (found.ContainsKey(u) || st == null || st.Length < 1 || st.Length > 3 || !st.All(char.IsDigit) || int.Parse(st, CultureInfo.InvariantCulture) > 255)
                        throw new SaveException(CheatLayout);
                    found[u] = new Unlock { Section = n, Pos = i, State = int.Parse(st, CultureInfo.InvariantCulture) };
                }
                lists.Add(n);
            }
            if (!want.SetEquals(found.Keys)) throw new SaveException(CheatLayout);
            return found;
        }

        static bool IsInteger(string s)
        {
            int i = s.StartsWith("-") ? 1 : 0;
            return s.Length > i && s.Substring(i).All(c => c >= '0' && c <= '9');
        }

        static void ReadCheats(SaveMoney.Jsav j, ProgressState s)
        {
            string t;
            var recs = CheatRecords(SaveMore.Root(j, SecChallenges, out t));
            HashSet<int> lists;
            var found = UnlockLists(j, out lists);
            foreach (var c in ProgressData.Cheats)
            {
                var u = found[HexId(c[1])];
                s.Cheats.Add(new ProgressCheat { Name = c[0], Id = c[1], Tracker = c[2], Buttons = c[3], State = u.State,
                                                 Unlocked = (u.State & ProgressData.CheatUnlocked) != 0, TrackerDone = recs[HexId(c[2])].Done });
            }
            s.CheatsUnlocked = s.Cheats.Count(x => x.Unlocked);
            var m = found[ProgressData.CheatStoryMarker];
            s.CheatsStoryFlag = (m.State & ProgressData.CheatUnlocked) != 0 ? 1 : 0;
        }

        /// The cheats an edit names: all, or by unlock or tracker id (8 hex digits, 0x optional), in cheatdata's order.
        static List<string[]> ChosenCheats(ProgressEdit e, List<Rec> allRecs)
        {
            if (e.CheatsAll) return ProgressData.Cheats.ToList();
            var pick = new HashSet<string>();
            foreach (var x in e.Cheats ?? new List<string>())
            {
                var h = x != null && x.StartsWith("0x") ? x.Substring(2) : x;
                uint v;
                if (h == null || h.Length != 8 || !uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) throw new SaveException("a cheat id is not 8 hex digits");
                var c = ProgressData.Cheats.FirstOrDefault(r => HexId(r[1]) == v || HexId(r[2]) == v);
                if (c == null) throw new SaveException(allRecs.Any(r => r.Id == v) ? "only the 62 cheats can be unlocked this way" : "a cheat id the editor does not know");
                pick.Add(c[1]);
            }
            return ProgressData.Cheats.Where(c => pick.Contains(c[1])).ToList();
        }

        /// Each chosen cheat: bit 2 of its unlock state set and its tracker completed (isComplete true, the empty
        /// parameter); with the story flag, bit 2 of the story marker too. Nothing else changes.
        static byte[] UnlockCheats(byte[] jsav, ProgressEdit e, List<string> log)
        {
            var j = SaveMoney.Load(jsav);
            string t;
            var root = SaveMore.Root(j, SecChallenges, out t);
            var recs = CheatRecords(root);
            var allRecs = Records(root);
            HashSet<int> lists;
            var found = UnlockLists(j, out lists);
            int secCh = SaveMoney.Section(j, SecChallenges);
            if (lists.Contains(secCh)) throw new SaveException(CheatLayout);
            var chosen = ChosenCheats(e, allRecs);
            const int Bit = ProgressData.CheatUnlocked;
            var states = new Dictionary<uint, int[]>();
            foreach (var c in chosen) { var u = found[HexId(c[1])]; if ((u.State & Bit) == 0) states[HexId(c[1])] = new[] { u.State, u.State | Bit }; }
            var mk = found[ProgressData.CheatStoryMarker];
            if (e.CheatsStoryFlag && (mk.State & Bit) == 0) states[ProgressData.CheatStoryMarker] = new[] { mk.State, mk.State | Bit };
            var trackers = chosen.Select(c => recs[HexId(c[2])]).Where(r => !r.Done).ToList();
            if (states.Count == 0 && trackers.Count == 0) return jsav;
            var o = jsav;
            if (trackers.Count > 0)
            {
                var ed = new List<SaveMore.Ed>();
                foreach (var r in trackers) { ed.Add(SaveMore.Set(r.DoneNode, "true")); ed.Add(SaveMore.Set(r.Param, EmptyParam)); }
                CheckNoOverlap(ed);
                o = SaveMore.Edit(o, SecChallenges, (tt, rr) => ed);
            }
            foreach (var sec in states.Keys.Select(u => found[u].Section).Distinct().ToList())
            {
                var mine = states.Where(kv => found[kv.Key].Section == sec).ToList();
                o = SaveMore.Edit(o, j.Ents[sec][0], (tt, rr) =>
                {
                    var data = Typed(SaveMoney.Path(rr, SaveMore.Code, "$0x" + j.Ents[sec][0].ToString("x8"), KUnlockStates), "char_array");
                    var ed = new List<SaveMore.Ed>();
                    foreach (var kv in mine)
                    {
                        var node = data[found[kv.Key].Pos];
                        if (node.Num != kv.Value[0].ToString(CultureInfo.InvariantCulture)) throw new SaveException("an unlock state is not what was read; nothing written");
                        ed.Add(SaveMore.Set(node, kv.Value[1].ToString(CultureInfo.InvariantCulture)));
                    }
                    return ed;
                });
            }
            // read back: the chosen cheats unlocked and complete, the marker as asked, every other record and state as it was
            var j2 = SaveMoney.Load(o);
            string t2;
            var root2 = SaveMore.Root(j2, SecChallenges, out t2);
            var recs2 = CheatRecords(root2);
            HashSet<int> lists2;
            var found2 = UnlockLists(j2, out lists2);
            var doneIds = new HashSet<uint>(trackers.Select(r => r.Id));
            if (chosen.Any(c => (found2[HexId(c[1])].State & Bit) == 0 || !recs2[HexId(c[2])].Done)
                || ((found2[ProgressData.CheatStoryMarker].State & Bit) != 0) != (e.CheatsStoryFlag || (mk.State & Bit) != 0)
                || found.Any(kv => found2[kv.Key].State != (states.ContainsKey(kv.Key) ? states[kv.Key][1] : kv.Value.State))
                || !lists2.SetEquals(lists))
                throw new SaveException("the cheats did not read back as written");
            var before = allRecs.ToDictionary(r => r.Set.ToString("x8") + r.Id.ToString("x8"));
            var after = Records(root2);
            if (after.Count != allRecs.Count) throw new SaveException("the cheats did not read back as written");
            foreach (var r in after)
            {
                Rec b;
                if (!before.TryGetValue(r.Set.ToString("x8") + r.Id.ToString("x8"), out b)) throw new SaveException("the cheats did not read back as written");
                bool target = r.Set == CheatSet && doneIds.Contains(r.Id);
                if (target ? (!r.Done || Tok(t2, r.Param) != EmptyParam) : (r.Done != b.Done || Tok(t2, r.Param) != Tok(t, b.Param)))
                    throw new SaveException("the cheats did not read back as written");
            }
            foreach (var c in chosen)
            {
                bool st = states.ContainsKey(HexId(c[1])), tr = doneIds.Contains(HexId(c[2]));
                if (st || tr) log.Add("cheat " + (st ? "unlocked" : "tracker completed") + ": " + c[0]);
            }
            if (states.ContainsKey(ProgressData.CheatStoryMarker)) log.Add("cheats usable before the story ends (story marker " + mk.State + " -> " + (mk.State | Bit) + ")");
            return o;
        }

        // ================================================================ stunts (completiondata.py, savedit.stunt_edits)

        static readonly string[] StuntKeys = { "jumps", "base", "bridges" };
        static readonly string[] StuntLabels = { "Stunt jumps", "Base jumps", "Under the bridge and knife flights" };
        static readonly uint[][] StuntHashes = { ProgressData.StuntJumps, ProgressData.BaseJumps, ProgressData.BridgesAndKnifeFlights };
        static readonly string[][] StuntCounters = { new[] { "stuntjumps" }, new[] { "basejumps" }, new[] { "underthebridge", "knifeflights" } };
        static readonly int[][] StuntCounterTotals = { new[] { 130 }, new[] { 25 }, new[] { 202, 40 } };
        static readonly int[] StuntGameTotals = { 130, 25, 242 };
        const int StuntsFor100 = 300;

        static void ReadStunts(Stats st, ProgressState s)
        {
            for (int g = 0; g < 3; g++)
            {
                var states = StuntHashes[g].Select(h => st.Value("completionstate", "0x" + Hex8(h), Story)).Where(x => x != null).ToList();
                s.Stunts.Add(new ProgressStunts { Key = StuntKeys[g], Label = StuntLabels[g], Count = states.Count, GameTotal = StuntGameTotals[g], Done = states.Count(x => x.Value != 0) });
            }
            var u = st.Value("uniquestuntscompleted", "totalstunts", Story);
            s.StuntsUnique = u != null ? (long)u.Value : -1;
        }

        static List<int> Split(int n, int[] totals)
        {
            if (totals.Length == 1) return new List<int> { n };
            int whole = totals.Sum();
            if (n == whole) return totals.ToList();
            var parts = totals.Select(x => n * x / whole).ToList();
            parts[0] += n - parts.Sum();
            return parts;
        }

        static byte[] CompleteStunts(byte[] jsav, bool[] which, List<string> log)
        {
            var st = LoadStats(jsav);
            Func<string, string, double?> val = (b, q) => st.Value(b, q, Story);
            // put: queue a change only when the row exists and differs from the save (as stunt_edits' put)
            Action<string, string, double> put = (b, q, v) => { if (st.Value(b, q, Story) != null) st.Set(b, q, Story, v); };
            var uniqueNow = new Dictionary<string, int>();
            var origUnique = new Dictionary<string, double?>();
            int marked = 0;
            for (int g = 0; g < 3; g++)
            {
                var rows = StuntHashes[g].Select(h => "0x" + Hex8(h)).Where(q => val("completionstate", q) != null).ToList();
                if (which[g])
                {
                    foreach (var q in rows)
                    {
                        if (val("found", q) != null)
                        {
                            if (st.TypeOf("found", q, Story) != "bool") throw new SaveException("a stunt row is not what the editor expects");
                            put("found", q, 1);
                        }
                        if (val("completionstate", q) == 0) { put("completionstate", q, 1); marked++; }
                        var times = val("numtimescompleted", q);
                        if (times != null && times.Value == 0) put("numtimescompleted", q, 1);
                    }
                    var share = Split(rows.Count, StuntCounterTotals[g]);
                    for (int k = 0; k < StuntCounters[g].Length; k++) uniqueNow[StuntCounters[g][k]] = share[k];
                }
                else
                    foreach (var q in StuntCounters[g]) { var r = val("uniquestuntscompleted", q); uniqueNow[q] = r != null ? (int)r.Value : 0; }
            }
            for (int g = 0; g < 3; g++)
            {
                if (!which[g]) continue;
                foreach (var q in StuntCounters[g])
                {
                    origUnique[q] = val("uniquestuntscompleted", q);
                    put("uniquestuntscompleted", q, uniqueNow[q]);
                    put("numfound", q, uniqueNow[q]);
                    var r = val("stuntscompleted", q);
                    if (r != null) put("stuntscompleted", q, Math.Max(r.Value, uniqueNow[q]));
                }
            }
            int total = uniqueNow.Values.Sum();
            var oldTotal = val("uniquestuntscompleted", "totalstunts");
            put("uniquestuntscompleted", "totalstunts", total);
            var rt = val("stuntscompleted", "totalstunts");
            if (rt != null) put("stuntscompleted", "totalstunts", Math.Max(rt.Value, total));
            put(TP, "totalstunts", Math.Round(Math.Min(100.0, total * 100.0 / StuntsFor100), 6, MidpointRounding.ToEven));
            if (!st.Changed) return jsav;
            var o = WriteStats(jsav, st);
            for (int g = 0; g < 3; g++) if (which[g]) log.Add(StuntLabels[g] + ": every stunt in the save completed");
            log.Add("unique stunts: " + (oldTotal != null ? ((long)oldTotal.Value).ToString(CultureInfo.InvariantCulture) : "?") + " -> " + total + " (" + marked + " newly completed)");
            return o;
        }

        // ================================================================ meditation (activities.py)

        const string SpotBase = "0xa74bee3d";
        static readonly uint[] Spots =
        {
            0x2eeb9ddd, 0x4e7cb866, 0x555feac5, 0x64a7f37a, 0x67c08f86, 0x7c6a1448, 0x8335543e, 0x8c9bb4ab, 0x9132e266,
            0xa0cfdd13, 0xa3088621, 0xaaacf0cd, 0xb448a8a1, 0xba2d8fce, 0xc37fa272, 0xc7a54f5a, 0xe7db6b29, 0xea10142f,
        };
        static readonly string[] CharOwner = { "charlucia", "charjason" };

        static void ReadMeditation(Stats st, ProgressState s)
        {
            s.MeditationDone = Spots.Count(h => (st.Value(SpotBase, "0x" + Hex8(h), Story) ?? 0) != 0);
            var u = st.Value("uniquemeditations", null, Story);
            s.MeditationCounter = u != null ? (long)u.Value : -1;
        }

        /// A stat moved by an edit: (base, qualifier, owner) hashes, its old and new values, and whether it is a whole number.
        sealed class Moved { public uint[] Key; public double Old, New; public bool Whole; }

        /// Incomplete trackers whose score follows a moved row and equals its old value get the new one.
        static byte[] MirrorTrackers(byte[] jsav, List<Moved> moved, List<string> log)
        {
            if (moved.Count == 0) return jsav;
            int n = 0, kept = 0;
            var planned = new Dictionary<string, string>();
            var o = SaveMore.Edit(jsav, SecChallenges, (t, root) =>
            {
                var ed = new List<SaveMore.Ed>();
                foreach (var r in Records(root))
                {
                    if (r.Done) continue;
                    var scores = Scores(r.Param);
                    for (int i = 0; i < scores.Count; i++)
                    {
                        var sc = scores[i];
                        var m = moved.FirstOrDefault(x => x.Key[0] == sc.Value[0] && x.Key[1] == sc.Value[1] && x.Key[2] == sc.Value[2]);
                        if (m == null || !m.Whole) continue;
                        var tok = Tok(t, sc.Key);
                        if (tok.TrimStart('-').Length == 0 || !tok.TrimStart('-').All(char.IsDigit)) continue;
                        if (tok != ((long)m.Old).ToString(CultureInfo.InvariantCulture)) { kept++; continue; }
                        var nv = ((long)m.New).ToString(CultureInfo.InvariantCulture);
                        ed.Add(SaveMore.Set(sc.Key, nv)); n++;
                        planned[ScoreKey(r, i)] = nv;
                    }
                }
                CheckNoOverlap(ed);
                return ed;
            });
            CheckScores(jsav, o, planned, new HashSet<string>());
            if (n > 0) log.Add(n + " challenge tracker scores kept in step");
            if (kept > 0) log.Add(kept + " challenge tracker scores left as they were (edited before)");
            return o;
        }

        static byte[] CompleteMeditation(byte[] jsav, int who, List<string> log)
        {
            if (who < 0 || who > 1) throw new SaveException("meditations count for Lucia (0) or Jason (1)");
            var st = LoadStats(jsav);
            var fresh = new List<uint>();
            foreach (var h in Spots)
            {
                var v = st.Value(SpotBase, "0x" + Hex8(h), Story);
                if (v == null) throw new SaveException("the meditation spots are not where the editor expects them");
                if (v.Value == 0) fresh.Add(h);
            }
            if (fresh.Count == 0) return jsav;
            int n = fresh.Count;
            foreach (var h in fresh) st.Set(SpotBase, "0x" + Hex8(h), Story, 1);
            var unique = st.Value("uniquemeditations", null, Story);
            var total = st.Value("totalmeditations", null, Story);
            var mine = st.Value("totalmeditations", null, CharOwner[who]);
            if (unique == null || total == null || mine == null) throw new SaveException("the meditation counters are not where the editor expects them");
            st.Set("uniquemeditations", null, Story, unique.Value + n);
            st.Set("totalmeditations", null, Story, total.Value + n);
            st.Set("totalmeditations", null, CharOwner[who], mine.Value + n);
            st.Set(TP, "uniquemeditations", Story, Pct32(unique.Value + n, 15));
            var o = WriteStats(jsav, st);
            uint story = SaveCodec.Joaat(Story);
            log.Add("meditation spots: " + (long)unique.Value + " -> " + (long)(unique.Value + n) + " (" + n + " spots, solo meditations for " + SaveMoney.Who[who] + ")");
            o = MirrorTrackers(o, new List<Moved>
            {
                new Moved { Key = new[] { SaveCodec.Joaat("totalmeditations"), 0u, story }, Old = total.Value, New = total.Value + n, Whole = true },
                new Moved { Key = new[] { SaveCodec.Joaat("uniquemeditations"), 0u, story }, Old = unique.Value, New = unique.Value + n, Whole = true },
            }, log);
            return o;
        }

        // ================================================================ activities (activities2.py)

        public static readonly string[] ActivityKeys = { "videogames", "races", "racechallenges", "shootingranges", "pool", "minigolf", "drones", "bret" };
        static readonly string[] ActivityLabels = { "VIDEO GAMES PLAYED", "UNIQUE RACES WON", "RACE CHALLENGE GOLD MEDALS", "SHOOTING RANGE GOLD MEDALS",
                                                    "POOL OPPONENTS DEFEATED", "MINI GOLF LOCATIONS PLAYED", "DRONE TIME TRIALS COMPLETED", "BRET'S TARGET DECKS" };
        static readonly string[][] ActivityCounter =
        {
            new[] { "0x40af8eca", null, "arcadegameany" }, new[] { "uniqueraceswon", null, Story }, new[] { "numgoldmedals", "racechallenges", Story },
            new[] { "shootingrangegoldmedals", null, Story }, new[] { "opponentsdefeated", "pool", Story }, new[] { "golfcoursescompleted", null, Story },
            new[] { "droneracesroutescompleted", null, Story }, new[] { "0xa49f352b", "cs_bret_vogel", Story },
        };
        static readonly string[] ActivityPct = { "arcadegameany", "uniqueraceswon", "racechallenges", "shootingrangegoldmedals", "pool", "golfcoursescompleted", "droneracesroutescompleted", "0xa49f352b" };
        static readonly int[] ActivityOf = { 4, 30, 10, 42, 5, 2, 42, 15 };
        static readonly string[] ActivityConfidence = { "verified", "inferred", "inferred", "verified", "inferred", "inferred", "inferred", "counter_only" };
        const int Gold = 4;

        static readonly string[] Arcade = { "arcadegamesurvivor", "arcadegametenebrae", "arcadegamebangforyourbuck", "arcadegametimejackersrewind" };
        static readonly uint[] Races =
        {
            0x063f3aef, 0x138ed13e, 0x1545ad16, 0x1759b54c, 0x1cd960c4, 0x2c40df1a, 0x2df90ee6, 0x35dfe3cc, 0x3998e6ec,
            0x39ef7a77, 0x3a97b294, 0x3bc1fa0e, 0x3cb1207f, 0x40500734, 0x45ed32eb, 0x4849131c, 0x520f3da1, 0x62fc6d09,
            0x7a88f79b, 0x8a528867, 0x933828f9, 0x959544ac, 0x968b33a9, 0xa9710164, 0xaad55c3d, 0xb9dffa52, 0xba1e9b50,
            0xbc6ebba5, 0xbf54853b, 0xc84cb7ac, 0xc85c8052, 0xcd8a21a6, 0xd88ca927, 0xdc4de70d, 0xe2b74c00, 0xe9bf7da0,
            0xecd5c9f9, 0xf2f6f630, 0xf600aec8, 0xfc237a04, 0xff7f818a,
        };
        static readonly string[] RaceGroups = { "vcgroup", "thrillbillymudclubgroup", "gellhornracewaygroup", "hamletboonespeedwaygroup", "ambrosiagroup", "lcgroup" };
        static readonly string[] RaceGroupLabels = { "Hit 'n' Run VC", "Thrillbilly Mud Club", "Gellhorn Raceway", "Boone Speedway", "Ambrosia Raceway", "Animal Crackers" };
        static readonly int[] RaceGroupSizes = { 9, 8, 11, 2, 2, 8 };
        static readonly string[] RaceChallenges =
        {
            "0x5f1c728d", "0x751cc590", "0x83bc934e", "0x9caae678", "0xf1ce4060", "gellhornracewaydragstrip", "mountkalagadownhillmtb",
            "hamletbackyardbmx", "0x5d16f293", "mudclubairtime", "mudclubhillclimb", "mudclubswamprun", "mudclubdragstrip",
        };
        static readonly string[] Tiers = { "beginner", "intermediate", "advanced", "master" };
        static readonly string[][] Ranges =     // venue, range, tiers (indexes into Tiers)
        {
            new[] { "griffin", "3point", "012" }, new[] { "griffin", "hook", "012" }, new[] { "griffin", "loop", "012" },
            new[] { "griffin", "compound", "123" }, new[] { "griffin", "maze", "123" }, new[] { "griffin", "villa", "123" },
            new[] { "rodgers", "alien", "0123" }, new[] { "rodgers", "copsandrobbers", "0123" }, new[] { "rodgers", "hunting", "0123" },
            new[] { "rodgers", "market", "0123" }, new[] { "rodgers", "saloon", "0123" }, new[] { "rodgers", "undead", "0123" },
        };
        static readonly string[] Venues = { "griffin", "rodgers" };
        static readonly string[] MedalBases = { "shootingrangebronzemedals", "shootingrangesilvermedals", "shootingrangegoldmedals" };
        static readonly int[] MedalNeed = { 2, 3, 4 };
        const string TotalMedals = "shootingrangetotalmedals";
        static readonly string[] PoolVenues = { "pooldelights", "poolkowaachobee", "poolrustyanchor", "poolskeetersbar", "poolthethirstywolf", "poolzoticos", "0x02ee1e5a" };
        const string PoolFlag = "0x68ea5b9f";
        static readonly string[] MiniGolf = { "frontieradventuregolf", "kinggatoradventuregolf" };
        static readonly string[] DroneVenues = { "ambrosia", "balsero", "buckskinswamp", "capri", "daltonisland", "downtown", "draperisland", "hamlet",
                                                 "millport", "moreausawmill", "portgellhorn", "vicebeach", "waningsands", "watsonbay" };
        static readonly string[] DroneRoutes = { "routea", "routeb", "routec" };
        const string Decks = "0xa49f352b", Bret = "cs_bret_vogel";

        /// The courses: (venue, range owner, tier).
        static IEnumerable<string[]> Courses()
        {
            foreach (var r in Ranges)
                foreach (var c in r[2])
                    yield return new[] { r[0], r[0] + r[1] + "range", Tiers[c - '0'] };
        }

        static int Items(Stats st, int k, out int itemsTotal)
        {
            Func<string, string, string, double> v = (b, q, o) => st.Value(b, q, o) ?? 0;
            switch (ActivityKeys[k])
            {
                case "videogames": itemsTotal = Arcade.Length; return Arcade.Count(g => v("started", null, g) != 0);
                case "races": itemsTotal = Races.Length; return Races.Count(r => v("raceswon", "0x" + Hex8(r), Story) != 0);
                case "racechallenges": itemsTotal = RaceChallenges.Length; return RaceChallenges.Count(c => v("highestmedal", c, Story) >= Gold);
                case "shootingranges": itemsTotal = Courses().Count(); return Courses().Count(c => v("highestmedal", c[2], c[1]) >= Gold);
                case "pool": itemsTotal = PoolVenues.Length; return PoolVenues.Count(p => v(PoolFlag, p, Story) != 0);
                case "minigolf": itemsTotal = MiniGolf.Length; return MiniGolf.Count(g => v("coursecompleted", null, g) != 0);
                case "drones": itemsTotal = DroneVenues.Length * DroneRoutes.Length; return DroneVenues.Sum(d => DroneRoutes.Count(r => v("completionstate", r, d) != 0));
                default: itemsTotal = 15; var dk = st.Value(Decks, Bret, Story); return dk != null ? (int)dk.Value : -1;
            }
        }

        static void ReadActivities(Stats st, ProgressState s)
        {
            for (int k = 0; k < ActivityKeys.Length; k++)
            {
                var c = ActivityCounter[k];
                var cnt = st.Value(c[0], c[1], c[2]);
                var pct = st.Value(TP, ActivityPct[k], Story);
                int total, items = Items(st, k, out total);
                bool consistent = cnt != null && items == (long)cnt.Value;
                if (ActivityKeys[k] == "bret") { var sw = st.Value(Decks, null, Story); consistent = cnt != null && sw != null && sw.Value == cnt.Value; }
                s.Activities.Add(new ProgressActivity
                {
                    Key = ActivityKeys[k], Label = ActivityLabels[k], Counter = cnt != null ? (long)cnt.Value : -1, Of = ActivityOf[k], Items = items, ItemsTotal = total,
                    Percent = pct ?? -1, Confidence = ActivityConfidence[k], Consistent = consistent, FullOffered = ActivityKeys[k] != "bret",
                });
            }
        }

        /// Queues changes on the stats and remembers each moved row (for the tracker mirrors), as activities2.Edit.
        sealed class ActEd
        {
            public Stats St;
            public Dictionary<string, Moved> MovedRows = new Dictionary<string, Moved>();

            public double Get(string b, string q, string o)
            {
                var v = St.Value(b, q, o ?? Story);
                if (v == null) throw new SaveException("an activity row is not where the editor expects it");
                return v.Value;
            }

            public bool Put(string b, string q, string o, double nv)
            {
                o = o ?? Story;
                double old = Get(b, q, o);
                string type = St.TypeOf(b, q, o);
                if (type == "float") { if (old == F32(nv)) return false; }
                else if (old == nv) return false;
                St.Set(b, q, o, nv);
                var k = H(b).ToString("x8") + "/" + H(q).ToString("x8") + "/" + H(o).ToString("x8");
                Moved m;
                if (!MovedRows.TryGetValue(k, out m)) MovedRows[k] = m = new Moved { Key = new[] { H(b), H(q), H(o) }, Old = old, Whole = type != "bool" && type != "float" };
                m.New = St.Value(b, q, o).Value;
                return true;
            }

            public void Add(string b, string q, string o, double n) { if (n != 0) Put(b, q, o, Get(b, q, o) + n); }

            public double RaiseTo(string b, string q, string o, double target)
            {
                double cur = Get(b, q, o);
                if (target > cur) { Put(b, q, o, target); return target - cur; }
                return 0;
            }
        }

        static void Percent(ActEd ed, int k, double count) { ed.Put(TP, ActivityPct[k], Story, Pct32(count, ActivityOf[k])); }

        static double Counter(ActEd ed, int k, double add)
        {
            var c = ActivityCounter[k];
            ed.Add(c[0], c[1], c[2], add);
            double nv = ed.Get(c[0], c[1], c[2]);
            Percent(ed, k, nv);
            return nv;
        }

        static double CounterOnly(ActEd ed, int k)
        {
            var c = ActivityCounter[k];
            return Counter(ed, k, Math.Max(0, ActivityOf[k] - ed.Get(c[0], c[1], c[2])));
        }

        /// One activity line at a level (1 counter, 2 full): how many items were added.
        static double ApplyActivity(ActEd ed, int k, int level)
        {
            var key = ActivityKeys[k];
            if (key == "bret")
            {
                double cur = ed.Get(Decks, Bret, Story), story = ed.Get(Decks, null, Story);
                double add = Math.Max(0, ActivityOf[k] - cur);
                Counter(ed, k, add);
                if (story == cur) ed.Add(Decks, null, Story, add);
                return add;
            }
            if (level == 1)
            {
                var c = ActivityCounter[k];
                double before = ed.Get(c[0], c[1], c[2]);
                return CounterOnly(ed, k) - before;
            }
            double n = 0;
            switch (key)
            {
                case "videogames":
                    foreach (var g in Arcade) if (ed.Get("started", null, g) == 0) { n++; ed.Put("started", null, g, 1); }
                    if (n > 0) ed.Put("started", null, "arcadegameany", 1);
                    Counter(ed, k, n);
                    return n;
                case "races":
                    foreach (var r in Races)
                    {
                        var q = "0x" + Hex8(r);
                        if (ed.Get("raceswon", q, Story) == 0) { n++; ed.Put("raceswon", q, Story, 1); ed.Add("racesplayed", q, Story, 1); }
                    }
                    for (int g = 0; g < RaceGroups.Length; g++)
                    {
                        double add = RaceGroupSizes[g] - ed.Get("uniqueraceswon", RaceGroups[g], Story);
                        if (add <= 0) continue;
                        ed.Put("uniqueraceswon", RaceGroups[g], Story, RaceGroupSizes[g]);
                        if (ed.Get("uniqueracesplayed", RaceGroups[g], Story) < RaceGroupSizes[g]) ed.Put("uniqueracesplayed", RaceGroups[g], Story, RaceGroupSizes[g]);
                        foreach (var b in new[] { "raceswon", "racesplayed", "racescompleted", "firstplacereached" }) ed.Add(b, RaceGroups[g], Story, add);
                    }
                    Counter(ed, k, n);
                    return n;
                case "racechallenges":
                    foreach (var c in RaceChallenges) if (ed.Get("highestmedal", c, Story) < Gold) { n++; ed.Put("highestmedal", c, Story, Gold); }
                    if (n == 0) return 0;
                    ed.RaiseTo("numgoldmedals", "racechallenges", Story, RaceChallenges.Length);
                    Percent(ed, k, ed.Get("numgoldmedals", "racechallenges", Story));
                    return n;
                case "shootingranges":
                    return ShootingRanges(ed, k);
                case "pool":
                    foreach (var p in PoolVenues) if (ed.Get(PoolFlag, p, Story) == 0) { n++; ed.Put(PoolFlag, p, Story, 1); ed.Add("gameswon", p, Story, 1); }
                    ed.Add("gameswon", "pool", Story, n);
                    ed.Add("gamesstarted", "pool", Story, n);
                    Counter(ed, k, n);
                    return n;
                case "minigolf":
                    foreach (var g in MiniGolf) if (ed.Get("coursecompleted", null, g) == 0) { n++; ed.Put("coursecompleted", null, g, 1); ed.Add("gamescompleted", "holes18", g, 1); }
                    ed.Add("gamescompleted", "holes18", Story, n);
                    ed.Add("gamesstarted", "holes18", Story, n);
                    Counter(ed, k, n);
                    return n;
                case "drones":
                    double found = 0;
                    foreach (var v in DroneVenues)
                    {
                        if (ed.Get("found", null, v) == 0) { found++; ed.Put("found", null, v, 1); }
                        double m = 0;
                        foreach (var r in DroneRoutes)
                        {
                            if (ed.Get("completionstate", r, v) == 0) { m++; ed.Put("completionstate", r, v, 1); }
                            if (ed.Get("attempts", r, v) < 1) ed.Put("attempts", r, v, 1);
                        }
                        ed.Add("routescompleted", null, v, m);
                        n += m;
                    }
                    ed.Add("droneracesfound", null, Story, found);
                    Counter(ed, k, n);
                    return n;
            }
            throw new SaveException("an activity the editor does not know");
        }

        /// The medal counters recounted from every course's highestmedal: bronze / silver / gold = courses at >= 2 / 3 / 4,
        /// the total = the sum of highestmedal - 1 (at most 3).
        static Dictionary<string, double> MedalCounts(Dictionary<string, double> medals)
        {
            var o = new Dictionary<string, double>();
            foreach (var c in Courses())
            {
                double m = medals[c[1] + "/" + c[2]];
                for (int i = 0; i < 3; i++)
                {
                    double hit = m >= MedalNeed[i] ? 1 : 0;
                    foreach (var k in new[] { MedalBases[i] + "||" + c[1], MedalBases[i] + "|" + c[2] + "|" + c[0], MedalBases[i] + "||" + c[0], MedalBases[i] + "||" + Story })
                        o[k] = (o.ContainsKey(k) ? o[k] : 0) + hit;
                }
                double won = Math.Max(0, Math.Min(m, Gold) - 1);
                foreach (var k in new[] { TotalMedals + "||" + c[1], TotalMedals + "|" + c[2] + "|" + c[0], TotalMedals + "||" + c[0], TotalMedals + "||" + Story })
                    o[k] = (o.ContainsKey(k) ? o[k] : 0) + won;
            }
            return o;
        }

        static double ShootingRanges(ActEd ed, int k)
        {
            var before = new Dictionary<string, double>();
            foreach (var c in Courses()) before[c[1] + "/" + c[2]] = ed.Get("highestmedal", c[2], c[1]);
            var after = new Dictionary<string, double>(before);
            foreach (var c in Courses())
            {
                string id = c[1] + "/" + c[2];
                after[id] = Math.Max(before[id], Gold);
                if (before[id] < Gold) ed.Put("highestmedal", c[2], c[1], Gold);
                if (ed.Get("unlocked", c[2], c[1]) == 0) ed.Put("unlocked", c[2], c[1], 1);
                if (ed.Get("timescompleted", c[2], c[1]) < 1) ed.Put("timescompleted", c[2], c[1], 1);
            }
            var r0 = MedalCounts(before); var r1 = MedalCounts(after);
            string goldStory = "shootingrangegoldmedals||" + Story;
            double goldNew = r1[goldStory] - r0[goldStory];
            foreach (var kv in r1)
            {
                if (kv.Key == goldStory) continue;
                var p = kv.Key.Split('|');
                ed.RaiseTo(p[0], p[1].Length > 0 ? p[1] : null, p[2], kv.Value);
            }
            var unl = new Dictionary<string, double>(); var done = new Dictionary<string, double>();
            var owners = new List<string>();
            foreach (var c in Courses())
            {
                double u = ed.Get("unlocked", c[2], c[1]) != 0 ? 1 : 0, d = ed.Get("timescompleted", c[2], c[1]) >= 1 ? 1 : 0;
                foreach (var ow in new[] { c[1], c[0] })
                {
                    if (!unl.ContainsKey(ow)) { unl[ow] = 0; done[ow] = 0; owners.Add(ow); }
                    unl[ow] += u; done[ow] += d;
                }
            }
            foreach (var ow in owners)
            {
                if (unl[ow] > 0 && ed.Get("unlocked", null, ow) == 0) ed.Put("unlocked", null, ow, 1);
                ed.RaiseTo("challengesunlocked", null, ow, unl[ow]);
                ed.RaiseTo("uniquechallengescompleted", null, ow, done[ow]);
            }
            var ranges = new Dictionary<string, double>();
            foreach (var v in Venues) ranges[v] = Ranges.Count(r => r[0] == v && ed.Get("unlocked", null, r[0] + r[1] + "range") != 0);
            foreach (var v in Venues) ed.RaiseTo("shootingrangecoursesunlocked", null, v, ranges[v]);
            ed.RaiseTo("shootingrangelocationsunlocked", null, Story, Venues.Count(v => ed.Get("unlocked", null, v) != 0));
            ed.RaiseTo("shootingrangecoursesunlocked", null, Story, ranges.Values.Sum());
            ed.RaiseTo("shootingrangechallengesunlocked", null, Story, Venues.Sum(v => unl[v]));
            ed.RaiseTo("shootingrangegoldmedals", null, Story, r1[goldStory]);
            Percent(ed, k, ed.Get("shootingrangegoldmedals", null, Story));
            return goldNew;
        }

        static byte[] CompleteActivities(byte[] jsav, ProgressEdit e, List<string> log)
        {
            for (int k = 0; k < ActivityKeys.Length; k++)
            {
                int lv = e.Activity[k];
                if (lv < 0 || lv > 2) throw new SaveException("an activity level from 0 to 2");
                if (lv == 0) continue;
                if ((ActivityConfidence[k] == "inferred" && lv == 2) || ActivityConfidence[k] == "counter_only")
                    if (!e.Unverified) throw new SaveException(ActivityLabels[k] + ": not verified on game saves; allow unverified options to write it");
            }
            var st = LoadStats(jsav);
            var ed = new ActEd { St = st };
            var lines = new List<string>();
            for (int k = 0; k < ActivityKeys.Length; k++)
            {
                if (e.Activity[k] == 0) continue;
                var c = ActivityCounter[k];
                double before = ed.Get(c[0], c[1], c[2]);
                double added = ApplyActivity(ed, k, ActivityKeys[k] == "bret" ? 1 : e.Activity[k]);
                double now = ed.Get(c[0], c[1], c[2]);
                // a line counts only when it added something (activities2.apply logs a line only for `new`, and writes
                // nothing when no line did): shooting ranges already at gold with a low counter are left as they are
                if (added > 0)
                    lines.Add(ActivityLabels[k].Substring(0, 1) + ActivityLabels[k].Substring(1).ToLowerInvariant() + ": " + (long)before + " -> " + (long)now + " of " + ActivityOf[k]
                              + (e.Activity[k] == 2 && ActivityKeys[k] != "bret" ? " (" + (long)added + " items)" : " (counter only)"));
            }
            if (lines.Count == 0 || !st.Changed) return jsav;     // as activities2.apply: nothing added, nothing written
            var o = WriteStats(jsav, st);
            log.AddRange(lines);
            return MirrorTrackers(o, ed.MovedRows.Values.ToList(), log);
        }

        // ================================================================ optional tasks (tasks.apply, counter only)

        static byte[] OptionalTasksCounter(byte[] jsav, List<string> log)
        {
            var st = LoadStats(jsav);
            var cur = st.Value("sidetaskscompleted", null, Story);
            if (cur == null || st.Value(TP, "optionaltasks", Story) == null) throw new SaveException("the optional tasks counter is not where the editor expects it");
            if (cur.Value < TasksThreshold) st.Set("sidetaskscompleted", null, Story, TasksThreshold);
            st.Set(TP, "optionaltasks", Story, TasksPercent(Math.Max(cur.Value, TasksThreshold)));
            if (!st.Changed) return jsav;
            var o = WriteStats(jsav, st);
            log.Add("optional tasks (counter only, no task recorded): " + (long)cur.Value + " -> " + (long)Math.Max(cur.Value, TasksThreshold) + " / 100");
            return o;
        }

        // ================================================================ trophies (trophydata.py, read only)

        static void ReadTrophies(byte[] jsav, ProgressState s)
        {
            var lines = s.Lines.ToDictionary(x => x.Key);
            MoreState more = null;
            try { more = SaveMore.Read(jsav); } catch (Exception) { }
            foreach (var t in ProgressData.Trophies)
            {
                var tr = new ProgressTrophy { Id = t[0], Name = t[1], Grade = t[2], Requirement = t[3], Settable = t[4] != null, Reason = t[5], Hidden = t[6] == "hidden", State = t[4] != null ? "unknown" : null };
                var back = t[4] != null ? t[4].Split(':') : null;
                if (back != null && back[0] == "line")
                {
                    ProgressLine ln;
                    LineDef def = Lines.First(x => x.Key == back[1]);
                    tr.SetBy = def.SetBy != null ? def.SetBy : back[1] == "cardsets" ? "collectibles" : back[1] == "vaults" ? "robberies" : back[1] == "markedbills" ? "fencing" : back[1] == "vehicles" ? "vehicles" : null;
                    double need = back[2].Length > 0 ? double.Parse(back[2], CultureInfo.InvariantCulture) : -1;
                    if (lines.TryGetValue(back[1], out ln))
                    {
                        bool numeric = ln.Value >= 0;
                        bool done = need >= 0 && numeric ? ln.Value >= need : ln.Done || ln.Percent >= 100 || (numeric && ln.Of > 0 && ln.Value >= ln.Of);
                        bool started = (numeric && ln.Value > 0) || ln.Percent > 0;
                        tr.State = done ? "done" : started ? "partial" : "none";
                        tr.Value = numeric ? ln.Value : -1; tr.Need = need >= 0 ? need : ln.Of;
                    }
                }
                else if (back != null && back[0] == "stunts")
                {
                    tr.SetBy = "Stunts";
                    double need = double.Parse(back[1], CultureInfo.InvariantCulture);
                    if (s.StuntsUnique >= 0) { tr.State = s.StuntsUnique >= need ? "done" : s.StuntsUnique > 0 ? "partial" : "none"; tr.Value = s.StuntsUnique; tr.Need = need; }
                }
                else if (back != null && back[0] == "levels")
                {
                    tr.SetBy = "SaveMore.Levels";
                    int top = int.Parse(back[2], CultureInfo.InvariantCulture);
                    if (more != null && more.Levels[0] != null && more.Levels[1] != null)
                    {
                        int a = more.Levels[0][0], b = more.Levels[1][0], got = Math.Min(a, top) + Math.Min(b, top);
                        tr.State = Math.Min(a, b) >= top ? "done" : got > 0 ? "partial" : "none"; tr.Value = got; tr.Need = 2 * top;
                    }
                }
                else if (back != null && back[0] == "fog")
                {
                    tr.SetBy = "SaveMore.Map";
                    if (more != null && more.MapHave >= 0)
                    {
                        tr.State = more.MapHave >= SaveMore.MapTotal ? "done" : more.MapHave > 0 ? "partial" : "none"; tr.Value = more.MapHave; tr.Need = SaveMore.MapTotal;
                    }
                }
                else if (t[0] == "a_long_road" && s.Overall >= 0)
                {
                    tr.State = s.Overall >= 100 ? "done" : s.Overall > 0 ? "partial" : "none"; tr.Value = s.Overall; tr.Need = 100;
                }
                s.Trophies.Add(tr);
            }
        }

        // ================================================================ read and apply

        public static ProgressState Read(byte[] jsav)
        {
            var s = new ProgressState();
            SaveMoney.Jsav j = null;
            Stats st = null;
            try { j = SaveMoney.Load(jsav); st = LoadStats(jsav); }
            catch (Exception ex) { s.Problems.Add("stats: " + ex.Message); }
            if (st != null)
            {
                Part(s, "checklist", () =>
                {
                    s.Lines = ReadLines(st);
                    var ov = st.Value(TP, null, Story);
                    s.Overall = ov ?? -1;
                    s.OverallComputed = OverallOf(st);
                });
                Part(s, "missions", () => ReadTasks(j, st, s));
                Part(s, "challenges", () => ReadChallenges(j, st, s));
                Part(s, "stunts", () => ReadStunts(st, s));
                Part(s, "meditation", () => ReadMeditation(st, s));
                Part(s, "activities", () => ReadActivities(st, s));
            }
            if (j != null) Part(s, "cheats", () => ReadCheats(j, s));
            Part(s, "trophies", () => ReadTrophies(jsav, s));
            return s;
        }

        /// Every section but the ones the options may change is byte for byte as it was, and the blocks are the same.
        static void SameElsewhere(byte[] a, byte[] b, HashSet<uint> allowed)
        {
            if (a == b) return;
            var x = SaveMoney.Load(a); var y = SaveMoney.Load(b);
            if (x.Count != y.Count) throw new SaveException("the save's blocks changed; nothing written");
            for (int i = 0; i < x.Count; i++)
            {
                if (x.Ents[i][0] != y.Ents[i][0] || x.Ents[i][1] != y.Ents[i][1] || x.Ents[i][2] != y.Ents[i][2]) throw new SaveException("the save's blocks changed; nothing written");
                if (!allowed.Contains(x.Ents[i][0]) && SaveMoney.Text(x, i) != SaveMoney.Text(y, i)) throw new SaveException("a section the editor did not mean to touch changed; nothing written");
            }
        }

        static void Part(ProgressState s, string what, Action a)
        {
            try { a(); }
            catch (SaveException e) { s.Problems.Add(what + ": " + e.Message); }
            catch (Exception e) { s.Problems.Add(what + ": " + e.GetType().Name); }
        }

        public static byte[] Apply(byte[] jsav, ProgressEdit e, List<string> log)
        {
            if (e == null || !e.Any) return jsav;
            if (log == null) log = new List<string>();
            // a save the helpers can't take apart (a number that is not one, a section past the end) is refused like any other
            try { return ApplyCore(jsav, e, log); }
            catch (SaveException) { throw; }
            catch (Exception ex) { throw new SaveException("the save is not laid out as the editor expects (" + ex.GetType().Name + "); nothing written"); }
        }

        static byte[] ApplyCore(byte[] jsav, ProgressEdit e, List<string> log)
        {
            if (e.ChallengeCategories == null || e.ChallengeCategories.Length != 8 || e.Stunts == null || e.Stunts.Length != 3 || e.Activity == null || e.Activity.Length != ActivityKeys.Length)
                throw new SaveException("a progress choice the editor does not know");
            var o = jsav;
            if (e.Stunts.Any(x => x)) o = CompleteStunts(o, e.Stunts, log);
            if (e.ChallengeCategories.Any(x => x) || (e.Challenges != null && e.Challenges.Count > 0)) o = CompleteChallenges(o, e, log);
            if (e.Meditation) o = CompleteMeditation(o, e.MeditationCharacter, log);
            if (e.Activity.Any(x => x != 0)) o = CompleteActivities(o, e, log);
            if (e.OptionalTasksCounter) o = OptionalTasksCounter(o, log);
            bool lines = o != jsav;                  // a checklist line moved: the overall figure follows
            var allowed = new HashSet<uint> { SecStat, SecChallenges };
            if (e.Awards) o = CompleteAwards(o, log);
            if (e.CheatsAll || (e.Cheats != null && e.Cheats.Count > 0) || e.CheatsStoryFlag)
            {
                HashSet<int> lists;
                var jj = SaveMoney.Load(o);
                UnlockLists(jj, out lists);
                foreach (var n in lists) allowed.Add(jj.Ents[n][0]);
                o = UnlockCheats(o, e, log);
            }
            // the 100% figure, as the game works it out (it does the same when it saves; Save Garage after its Completion parts)
            if (lines || e.Overall)
            {
                var st = LoadStats(o);
                var r = RefreshOverall(st);
                if (r == null) throw new SaveException("the 100% figure is not where the editor expects it");
                if (st.Changed)
                {
                    o = WriteStats(o, st);
                    log.Add("100% completion: " + F6(r[0]) + " -> " + F6(r[1]));
                }
            }
            SameElsewhere(jsav, o, allowed);
            return o;
        }
    }
}
