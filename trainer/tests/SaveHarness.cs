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
                var enc = SaveCodec.Encode(nj, raw, keys);
                Check(SaveCodec.Decode(enc, keys).SequenceEqual(nj), "the edited save encodes and decodes the same");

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
                Directory.Delete(tmp, true);
            }

            Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED");
            return fails == 0 ? 0 : 1;
        }
    }
}
