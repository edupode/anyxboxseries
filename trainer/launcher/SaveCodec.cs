// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The game's story save container (ASAV), read and written: what the save editor stands on. The layout, the checksum,
// the integrity trailer and the Save Game Header are as Save Garage documents them (github.com/NotHGM/save-garage,
// engine/xboxsave.py, GPL-3.0), whose container code is ported from gta6-ps5-to-victory by Noamb15 (MIT); this is our
// own C# of the same format. The values that unlock a save are not part of this program: they are read from a file
// the player gives or downloads when they click (alfizari's GTA-6-Save-decrypt, gta6_save_tool.py), never run, and
// checked against Save Garage's fingerprint of them.
//
//   0x000 "ASAV", u32 version (2 here), kind (1 story), 3, flags 0x180, 0x170, 0x170 + packed size, 0x170 + JSAV size
//   0x020 u64 time, 0x028 title (UTF-16, 128 units), 0x128 slot name, 0x150 autosave mark, 0x154 list value,
//   0x158 f32 percentage, 0x15C slot number, 0x160 checksum (joaat over signed bytes, seed 0x4BF672ED, field zeroed),
//   0x168 the container's end (0x170 + ciphertext + 32)
//   0x170 AES-256-CTR of the PKCS#7-padded LZ4 block of the JSAV; the last 32 bytes SHA-256(outer, SHA-256(inner, all
//         before)), two SHA-256 states after one block (an HMAC with its pads already absorbed).
// The JSAV: "JSAV", version 3, the counts of code and script blocks, an index of 20-byte entries, then JSON.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace XboxGameTrainer
{
    public sealed class SaveKeys
    {
        public byte[] Key, Counter;
        public uint[] Inner, Outer;

        /// Save Garage's SHA-256 of the values (it can't be turned back into them): what the game's must give.
        const string Fingerprint = "b988fa760a79070220eefecbf274a5fc549f49d4d983a1d54cb6ac878ec09ebb";
        /// The file the values are published in, at one commit, and its SHA-256.
        public const string SourceUrl = "https://raw.githubusercontent.com/alfizari/GTA-6-Save-decrypt/ea3b8f4b83cd50c49c253016258994c5e912d7a9/gta6_save_tool.py";

        /// The four values read as text out of gta6_save_tool.py (nothing in it runs) or our own keys file; null when
        /// they are not there or are not the game's.
        public static SaveKeys Parse(string text)
        {
            try
            {
                var k = new SaveKeys();
                k.Key = Hex(Regex.Match(text, "^SAVE_KEY\\s*=\\s*bytes\\.fromhex\\(\\s*\"([0-9a-fA-F]+)\"", RegexOptions.Multiline).Groups[1].Value);
                k.Counter = Hex(Regex.Match(text, "^INITIAL_COUNTER\\s*=\\s*bytes\\.fromhex\\(\\s*\"([0-9a-fA-F]+)\"", RegexOptions.Multiline).Groups[1].Value);
                k.Inner = Words(Regex.Match(text, "^INNER_STATE\\s*=\\s*\\(([^)]*)\\)", RegexOptions.Multiline).Groups[1].Value);
                k.Outer = Words(Regex.Match(text, "^OUTER_STATE\\s*=\\s*\\(([^)]*)\\)", RegexOptions.Multiline).Groups[1].Value);
                if (k.Key.Length != 32 || k.Counter.Length != 16 || k.Inner.Length != 8 || k.Outer.Length != 8) return null;
                var all = new List<byte>(Encoding.ASCII.GetBytes("save-garage xbox keys v1\0"));
                all.AddRange(k.Key); all.AddRange(k.Counter);
                foreach (var w in k.Inner) all.AddRange(BE(w));
                foreach (var w in k.Outer) all.AddRange(BE(w));
                using (var sha = SHA256.Create())
                    if (ToHex(sha.ComputeHash(all.ToArray())) != Fingerprint) return null;
                return k;
            }
            catch (Exception) { return null; }
        }

        /// Our own copy of the values (the same lines, so Parse reads it back).
        public string ToText()
        {
            Func<uint[], string> words = ws => string.Join(", ", Array.ConvertAll(ws, w => "0x" + w.ToString("X8")));
            return "SAVE_KEY = bytes.fromhex(\"" + ToHex(Key) + "\")\nINITIAL_COUNTER = bytes.fromhex(\"" + ToHex(Counter) +
                   "\")\nINNER_STATE = (" + words(Inner) + ")\nOUTER_STATE = (" + words(Outer) + ")\n";
        }

        static byte[] Hex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(2 * i, 2), 16);
            return b;
        }

        static uint[] Words(string s)
        {
            var ms = Regex.Matches(s, "0[xX]([0-9a-fA-F]{1,8})\\b");
            var w = new uint[ms.Count];
            for (int i = 0; i < w.Length; i++) w[i] = Convert.ToUInt32(ms[i].Groups[1].Value, 16);
            return w;
        }

        static byte[] BE(uint w) { return new[] { (byte)(w >> 24), (byte)(w >> 16), (byte)(w >> 8), (byte)w }; }

        public static string ToHex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
    }

    public sealed class SaveException : Exception
    {
        public SaveException(string m) : base(m) { }
    }

    public static class SaveCodec
    {
        const int Hdr = 0x170, Tag = 32;
        const uint Seed = 0x4BF672ED;

        static uint U32(byte[] b, int o) { return BitConverter.ToUInt32(b, o); }
        static void Put(byte[] b, int o, uint v) { BitConverter.GetBytes(v).CopyTo(b, o); }

        /// Jenkins one-at-a-time over signed bytes, as the game hashes its saves.
        public static uint JoaatSigned(byte[] d, int from, int count, uint x)
        {
            for (int i = from; i < from + count; i++)
            {
                x += (uint)(int)(sbyte)d[i];
                x += x << 10;
                x ^= x >> 6;
            }
            x += x << 3;
            x ^= x >> 11;
            return x + (x << 15);
        }

        /// The game's name hash (lower case).
        public static uint Joaat(string s)
        {
            uint h = 0;
            foreach (char c in s.ToLowerInvariant())
            {
                h += (byte)c;
                h += h << 10;
                h ^= h >> 6;
            }
            h += h << 3;
            h ^= h >> 11;
            return h + (h << 15);
        }

        static uint HeaderChecksum(byte[] raw)
        {
            var h = new byte[Hdr];
            Array.Copy(raw, h, Hdr);
            Put(h, 0x160, 0);
            return JoaatSigned(h, 0, Hdr, Seed);
        }

        /// The save's title as the load menu shows it.
        public static string Title(byte[] raw)
        {
            if (raw.Length < Hdr || Encoding.ASCII.GetString(raw, 0, 4) != "ASAV") return null;
            var t = Encoding.Unicode.GetString(raw, 0x28, 0x100);
            int z = t.IndexOf('\0');
            return z >= 0 ? t.Substring(0, z) : t;
        }

        public static DateTime Time(byte[] raw)
        {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(BitConverter.ToUInt64(raw, 0x20)).ToLocalTime();
        }

        /// AES-256-CTR (a 128-bit big-endian counter): the same both ways.
        static byte[] Ctr(SaveKeys k, byte[] data, int from, int count)
        {
            var o = new byte[count];
            using (var aes = new AesManaged { Key = k.Key, Mode = CipherMode.ECB, Padding = PaddingMode.None })
            using (var enc = aes.CreateEncryptor())
            {
                var ctr = (byte[])k.Counter.Clone();
                var ks = new byte[16];
                for (int i = 0; i < count; i += 16)
                {
                    enc.TransformBlock(ctr, 0, 16, ks, 0);
                    for (int j = 0; j < 16 && i + j < count; j++) o[i + j] = (byte)(data[from + i + j] ^ ks[j]);
                    for (int j = 15; j >= 0 && ++ctr[j] == 0; j--) { }
                }
            }
            return o;
        }

        static readonly uint[] K256 = {
            0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
            0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
            0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
            0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
            0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
            0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
            0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
            0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2,
        };

        static uint Rotr(uint x, int n) { return (x >> n) | (x << (32 - n)); }

        /// SHA-256 of a message whose first 64-byte block (not given) left the hash in `state`.
        static byte[] Sha256Resume(uint[] state, byte[] msg, int from, int count)
        {
            long total = 64 + (long)count;
            int pad = (int)((55 - total) % 64 + 64) % 64;
            var m = new byte[count + 1 + pad + 8];
            Array.Copy(msg, from, m, 0, count);
            m[count] = 0x80;
            ulong bits = (ulong)total * 8;
            for (int i = 0; i < 8; i++) m[m.Length - 1 - i] = (byte)(bits >> (8 * i));
            var h = (uint[])state.Clone();
            var w = new uint[64];
            for (int off = 0; off < m.Length; off += 64)
            {
                for (int i = 0; i < 16; i++) w[i] = (uint)(m[off + 4 * i] << 24 | m[off + 4 * i + 1] << 16 | m[off + 4 * i + 2] << 8 | m[off + 4 * i + 3]);
                for (int i = 16; i < 64; i++)
                {
                    uint s0 = Rotr(w[i - 15], 7) ^ Rotr(w[i - 15], 18) ^ (w[i - 15] >> 3);
                    uint s1 = Rotr(w[i - 2], 17) ^ Rotr(w[i - 2], 19) ^ (w[i - 2] >> 10);
                    w[i] = w[i - 16] + s0 + w[i - 7] + s1;
                }
                uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], hh = h[7];
                for (int i = 0; i < 64; i++)
                {
                    uint t1 = hh + (Rotr(e, 6) ^ Rotr(e, 11) ^ Rotr(e, 25)) + (g ^ (e & (f ^ g))) + K256[i] + w[i];
                    uint t2 = (Rotr(a, 2) ^ Rotr(a, 13) ^ Rotr(a, 22)) + ((a & b) | (c & (a | b)));
                    hh = g; g = f; f = e; e = d + t1; d = c; c = b; b = a; a = t1 + t2;
                }
                h[0] += a; h[1] += b; h[2] += c; h[3] += d; h[4] += e; h[5] += f; h[6] += g; h[7] += hh;
            }
            var o = new byte[32];
            for (int i = 0; i < 8; i++) { o[4 * i] = (byte)(h[i] >> 24); o[4 * i + 1] = (byte)(h[i] >> 16); o[4 * i + 2] = (byte)(h[i] >> 8); o[4 * i + 3] = (byte)h[i]; }
            return o;
        }

        static byte[] SaveTag(SaveKeys k, byte[] covered, int count)
        {
            var inner = Sha256Resume(k.Inner, covered, 0, count);
            return Sha256Resume(k.Outer, inner, 0, 32);
        }

        static byte[] Lz4Decompress(byte[] src, int limit)
        {
            var o = new MemoryStream();
            var buf = new byte[limit];
            int n = src.Length, i = 0, len = 0;
            while (i < n)
            {
                int t = src[i++];
                int lit = t >> 4;
                if (lit == 15) { int b; do { b = src[i++]; lit += b; } while (b == 255); }
                if (i + lit > n || len + lit > limit) throw new SaveException("damaged save (literals)");
                Array.Copy(src, i, buf, len, lit);
                len += lit; i += lit;
                if (i == n) break;
                int off = src[i] | src[i + 1] << 8;
                i += 2;
                int ml = t & 15;
                if (ml == 15) { int b; do { b = src[i++]; ml += b; } while (b == 255); }
                ml += 4;
                if (off == 0 || off > len || len + ml > limit) throw new SaveException("damaged save (match)");
                for (int j = 0; j < ml; j++) buf[len + j] = buf[len - off + j];
                len += ml;
            }
            var r = new byte[len];
            Array.Copy(buf, r, len);
            return r;
        }

        static void Lz4Len(List<byte> o, int v)
        {
            while (v >= 255) { o.Add(255); v -= 255; }
            o.Add((byte)v);
        }

        /// A raw LZ4 block: greedy, a hash table of 4-byte keys, within the format's end rules. Any valid block loads.
        static byte[] Lz4Compress(byte[] src)
        {
            int n = src.Length, anchor = 0, p = 0, lastMatch = n - 12, endMatch = n - 5;
            var o = new List<byte>(n / 2);
            var table = new int[1 << 16];
            for (int i = 0; i < table.Length; i++) table[i] = -1;
            Func<int, int> key = q => (int)((BitConverter.ToUInt32(src, q) * 2654435761u) >> 16);
            while (p < lastMatch)
            {
                int hk = key(p), c = table[hk];
                table[hk] = p;
                if (c < 0 || p - c > 65535 || BitConverter.ToUInt32(src, c) != BitConverter.ToUInt32(src, p)) { p++; continue; }
                int ml = 4, cap = endMatch - p;
                while (ml < cap && src[c + ml] == src[p + ml]) ml++;
                int lit = p - anchor;
                o.Add((byte)((Math.Min(lit, 15) << 4) | Math.Min(ml - 4, 15)));
                if (lit >= 15) Lz4Len(o, lit - 15);
                for (int j = anchor; j < p; j++) o.Add(src[j]);
                o.Add((byte)(p - c)); o.Add((byte)((p - c) >> 8));
                if (ml - 4 >= 15) Lz4Len(o, ml - 19);
                p += ml;
                anchor = p;
            }
            int last = n - anchor;
            o.Add((byte)(Math.Min(last, 15) << 4));
            if (last >= 15) Lz4Len(o, last - 15);
            for (int j = anchor; j < n; j++) o.Add(src[j]);
            return o.ToArray();
        }

        /// The JSAV inside a story save, every check done (header checksum, trailer, padding, sizes).
        public static byte[] Decode(byte[] raw, SaveKeys k)
        {
            if (raw.Length < Hdr + Tag || Encoding.ASCII.GetString(raw, 0, 4) != "ASAV") throw new SaveException("not a game save");
            if (U32(raw, 0x10) != 0x180 || U32(raw, 0x14) != Hdr) throw new SaveException("not a story save");
            if (U32(raw, 0x160) != HeaderChecksum(raw)) throw new SaveException("the save's header checksum is wrong (damaged)");
            int end = (int)U32(raw, 0x168), clear = (int)U32(raw, 0x18) - Hdr, decoded = (int)U32(raw, 0x1C) - Hdr;
            if (end > raw.Length || end < Hdr + Tag || clear < 0 || decoded < 0 || decoded > 64 << 20) throw new SaveException("the save's sizes are wrong");
            var tag = SaveTag(k, raw, end - Tag);
            for (int i = 0; i < Tag; i++) if (tag[i] != raw[end - Tag + i]) throw new SaveException("the save's integrity trailer is wrong (damaged, or not the game's)");
            var plain = Ctr(k, raw, Hdr, end - Tag - Hdr);
            int padn = plain.Length > 0 ? plain[plain.Length - 1] : 0;
            if (padn < 1 || padn > 16 || plain.Length - padn != clear) throw new SaveException("the save's padding is wrong");
            var comp = new byte[clear];
            Array.Copy(plain, comp, clear);
            var jsav = Lz4Decompress(comp, decoded);
            if (jsav.Length != decoded || Encoding.ASCII.GetString(jsav, 0, 4) != "JSAV") throw new SaveException("the save's content is not what the game writes");
            return jsav;
        }

        /// The save `template` came from, holding `jsav` instead: its title, slot, time and the rest kept; checked by
        /// decoding it again.
        public static byte[] Encode(byte[] jsav, byte[] template, SaveKeys k)
        {
            var comp = Lz4Compress(jsav);
            int padn = 16 - comp.Length % 16;
            var padded = new byte[comp.Length + padn];
            comp.CopyTo(padded, 0);
            for (int i = comp.Length; i < padded.Length; i++) padded[i] = (byte)padn;
            var ct = Ctr(k, padded, 0, padded.Length);
            var o = new byte[Hdr + ct.Length + Tag];
            Array.Copy(template, o, Hdr);
            Put(o, 0x18, (uint)(Hdr + comp.Length));
            Put(o, 0x1C, (uint)(Hdr + jsav.Length));
            Put(o, 0x168, (uint)o.Length);
            Put(o, 0x160, 0);
            ct.CopyTo(o, Hdr);
            Put(o, 0x160, HeaderChecksum(o));
            SaveTag(k, o, Hdr + ct.Length).CopyTo(o, Hdr + ct.Length);
            var back = Decode(o, k);
            if (back.Length != jsav.Length) throw new SaveException("the new save does not read back");
            for (int i = 0; i < back.Length; i++) if (back[i] != jsav[i]) throw new SaveException("the new save does not read back");
            return o;
        }

        /// The 296-byte "Save Game Header" kept beside the save (the slot's file "1"), made from the save alone.
        public static byte[] SaveGameHeader(byte[] data)
        {
            var b = new byte[0x128];
            Put(b, 0, 6);
            Put(b, 4, (uint)data.Length);
            Put(b, 8, JoaatSigned(data, 0, data.Length, 0));
            Array.Copy(data, 0x20, b, 0x10, 8);
            Array.Copy(data, 0x154, b, 0x18, 4);
            Array.Copy(data, 0x18, b, 0x1C, 8);
            Array.Copy(data, 0x28, b, 0x24, 0x100);
            uint x = 0;
            foreach (var r in new[] { new[] { 0x10, 0x18 }, new[] { 0x24, 0x124 }, new[] { 0x18, 0x1C }, new[] { 0x1C, 0x20 }, new[] { 0x20, 0x24 }, new[] { 0x08, 0x0C } })
                x = JoaatSigned(b, r[0], r[1] - r[0], x);
            Put(b, 0x0C, x);
            return b;
        }
    }
}
