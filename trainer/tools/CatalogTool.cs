// Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode. The catalog's tool, for edupode and the
// release workflow (.github/workflows/mods.yml):
//   CatalogTool keygen                          a new key: the secret seed (hex) on stdout, the public key on stderr
//   CatalogTool sign <mods.json>                writes <mods.json>.sig with the seed in CATALOG_SIGNING_KEY (hex)
//   CatalogTool verify <mods.json> <pub hex>    exit code 0 when <mods.json>.sig is that key's
//   CatalogTool set <mods.json> <mod.json> <dll> <tag>   puts the mod at the tag's version into the catalog
// The seed is never written to a file by this tool.

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace XboxGameTrainer
{
    static class CatalogTool
    {
        static string Hex(byte[] b) { return string.Concat(b.Select(x => x.ToString("x2"))); }

        static byte[] FromHex(string h)
        {
            h = (h ?? "").Trim();
            if (h.Length % 2 != 0) throw new FormatException("odd hex");
            var b = new byte[h.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16);
            return b;
        }

        static int Main(string[] a)
        {
            try
            {
                if (a.Length == 1 && a[0] == "keygen")
                {
                    var seed = new byte[32];
                    using (var r = RandomNumberGenerator.Create()) r.GetBytes(seed);
                    Console.Error.WriteLine("public key: " + Hex(Ed25519.PublicKey(seed)));
                    Console.Out.Write(Hex(seed));
                    return 0;
                }
                if (a.Length == 2 && a[0] == "sign")
                {
                    var seed = FromHex(Environment.GetEnvironmentVariable("CATALOG_SIGNING_KEY"));
                    if (seed.Length != 32) { Console.Error.WriteLine("CATALOG_SIGNING_KEY must hold the 32-byte seed in hex"); return 2; }
                    var json = File.ReadAllBytes(a[1]);
                    File.WriteAllBytes(a[1] + ".sig", Ed25519.Sign(json, seed));
                    Console.Error.WriteLine("signed with " + Hex(Ed25519.PublicKey(seed)));
                    return 0;
                }
                if (a.Length == 3 && a[0] == "verify")
                {
                    bool ok = Ed25519.Verify(File.ReadAllBytes(a[1]), File.ReadAllBytes(a[1] + ".sig"), FromHex(a[2]));
                    Console.Error.WriteLine(ok ? "good signature" : "BAD signature");
                    return ok ? 0 : 1;
                }
                if (a.Length == 5 && a[0] == "set")
                {
                    var text = Catalog.WithMod(File.ReadAllText(a[1], Encoding.UTF8), File.ReadAllText(a[2], Encoding.UTF8), File.ReadAllBytes(a[3]), a[4], DateTime.UtcNow);
                    File.WriteAllText(a[1], text, new UTF8Encoding(false));
                    var list = Catalog.Parse(text);
                    if (list.Rejected.Count > 0) { Console.Error.WriteLine("refused: " + string.Join("; ", list.Rejected)); return 3; }
                    Console.Error.WriteLine(list.Mods.Count + " mods in the catalog");
                    return 0;
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                return 4;
            }
            Console.Error.WriteLine("CatalogTool keygen | sign <mods.json> | verify <mods.json> <pub hex> | set <mods.json> <mod.json> <dll> <tag>");
            return 1;
        }
    }
}
