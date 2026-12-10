// Julia's Trainer Mod Loader: the launcher. By edupode (https://github.com/edupode/Xbox-game-trainer).
// Licensed under the GNU GPL v3 or later with an attribution term (see LICENSE): keep the credits.
//
// Run it and it does everything, for any VIctory build:
//  - Julia's Launcher 0.3.57 and later (mod API 2): the cheats go in the mods folder beside its victory.exe and
//    the engine draws the F8 page;
//  - NV, NV-Next, Foxhound: they load every DLL of %LOCALAPPDATA%\victory\mods, so the cheats go there;
//  - any other build: while this program is open (or in the tray) it puts the cheats in the game when it starts.
//    Nothing of the build is changed; the DLL finds the game and draws the F8 page in a window of its own;
//  - builds with the F8 cheats already inside (felicienradio's, Julia's Launcher before 0.3.57) are left alone.
// When a game of another build closes, a log of it goes to edupode (on unless the player turns it off), to fix
// what breaks on PCs we do not have.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Julia's Trainer Mod Loader by edupode")]
[assembly: AssemblyDescription("Cheats for any VIctory build (F8). By edupode: github.com/edupode/Xbox-game-trainer")]
[assembly: AssemblyCompany("edupode")]
[assembly: AssemblyProduct("Julia's Trainer Mod Loader")]
[assembly: AssemblyCopyright("edupode. GPL-3.0-or-later with attribution. github.com/edupode/Xbox-game-trainer")]
[assembly: AssemblyVersion("1.10.0.0")]
[assembly: AssemblyFileVersion("1.10.0.0")]

namespace XboxGameTrainer
{
    static class App
    {
        public const string Version = "1.10.0";
        public const string Repo = "edupode/Xbox-game-trainer";
        public const string Page = "https://github.com/edupode/Xbox-game-trainer";
        public const string Discord = "https://discord.gg/gtaport";
        public const string JuliasLauncher = "https://github.com/edupode/cold-project-vi/releases/latest";
        // Part of the program, shown on every screen: keep it (LICENSE, section 7(b)).
        public const string Credits = "Julia's Trainer Mod Loader (formerly Xbox Game Trainer) by edupode - https://github.com/edupode/Xbox-game-trainer";
        public const string DllName = "victory_cheats.dll";
        // What an engine with mod API 2 carries in its program (Julia's Launcher 0.3.57 and later).
        public const string ApiMarker = "VICTORY_MOD_API=2";
        // What an engine with the F8 cheats built in carries (its mod loader's entry name).
        public const string BuiltInMarker = "victory_mod_init";
        // Where the logs of games go (the same private report box as Julia's Launcher's).
        public const string ReportEndpoint = "https://vi-hardware.edupodept.workers.dev/v1/report";

        // The language: the one picked in a window (settings.ini lang=), else Windows'.
        // The languages: English and Portuguese are written beside each text (App.L); the others come from LangData,
        // English where a text has no translation yet.
        public static readonly string[] Langs = { "en", "pt", "fr", "es", "de", "it" };
        public static readonly string[] LangNames = { "English", "Português", "Français", "Español", "Deutsch", "Italiano" };
        public static string Lang = StartLang();
        public static bool Pt { get { return Lang == "pt"; } set { Lang = value ? "pt" : "en"; } }
        static string StartLang()
        {
            var l = Get("lang");
            if (l != null && Array.IndexOf(Langs, l) >= 0) return l;
            return Norm(CultureInfo.CurrentUICulture.Name);
        }
        /// A language code or culture name ("pt-BR", "fr") as one of Langs; English if it is none of them.
        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "en";
            var two = s.Length >= 2 ? s.Substring(0, 2).ToLowerInvariant() : s.ToLowerInvariant();
            return Array.IndexOf(Langs, two) >= 0 ? two : "en";
        }
        public static string LangName { get { return LangNames[Math.Max(0, Array.IndexOf(Langs, Lang))]; } }
        // A save folder given on the command line (--dir): Julia's Launcher's save library opens the editor on it.
        public static string SaveDirArg;
        public static string L(string en, string pt)
        {
            if (Lang == "pt") return pt;
            if (Lang == "en") return en;
            return LangData.Get(Lang, en) ?? en;
        }

        /// A button with the language's name that opens the list of languages; `pick` gets the code chosen.
        public static PsButton LangButton(Action<string> pick)
        {
            var b = new PsButton(LangName + "  ▾", true) { Height = 36, Font = Ps.Semi(9f) };
            b.Width = b.Fit(132);
            b.Click += (s, e) =>
            {
                var menu = new ContextMenu();
                for (int i = 0; i < Langs.Length; i++)
                {
                    string code = Langs[i];
                    var item = new MenuItem(LangNames[i], (s2, e2) => pick(code)) { Checked = code == Lang, RadioCheck = true };
                    menu.MenuItems.Add(item);
                }
                menu.Show(b, new Point(0, b.Height));
            };
            return b;
        }

        public static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string Home { get { return Path.Combine(Local, "XboxGameTrainer"); } }
        // The folder NV, NV-Next and Foxhound load DLLs from (VICTORY_HOME moves it).
        public static string VictoryHome
        {
            get
            {
                var h = Environment.GetEnvironmentVariable("VICTORY_HOME");
                return string.IsNullOrEmpty(h) ? Path.Combine(Local, "victory") : h;
            }
        }
        public static string SharedMods { get { return Path.Combine(VictoryHome, "mods"); } }
        static string Ini { get { return Path.Combine(Home, "settings.ini"); } }

