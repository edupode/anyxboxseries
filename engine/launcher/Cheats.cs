// Julia's Launcher: the F8 cheats. Since 0.3.57 the engine has them no more of its own: they are Xbox Game Trainer's
// mod DLL (victory_cheats.dll, by edupode: https://github.com/edupode/Xbox-game-trainer), which the engine loads from the
// mods folder beside victory.exe (mod API 2). The launcher carries the DLL inside itself (the resource victory_cheats.dll,
// taken from the trainer's latest release when the launcher is built) and puts it there before every game, so F8 opens
// as it always did, whatever installed the engine. launcher.ini's cheats_dll=0 leaves the folder alone.
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        const string CheatsDll = "victory_cheats.dll";

        // The DLL inside the launcher, or null when this launcher was built without it.
        static byte[] CheatsInside()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(CheatsDll))
                {
                    if (s == null) return null;
                    var bytes = new byte[s.Length];
                    int at = 0;
                    while (at < bytes.Length) { int n = s.Read(bytes, at, bytes.Length - at); if (n <= 0) break; at += n; }
                    return bytes;
                }
            }
            catch (Exception) { return null; }
        }

        // Before a game: the DLL in the folder the engine loads mods from (VICTORY_MODS_DIR, else mods beside victory.exe),
        // unless the same file is there already. A copy in use (a game still closing) is left as it is.
        void EnsureCheats(System.Collections.Generic.IDictionary<string, string> env)
        {
            if (ReadSetting("cheats_dll") == "0" || string.IsNullOrEmpty(VictoryExe)) return;
            string modsOff;
            if (env.TryGetValue("VICTORY_MODS", out modsOff) && modsOff == "0") return;
            var dll = CheatsInside();
            if (dll == null) return;
            string dir;
            if (!env.TryGetValue("VICTORY_MODS_DIR", out dir) || string.IsNullOrEmpty(dir))
                dir = Path.Combine(Path.GetDirectoryName(VictoryExe), "mods");
            var target = Path.Combine(dir, CheatsDll);
            try
            {
                if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(dll)) return;
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(target, dll);
                Log(L("F8 cheats ready: Xbox Game Trainer by edupode (", "Cheats do F8 prontos: Xbox Game Trainer do edupode (", "Triche F8 prête : Xbox Game Trainer d'edupode (") + target + ").");
            }
            catch (Exception e)
            {
                Log(L("F8 cheats could not be put in place: ", "Nao deu para pôr os cheats do F8: ", "La triche F8 n'a pas pu être installée : ") + e.Message);
            }
        }
    }
}
