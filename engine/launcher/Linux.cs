// Julia's Launcher under Wine or Proton (Linux, Steam Deck). The engine finds Wine by itself and sets what is fast
// and safe there (crates/victory-gpu/src/wine.rs, measured by a Linux tester on an RX 9070 XT with proton-cachyos);
// the launcher, which runs under the same Wine, finds it the same way and:
//  - sets those values too, so its session log, F1 and the Custom page tell the same story as the engine;
//  - does not offer the switches that broke there (Custom page, pasted profile codes);
//  - passes the Setup steps that only mean something on Windows (power plan, page file, graphics preference,
//    NVIDIA/AMD driver profiles, Resizable BAR), and the D3D12 Agility SDK (vkd3d-proton is the D3D12 there);
//  - shows a short Linux note once, and "Linux" in the banner.
// VICTORY_WINE=0 (as for the engine) keeps everything as on Windows. linux/play.sh starts the launcher this way.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class Wine
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetModuleHandleA(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr VersionFn();

        // Wine's version under Wine or Proton (ntdll exports `const char* wine_get_version()`), else null.
        public static readonly string Version = Detect();
        public static bool Here { get { return Version != null; } }
        // VICTORY_WINE=0: the engine keeps the launcher's settings, and the launcher offers them all.
        public static bool Forcing { get { return Here && Environment.GetEnvironmentVariable("VICTORY_WINE") != "0"; } }

        // The engine's UNDER_WINE (wine.rs), the same keys and values: keep the two lists together.
        public static readonly KeyValuePair<string, string>[] Forced = {
            new KeyValuePair<string, string>("VICTORY_THIN", "0"),
            new KeyValuePair<string, string>("VICTORY_JOIN_PARTS", "1"),
            new KeyValuePair<string, string>("VICTORY_UPLOAD_AHEAD", "0"),
            new KeyValuePair<string, string>("VICTORY_UNDER_WIDE", "0"),
            new KeyValuePair<string, string>("VICTORY_PIPELINE_WAIT_MS", "30"),
            new KeyValuePair<string, string>("VICTORY_FAULT_UNLOCKED", "0"),
            new KeyValuePair<string, string>("VICTORY_PORT_CONSTANTS", "0"),
            new KeyValuePair<string, string>("VICTORY_SAFE_COPY", "0"),
            new KeyValuePair<string, string>("VICTORY_CARD_STEPS", "1"),
            new KeyValuePair<string, string>("VICTORY_SUBMIT_SPLIT", "0"),
            new KeyValuePair<string, string>("VICTORY_PORT_GUARD", "0"),
        };

        static string Detect()
        {
            try
            {
                var ntdll = GetModuleHandleA("ntdll.dll");
                if (ntdll == IntPtr.Zero) return null;
                var f = GetProcAddress(ntdll, "wine_get_version");
                if (f == IntPtr.Zero) return null;
                var p = ((VersionFn)Marshal.GetDelegateForFunctionPointer(f, typeof(VersionFn)))();
                return p == IntPtr.Zero ? "?" : Marshal.PtrToStringAnsi(p);
            }
            catch (Exception) { return null; }
        }

        // A switch the engine sets by itself under Wine: not offered, and never set from a profile there.
        public static bool Forces(string key) { return Forcing && Forced.Any(kv => kv.Key == key); }

        public static void Apply(Dictionary<string, string> e)
        {
            if (!Forcing) return;
            foreach (var kv in Forced) e[kv.Key] = kv.Value;
        }

        // What runs us: linux/play.sh says (VI_LINUX_RUNNER, e.g. "proton-cachyos"); Proton sets STEAM_COMPAT_DATA_PATH.
        public static string Runner
        {
            get
            {
                var r = Environment.GetEnvironmentVariable("VI_LINUX_RUNNER");
                if (!string.IsNullOrEmpty(r)) return r;
                return Environment.GetEnvironmentVariable("STEAM_COMPAT_DATA_PATH") != null ? "Proton" : "Wine";
            }
        }

        // "/home/deck/Games" as Wine shows it to Windows programs (drive Z: is the Linux root).
        public static string WindowsPath(string unix)
        {
            if (string.IsNullOrEmpty(unix)) return unix;
            if (unix.Length > 1 && unix[1] == ':') return unix;
            return "Z:" + unix.Replace('/', '\\');
        }

        // Where a game folder is often kept on Linux, for the Setup's "Your game folder": the folder linux/play.sh was
        // given first (--game), then the usual folders of the Linux home (Wine passes HOME through).
        public static IEnumerable<string> GamePlaces()
        {
            var given = Environment.GetEnvironmentVariable("VI_LINUX_GAME_DIR");
            if (!string.IsNullOrEmpty(given)) yield return WindowsPath(given);
            var home = Environment.GetEnvironmentVariable("HOME");
            if (string.IsNullOrEmpty(home) || !home.StartsWith("/")) yield break;
            foreach (var d in new[] { "", "Downloads", "Desktop", "Documents", "Games", "games" })
                yield return WindowsPath(d.Length == 0 ? home : home + "/" + d);
        }
    }

    partial class LauncherForm
    {
        // Setup under Wine: only the steps that mean something there (the engine, the game folder, the shaders).
        void WineSteps()
        {
            if (!Wine.Here) return;
            foreach (var st in steps)
            {
                if (st.Fix == (Func<bool>)FindGame || st.Fix == (Func<bool>)PrepareBlocking || st.Fix == (Func<bool>)BuildBlocking || st.Fix == (Func<bool>)BuildAmdEngine) continue;
                st.Check = () => -1;
                st.Applies = () => false;
                st.Auto = false;
            }
        }

        // The Linux note: in the log at every start, as a notice once per launcher version.
        void ShowWineNoteOnce()
        {
            if (!Wine.Here) return;
            Log(string.Format(L("Linux ({0}, Wine {1}): the engine uses the settings that are fast under Wine; the Windows-only steps are skipped.",
                                "Linux ({0}, Wine {1}): o motor usa as definicoes rapidas no Wine; os passos so do Windows sao saltados.",
                                "Linux ({0}, Wine {1}) : le moteur utilise les réglages rapides sous Wine ; les étapes propres à Windows sont sautées."), Wine.Runner, Wine.Version));
            if (ReadSetting("wine_note") == Updater.Version) return;
            WriteSetting("wine_note", Updater.Version);
            var body = L("You are running under Wine or Proton (Linux, Steam Deck).\r\n\r\n" +
                         "•  The engine sets by itself the settings that are fast and safe there; the switches that broke under Wine are not shown on the Custom page.\r\n" +
                         "•  Windows-only steps (power plan, virtual memory, graphics preference, driver profiles, Resizable BAR) are skipped: Linux handles these itself.\r\n" +
                         "•  Smooth Motion, AMD Fluid Motion Frames and NVSmooth30 are Windows driver features and are off here.\r\n" +
                         "•  The first minutes stutter while vkd3d-proton builds its shader cache; it is kept for the next games.\r\n\r\n" +
                         "Linux support is new: send your logs (Help) if something goes wrong.",
                         "Estas a correr no Wine ou no Proton (Linux, Steam Deck).\r\n\r\n" +
                         "•  O motor poe sozinho as definicoes rapidas e seguras ai; os interruptores que falharam no Wine nao aparecem na pagina Personalizado.\r\n" +
                         "•  Os passos so do Windows (energia, memoria virtual, preferencia de graficos, perfis do driver, Resizable BAR) sao saltados: o Linux trata disso.\r\n" +
                         "•  Smooth Motion, AMD Fluid Motion Frames e NVSmooth30 sao do driver do Windows e ficam desligados aqui.\r\n" +
                         "•  Os primeiros minutos engasgam enquanto o vkd3d-proton faz a cache de shaders; fica guardada para os jogos seguintes.\r\n\r\n" +
                         "O suporte ao Linux e novo: envia os teus logs (Ajuda) se algo correr mal.",
                         "Tu tournes sous Wine ou Proton (Linux, Steam Deck).\r\n\r\n" +
                         "•  Le moteur met de lui-même les réglages rapides et sûrs là-bas ; les interrupteurs qui cassaient sous Wine ne sont pas montrés sur la page Personnalisé.\r\n" +
                         "•  Les étapes propres à Windows (alimentation, mémoire virtuelle, préférence graphique, profils du pilote, Resizable BAR) sont sautées : Linux s'en occupe.\r\n" +
                         "•  Smooth Motion, AMD Fluid Motion Frames et NVSmooth30 sont des fonctions du pilote Windows et restent désactivées ici.\r\n" +
                         "•  Les premières minutes saccadent pendant que vkd3d-proton fait son cache de shaders ; il est gardé pour les parties suivantes.\r\n\r\n" +
                         "Le support Linux est nouveau : envoie tes logs (Aide) si quelque chose ne va pas.");
            // The Linux package's guide (README-Linux.md beside the launcher) in Wine's Notepad.
            var guide = Path.Combine(root, "README-Linux.md");
            if (Notice("Linux · " + Wine.Runner, body, L("OK", "OK", "OK"), L("Linux guide", "Guia Linux", "Guide Linux")) == 2 && File.Exists(guide))
                try { System.Diagnostics.Process.Start("notepad.exe", "\"" + guide + "\""); } catch (Exception) { }
        }

        // `--print-env <folder> --generic`: the modes for a PC of no particular make (a 12 GB card, 32 GB of RAM, Resizable
        // BAR off, no maker's frame generation), whatever this PC has. release.yml makes the Linux package's modes/ so, on
        // a runner with no graphics card, for linux/play.sh --mode when the launcher's window cannot run.
        internal void GenericHardware()
        {
            vramGb = 12; ramGb = 32;
            integratedOnly = false;
            hasNvidia = hasRadeon = rtx30 = anyRtx = olderRtx = false;
            radeonName = "";
            rebar = rebarBios = canSmooth = rtxFrameGen = false;
            if (smoothBox != null) smoothBox.Checked = false;
        }

        // The Custom page's line about the switches left out under Wine (null on Windows).
        string WineCustomNote()
        {
            if (!Wine.Forcing) return null;
            var keys = string.Join(", ", Wine.Forced.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            return string.Format(L("Linux (Wine/Proton): the engine sets these itself there and they are not shown here: {0}. (VICTORY_WINE=0 in the environment shows them again.)",
                                   "Linux (Wine/Proton): o motor poe estes sozinho ai e nao aparecem aqui: {0}. (VICTORY_WINE=0 no ambiente volta a mostra-los.)",
                                   "Linux (Wine/Proton) : le moteur les met de lui-même là-bas et ils ne sont pas montrés ici : {0}. (VICTORY_WINE=0 dans l'environnement les remontre.)"), keys);
        }
    }
}