        public static string Get(string key)
        {
            try
            {
                if (!File.Exists(Ini)) return null;
                foreach (var line in File.ReadAllLines(Ini))
                {
                    int i = line.IndexOf('=');
                    if (i > 0 && line.Substring(0, i) == key) return line.Substring(i + 1);
                }
            }
            catch (Exception) { }
            return null;
        }

        public static void Set(string key, string value)
        {
            try
            {
                Directory.CreateDirectory(Home);
                var lines = File.Exists(Ini) ? File.ReadAllLines(Ini).Where(l => !l.StartsWith(key + "=")).ToList() : new List<string>();
                lines.Add(key + "=" + value);
                File.WriteAllLines(Ini, lines);
            }
            catch (Exception) { }
        }

        /// XboxGameTrainer.exe opens the trainer; with --save-editor only the save editor (Julia's Launcher's save
        /// library starts it so), with --dir <folder> on the saves in that folder and --lang en|pt in that language.
        [STAThread]
        static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2 for GitHub
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool editor = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--save-editor") editor = true;
                else if (args[i] == "--dir" && i + 1 < args.Length) SaveDirArg = args[++i];
                else if (args[i] == "--lang" && i + 1 < args.Length) Lang = Norm(args[++i]);
            }
            if (editor) Application.Run(new SaveEditorForm(SaveDirArg));
            else Application.Run(new MainForm());
        }
    }

    // One step of what the launcher does, drawn as a card with a state mark: a ring while waiting, a blue ring while
    // working, a green check when done, amber when it needs the player, red when it failed.
    class StepView : PsCard
    {
        static readonly Font TitleFont = Ps.Semi(11f), DetailFont = Ps.Ui(9f);
        static readonly Color Ink = Color.FromArgb(10, 18, 40);
        public string Title = "";
        public Func<string> Detail;   // asked at every paint, so a change of language shows at once
        public int State; // 0 waiting, 1 working, 2 done, 3 attention, 4 failed
        public bool Link;  // it can be clicked (a newer trainer is out)

        public StepView() { Size = new Size(608, 64); }

        public string DetailText
        {
            get { try { return Detail == null ? "" : Detail() ?? ""; } catch (Exception) { return ""; } }
        }

        protected override void OnMouseEnter(EventArgs e) { if (Link) { Fill = Ps.CardHover; Invalidate(); } base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Fill = Ps.Card; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ps.Smooth(g);
            float cx = 34, cy = Height / 2f, r = 11;
            var ring = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
            switch (State)
            {
                case 1:
                    using (var pen = new Pen(Ps.BlueLight, 2f)) g.DrawEllipse(pen, ring);
                    using (var b = new SolidBrush(Ps.BlueLight)) g.FillEllipse(b, cx - 4.5f, cy - 4.5f, 9, 9);
                    break;
                case 2:
                    using (var b = new SolidBrush(Ps.Good)) g.FillEllipse(b, ring);
                    using (var pen = new Pen(Ink, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, new[] { new PointF(cx - 5, cy + 0.5f), new PointF(cx - 1.5f, cy + 4), new PointF(cx + 5, cy - 3.5f) });
                    break;
                case 3:
                    using (var b = new SolidBrush(Ps.Warn)) g.FillEllipse(b, ring);
                    using (var pen = new Pen(Ink, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 1f);
                    using (var b = new SolidBrush(Ink)) g.FillEllipse(b, cx - 1.4f, cy + 3.6f, 2.8f, 2.8f);
                    break;
                case 4:
                    using (var b = new SolidBrush(Ps.Bad)) g.FillEllipse(b, ring);
                    using (var pen = new Pen(Ink, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4);
                        g.DrawLine(pen, cx - 4, cy + 4, cx + 4, cy - 4);
                    }
                    break;
                default:
                    using (var pen = new Pen(Ps.Faint, 2f)) g.DrawEllipse(pen, ring);
                    break;
            }
            var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Title, TitleFont, new Rectangle(62, 11, Width - 84, 24), Ps.Text, flags);
            var tint = State == 4 ? Ps.Bad : Link ? Ps.BlueLight : Ps.Muted;
            TextRenderer.DrawText(g, DetailText, DetailFont, new Rectangle(62, 35, Width - 84, 20), tint, flags);
        }
    }

    // What a victory.exe is, read from its bytes.
    enum Build { Unknown, ModsFolder, BuiltIn, Other }

    static class Builds
    {
        static readonly Dictionary<string, Build> seen = new Dictionary<string, Build>(StringComparer.OrdinalIgnoreCase);

        public static Build Of(string exe)
        {
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return Build.Unknown;
            string key;
            try { var fi = new FileInfo(exe); key = exe + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks; }
            catch (Exception) { return Build.Unknown; }
            lock (seen)
            {
                Build b;
                if (seen.TryGetValue(key, out b)) return b;
            }
            var kind = Build.Unknown;
            try
            {
                var bytes = File.ReadAllBytes(exe);
                kind = IndexOf(bytes, Encoding.ASCII.GetBytes(App.ApiMarker)) >= 0 ? Build.ModsFolder
                     : IndexOf(bytes, Encoding.ASCII.GetBytes(App.BuiltInMarker)) >= 0 ? Build.BuiltIn
                     : Build.Other;
            }
            catch (Exception) { }
            lock (seen) seen[key] = kind;
            return kind;
        }

        public static string Name(Build b)
        {
            switch (b)
            {
                case Build.ModsFolder: return App.L("Julia's Launcher 0.3.57 or later: the engine shows the cheats", "Julia's Launcher 0.3.57 ou mais recente: o motor mostra os cheats");
                case Build.BuiltIn: return App.L("this build already has F8 cheats inside: nothing to add", "esta build ja tem cheats F8 la dentro: nada a acrescentar");
                case Build.Other: return App.L("another VIctory build: the cheats go in when the game starts", "outra build VIctory: os cheats entram quando o jogo abre");
                default: return App.L("not read", "nao lido");
            }
        }

        static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                if (hay[i] != needle[0]) continue;
                int k = 1;
                while (k < needle.Length && hay[i + k] == needle[k]) k++;
                if (k == needle.Length) return i;
            }
            return -1;
        }
    }

    // Puts the DLL in a running game: LoadLibraryW on a thread of the game's (the same way the game loads any DLL).
    static class Inject
    {
        const uint Access = 0x0002 | 0x0400 | 0x0008 | 0x0010 | 0x0020; // create thread, query, VM operation/read/write
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr at, UIntPtr size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualFreeEx(IntPtr p, IntPtr at, UIntPtr size, uint type);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr p, IntPtr at, byte[] data, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateRemoteThread(IntPtr p, IntPtr attr, UIntPtr stack, IntPtr start, IntPtr arg, uint flags, out uint id);
        [DllImport("kernel32.dll", SetLastError = true)] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeThread(IntPtr h, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);

        // Whether the game already has the cheats (loaded by its engine, or put there before).
        public static bool Has(Process p)
        {
            try
            {
                p.Refresh();
                foreach (ProcessModule m in p.Modules)
                    if (string.Equals(m.ModuleName, App.DllName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // Null when it went in, else why not.
        public static string Into(Process p, string dll)
        {
            if (IntPtr.Size != 8) return "this program runs as 32-bit";
            var h = OpenProcess(Access, false, p.Id);
            if (h == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
            IntPtr mem = IntPtr.Zero;
            try
            {
                var path = Encoding.Unicode.GetBytes(dll + "\0");
                mem = VirtualAllocEx(h, IntPtr.Zero, (UIntPtr)(uint)path.Length, 0x3000, 0x04);
                if (mem == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                UIntPtr written;
                if (!WriteProcessMemory(h, mem, path, (UIntPtr)(uint)path.Length, out written)) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                // kernel32 is at the same place in every process of a session.
                var load = GetProcAddress(GetModuleHandle("kernel32.dll"), "LoadLibraryW");
                uint id;
                var t = CreateRemoteThread(h, IntPtr.Zero, UIntPtr.Zero, load, mem, 0, out id);
                if (t == IntPtr.Zero) return new Win32Exception(Marshal.GetLastWin32Error()).Message;
                WaitForSingleObject(t, 15000);
                uint code;
                GetExitCodeThread(t, out code);
                CloseHandle(t);
                return code == 0 ? "the game did not load the DLL" : null;
            }
            finally
            {
                if (mem != IntPtr.Zero) VirtualFreeEx(h, mem, UIntPtr.Zero, 0x8000);
                CloseHandle(h);
            }
        }
    }

    // A game seen running: for the log sent when it closes.
    class Session
    {
        public Process Proc;
        public int Pid;
        public string Exe;
        public Build Kind;
        public DateTime Start;
        public bool Injected, Tried, ModsTried;
        public string Note = "";
    }

    class MainForm : PsForm
    {
        readonly StepView engine = new StepView(), kind = new StepView(), install = new StepView(), update = new StepView(), game = new StepView();
        readonly PsButton go, pick, remove, discord, saves, mods;
        PsButton lang;
        readonly PsToggle logsBox;
        readonly PsLabel sub, logsText, logsNote;
        readonly LinkLabel discordLink, credit;
        readonly NotifyIcon tray;
        readonly Dictionary<int, Session> sessions = new Dictionary<int, Session>();
        string engineExe, launcherExe;
        bool quitting, trayTold;
        volatile bool watching;

        const int Left0 = 36, Inner = 608;   // the column everything lines up on
        const int PillLeft = Left0 - 3;      // a pill is drawn 3 px inside its control
        const int PillRight = Left0 + Inner + 3;

        public MainForm()
        {
            Text = "Julia's Trainer Mod Loader " + App.Version + " - by edupode";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Left0 * 2 + Inner, 736);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            // The name, as a console's home screen shows a game's.
            var title = new PsLabel("Julia's Trainer Mod Loader", Ps.Light(22f), Ps.Text) { Location = new Point(Left0 - 4, 20) };
            var by = new PsLabel("by edupode", Ps.Semi(11f), Ps.Muted);
            by.Location = new Point(title.Left + title.PreferredWidth + 4, title.Top + title.PreferredHeight - by.PreferredHeight - 8);
            sub = new PsLabel("", Ps.Ui(10f), Ps.Muted) { Location = new Point(Left0, 72) };
            Controls.Add(title);
            Controls.Add(by);
            Controls.Add(sub);

            // The language, top right (as in the save editor).
            PlaceLang();

            // The five steps, one card each.
            int y = 112;
            foreach (var s in new[] { engine, kind, install, update, game })
            {
                s.Location = new Point(Left0, y);
                s.Width = Inner;
                Controls.Add(s);
                y += 74;
            }
            y += 4;

            go = new PsButton("", true) { Location = new Point(PillLeft, y) };
            pick = new PsButton("", false) { Location = new Point(PillLeft, y) };
            remove = new PsButton("", false) { Location = new Point(PillLeft, y) };
            go.Click += (s, e) => StartGame();
            pick.Click += (s, e) => PickEngine();
            remove.Click += (s, e) => Uninstall();
            Controls.AddRange(new Control[] { go, pick, remove });
            y += 54;

            // The game logs: a switch on a card, the sentence beside it (clicking the sentence flips it too).
            var logsCard = new PsCard { Location = new Point(Left0, y), Size = new Size(Inner, 64) };
            logsBox = new PsToggle { On = App.Get("share_logs") != "0" };
            logsBox.Location = new Point(Inner - 22 - logsBox.Width, (logsCard.Height - logsBox.Height) / 2);
            logsBox.Changed += (s, e) => App.Set("share_logs", logsBox.On ? "1" : "0");
            logsText = new PsLabel("", Ps.Ui(10.5f), Ps.Text) { AutoSize = false, Location = new Point(22, 10), Size = new Size(logsBox.Left - 22 - 20, 24), Cursor = Cursors.Hand };
            logsNote = new PsLabel("", Ps.Ui(8.5f), Ps.Muted) { AutoSize = false, Location = new Point(23, 34), Size = new Size(logsBox.Left - 23 - 20, 20), Cursor = Cursors.Hand };
            logsText.Click += (s, e) => logsBox.On = !logsBox.On;
            logsNote.Click += (s, e) => logsBox.On = !logsBox.On;
            logsCard.Controls.Add(logsText);
            logsCard.Controls.Add(logsNote);
            logsCard.Controls.Add(logsBox);
            Controls.Add(logsCard);
            y += 80;

            discord = new PsButton("", false) { Location = new Point(PillLeft, y) };
            discord.Click += (s, e) => Open(App.Discord);
            discordLink = new LinkLabel
            {
                Text = "discord.gg/gtaport", Font = Ps.Ui(9.5f), LinkColor = Ps.BlueLight, ActiveLinkColor = Ps.Text, BackColor = Color.Transparent,
                LinkBehavior = LinkBehavior.HoverUnderline, AutoSize = true, Location = new Point(PillLeft, y + 10),
            };
            discordLink.LinkClicked += (s, e) => Open(App.Discord);
            saves = new PsButton("", false) { Location = new Point(PillLeft, y) };
            saves.Click += (s, e) =>
            {
                using (var f = new SaveEditorForm()) { f.StartPosition = FormStartPosition.CenterParent; f.ShowDialog(this); }
                Texts(); // the language may have been changed in there
            };
            mods = new PsButton("", false) { Location = new Point(PillLeft, y) };
            mods.Click += (s, e) =>
            {
                using (var f = new ModsForm(engineExe)) { f.StartPosition = FormStartPosition.CenterParent; f.ShowDialog(this); }
            };
            Controls.Add(discord);
            Controls.Add(discordLink);
            Controls.Add(saves);
            Controls.Add(mods);
            y += 58;

            // The credits: part of the program, on its main window, always.
            credit = new LinkLabel
            {
                Font = Ps.Ui(8.5f), ForeColor = Ps.Muted, LinkColor = Ps.BlueLight, ActiveLinkColor = Ps.Text, BackColor = Color.Transparent,
                LinkBehavior = LinkBehavior.HoverUnderline, AutoSize = false, Location = new Point(Left0, y), Size = new Size(Inner, 40), UseMnemonic = false,
            };
            credit.LinkClicked += (s, e) => Open(App.Page);
            Controls.Add(credit);

            tray = new NotifyIcon { Icon = Icon, Text = "Julia's Trainer Mod Loader by edupode", Visible = false };
            tray.DoubleClick += (s, e) => ShowAgain();

            Texts();
            ActiveControl = go; // the focus starts on the main action, as a console's menu does

            // Closing the window keeps the trainer watching for the game, in the tray.
            FormClosing += (s, e) =>
            {
                if (quitting || !watching || e.CloseReason != CloseReason.UserClosing) { tray.Visible = false; return; }
                e.Cancel = true;
                Hide();
                tray.Visible = true;
                if (!trayTold)
                {
                    trayTold = true;
                    tray.ShowBalloonTip(5000, "Julia's Trainer Mod Loader", App.L("Still here: the cheats go in when the game starts. Right-click to quit.", "Continuo aqui: os cheats entram quando o jogo abrir. Clique direito para sair."), ToolTipIcon.Info);
                }
            };

            Shown += (s, e) => { AskLogs(); new Thread(RunAll) { IsBackground = true }.Start(); };
        }

        // Every text of the window in the language picked, and what is placed by the width of its text.
        void Texts()
        {
            SuspendLayout();
            PlaceLang();
            sub.Text = App.L("Cheats for any VIctory build. Press F8 in the game.", "Cheats para qualquer build VIctory. Carrega F8 no jogo.");

            engine.Title = App.L("Find your game build", "Encontrar a tua build do jogo");
            kind.Title = App.L("See which build it is", "Ver que build e");
            install.Title = App.L("Install the cheats", "Instalar os cheats");
            update.Title = App.L("Look for a newer trainer", "Procurar um trainer mais novo");
            game.Title = App.L("Put the cheats in the game", "Meter os cheats no jogo");
            foreach (var s in new[] { engine, kind, install, update, game }) s.Invalidate();

            go.Text = App.L("Start the game", "Abrir o jogo");
            go.Width = go.Fit(200);
            pick.Text = App.L("Choose victory.exe...", "Escolher o victory.exe...");
            pick.Width = pick.Fit(200);
            pick.Left = go.Right + 6;
            remove.Text = App.L("Uninstall", "Desinstalar");
            remove.Width = remove.Fit(150);
            remove.Left = PillRight - remove.Width;

            // The sentence on two lines: what it does, and (why) in grey under it.
            var logs = App.L("Send a log of each game to edupode (to fix what breaks; your user name is taken out)", "Enviar uma log de cada jogo ao edupode (para arrumar o que falha; sem o teu nome de utilizador)");
            int cut = logs.IndexOf(" (", StringComparison.Ordinal);
            logsText.Text = cut > 0 ? logs.Substring(0, cut) : logs;
            logsNote.Text = cut > 0 ? logs.Substring(cut + 1) : "";

            discord.Text = App.L("Join the Discord", "Entra no Discord");
            discord.Width = discord.Fit(180);
            discordLink.Left = discord.Right + 10;
            saves.Text = App.L("Save editor", "Editor de saves");
            saves.Width = saves.Fit(180);
            saves.Left = PillRight - saves.Width;
            mods.Text = App.L("Mods", "Mods");
            mods.Width = mods.Fit(110);
            mods.Left = saves.Left - 6 - mods.Width;
            discordLink.Visible = discordLink.Left + discordLink.PreferredWidth < mods.Left - 8;

            credit.Text = App.L("Made by edupode. Using this work? Credit edupode and link the repository: ", "Feito por edupode. Vais usar este trabalho? Da os creditos ao edupode e poe o link do repositorio: ") + App.Credits;
            credit.Links.Clear();
            int at = credit.Text.IndexOf(App.Page, StringComparison.Ordinal);
            if (at >= 0) credit.Links.Add(at, App.Page.Length, App.Page);

            var menu = new ContextMenu();
            menu.MenuItems.Add(App.L("Open", "Abrir"), (s, e) => ShowAgain());
            menu.MenuItems.Add("Discord", (s, e) => Open(App.Discord));
            menu.MenuItems.Add(App.L("Quit", "Sair"), (s, e) => { quitting = true; Close(); });
            var old = tray.ContextMenu;
            tray.ContextMenu = menu;
            if (old != null) old.Dispose();
            ResumeLayout();
            Invalidate(true);
        }

        /// The language button, top right, with the language's name (made again when it changes).
        void PlaceLang()
        {
            if (lang != null) { Controls.Remove(lang); lang.Dispose(); }
            lang = App.LangButton(Language);
            lang.Location = new Point(PillRight - lang.Width, 24);
            Controls.Add(lang);
        }

        void Language(string code)
        {
            if (App.Lang == code) return;
            App.Lang = code;
            App.Set("lang", code);
            Texts();
        }

        void ShowAgain() { Show(); WindowState = FormWindowState.Normal; Activate(); tray.Visible = false; }

        void Ui(Action a) { try { BeginInvoke(a); } catch (Exception) { } }

        // A step's state; the detail is a text that does not change with the language (a path, an error from Windows) ...
        void Step(StepView v, int state, string detail)
        {
            Step(v, state, () => detail);
        }

        // ... or one made in the language of the moment.
        void Step(StepView v, int state, Func<string> detail)
        {
            Ui(() => { v.State = state; v.Detail = detail; v.Invalidate(); });
        }

        static Func<string> T(string en, string pt) { return () => App.L(en, pt); }

        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { } }

        // Once: the logs are on, what is sent and why; the player can turn them off.
        void AskLogs()
        {
            if (App.Get("share_logs_seen") == "1") return;
            App.Set("share_logs_seen", "1");
            var text = App.L(
                "When a game closes, Julia's Trainer Mod Loader sends edupode a log of that game.\r\n\r\n" +
                "It shows why the game slows down, breaks or closes, on PCs and builds we do not have.\r\n\r\n" +
                "Sent: the graphics card, processor, RAM, Windows, which build you played, how long it ran and how it ended, and the end of the game's and the trainer's logs. Your user name is taken out of every path. Never: your files, your saves, your IP address.\r\n\r\n" +
                "Keep the logs on? (You can change it any time in the trainer's window.)",
                "Quando um jogo fecha, o Julia's Trainer Mod Loader envia ao edupode uma log dessa sessão.\r\n\r\n" +
                "Ajuda a ver porque o jogo fica lento, falha ou fecha, em PCs e builds que não temos.\r\n\r\n" +
                "É enviado: a placa gráfica, o processador, a RAM, o Windows, que build jogaste, quanto tempo correu e como acabou, e o fim das logs do jogo e do trainer. O teu nome de utilizador é tirado de todos os caminhos. Nunca: os teus ficheiros, os teus saves, o teu IP.\r\n\r\n" +
                "Queres manter as logs ligadas? (Podes mudar quando quiseres na janela do trainer.)");
            var on = MessageBox.Show(this, text, App.L("Game logs", "Logs do jogo"), MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes;
            App.Set("share_logs", on ? "1" : "0");
            logsBox.On = on;
        }

        // Everything, in order, as soon as the window shows; then the watch for the game.
        void RunAll()
        {
            FindEngine();
            var b = ReadKind();
            Install(b);
            CheckUpdate();
            FindLauncher();
            if (!watching)
            {
                watching = true;
                new Thread(Watch) { IsBackground = true }.Start();
            }
        }

        void FindEngine()
        {
            Step(engine, 1, T("Looking...", "A procurar..."));
            var candidates = new List<string>();
            var saved = App.Get("engine");
            if (!string.IsNullOrEmpty(saved)) candidates.Add(saved);
            foreach (var p in VictoryProcesses())
            {
                try { candidates.Add(p.MainModule.FileName); } catch (Exception) { }
            }
            candidates.Add(Path.Combine(App.VictoryHome, "app", "victory.exe"));
            engineExe = candidates.FirstOrDefault(File.Exists);
            if (engineExe == null)
                Step(engine, 3, T("None picked: any build you start is found while this is open. Or choose victory.exe.", "Nenhuma escolhida: qualquer build que abras e encontrada enquanto isto esta aberto. Ou escolhe o victory.exe."));
            else
                Step(engine, 2, engineExe);
        }

        Build ReadKind()
        {
            if (engineExe == null) { Step(kind, 3, T("Read when the game starts.", "Lida quando o jogo abrir.")); return Build.Unknown; }
            Step(kind, 1, T("Reading the build...", "A ler a build..."));
            var b = Builds.Of(engineExe);
            Step(kind, b == Build.Unknown ? 3 : 2, () => Builds.Name(b));
            return b;
        }

        static byte[] Dll()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(App.DllName))
            {
                if (s == null) throw new IOException("the cheats DLL is missing from this program");
                var dll = new byte[s.Length];
                int at = 0;
                while (at < dll.Length) { int n = s.Read(dll, at, dll.Length - at); if (n <= 0) break; at += n; }
                return dll;
            }
        }

        // The DLL in a folder; false when it is in use (a game is running with it) and differs.
        static bool Put(string dir, byte[] dll)
        {
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, App.DllName);
            if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(dll)) return true;
            try { File.WriteAllBytes(target, dll); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        string InjectedDll { get { return Path.Combine(App.SharedMods, App.DllName); } }

        void Install(Build b)
        {
            Step(install, 1, T("Copying...", "A copiar..."));
            try
            {
                var dll = Dll();
                var places = new List<string>();
                // NV, NV-Next and Foxhound load it from here; for other builds it is put in the game from here.
                if (!Put(App.SharedMods, dll)) { Step(install, 3, T("Close the game first, then open this again.", "Fecha o jogo primeiro e abre isto outra vez.")); return; }
                places.Add(App.SharedMods);
                if (b == Build.ModsFolder)
                {
                    var mods = Path.Combine(Path.GetDirectoryName(engineExe), "mods");
                    if (!Put(mods, dll)) { Step(install, 3, T("Close the game first, then open this again.", "Fecha o jogo primeiro e abre isto outra vez.")); return; }
                    places.Add(mods);
                }
                App.Set("installed", string.Join(";", places.ToArray()));
                var where = string.Join(" + ", places.ToArray());
                Step(install, 2, () => (b == Build.BuiltIn ? App.L("Ready for other builds; this one has its own. ", "Pronto para outras builds; esta tem os seus. ") : App.L("Installed in ", "Instalado em ")) + where);
            }
            catch (Exception ex) { Step(install, 4, ex.Message); }
        }

        void CheckUpdate()
        {
            Step(update, 1, T("Asking GitHub...", "A perguntar ao GitHub..."));
            try
            {
                using (var w = new WebClient())
                {
                    w.Headers.Add("User-Agent", "XboxGameTrainer");
                    var json = w.DownloadString("https://api.github.com/repos/" + App.Repo + "/releases/latest");
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)");
                    if (m.Success && new Version(m.Groups[1].Value) > new Version(App.Version))
                    {
                        var newer = m.Groups[1].Value;
                        Step(update, 3, () => App.L("Version ", "Versao ") + newer + App.L(" is out: click to download.", " ja saiu: clica para descarregar."));
                        Ui(() => { update.Click += (s, e) => Open(App.Page + "/releases/latest"); update.Link = true; update.Cursor = Cursors.Hand; update.Invalidate(); });
                        return;
                    }
                }
                Step(update, 2, () => App.L("You have the latest (", "Tens a mais recente (") + App.Version + ").");
            }
            catch (Exception)
            {
                Step(update, 2, () => App.L("Could not ask GitHub; this one is ", "Nao deu para perguntar ao GitHub; esta e a ") + App.Version + ".");
            }
        }

        // Julia's Launcher: where it was last seen, or the usual places (to start it with the button).
        void FindLauncher()
        {
            var places = new List<string>();
            var saved = App.Get("launcher");
            if (!string.IsNullOrEmpty(saved)) places.Add(saved);
            foreach (var p in Process.GetProcesses())
            {
                try { if (p.ProcessName.StartsWith("Julia", StringComparison.OrdinalIgnoreCase)) places.Add(p.MainModule.FileName); } catch (Exception) { }
            }
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var dir in new[] { Path.Combine(user, "Desktop"), Path.Combine(user, "Downloads"), Path.Combine(user, "OneDrive", "Desktop"), Path.GetDirectoryName(Application.ExecutablePath) })
            {
                try { places.AddRange(Directory.GetFiles(dir, "Julia*Launcher*.exe", SearchOption.TopDirectoryOnly)); } catch (Exception) { }
            }
            launcherExe = places.FirstOrDefault(File.Exists);
            if (launcherExe != null) App.Set("launcher", launcherExe);
        }

        // The button: Julia's Launcher when the build is its own, else the build's victory.exe.
        void StartGame()
        {
            var b = Builds.Of(engineExe);
            string exe = (b == Build.ModsFolder || engineExe == null) && launcherExe != null ? launcherExe : engineExe;
            if (exe == null) { PickEngine(); return; }
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); }
            catch (Exception ex) { Step(game, 4, ex.Message); }
        }

        static IEnumerable<Process> VictoryProcesses()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                string name;
                try { name = p.ProcessName; } catch (Exception) { continue; }
                if (p.Id != me && name.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 && name.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0)
                    yield return p;
            }
        }

        // While open: every build that starts gets the cheats (unless it has them), and each game's log is sent when it closes.
        void Watch()
        {
            Step(game, 1, T("Waiting for the game: start your build as usual.", "A espera do jogo: abre a tua build como sempre."));
            while (watching)
            {
                try { Tick(); } catch (Exception) { }
                Thread.Sleep(400);
            }
        }

        void Tick()
        {
            foreach (var p in VictoryProcesses())
            {
                Session s;
                if (!sessions.TryGetValue(p.Id, out s))
                {
                    s = new Session { Proc = p, Pid = p.Id, Start = DateTime.Now };
                    try { s.Start = p.StartTime; } catch (Exception) { }
                    try { s.Exe = p.MainModule.FileName; } catch (Exception) { }
                    try { if (p.Handle == IntPtr.Zero) s.Note = "no handle"; } catch (Exception) { } // opened now, for its exit code
                    s.Kind = Builds.Of(s.Exe);
                    sessions[p.Id] = s;
                }
                // The catalog's mods that are on, for builds that load no mods folder (after the trainer's turn).
                if (s.Tried && !s.ModsTried && (s.Kind == Build.Other || s.Kind == Build.BuiltIn))
                {
                    s.ModsTried = true;
                    var put = Mods.InjectInto(p);
                    if (put != null) s.Note += "; " + put;
                }
                if (s.Tried || s.Kind == Build.BuiltIn || s.Kind == Build.ModsFolder) { s.Tried = true; continue; }
                // A moment for the process to set itself up (and for NV-like builds to load their mods folder).
                if ((DateTime.Now - s.Start).TotalSeconds < 2) continue;
                s.Tried = true;
                if (Inject.Has(p)) { s.Note = "loaded by the build"; Step(game, 2, T("In the game (its build loaded them): press F8.", "No jogo (a build carregou-os): carrega F8.")); continue; }
                var why = Inject.Into(p, InjectedDll);
                s.Injected = why == null;
                s.Note = why == null ? "put in by the launcher" : "not put in: " + why;
                Step(game, why == null ? 2 : 4, () => why == null
                    ? App.L("In the game: press F8 (it finds the game in a few seconds).", "No jogo: carrega F8 (encontra o jogo em poucos segundos).")
                    : App.L("Could not put the cheats in: ", "Nao deu para meter os cheats: ") + why);
            }
            foreach (var s in sessions.Values.ToList())
            {
                bool gone;
                try { gone = s.Proc.HasExited; } catch (Exception) { gone = true; }
                if (!gone) continue;
                sessions.Remove(s.Pid);
                int code = -1;
                try { code = s.Proc.ExitCode; } catch (Exception) { }
                Step(game, 1, T("Waiting for the game: start your build as usual.", "A espera do jogo: abre a tua build como sempre."));
                if (s.Kind != Build.ModsFolder && s.Kind != Build.BuiltIn && App.Get("share_logs") != "0" && (DateTime.Now - s.Start).TotalSeconds > 20)
                    SendLog(s, code);
            }
        }

        // --- The log of a game ---------------------------------------------------------------------------

        static string Scrub(string text)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var t = (text ?? "").Replace(home, "%USERPROFILE%");
            t = t.Replace(Environment.UserName + "\\", "<user>\\");
            return Regex.Replace(t, @"(?i)([\\/]Users[\\/])[^\\/\r\n""']+", "$1<user>");
        }

        static string Tail(string file, int bytes)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Length > bytes) f.Seek(-bytes, SeekOrigin.End);
                    return new StreamReader(f).ReadToEnd();
                }
            }
            catch (Exception) { return ""; }
        }

        static string Wmi(string query, string field)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                    foreach (ManagementObject o in s.Get())
                    {
                        var v = o[field];
                        if (v != null && v.ToString().Trim().Length > 0) return v.ToString().Trim();
                    }
            }
            catch (Exception) { }
            return "";
        }

        // The PC's ID, the same as Julia's Launcher's (VI-XXXX-XXXX, from parts that never leave the PC).
        static string PcId()
        {
            var parts = Wmi("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID") + "|" + Wmi("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber") + "|" + Wmi("SELECT ProcessorId FROM Win32_Processor", "ProcessorId");
            const string digits = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(parts + "|cold-project-vi"));
            ulong v = 0;
            for (int i = 0; i < 5; i++) v = v << 8 | hash[i];
            var sb = new StringBuilder("VI-");
            for (int i = 7; i >= 0; i--)
            {
                sb.Append(digits[(int)(v >> (i * 5) & 31)]);
                if (i == 4) sb.Append('-');
            }
            return sb.ToString();
        }

        // The game's logs written while it ran: the trainer's, the engine's (VICTORY_HOME\logs, beside the exe)
        // and crash notes; the newest few.
        static List<string> LogsOf(Session s)
        {
            var since = s.Start.AddSeconds(-30);
            var found = new List<string>();
            Action<string, string> look = (dir, pattern) =>
            {
                try
                {
                    if (!Directory.Exists(dir)) return;
                    found.AddRange(Directory.GetFiles(dir, pattern, SearchOption.TopDirectoryOnly).Where(f => File.GetLastWriteTime(f) >= since));
                }
                catch (Exception) { }
            };
            look(Path.Combine(App.Home, "logs"), "trainer-*-" + s.Pid + ".log");
            look(Path.Combine(App.VictoryHome, "logs"), "*.log");
            if (!string.IsNullOrEmpty(s.Exe))
            {
                var dir = Path.GetDirectoryName(s.Exe);
                look(dir, "*.log");
                look(Path.Combine(dir, "logs"), "*.log");
            }
            // Crash notes (crashes.log) a level or two under VICTORY_HOME.
            try
            {
                foreach (var d1 in Directory.GetDirectories(App.VictoryHome))
                {
                    look(d1, "crashes.log");
                    foreach (var d2 in Directory.GetDirectories(d1)) look(d2, "crashes.log");
                }
            }
            catch (Exception) { }
            return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(File.GetLastWriteTime).Take(5).ToList();
        }

        static string Summary(Session s, int code, List<string> logs)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Julia's Trainer Mod Loader game log");
            sb.AppendLine(App.Credits);
            sb.AppendLine("Kind: session (another build)");
            sb.AppendLine("Trainer: v" + App.Version + "   Cheats: " + s.Note);
            long size = 0;
            string sha = "";
            try
            {
                size = new FileInfo(s.Exe).Length;
                using (var f = File.OpenRead(s.Exe)) using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Substring(0, 16).ToLowerInvariant();
            }
            catch (Exception) { }
            sb.AppendLine("Build: " + (s.Exe ?? "?") + "   " + size + " bytes   sha256 " + sha + "   " + s.Kind);
            sb.AppendLine("GPU: " + Wmi("SELECT Name FROM Win32_VideoController", "Name") + " (driver " + Wmi("SELECT DriverVersion FROM Win32_VideoController", "DriverVersion") + ")");
            long ram = 0;
            long.TryParse(Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory"), out ram);
            sb.AppendLine("CPU: " + Wmi("SELECT Name FROM Win32_Processor", "Name") + "   RAM: " + Math.Round(ram / 1073741824.0) + " GB   Logical cores: " + Environment.ProcessorCount);
            sb.AppendLine("Windows: " + Wmi("SELECT Caption FROM Win32_OperatingSystem", "Caption") + " " + Wmi("SELECT BuildNumber FROM Win32_OperatingSystem", "BuildNumber"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Played: {0:0.0} min   Ended: {1}", (DateTime.Now - s.Start).TotalMinutes, code == 0 ? "normally (code 0)" : "code " + code + " (0x" + code.ToString("X8") + ")"));
            sb.AppendLine("Logs: " + string.Join(", ", logs.Select(Path.GetFileName).ToArray()));
            return Scrub(sb.ToString());
        }

        void SendLog(Session s, int code)
        {
            new Thread(() =>
            {
                try
                {
                    Thread.Sleep(3000); // the game's last lines
                    var logs = LogsOf(s);
                    var summary = Summary(s, code, logs);
                    foreach (var tail in new[] { 256 * 1024, 96 * 1024, 32 * 1024 })
                    {
                        byte[] data;
                        using (var mem = new MemoryStream())
                        {
                            using (var z = new ZipArchive(mem, ZipArchiveMode.Create, true))
                            {
                                Put(z, "summary.txt", Encoding.UTF8.GetBytes(summary));
                                int k = 0;
                                foreach (var l in logs) Put(z, (++k) + "-" + Path.GetFileName(l), Encoding.UTF8.GetBytes(Scrub(Tail(l, tail))));
                            }
                            data = mem.ToArray();
                        }
                        if (data.Length > 1000 * 1024) continue;
                        var req = (HttpWebRequest)WebRequest.Create(App.ReportEndpoint);
                        req.Method = "POST";
                        req.ContentType = "application/zip";
                        req.UserAgent = "Xbox-Game-Trainer";
                        req.Timeout = 60000;
                        req.Headers["X-VI-Id"] = PcId();
                        req.Headers["X-VI-Kind"] = "session";
                        req.ContentLength = data.Length;
                        using (var st = req.GetRequestStream()) st.Write(data, 0, data.Length);
                        using (var r = (HttpWebResponse)req.GetResponse()) { }
                        Step(game, 1, T("Game log sent to edupode. Thank you! Waiting for the game.", "Log do jogo enviada ao edupode. Obrigado! A espera do jogo."));
                        return;
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        static void Put(ZipArchive z, string name, byte[] bytes)
        {
            var e = z.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = e.Open()) s.Write(bytes, 0, bytes.Length);
        }

        void PickEngine()
        {
            using (var d = new OpenFileDialog { Filter = "victory*.exe|victory*.exe|*.exe|*.exe", Title = App.L("Choose your build's victory.exe", "Escolhe o victory.exe da tua build") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                App.Set("engine", d.FileName);
            }
            foreach (var s in new[] { engine, kind, install, update }) { s.State = 0; s.Detail = null; s.Invalidate(); }
            new Thread(RunAll) { IsBackground = true }.Start();
        }

        void Uninstall()
        {
            var places = (App.Get("installed") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            places.Add(App.SharedMods);
            string error = null;
            foreach (var dir in places.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { var f = Path.Combine(dir, App.DllName); if (File.Exists(f)) File.Delete(f); }
                catch (Exception ex) { error = ex.Message; }
            }
            App.Set("installed", "");
            Step(install, error == null ? 3 : 4, () => error ?? App.L("Uninstalled: F8 does nothing until you install it again (open this program).", "Desinstalado: o F8 nao faz nada ate voltares a instalar (abre este programa)."));
            watching = false;
            Step(game, 3, T("Not watching for the game.", "Ja nao espera pelo jogo."));
        }
    }
}
