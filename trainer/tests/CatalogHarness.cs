// Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode. A console check of the mod catalog:
// signatures, the cached copy, installing, removing and switching mods. Runs in a temporary folder.
//   tests\catalog.cmd        (exit code = failures)

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace XboxGameTrainer
{
    static class CatalogHarness
    {
        static int fails;

        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what);
            if (!ok) fails++;
        }

        static byte[] Hex(string h)
        {
            var b = new byte[h.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
            return b;
        }

        static string Sha(byte[] b)
        {
            using (var s = SHA256.Create()) return string.Concat(s.ComputeHash(b).Select(x => x.ToString("x2")));
        }

        const string Prefix = "https://github.com/edupode/Xbox-game-trainer/releases/download/";

        static string ModJson(string id, string file, string sha, long size)
        {
            return "{\"id\":\"" + id + "\",\"version\":\"1.0.0\",\"name\":{\"en\":\"Doors\",\"pt\":\"Portas\"},"
                + "\"description\":{\"en\":\"Every door opens.\"},\"author\":\"edupode\",\"license\":\"GPL-3.0-or-later\","
                + "\"source\":\"https://github.com/edupode/Xbox-game-trainer/tree/main/mods/" + id + "\","
                + "\"file\":\"" + file + "\",\"sha256\":\"" + sha + "\",\"size\":" + size + ","
                + "\"game_exe\":[\"1.0.2.1\"],\"min_launcher\":\"1.7.0\",\"conflicts\":[]}";
        }

        static string ListJson(int format, string updated, params string[] mods)
        {
            return "{\"format\":" + format + ",\"updated\":\"" + updated + "\",\"mods\":[" + string.Join(",", mods) + "]}";
        }

        static int Main()
        {
            // RFC 8032, section 7.1, test 1 (the empty message).
            var seed = Hex("9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60");
            var pub = Ed25519.PublicKey(seed);
            Check(pub.SequenceEqual(Hex("d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a")), "RFC 8032 test 1: the public key");
            var sig = Ed25519.Sign(new byte[0], seed);
            Check(sig.SequenceEqual(Hex("e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b")), "RFC 8032 test 1: the signature");
            Check(Ed25519.Verify(new byte[0], sig, pub), "RFC 8032 test 1: verifies");

            // The catalog in the repository is signed with a key the launcher knows.
            var repo = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Environment.GetEnvironmentVariable("JTML_REPO") ?? "."));
            var shipped = Path.Combine(repo, "catalog", "mods.json");
            Check(Catalog.Keys.Length >= 1 && File.Exists(shipped) && Catalog.Check(File.ReadAllBytes(shipped), File.ReadAllBytes(shipped + ".sig"), Catalog.Keys), "catalog/mods.json is signed with the launcher's key");
            Check(Catalog.Parse(File.ReadAllText(shipped)).Format == Catalog.Format, "and is of the launcher's format");

            var key = Hex("4ccd089b28ff96da9db6c346ec114e0f5b8a319f35aba624da8cf6ed4fb8a6fb");
            var keyPub = Ed25519.PublicKey(key);
            Catalog.Keys = new[] { keyPub };
            var file = Encoding.ASCII.GetBytes("MZ a mod's bytes");
            var good = ModJson("doors", Prefix + "mod-doors-v1.0.0/doors.dll", Sha(file), file.Length);
            var json = Encoding.UTF8.GetBytes(ListJson(1, "2026-12-09T12:00:00Z", good));
            var jsig = Ed25519.Sign(json, key);
            Check(Catalog.Check(json, jsig, Catalog.Keys), "a signed catalog checks");
            var flipped = (byte[])json.Clone();
            flipped[10] ^= 1;
            Check(!Catalog.Check(flipped, jsig, Catalog.Keys), "one flipped byte fails the check");
            Check(Catalog.Check(json, jsig, new[] { Ed25519.PublicKey(seed), keyPub }), "any key of the list will do");

            var list = Catalog.Parse(Encoding.UTF8.GetString(json));
            Check(list.Format == 1 && list.Mods.Count == 1 && list.Mods[0].Id == "doors", "the catalog parses");
            Check(list.Mods[0].Name("pt") == "Portas" && list.Mods[0].Name("de") == "Doors", "a name in the language, English when missing");
            Check(list.Mods[0].GameExe.Length == 1 && list.Mods[0].MinLauncher == "1.7.0", "game_exe and min_launcher");

            var outside = ModJson("evil", "https://example.com/evil.dll", Sha(file), file.Length);
            var badId = ModJson("../x", Prefix + "x/x.dll", Sha(file), file.Length);
            var mixed = Catalog.Parse(ListJson(1, "2026-12-09T12:00:00Z", good, outside, badId));
            Check(mixed.Mods.Count == 1 && mixed.Mods[0].Id == "doors", "a file outside our releases and a bad id are refused");

            // The release workflow's step: a mod's entry from its mod.json, its DLL and its tag.
            var meta = "{\"id\":\"doors\",\"name\":{\"en\":\"Doors\"},\"author\":\"edupode\",\"license\":\"GPL-3.0-or-later\",\"game_exe\":[\"1.0.2.1\"],\"min_launcher\":\"1.7.0\",\"keys\":{\"en\":\"F9: open\",\"pt\":\"F9: abrir\"}}";
            var when = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
            var set = Catalog.Parse(Catalog.WithMod(ListJson(1, "2026-12-09T12:00:00Z"), meta, file, "mod-doors-v1.2.0", when));
            Check(set.Mods.Count == 1 && set.Mods[0].Version == "1.2.0" && set.Mods[0].Sha256 == Sha(file) && set.Mods[0].Size == file.Length, "WithMod adds the mod from its tag and DLL");
            Check(set.Mods[0].Keys("pt") == "F9: abrir" && set.Mods[0].Keys("de") == "F9: open", "the keys travel from mod.json, in the language, English when missing");
            Check(set.Mods[0].Credit == "@edupode", "the author is credited as @edupode");
            Check(Catalog.Parse(ListJson(1, "2026-12-09T12:00:00Z")).Mods.All(x => x.Keys("en") == ""), "a mod without keys has none");
            Check(set.Mods[0].File == Prefix + "mod-doors-v1.2.0/doors.dll" && set.Updated == when, "with its release link and the time");
            var again = Catalog.Parse(Catalog.WithMod(Catalog.WithMod(ListJson(1, "2026-12-09T12:00:00Z"), meta, file, "mod-doors-v1.2.0", when), meta, file, "mod-doors-v1.3.0", when.AddDays(1)));
            Check(again.Mods.Count == 1 && again.Mods[0].Version == "1.3.0", "a new version replaces the old entry");
            bool refused = false;
            try { Catalog.WithMod(ListJson(1, "2026-12-09T12:00:00Z"), meta, file, "mod-other-v1.0.0", when); } catch (FormatException) { refused = true; }
            Check(refused, "a tag of another mod is refused");

            var root = Path.Combine(Path.GetTempPath(), "jtml-catalog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                // Load: the cached copy stays for a bad signature, an older catalog and a newer format.
                var cache = Path.Combine(root, "cache");
                var served = new Dictionary<string, byte[]> { { "mods.json", json }, { "mods.json.sig", jsig } };
                string why;
                var loaded = Catalog.Load(cache, n => served[n], out why);
                Check(loaded != null && loaded.Mods.Count == 1, "Load takes a good catalog and caches it");
                var older = Encoding.UTF8.GetBytes(ListJson(1, "2026-12-01T00:00:00Z"));
                served["mods.json"] = older;
                served["mods.json.sig"] = Ed25519.Sign(older, key);
                loaded = Catalog.Load(cache, n => served[n], out why);
                Check(loaded != null && loaded.Mods.Count == 1 && why != null, "an older catalog is refused, the cached one kept");
                served["mods.json"] = flipped;
                served["mods.json.sig"] = jsig;
                loaded = Catalog.Load(cache, n => served[n], out why);
                Check(loaded != null && loaded.Mods.Count == 1 && why != null, "a bad signature keeps the cached one");
                var newer = Encoding.UTF8.GetBytes(ListJson(2, "2027-01-01T00:00:00Z"));
                served["mods.json"] = newer;
                served["mods.json.sig"] = Ed25519.Sign(newer, key);
                loaded = Catalog.Load(cache, n => served[n], out why);
                Check(loaded != null && loaded.Mods.Count == 1 && why != null, "format 2 changes nothing");
                loaded = Catalog.Load(cache, n => { throw new IOException("offline"); }, out why);
                Check(loaded != null && loaded.Mods.Count == 1, "offline: the cached one");

                var mod = list.Mods[0];
                var record = Path.Combine(root, "installed.json");
                var a = Path.Combine(root, "a");
                var b = Path.Combine(root, "b");
                var c = Path.Combine(root, "c");
                Directory.CreateDirectory(a);
                Directory.CreateDirectory(b);

                // A wrong SHA-256 writes nothing.
                var r = Catalog.Install(mod, Encoding.ASCII.GetBytes("something else"), new[] { a, b }, record);
                Check(!r.Ok && !File.Exists(Path.Combine(a, "doors.dll")) && !File.Exists(record), "a wrong SHA-256 writes nothing");

                // A same-named file that is not ours is skipped and left as it was.
                File.WriteAllText(Path.Combine(b, "doors.dll"), "someone else's");
                r = Catalog.Install(mod, file, new[] { a, b }, record);
                Check(r.Ok && File.ReadAllBytes(Path.Combine(a, "doors.dll")).SequenceEqual(file), "installed in the first folder");
                Check(File.ReadAllText(Path.Combine(b, "doors.dll")) == "someone else's" && r.Skipped.Count == 1, "an unknown same-named file is skipped and untouched");
                var installed = Catalog.Read(record);
                Check(installed.Count == 1 && installed[0].Id == "doors" && installed[0].On && installed[0].Files.Count == 1, "the record holds what was written");
                Check(Catalog.Verified(installed[0], Path.Combine(a, "doors.dll")), "our copy is verified (recorded, same SHA-256)");
                Check(!Catalog.Verified(installed[0], Path.Combine(b, "doors.dll")), "the player's own same-named file is not");
                File.WriteAllText(Path.Combine(root, "swap.dll"), "changed by hand");
                Check(!Catalog.Verified(installed[0], Path.Combine(root, "swap.dll")), "a path the record does not hold is not");

                // A record that cannot be written takes the copies back: nothing is left that no record knows.
                var record3 = Path.Combine(root, "installed3.json");
                File.WriteAllText(record3, "[]");
                var e3 = Path.Combine(root, "e");
                Directory.CreateDirectory(e3);
                using (new FileStream(record3, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var r3 = Catalog.Install(mod, file, new[] { e3 }, record3);
                    Check(!r3.Ok && r3.Why != null, "a locked record: the install fails with a reason");
                }
                Check(!File.Exists(Path.Combine(e3, "doors.dll")), "and the copy it wrote is taken back");
                Check(Catalog.Read(record3).Count == 0, "and the record is as it was");

                // A failing folder rolls the others back.
                File.Delete(Path.Combine(b, "doors.dll"));
                File.WriteAllText(c, "a file where a folder should be");
                var record2 = Path.Combine(root, "installed2.json");
                var d = Path.Combine(root, "d");
                Directory.CreateDirectory(d);
                r = Catalog.Install(mod, file, new[] { d, b, Path.Combine(c, "sub") }, record2);
                Check(!r.Ok && !File.Exists(Path.Combine(d, "doors.dll")) && !File.Exists(Path.Combine(b, "doors.dll")), "a failing third folder rolls back the first two");
                Check(Catalog.Read(record2).Count == 0, "and records nothing");

                // On and off.
                Check(Catalog.SetOn("doors", false, record) == null, "switched off");
                Check(!File.Exists(Path.Combine(a, "doors.dll")) && File.Exists(Path.Combine(a, "doors.dll.off")), "off is doors.dll.off");
                Check(!Catalog.Read(record)[0].On, "the record says off");
                Check(Catalog.SetOn("doors", true, record) == null && File.Exists(Path.Combine(a, "doors.dll")), "and back on");

                // Remove leaves a hand-changed copy.
                r = Catalog.Install(mod, file, new[] { a, b }, record);
                Check(r.Ok && File.Exists(Path.Combine(b, "doors.dll")), "installing again reaches the second folder too");
                File.WriteAllText(Path.Combine(b, "doors.dll"), "changed by hand");
                var said = Catalog.Remove("doors", record);
                Check(!File.Exists(Path.Combine(a, "doors.dll")), "Remove deletes our copy");
                Check(File.Exists(Path.Combine(b, "doors.dll")) && said != null, "and leaves the hand-changed one, saying so");
                Check(Catalog.Read(record).Count == 0, "the mod leaves the record");
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (IOException) { }
            }
            Console.WriteLine(fails == 0 ? "all good" : fails + " failed");
            return fails;
        }
    }
}
