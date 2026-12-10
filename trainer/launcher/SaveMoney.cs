// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// What the save editor reads and changes inside a save (the JSAV SaveCodec gives): each character's pocket cash and
// home stash, and the money stats kept in step with them. Where these are is as Save Garage found them on game-written
// saves (github.com/NotHGM/save-garage, engine/money.py, GPL-3.0): the inventory section 0xd3f59a5e holds an inventory
// per character (0 Lucia, 1 Jason) with parallel arrays (ids, parents, item, slot, quantity); money is the item
// currency_cash; pocket cash sits in slot slotid_currency_cash_20000, the home stash in the boxes under
// property_storage; stats 265 (cash in the pocket), 266 (stash) and 274 (pocket plus checking) mirror them, a row per
// character. The text is changed in place, number by number: the game is particular about how its JSON is written.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    /// A JSON value with where it is in the text: enough to find a number and put another in its place.
    sealed class JNode
    {
        public int Start, End;
        public Dictionary<string, JNode> Obj;
        public List<JNode> Arr;
        public string Str;
        public string Num;
        public JNode this[string k] { get { JNode v; return Obj != null && Obj.TryGetValue(k, out v) ? v : null; } }

        /// The values of an array, or of a {"$content":..., "$data": [...]} wrapper.
        public List<JNode> Items()
        {
            if (Arr != null) return Arr;
            var d = this["$data"];
            return d != null && d.Arr != null ? d.Arr : new List<JNode>();
        }

        public long Long() { return Num != null ? (long)double.Parse(Num, CultureInfo.InvariantCulture) : 0; }

        public static JNode Parse(string s, ref int i)
        {
            Ws(s, ref i);
            var n = new JNode { Start = i };
            char c = s[i];
            if (c == '{')
            {
                n.Obj = new Dictionary<string, JNode>();
                i++; Ws(s, ref i);
                if (s[i] == '}') { i++; n.End = i; return n; }
                while (true)
                {
                    var k = Parse(s, ref i).Str;
                    Ws(s, ref i); i++; // :
                    var v = Parse(s, ref i);
                    if (!n.Obj.ContainsKey(k)) n.Obj[k] = v;
                    Ws(s, ref i);
                    if (s[i++] == '}') break;
                }
            }
            else if (c == '[')
            {
                n.Arr = new List<JNode>();
                i++; Ws(s, ref i);
                if (s[i] == ']') { i++; n.End = i; return n; }
                while (true)
                {
                    n.Arr.Add(Parse(s, ref i));
                    Ws(s, ref i);
                    if (s[i++] == ']') break;
                }
            }
            else if (c == '"')
            {
                var sb = new StringBuilder();
                i++;
                while (s[i] != '"')
                {
                    if (s[i] == '\\') { sb.Append(s[i + 1]); i += 2; } else sb.Append(s[i++]);
                }
                i++;
                n.Str = sb.ToString();
            }
            else
            {
                int a = i;
                while (i < s.Length && "+-0123456789.eEtrufalsn".IndexOf(s[i]) >= 0) i++;
                n.Num = s.Substring(a, i - a);
            }
            n.End = i;
            return n;
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    }

    /// One money figure of a save that the editor shows and can set.
    public sealed class MoneyLine
    {
        public int Inventory;     // 0 Lucia, 1 Jason
        public string Kind;       // "pocket" or "stash"
        public long Value;
        public int Rows;          // how many money rows it is made of (the first one takes a change)
    }

    public static class SaveMoney
    {
        const uint SecInv = 0xd3f59a5e, SecStat = 0x0635cbd9;
        static readonly uint MoneyItem = SaveCodec.Joaat("currency_cash");
        static readonly uint CashSlot = SaveCodec.Joaat("slotid_currency_cash_20000");
        static readonly uint BoxSlot = SaveCodec.Joaat("slotid_currency_cash_container");
        static readonly uint PropertyStorage = SaveCodec.Joaat("property_storage");
        static readonly uint[] Accounts = { SaveCodec.Joaat("bank_checking"), SaveCodec.Joaat("bank_savings"), 0x72151ac3 };
        const string KInvs = "$0x789bdd41", KMain = "$0xfc8f2620", KGuid = "$0xb4bfeab1", KParent = "$0xc5730137",
                     KItem = "$0xbe8e255c", KSlot = "$0x12ae4287", KQty = "$0xe3fead7a", KParents = "$0xd558e4da";
        public static readonly string[] Who = { "Lucia", "Jason" };

        /// The sections of a JSAV: their index entries and texts (latin-1, byte for byte).
        internal sealed class Jsav
        {
            public byte[] Raw;
            public int Count;
            public uint[][] Ents;
        }

        internal static Jsav Load(byte[] b)
        {
            var j = new Jsav { Raw = b };
            j.Count = (int)(BitConverter.ToUInt32(b, 8) + BitConverter.ToUInt32(b, 12));
            j.Ents = new uint[j.Count][];
            for (int i = 0; i < j.Count; i++)
            {
                j.Ents[i] = new uint[5];
                for (int k = 0; k < 5; k++) j.Ents[i][k] = BitConverter.ToUInt32(b, 16 + 20 * i + 4 * k);
            }
            return j;
        }

        internal static int Section(Jsav j, uint hash)
        {
            for (int i = 0; i < j.Count; i++) if (j.Ents[i][0] == hash) return i;
            throw new SaveException("this save's layout is not one the editor knows");
        }

        internal static string Text(Jsav j, int i) { return Encoding.GetEncoding(28591).GetString(j.Raw, (int)j.Ents[i][3], (int)j.Ents[i][4]); }

        /// The JSAV with section `i`'s text replaced: the sections after it move, the index follows, and the padding
        /// after the JSON is what the game writes (a NUL, then up to the next 16-byte boundary, 2 to 17 bytes).
        internal static byte[] Replace(Jsav j, int i, string text)
        {
            var nb = Encoding.GetEncoding(28591).GetBytes(text);
            int start = (int)j.Ents[i][3], oldLen = (int)j.Ents[i][4], delta = nb.Length - oldLen;
            var last = j.Ents[j.Count - 1];
            int jsonEnd = (int)(last[3] + last[4]) + 4;          // the body's closing "]}" and what the game puts there
            var body = new List<byte>(j.Raw.Length + delta + 32);
            for (int k = 0; k < start; k++) body.Add(j.Raw[k]);
            body.AddRange(nb);
            for (int k = start + oldLen; k < jsonEnd && k < j.Raw.Length; k++) body.Add(j.Raw[k]);
            int end = body.Count;
            int pad = 2 + ((-(end + 2)) % 16 + 16) % 16;
            for (int k = 0; k < pad; k++) body.Add(0);
            var o = body.ToArray();
            for (int k = 0; k < j.Count; k++)
            {
                uint off = j.Ents[k][3], len = j.Ents[k][4];
                if (k == i) len = (uint)nb.Length;
                else if (off > start) off = (uint)(off + delta);
                BitConverter.GetBytes(off).CopyTo(o, 16 + 20 * k + 12);
                BitConverter.GetBytes(len).CopyTo(o, 16 + 20 * k + 16);
            }
            return o;
        }

        internal sealed class Inv
        {
            public List<JNode> Guid, Parent, Item, Slot, Qty, Parents;
        }

        internal static List<Inv> Inventories(string text, out JNode root)
        {
            int p = 0;
            root = JNode.Parse(text, ref p);
            var list = Path(root, "$0x7a47cb05", "$0xd3f59a5e", KInvs);
            var o = new List<Inv>();
            if (list == null || list.Arr == null) return o;
            foreach (var inv in list.Arr)
            {
                var m = inv[KMain];
                if (m == null) { o.Add(null); continue; }
                o.Add(new Inv
                {
                    Guid = m[KGuid] != null ? m[KGuid].Items() : new List<JNode>(),
                    Parent = m[KParent] != null ? m[KParent].Items() : new List<JNode>(),
                    Item = m[KItem] != null ? m[KItem].Items() : new List<JNode>(),
                    Slot = m[KSlot] != null ? m[KSlot].Items() : new List<JNode>(),
                    Qty = m[KQty] != null ? m[KQty].Items() : new List<JNode>(),
                    Parents = inv[KParents] != null ? inv[KParents].Items() : new List<JNode>(),
                });
            }
            return o;
        }

        internal static uint U(JNode n) { return (uint)(n.Long() & 0xffffffff); }

        internal static JNode Path(JNode n, params string[] keys)
        {
            foreach (var k in keys) { if (n == null) return null; n = n[k]; }
            return n;
        }

        /// The rows under row `row`.
        static List<int> Children(Inv v, int row)
        {
            var g = v.Guid[row].Long();
            int p = v.Parents.FindIndex(x => x.Long() == g);
            var o = new List<int>();
            if (p < 0) return o;
            for (int r = 0; r < v.Guid.Count; r++) if (r != row && r < v.Parent.Count && v.Parent[r].Long() == p) o.Add(r);
            return o;
        }

        /// Each character's pocket rows and stash rows.
        static void Rows(Inv v, out List<int> pocket, out List<int> stash)
        {
            pocket = new List<int>(); stash = new List<int>();
            var taken = new HashSet<int>();
            int n = Math.Min(v.Item.Count, Math.Min(v.Slot.Count, v.Qty.Count));
            for (int r = 0; r < n; r++)
            {
                uint it = U(v.Item[r]);
                if (Array.IndexOf(Accounts, it) >= 0 || it == PropertyStorage)
                {
                    var stack = new List<int>(Children(v, r));
                    while (stack.Count > 0)
                    {
                        int c = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1);
                        if (!taken.Add(c)) continue;
                        if (it == PropertyStorage && U(v.Item[c]) == MoneyItem) stash.Add(c);
                        stack.AddRange(Children(v, c));
                    }
                }
            }
            for (int r = 0; r < n; r++)
                if (!taken.Contains(r) && U(v.Item[r]) == MoneyItem && U(v.Slot[r]) == CashSlot) pocket.Add(r);
            stash.Sort();
        }

        /// The money the editor can set, per character.
        public static List<MoneyLine> Read(byte[] jsav)
        {
            var j = Load(jsav);
            JNode root;
            var invs = Inventories(Text(j, Section(j, SecInv)), out root);
            var o = new List<MoneyLine>();
            for (int k = 0; k < invs.Count && k < 2; k++)
            {
                var v = invs[k];
                if (v == null) continue;
                List<int> pocket, stash;
                Rows(v, out pocket, out stash);
                o.Add(new MoneyLine { Inventory = k, Kind = "pocket", Value = pocket.Sum(r => v.Qty[r].Long()), Rows = pocket.Count });
                o.Add(new MoneyLine { Inventory = k, Kind = "stash", Value = stash.Sum(r => v.Qty[r].Long()), Rows = stash.Count });
            }
            return o;
        }

        /// The save with one character's pocket or stash set to `value`: the first money row takes it, the others go
        /// to 0, and the money stats of that character follow by the same difference. Rows are never added: a figure
        /// with none is refused (pick up some cash in the game first).
        public static byte[] Set(byte[] jsav, int inventory, string kind, long value, List<string> log)
        {
            // 50,000,000 a box at most: the game adds amounts and limits in signed 32-bit numbers (a bank screen showed
            // -$1,294,967,299 with 999,999,999 limits), and the trainer lifts the limits to that.
            if (value < 0 || value > 50000000) throw new SaveException("an amount from 0 to 50,000,000");
            var j = Load(jsav);
            int si = Section(j, SecInv);
            var text = Text(j, si);
            JNode root;
            var invs = Inventories(text, out root);
            if (inventory >= invs.Count || invs[inventory] == null) throw new SaveException("no such character in this save");
            var v = invs[inventory];
            List<int> pocket, stash;
            Rows(v, out pocket, out stash);
            var rows = kind == "stash" ? stash : pocket;
            if (rows.Count == 0) throw new SaveException("this save has no " + kind + " money row for " + Who[inventory] + " yet: get some cash in the game, save, then edit");
            long old = rows.Sum(r => v.Qty[r].Long());
            // The changes, from the end of the text, so the earlier spans stay where they are.
            var edits = new List<KeyValuePair<JNode, long>>();
            for (int i = 0; i < rows.Count; i++) edits.Add(new KeyValuePair<JNode, long>(v.Qty[rows[i]], i == 0 ? value : 0));
            text = Apply(text, edits);
            var o = Replace(j, si, text);
            log.Add(Who[inventory] + " " + kind + ": " + old + " -> " + value);
            // The stats.
            j = Load(o);
            int ss = Section(j, SecStat);
            var st = Text(j, ss);
            int p = 0;
            var sroot = JNode.Parse(st, ref p);
            var table = Path(sroot, "$0x7a47cb05", "$0x0635cbd9", "$0x97232209");
            if (table == null) { log.Add("stats not found: left as they were"); return o; }
            var vals = table["$0x450ce2f0"] != null ? table["$0x450ce2f0"].Items() : new List<JNode>();
            var ids = table["$0x92f37a48"] != null ? table["$0x92f37a48"].Items() : new List<JNode>();
            var chars = table["$0x46be9d78"] != null ? table["$0x46be9d78"].Items() : new List<JNode>();
            var names = Path(sroot, "$0x7a47cb05", "$0x0635cbd9", "$0x50983a95");
            var nameList = names != null ? names.Items().Select(x => U(x)).ToList() : new List<uint>();
            Func<string, int, int> baseOf = (name, usual) =>
            {
                int at = nameList.IndexOf(SaveCodec.Joaat(name));
                return at >= 0 ? at : (usual >= nameList.Count ? usual : -1);
            };
            var bases = kind == "stash" ? new[] { baseOf("moneyownednowstash", 266) } : new[] { baseOf("moneyownednowpocket", 265), baseOf("moneyownednow", 274) };
            var sedits = new List<KeyValuePair<JNode, long>>();
            for (int r = 0; r < vals.Count && r < ids.Count && r < chars.Count; r++)
                if (bases.Contains((int)ids[r].Long()) && chars[r].Long() == inventory + 1)
                    sedits.Add(new KeyValuePair<JNode, long>(vals[r], vals[r].Long() - old + value));
            if (sedits.Count == 0) { log.Add("no money stats for " + Who[inventory] + ": left as they were"); return o; }
            o = Replace(j, ss, Apply(st, sedits));
            log.Add(sedits.Count + " money stats kept in step");
            return o;
        }

        static string Apply(string text, List<KeyValuePair<JNode, long>> edits)
        {
            var sb = new StringBuilder(text);
            foreach (var e in edits.OrderByDescending(x => x.Key.Start))
            {
                sb.Remove(e.Key.Start, e.Key.End - e.Key.Start);
                sb.Insert(e.Key.Start, e.Value.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// The JSAV's JSON (everything after the index), for editing by hand.
        public static string ExportJson(byte[] jsav)
        {
            int at = IndexOf(jsav, Encoding.ASCII.GetBytes("{\"CodeSaveBlocks\":["));
            if (at < 0) throw new SaveException("no JSON in this save");
            int end = jsav.Length;
            while (end > at && jsav[end - 1] == 0) end--;
            return Encoding.UTF8.GetString(jsav, at, end - at);
        }

        /// The save with its JSON replaced by `json` (edited by hand): the blocks must be the same ones, in the same
        /// order (each still holding its own section), or it is refused; the index is made again from where they are.
        public static byte[] ImportJson(byte[] jsav, string json)
        {
            var j = Load(jsav);
            // The JSON starts where the game put it (the index, then zeros to a 16-byte boundary).
            int head = IndexOf(jsav, Encoding.ASCII.GetBytes("{\"CodeSaveBlocks\":["));
            if (head < 16 + 20 * j.Count) throw new SaveException("no JSON in this save");
            var nb = Encoding.UTF8.GetBytes(json.Trim());
            var text = Encoding.GetEncoding(28591).GetString(nb);
            JNode doc;
            try { int p = 0; doc = JNode.Parse(text, ref p); }
            catch (Exception) { throw new SaveException("the JSON does not read (a comma, quote or bracket out of place?)"); }
            var code = doc["CodeSaveBlocks"]; var script = doc["ScriptSaveBlocks"];
            if (code == null || script == null || code.Arr == null || script.Arr == null) throw new SaveException("the JSON has no CodeSaveBlocks and ScriptSaveBlocks");
            var blocks = code.Arr.Concat(script.Arr).ToList();
            if (code.Arr.Count != BitConverter.ToUInt32(jsav, 8) || script.Arr.Count != BitConverter.ToUInt32(jsav, 12)) throw new SaveException("blocks were added or taken away: the save must keep the same blocks");
            var o = new byte[head + nb.Length];
            Array.Copy(jsav, o, head);
            nb.CopyTo(o, head);
            for (int k = 0; k < blocks.Count; k++)
            {
                var b = blocks[k];
                var inner = b.Obj != null && b.Obj.Count > 0 ? b.Obj.Values.First() : null;
                string first = inner != null && inner.Obj != null && inner.Obj.Count > 0 ? FirstKey(text, inner) : null;
                if (first != "$0x" + j.Ents[k][0].ToString("x8")) throw new SaveException("block " + k + " is not where it was");
                BitConverter.GetBytes((uint)(head + b.Start)).CopyTo(o, 16 + 20 * k + 12);
                BitConverter.GetBytes((uint)(b.End - b.Start)).CopyTo(o, 16 + 20 * k + 16);
            }
            int end = o.Length;
            int pad = 2 + ((-(end + 2)) % 16 + 16) % 16;
            Array.Resize(ref o, end + pad);
            return o;
        }

        /// The first key of an object as written (a dictionary does not keep the order).
        static string FirstKey(string text, JNode n)
        {
            int i = n.Start + 1;
            while (char.IsWhiteSpace(text[i])) i++;
            int p = i;
            var k = JNode.Parse(text, ref p);
            return k.Str;
        }

        static int IndexOf(byte[] h, byte[] n)
        {
            for (int i = 0; i + n.Length <= h.Length; i++)
            {
                int k = 0;
                while (k < n.Length && h[i + k] == n[k]) k++;
                if (k == n.Length) return i;
            }
            return -1;
        }
    }
}
