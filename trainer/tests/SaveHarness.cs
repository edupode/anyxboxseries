// Xbox Game Trainer, by edupode. A console check of the save editor's everything view and save creator on real saves:
//   tests\run.cmd <save-keys.txt> <a save's "0" file> [another save's "0" file]
// Nothing is written next to the saves given; the creator writes in a temporary folder.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    static class SaveHarness
    {
        static int fails;

        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what);
            if (!ok) fails++;
        }

        static bool Throws(Action a) { try { a(); return false; } catch (SaveException) { return true; } }
        /// Refused with a SaveException whose message says `why`.
        static bool ThrowsSave(Action a, string why) { try { a(); return false; } catch (SaveException e) { return e.Message.Contains(why); } }

        /// The bytes two saves differ in, once their common start and common end are set aside (D7: an edit must
        /// leave every byte outside what it planned to change as it was).
        static void Window(byte[] a, byte[] b, out int oldLen, out int newLen)
        {
            int n = Math.Min(a.Length, b.Length), p = 0, s = 0;
            while (p < n && a[p] == b[p]) p++;
            while (s < n - p && a[a.Length - 1 - s] == b[b.Length - 1 - s]) s++;
            oldLen = a.Length - p - s; newLen = b.Length - p - s;
        }

        static IEnumerable<TNode> All(TNode n)
        {
            yield return n;
            if (n.Kids != null) foreach (var k in n.Kids) foreach (var x in All(k)) yield return x;
        }

        static int Main(string[] args)
        {
            var keys = SaveKeys.Parse(File.ReadAllText(args[0]));
            Check(keys != null, "the keys read");

            Console.WriteLine("synthetic JSON");
            var syn = SaveTree.Parse("{\"a\":1,\"b\":[10,20,30],\"a\":2,\"s\":\"x\\\"y\\u00e9\",\"f\":1.5}");
            Check(SaveTree.Find(syn, "/a#2") != null && syn.Raw(SaveTree.Find(syn, "/a#2")) == "2", "a key twice: the second is /a#2");
            Check(SaveTree.Shown(syn, SaveTree.Find(syn, "/s")) == "x\"yé", "a string's escapes undone");
            var t1 = SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/s", Op = "set", Value = "q\"w" });
            Check(SaveTree.Shown(SaveTree.Parse(t1), SaveTree.Find(SaveTree.Parse(t1), "/s")) == "q\"w", "a string with a quote written back escaped");
            Check(Throws(() => SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/a", Op = "set", Value = "1.5" })), "1.5 refused in a whole number");
            Check(SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/f", Op = "set", Value = "2.25" }).Contains("\"f\":2.25"), "a fraction kept where there was one");
            Check(Throws(() => SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/a", Op = "set", Value = "abc" })), "text refused in a number");
            var t2 = SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/b/[0]", Op = "copy" });
            Check(t2.Contains("[10,20,30,10]"), "copy: the item added at the end");
            var t3 = SaveTree.ApplyText(t2, new TreeEdit { Path = "/b/[1]", Op = "remove" });
            Check(t3.Contains("[10,30,10]"), "then remove: later paths follow the earlier edit");
            Check(SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/b/[0]", Op = "remove" }).Contains("[20,30]"), "remove the first item");
            Check(Throws(() => SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/a", Op = "copy" })), "copy refused outside a list");
            Check(Throws(() => SaveTree.ApplyText(syn.Text, new TreeEdit { Path = "/zz", Op = "set", Value = "1" })), "a path not there refused");

            Console.WriteLine("shared names");
            int before = SaveTree.NameCount;
            uint sh; string sn;
            Check(SaveTree.SharedLine("bank_checking", out sh, out sn) && sh == SaveCodec.Joaat("bank_checking"), "a name: hashed as the game does");
            Check(SaveTree.SharedLine("0x2118c848 start point x y z", out sh, out sn) && sh == 0x2118c848u && sn == "start point x y z", "a hash and words");
            Check(!SaveTree.SharedLine("0x2118c848 <script>", out sh, out sn) && !SaveTree.SharedLine("Bank Checking", out sh, out sn), "anything else refused");
            int got = SaveTree.AddShared("# a comment\nbank_checking\n0x2118c848 start point x y z  # where the save loads\n0x2118c848 again\n\nnot ok!\n");
            Check(got == 1 && SaveTree.NameCount == before + 1 && SaveTree.Label("$0x2118c848") == "start point x y z · 0x2118c848", "the file read: comments skipped, our own names first, the first line for a hash kept");
            var jsavs = new List<byte[]>(); var raws = new List<byte[]>();
            for (int s = 1; s < args.Length; s++)
            {
                Console.WriteLine("save " + args[s]);
                var raw = File.ReadAllBytes(args[s]);
                var jsav = SaveCodec.Decode(raw, keys);
                raws.Add(raw); jsavs.Add(jsav);
                var json = SaveMoney.ExportJson(jsav);
                Check(SaveMoney.ImportJson(jsav, json).SequenceEqual(jsav), "export then import gives the same save");

                var sw = Stopwatch.StartNew();
                var d = SaveTree.Parse(json);
                var nodes = All(d.Root).ToList();
                sw.Stop();
                Console.WriteLine("        " + nodes.Count + " values, parsed in " + sw.ElapsedMilliseconds + " ms, " + json.Length + " characters");
                Check(sw.ElapsedMilliseconds < 1000, "parsed in well under a second");
                bool paths = true;
                foreach (var n in nodes) if (SaveTree.Find(d, SaveTree.Path(n)) != n) { paths = false; Console.WriteLine("        no way back to " + SaveTree.Path(n)); break; }
                Check(paths, "every value found again by its path");
                int named = nodes.Count(n => n.Key != null && SaveTree.Label(n.Key) != n.Key);
                Console.WriteLine("        " + SaveTree.NameCount + " names known, " + named + " keys named in this save");
                Check(named > 0, "some keys named");
                int namedValues = nodes.Count(n => n.Kids == null && SaveTree.ValueName(d, n) != null);
                Console.WriteLine("        " + namedValues + " values named (hashes written as numbers or strings)");
                foreach (var n in nodes.Where(n => n.Kids == null && SaveTree.ValueName(d, n) != null).Take(4))
                    Console.WriteLine("          e.g. " + SaveTree.Pretty(SaveTree.Path(n)) + " = " + d.Raw(n) + " (" + SaveTree.ValueName(d, n) + ")");

                // A whole number deep in the save: set it to one more, read back, compared.
                var num = nodes.First(n => n.Kind == TKind.Num && SaveTree.Path(n).Split('/').Length > 5 && !d.Raw(n).Contains(".") && !d.Raw(n).Contains("e") && d.Raw(n).Length < 9);
                string path = SaveTree.Path(num), was = d.Raw(num), now = (long.Parse(was) + 1).ToString();
                Console.WriteLine("        set " + SaveTree.Pretty(path) + " " + was + " -> " + now);
                var edits = new List<TreeEdit> { new TreeEdit { Path = path, Op = "set", Value = now } };
                var log = new List<string>();
                var nj = SaveTree.Apply(jsav, edits, log);
                Check(SaveTree.ValueAt(nj, path) == now, "the value reads back changed");
                var rows = SaveTree.Compare(jsav, nj);
                Check(rows.Count == 1 && rows[0][0] == path && rows[0][1] == was && rows[0][2] == now, "compare finds exactly that value");
                Check(SaveTree.Compare(jsav, jsav).Count == 0, "a save compared with itself: nothing");
                int wo, wn;
                Window(jsav, nj, out wo, out wn);
                Check(wo <= was.Length && wn <= now.Length, "everything else byte for byte as it was (" + wo + " bytes became " + wn + ")");
                Check(SaveTree.Apply(jsav, new List<TreeEdit>(), null).SequenceEqual(jsav), "no edits: the same bytes");
                var enc = SaveCodec.Encode(nj, raw, keys);
                Check(SaveCodec.Decode(enc, keys).SequenceEqual(nj), "the edited save encodes and decodes the same");

                // Money (D7): one character's single-row pocket or stash one more; the only values that change are that
                // row and the money stats that follow it, each by one, and the bytes around them stay as they were.
                var line = SaveMoney.Read(jsav).FirstOrDefault(l => l.Rows == 1 && l.Value < 50000000);
                if (line == null) Console.WriteLine("        no single-row money line in this save: money check skipped");
                else
                {
                    var nm = SaveMoney.Set(jsav, line.Inventory, line.Kind, line.Value + 1, new List<string>());
                    var mrows = SaveTree.Compare(jsav, nm);
                    Console.WriteLine("        money " + line.Inventory + " " + line.Kind + " " + line.Value + " -> " + (line.Value + 1) + ": " + mrows.Count + " values changed");
                    long d0, d1;
                    Check(mrows.Count >= 1 && mrows.All(r => long.TryParse(r[1], out d0) && long.TryParse(r[2], out d1) && d1 == d0 + 1), "money: only the planned values changed, each by one");
                    int grow = mrows.Sum(r => r[2].Length - r[1].Length);
                    Check(nm.Length - jsav.Length == grow && SaveMoney.Read(nm).Any(l => l.Inventory == line.Inventory && l.Kind == line.Kind && l.Value == line.Value + 1), "money: reads back, and the save grows only by the new digits");
                }

                // The start point (D2): moved by a metre each way; only its numbers change, in the start section and in the
                // player's own position, and they read back.
                var st = SaveMore.Read(jsav).Start;
                if (st == null) Console.WriteLine("        no start point in this save: start check skipped");
                else
                {
                    var to = new[] { st[0] + 1, st[1] - 1, st[2] + 0.5 };
                    var ns = SaveMore.Apply(jsav, new MoreEdit { Start = to }, new List<string>());
                    var srows = SaveTree.Compare(jsav, ns);
                    Console.WriteLine("        start " + string.Join(", ", st) + " -> " + string.Join(", ", to) + ": " + srows.Count + " values changed");
                    Check(srows.Count >= 3 && srows.Count <= 6 && srows.All(r => r[0].EndsWith("/$x") || r[0].EndsWith("/$y") || r[0].EndsWith("/$z")), "start: only x, y, z changed");
                    var back = SaveMore.Read(ns).Start;
                    Check(back != null && Math.Abs(back[0] - to[0]) < 1e-5 && Math.Abs(back[1] - to[1]) < 1e-5 && Math.Abs(back[2] - to[2]) < 1e-5, "start: reads back");
                    Check(Throws(() => SaveMore.Apply(jsav, new MoreEdit { Start = new[] { 50000.0, 0, 0 } }, null)), "start: off the map refused");
                }

                // A list deep in the save: copy its first item, then remove the copy: the save as it was.
                var list = nodes.First(n => n.Kind == TKind.Arr && n.Kids.Count > 0 && SaveTree.Path(n).Split('/').Length > 4);
                var lp = SaveTree.Path(list);
                var c1 = SaveTree.ApplyText(json, new TreeEdit { Path = lp + "/[0]", Op = "copy" });
                var cl = SaveTree.Find(SaveTree.Parse(c1), lp);
                Check(cl.Kids.Count == list.Kids.Count + 1, "copy: " + SaveTree.Pretty(lp) + " grows by one");
                var c2 = SaveTree.ApplyText(c1, new TreeEdit { Path = lp + "/[" + list.Kids.Count + "]", Op = "remove" });
                Check(c2 == json, "remove the copy: the text as it was");
                Check(Throws(() => SaveTree.Apply(jsav, new List<TreeEdit> { new TreeEdit { Path = "/CodeSaveBlocks/[0]", Op = "remove" } }, null)), "a whole block can't be removed");
            }

            Console.WriteLine("creator");
            Check(SaveCreator.Folder("SARC0000") == "SARC0000~f3a9b4e1a0576c96", "folder name of SARC0000 as the engine's");
            Check(SaveCreator.Folder("SARC0015") == "SARC0015~f3ad35e1a05a7da0", "folder name of SARC0015 as the engine's");
            Check(SaveCreator.CleanTitle("  a\tb\r\n  c  ") == "a b c", "a name: controls and runs of spaces made one space, trimmed");
            Check(SaveCreator.CleanTitle(new string('x', 200)).Length == 127, "a name: cut to the 127 the header holds");
            Check(SaveCreator.CleanTitle(new string('x', 126) + "😀") == new string('x', 126), "a name: an emoji is not cut in half");
            Check(SaveCreator.CleanTitle(" \t ") == "" && SaveCreator.CleanTitle(null) == "", "a name of only spaces is empty");
            Check(SaveCreator.DefaultTitle("Chapter 2", "SARC0000") == "Chapter 2 (trainer)", "the new save's name: the source's, marked");
            Check(SaveCreator.DefaultTitle("Chapter 2 (trainer)", "SARC0001") == "Chapter 2 (trainer)", "the mark is not added twice");
            Check(SaveCreator.DefaultTitle(null, "SARC0003") == "SARC0003 (trainer)", "no title: the slot's name, marked");
            Check(ThrowsSave(() => SaveCreator.Header(new byte[0x100], 1, "t", DateTime.UtcNow), "too short"), "a source header too short is refused by name");
            if (jsavs.Count > 0)
            {
                var tmp = Path.Combine(Path.GetTempPath(), "xgt-creator-" + Guid.NewGuid().ToString("n"));
                Directory.CreateDirectory(Path.Combine(tmp, SaveCreator.Folder("SARC0000"), "v1"));
                var free = SaveCreator.Free(tmp);
                Check(free.Count == 14 && free[0] == 1, "14 free slots in an empty folder");
                var made = SaveCreator.Create(tmp, raws[0], jsavs[0], keys, 1, "Test save (trainer)");
                var back = File.ReadAllBytes(Path.Combine(made, "0"));
                Check(SaveCodec.Decode(back, keys).SequenceEqual(jsavs[0]), "the new slot decodes to the save");
                Check(SaveCodec.Title(back) == "Test save (trainer)", "its title");
                Check(Encoding.ASCII.GetString(back, 0x128, 8) == "SARC0001" && BitConverter.ToUInt32(back, 0x15C) == 1 && BitConverter.ToUInt32(back, 0x150) == 0, "its slot name, number and no autosave mark");
                Check(Path.GetFileName(Path.GetDirectoryName(made)) == SaveCreator.Folder("SARC0001"), "its folder");
                Check(File.ReadAllBytes(Path.Combine(made, "1")).SequenceEqual(SaveCodec.SaveGameHeader(back)), "its Save Game Header");
                var man = File.ReadAllBytes(Path.Combine(made, "manifest"));
                Check(man.Length == 4 + 8 + 4 + 8 + 4 + 14 + 4 + 16 && Encoding.ASCII.GetString(man, 4, 8) == "SARC0001", "its manifest");
                Check(Throws(() => SaveCreator.Create(tmp, raws[0], jsavs[0], keys, 1, "again")), "a used slot refused");
                Check(!SaveCreator.Free(tmp).Contains(1), "slot 1 no longer free");
                Check(Throws(() => SaveCreator.Create(tmp, raws[0], jsavs[0], keys, 2, " \t ")), "a name of only spaces refused");
                Check(Directory.GetDirectories(tmp, ".*").Length == 0, "no staging folder left behind");
                var tidy = SaveCreator.Create(tmp, raws[0], jsavs[0], keys, 3, "  Tidy\tname  ");
                Check(SaveCodec.Title(File.ReadAllBytes(Path.Combine(tidy, "0"))) == "Tidy name", "the name written cleaned");
                Directory.Delete(tmp, true);
            }

            Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED");
            return fails == 0 ? 0 : 1;
        }
    }
}
