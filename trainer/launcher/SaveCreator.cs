// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save creator: a new save slot made from an open save, next to it, in the layout the VIctory engine keeps its
// saves in (crates/victory-hle/src/modules/xgamesave.rs): a folder "<name>~<FNV-1a 64 of the name>", in it "v1"
// with the blobs 0 (the save) and 1 (its Save Game Header) and a manifest (u32 length + bytes: the name, the display
// name, then each blob's name). The source slot is only read.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace XboxGameTrainer
{
    public static class SaveCreator
    {
        /// The manual slot numbers offered (the autosave is SARC0015, the first manual one SARC0000).
        public const int First = 1, Last = 14;

        public static string Name(int number) { return "SARC" + number.ToString("0000"); }

        /// The container's folder name, as the engine's container_dir makes it.
        public static string Folder(string name)
        {
            ulong h = 0xcbf29ce484222325UL;
            foreach (byte b in Encoding.UTF8.GetBytes(name)) { h ^= b; h = unchecked(h * 0x100000001b3UL); }
            return name + "~" + h.ToString("x16");
        }

        /// The folder the slots are in, from a slot's version folder (…\SARC0000~…\v1).
        public static string SavesDir(string slotVersionDir)
        {
            return Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(slotVersionDir)));
        }

        static bool Used(string savesDir, int number)
        {
            return Directory.Exists(savesDir) && Directory.GetDirectories(savesDir, Name(number) + "~*").Length > 0;
        }

        /// The manual slot numbers no save uses yet.
        public static List<int> Free(string savesDir)
        {
            var l = new List<int>();
            for (int n = First; n <= Last; n++) if (!Used(savesDir, n)) l.Add(n);
            return l;
        }

        static void Put32(byte[] b, int at, uint v) { BitConverter.GetBytes(v).CopyTo(b, at); }

        /// The UTF-16 units of a title the header holds (0x100 bytes, the last two a terminator).
        public const int TitleMax = 127;
        /// What marks a save this tool made.
        const string Mark = " (trainer)";
        /// The header's bytes Header writes (up to the slot number at 0x15C).
        const int HeaderMin = 0x160;

        /// A title as the header keeps it: controls and runs of spaces made one space, trimmed, and cut to TitleMax
        /// without leaving half of an emoji.
        public static string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            var sb = new StringBuilder(title.Length);
            bool space = false;
            foreach (char c in title)
            {
                if (char.IsControl(c) || char.IsWhiteSpace(c)) { space = true; continue; }
                if (space && sb.Length > 0) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            var s = sb.ToString();
            if (s.Length <= TitleMax) return s;
            int cut = TitleMax;
            if (char.IsHighSurrogate(s[cut - 1])) cut--;
            return s.Substring(0, cut).TrimEnd();
        }

        /// The name offered for a save made from one titled `sourceTitle` (or, untitled, named `sourceName`): the
        /// source's, marked once.
        public static string DefaultTitle(string sourceTitle, string sourceName)
        {
            var b = CleanTitle(string.IsNullOrEmpty(CleanTitle(sourceTitle)) ? sourceName : sourceTitle);
            if (b.EndsWith(Mark.Trim(), StringComparison.Ordinal)) return b;
            if (b.Length > TitleMax - Mark.Length) b = CleanTitle(b.Substring(0, TitleMax - Mark.Length));
            return b + Mark;
        }

        /// The source's header made into the new slot's: its time now, the title, the slot's name and number, no
        /// autosave mark. Encode then sets the sizes and the checksum.
        public static byte[] Header(byte[] raw, int number, string title, DateTime utc)
        {
            if (raw == null || raw.Length < HeaderMin) throw new SaveException("the source save's header is too short (" + (raw == null ? 0 : raw.Length) + " bytes, at least " + HeaderMin + ")");
            var t = new byte[raw.Length];
            Array.Copy(raw, t, raw.Length);
            BitConverter.GetBytes((ulong)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).CopyTo(t, 0x20);
            Array.Clear(t, 0x28, 0x100);
            var tb = Encoding.Unicode.GetBytes(CleanTitle(title));
            Array.Copy(tb, 0, t, 0x28, tb.Length);
            Array.Clear(t, 0x128, 0x28);
            var nb = Encoding.ASCII.GetBytes(Name(number));
            Array.Copy(nb, 0, t, 0x128, nb.Length);
            Put32(t, 0x150, 0);
            Put32(t, 0x15C, (uint)number);
            return t;
        }

        static byte[] Manifest(params string[] parts)
        {
            var o = new List<byte>();
            foreach (var s in parts)
            {
                var b = Encoding.UTF8.GetBytes(s);
                o.AddRange(BitConverter.GetBytes((uint)b.Length));
                o.AddRange(b);
            }
            return o.ToArray();
        }

        /// A new slot holding `jsav`, made from the source's container `raw`; its folder. Refused if the number is in use.
        public static string Create(string savesDir, byte[] raw, byte[] jsav, SaveKeys k, int number, string title)
        {
            if (number < First || number > Last) throw new SaveException("slot " + number + " is not one of " + First + " to " + Last);
            title = CleanTitle(title);
            if (title.Length == 0) throw new SaveException("the new save needs a name");
            if (Used(savesDir, number)) throw new SaveException(Name(number) + " is already a save: pick a free one");
            var enc = SaveCodec.Encode(jsav, Header(raw, number, title, DateTime.UtcNow), k);
            if (!SaveCodec.Decode(enc, k).SequenceEqual(jsav)) throw new SaveException("the new save did not read back the same");
            var hdr = SaveCodec.SaveGameHeader(enc);
            var name = Name(number);
            var dir = Path.Combine(savesDir, Folder(name));
            // Written in a staging folder and moved in at the end, so a slot is never there half made.
            var staged = Path.Combine(savesDir, "." + name + "-new.gone");   // ".gone": the engine clears it if one is left behind
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
            try
            {
                var v1 = Path.Combine(staged, "v1");
                Directory.CreateDirectory(v1);
                File.WriteAllBytes(Path.Combine(v1, "0"), enc);
                File.WriteAllBytes(Path.Combine(v1, "1"), hdr);
                File.WriteAllBytes(Path.Combine(v1, "manifest"), Manifest(name, name, "Save Game Data", "Save Game Header"));
                // What the disk holds is what the game will read: it must decode to the save too.
                if (!SaveCodec.Decode(File.ReadAllBytes(Path.Combine(v1, "0")), k).SequenceEqual(jsav))
                    throw new SaveException("the new save did not read back the same from the disk");
                Directory.Move(staged, dir);
            }
            catch
            {
                try { if (Directory.Exists(staged)) Directory.Delete(staged, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
            return Path.Combine(dir, "v1");
        }
    }
}
