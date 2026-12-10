// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's capacity bars: Lucia's and Jason's health, stamina, melee-stamina and focus capacity (the length of
// the bars, not the levels SaveMore sets). Each is kept in four places: two copies in PlayerCharacter's attributeSet
// (slots 0-3, repeated at 30-33) and the points and rank rows of the stats; the four are set together.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): where each value is, which values the game
// writes and what is checked before and after writing are as Save Garage found them on game-written saves
// (engine/growth.py, with featurelib.py and savedit.py's stats rules, GPL-3.0 with the additional terms in its NOTICE).
// This is a modified version, not Save Garage, and NotHGM does not make, check or support it. Like SaveMoney, every
// value is changed in place in the text, its old token read first; nothing else of the save is written again.
// Uses WeaponsStats from SaveWeapons.cs for the stats rows.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    /// The capacities read from a save. [character 0 Lucia, 1 Jason][capacity, in SaveGrowth.Keys order].
    public sealed class GrowthState
    {
        public int[][] Value = { new[] { -1, -1, -1, -1 }, new[] { -1, -1, -1, -1 } };   // 0..100; -1: not offered in this save
        public bool[][] Consistent = { new bool[4], new bool[4] };                       // the four copies agree
        public string Problem;                                                          // why none can be read (null when they can)
    }

    /// The capacities to set: [character][capacity] 0..100, -1 (or a null row) to leave it as it is.
    public sealed class GrowthEdit
    {
        public int[][] Value = { new[] { -1, -1, -1, -1 }, new[] { -1, -1, -1, -1 } };

        public bool Any { get { return Value != null && Value.Any(r => r != null && r.Any(x => x >= 0)); } }
    }

    public static class SaveGrowth
    {
        public const int Max = 100;                                  // the game's highest written value
        public static readonly string[] Keys = { "healthmax", "staminamax", "meleestaminamax", "specialabilitymax" };
        public static readonly string[] Labels = { "Health capacity", "Stamina capacity", "Melee stamina capacity", "Focus capacity" };
        const uint Sec = 0x22a87829;                                 // PlayerCharacter
        const string KSet = "$0xdad204f6", KName = "$0xacec22be", KAttrs = "$0x749dbb9e";   // attributeSet, its name and attributes
        static readonly string[] Owner = { "charlucia", "charjason" };
        static readonly uint[] NameHash = { SaveCodec.Joaat("lucia"), SaveCodec.Joaat("jason") };
        static readonly Regex HashTok = new Regex("\\A\"0x([0-9a-fA-F]{8})\"\\z", RegexOptions.CultureInvariant);
        static readonly Regex IntTok = new Regex(@"\A-?(?:0|[1-9][0-9]*)\z", RegexOptions.CultureInvariant);
        const string Layout = "the capacity bars are not laid out as the editor expects; nothing written";
        const string Verify = "the edit did not read back exactly as planned; nothing written";

        sealed class Cap { public int Value, Mirror, Points, Rank; public JNode TokValue, TokMirror; }

        /// Each character's capacities that are offered (all four copies known ints from 0 to 100), or refused.
        static Cap[][] Inspect(byte[] jsav, out WeaponsStats st)
        {
            var j = SaveMoney.Load(jsav);
            string t = SaveMoney.Text(j, SaveMoney.Section(j, Sec));
            st = WeaponsStats.Load(jsav);
            int p = 0;
            JNode root;
            try { root = JNode.Parse(t, ref p); }
            catch (Exception) { throw new SaveException(Layout); }
            var set = SaveMoney.Path(root, SaveMore.Code, "$0x22a87829", KSet);
            if (set == null || set.Arr == null) throw new SaveException(Layout);
            var o = new Cap[2][];
            foreach (var el in set.Arr)
            {
                var name = el.Obj != null ? el[KName] : null;
                if (name == null) throw new SaveException(Layout);
                if (name.Obj != null)
                {
                    if (name.Obj.Count != 1 || name["$data"] == null) continue;   // not a typed name hash: not a character
                    name = name["$data"];
                }
                var m = HashTok.Match(t.Substring(name.Start, name.End - name.Start));
                if (!m.Success) continue;
                int c = Array.IndexOf(NameHash, uint.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                if (c < 0) continue;
                if (o[c] != null) throw new SaveException(Layout);            // a character twice: not as the game writes it
                var attrs = el[KAttrs];
                var data = attrs != null && attrs.Obj != null ? attrs["$data"] : null;
                if (data == null || data.Arr == null || data.Arr.Count < 34) throw new SaveException(Layout);
                var vals = new List<long>();
                foreach (var tok in data.Arr)
                {
                    string raw = t.Substring(tok.Start, tok.End - tok.Start);
                    long v;
                    if (!IntTok.IsMatch(raw) || !long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw new SaveException(Layout);
                    vals.Add(v);
                }
                o[c] = new Cap[4];
                for (int k = 0; k < 4; k++)
                {
                    long value = vals[k], mirror = vals[k + 30];
                    double? points = st.Value("points", Keys[k], Owner[c]), rank = st.Value("rank", Keys[k], Owner[c]);
                    // Game saves don't always keep the four copies equal; all four must still be known ints from 0 to 100.
                    if (value < 0 || value > Max || mirror < 0 || mirror > Max || points == null || rank == null
                        || !st.IsIntRow("points", Keys[k], Owner[c]) || !st.IsIntRow("rank", Keys[k], Owner[c])
                        || points < 0 || points > Max || rank < 0 || rank > Max) continue;   // an unfamiliar save: left alone
                    o[c][k] = new Cap { Value = (int)value, Mirror = (int)mirror, Points = (int)points.Value, Rank = (int)rank.Value, TokValue = data.Arr[k], TokMirror = data.Arr[k + 30] };
                }
            }
            if (o[0] == null || o[1] == null) throw new SaveException(Layout);
            return o;
        }

        /// What the capacity bars show; never throws.
        public static GrowthState Read(byte[] jsav)
        {
            var s = new GrowthState();
            try
            {
                WeaponsStats st;
                var caps = Inspect(jsav, out st);
                for (int c = 0; c < 2; c++)
                    for (int k = 0; k < 4; k++)
                    {
                        var x = caps[c][k];
                        if (x == null) continue;
                        s.Value[c][k] = x.Value;
                        s.Consistent[c][k] = x.Value == x.Mirror && x.Value == x.Points && x.Value == x.Rank;
                    }
            }
            catch (SaveException ex) { s.Problem = ex.Message; }
            catch (Exception ex) { s.Problem = "not readable (" + ex.GetType().Name + ")"; }
            return s;
        }

        /// All four copies of each chosen capacity set to the same value; the result is read back.
        public static byte[] Apply(byte[] jsav, GrowthEdit e, List<string> log)
        {
            if (e == null || !e.Any) return jsav;
            if (e.Value.Length != 2) throw new SaveException("a capacity choice the editor does not know");
            for (int c = 0; c < 2; c++)
            {
                if (e.Value[c] == null) continue;
                if (e.Value[c].Length != 4) throw new SaveException("a capacity choice the editor does not know");
                if (e.Value[c].Any(v => v > Max || v < -1)) throw new SaveException("a capacity from 0 to " + Max);
            }
            WeaponsStats st;
            var caps = Inspect(jsav, out st);
            var eds = new List<SaveMore.Ed>();
            var lines = new List<string>();
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 4; k++)
                {
                    int v = e.Value[c] == null ? -1 : e.Value[c][k];
                    if (v < 0) continue;
                    var x = caps[c][k];
                    if (x == null) throw new SaveException(Layout);
                    // each copy that differs is written, so a value the first slot already holds still brings the others in line
                    if (x.Value != v) eds.Add(SaveMore.Set(x.TokValue, v.ToString(CultureInfo.InvariantCulture)));
                    if (x.Mirror != v) eds.Add(SaveMore.Set(x.TokMirror, v.ToString(CultureInfo.InvariantCulture)));
                    if (x.Value != v || x.Mirror != v || x.Points != v || x.Rank != v)
                        lines.Add(SaveMoney.Who[c] + " " + Labels[k].ToLowerInvariant() + ": " + x.Value + " -> " + v);
                    if (!st.Set("points", Keys[k], v, Owner[c]) || !st.Set("rank", Keys[k], v, Owner[c])) throw new SaveException(Layout);
                }
            if (lines.Count == 0) return jsav;
            var j0 = SaveMoney.Load(jsav);
            string before = SaveMoney.Text(j0, SaveMoney.Section(j0, Sec));
            var o = eds.Count == 0 ? jsav : SaveMore.Edit(jsav, Sec, (t, root) => { if (t != before) throw new SaveException(Verify); return eds; });
            o = st.Write(o);
            WeaponsStats st2;
            var after = Inspect(o, out st2);
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 4; k++)
                {
                    int v = e.Value[c] == null ? -1 : e.Value[c][k];
                    if (v < 0) continue;
                    var x = after[c][k];
                    if (x == null || x.Value != v || x.Mirror != v || x.Points != v || x.Rank != v) throw new SaveException(Verify);
                }
            log.AddRange(lines);
            return o;
        }
    }
}
