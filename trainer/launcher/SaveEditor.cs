// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor: a window that lists the game's save slots on this PC and changes what is in them: each
// character's money (pocket and home stash), levels, skills, special meter and consumables, and the health, armour,
// time of day, relationship and map; and it takes the whole JSON of a save out to a file and back in, for anything
// else by hand. A copy of the slot goes to the backups folder before anything is written.
//
// Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage): the save format and where each value is
// are as Save Garage found them. This is a modified version, not Save Garage, and NotHGM does not make or support it.
//
// The game's save keys are not part of this program: the player downloads the file they are published in (with a
// click, checked against Save Garage's fingerprint) or loads a copy they have. Nothing of the game is in here.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace XboxGameTrainer
{
    /// A save slot on disk: the newest version folder of one SARC slot (it holds 0, the save, and 1, its header).
    sealed class SaveSlot
    {
        public string Dir, Name, Root;
        public DateTime When;
        public string Title;
        public override string ToString()
        {
            return Name + "   " + When.ToString("yyyy-MM-dd HH:mm") + "   " + (Title ?? "") + "   (" + Root + ")";
        }

        /// The folders saves may be in: the engine's own default, what VICTORY_DATA_DIR and Julia's Launcher point at,
        /// any folder the player chose, and one given on the command line.
        public static List<string> Roots()
        {
            var r = new List<string>();
            if (!string.IsNullOrEmpty(App.SaveDirArg)) r.Add(App.SaveDirArg);
            var env = Environment.GetEnvironmentVariable("VICTORY_DATA_DIR");
            if (!string.IsNullOrEmpty(env)) r.Add(env);
            r.Add(Path.Combine(App.VictoryHome, "data"));
            try
            {
                var ini = Path.Combine(App.VictoryHome, "launcher.ini");
                if (File.Exists(ini))
                    foreach (var line in File.ReadAllLines(ini))
                        if (line.StartsWith("data=") && line.Length > 5) r.Add(line.Substring(5));
            }
            catch (Exception) { }
            var mine = App.Get("save_dirs");
            if (!string.IsNullOrEmpty(mine)) r.AddRange(mine.Split('|').Where(s => s.Length > 0));
            return r.Where(Directory.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<SaveSlot> Find(IEnumerable<string> roots)
        {
            var found = new List<SaveSlot>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                IEnumerable<string> slots;
                try
                {
                    var l = Directory.EnumerateDirectories(root, "SARC*", SearchOption.AllDirectories).ToList();
                    if (Path.GetFileName(root).StartsWith("SARC", StringComparison.OrdinalIgnoreCase)) l.Add(root);
                    slots = l;
                }
                catch (Exception) { continue; }
                foreach (var slot in slots)
                {
                    try
                    {
                        // The newest version folder (v1, v2, ... v16) with both files in it.
                        var best = Directory.GetDirectories(slot, "v*")
                            .Select(d => new { d, n = Num(Path.GetFileName(d).Substring(1)) })
                            .Where(x => x.n >= 0 && File.Exists(Path.Combine(x.d, "0")) && File.Exists(Path.Combine(x.d, "1")))
                            .OrderByDescending(x => x.n).FirstOrDefault();
                        if (best == null || !seen.Add(Path.GetFullPath(best.d))) continue;
                        var s = new SaveSlot { Dir = best.d, Root = root, Name = Path.GetFileName(slot).Split('~')[0] };
                        s.When = File.GetLastWriteTime(Path.Combine(best.d, "0"));
                        try
                        {
                            var head = new byte[0x170];
                            using (var f = File.OpenRead(Path.Combine(best.d, "0"))) f.Read(head, 0, head.Length);
                            s.Title = SaveCodec.Title(head);
                            var t = SaveCodec.Time(head);
                            if (t.Year > 2000) s.When = t.ToLocalTime();
                        }
                        catch (Exception) { }
                        found.Add(s);
                    }
                    catch (Exception) { }
                }
            }
            return found.OrderByDescending(s => s.When).ToList();
        }

        static int Num(string s) { int n; return int.TryParse(s, out n) ? n : -1; }
    }

    sealed class SaveEditorForm : PsForm
    {
        static string KeyFile { get { return Path.Combine(App.Home, "save-keys.txt"); } }
        static string Backups { get { return Path.Combine(App.Home, "save-backups"); } }
        public const string SaveGarage = "Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)";
        const string SaveGarageSupport = "https://savegarage.dev/support";

        SaveKeys keys;
        SaveSlot slot;
        byte[] raw, jsav;
        List<MoneyLine> money = new List<MoneyLine>();
        MoreState more = new MoreState();
        // The other parts of the save; null where that part could not be read (why in `unread`).
        GrowthState growth;
        WeaponsState weapons;
        ItemsState items;
        VehiclesState cars;
        ProgressState progress;
        WorldProgressState world;
        readonly Dictionary<string, string> unread = new Dictionary<string, string>();

        // The controls of the open save, by what they change.
        readonly List<PsNumber> moneyFields = new List<PsNumber>();
        // The toggles and numbers of the newer pages, by the key their value is kept under in `asked`.
        readonly Dictionary<string, PsToggle> toggles = new Dictionary<string, PsToggle>();
        readonly Dictionary<string, PsNumber> numbers = new Dictionary<string, PsNumber>();
        readonly PsNumber[][] levelFields = { new PsNumber[3], new PsNumber[3] };
        readonly PsToggle[] skills = new PsToggle[2], special = new PsToggle[2], consumables = new PsToggle[2];
        PsNumber health, hour, minute, rel;
        PsToggle armour, map;
        ComboBox startPlace;
        TextBox startAt;

        PsLabel keyState, status;
        PsList slots;
        PsTabs tabs;
        PsCard page;
        PsButton getKeys, loadKeys, write, export, import, everything, newSave;
        // What the Everything window asks for, written after the tabs' options.
        readonly List<TreeEdit> treeEdits = new List<TreeEdit>();
        readonly string startDir;

        public SaveEditorForm() : this(null) { }

        public SaveEditorForm(string dir)
        {
            startDir = dir;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1120, 804);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Build();
            Shown += (s, e) => { LoadKeys(); ListSlots(startDir); };
        }

        void Build()
        {
            SuspendLayout();
            Controls.Clear();
            Text = App.L("Save editor", "Editor de saves") + " - Julia's Trainer Mod Loader " + App.Version + " - by edupode";

            Controls.Add(new PsLabel(App.L("Save editor", "Editor de saves"), Ps.Light(26f), Ps.Text) { Location = new Point(36, 22) });
            Controls.Add(new PsLabel(App.L("Close the game first. A copy of the save is kept before every change.", "Fecha o jogo primeiro. Antes de cada mudança fica uma cópia do save."), Ps.Ui(10f), Ps.Muted) { Location = new Point(40, 72) });

            // The language, top right.
            var lang = App.LangButton(Language);
            lang.Location = new Point(ClientSize.Width - 32 - lang.Width, 26);
            Controls.Add(lang);

            // The keys (a line when ready, a card with two buttons when not).
            keyState = new PsLabel("", Ps.Ui(9.5f), Ps.Muted) { AutoSize = false, Location = new Point(40, 100), Size = new Size(1040, 22) };
            getKeys = new PsButton(App.L("Download the key file", "Descarregar o ficheiro das chaves"), true) { Location = new Point(40, 124) };
            getKeys.Width = getKeys.Fit(240);
            loadKeys = new PsButton(App.L("Load a key file...", "Carregar um ficheiro de chaves..."), false) { Location = new Point(48 + getKeys.Width, 124) };
            loadKeys.Width = loadKeys.Fit(200);
            getKeys.Click += (s, e) => DownloadKeys();
            loadKeys.Click += (s, e) => PickKeys();
            Controls.AddRange(new Control[] { keyState, getKeys, loadKeys });

            // The saves, on the left.
            Controls.Add(new PsLabel(App.L("Saves", "Saves"), Ps.Semi(13f), Ps.Text) { Location = new Point(38, 172) });
            slots = new PsList { Location = new Point(40, 206), Size = new Size(340, 420) };
            slots.Line1 = o => { var s = (SaveSlot)o; return s.Name + "   " + (s.Title ?? ""); };
            slots.Line2 = o => { var s = (SaveSlot)o; return s.When.ToString("yyyy-MM-dd  HH:mm") + "   " + s.Root; };
            slots.SelectedIndexChanged += (s, e) => Open(slots.SelectedItem as SaveSlot);
            var again = new PsButton(App.L("Look again", "Procurar outra vez"), false) { Location = new Point(36, 636) };
            again.Width = again.Fit(150);
            var folder = new PsButton(App.L("Another folder...", "Outra pasta..."), false) { Location = new Point(44 + again.Width, 636) };
            folder.Width = folder.Fit(150);
            again.Click += (s, e) => ListSlots(slot != null ? slot.Dir : null);
            folder.Click += (s, e) => PickFolder();
            Controls.AddRange(new Control[] { slots, again, folder });

            // What is in the chosen save, on the right, by tab.
            tabs = new PsTabs { Location = new Point(410, 166), Width = 690, Font = Ps.Ui(11f) };
            tabs.Items = new[] { App.L("Money", "Dinheiro"), "Lucia", "Jason", App.L("Weapons", "Armas"), App.L("Wardrobe", "Roupa"),
                                 App.L("Cars", "Carros"), App.L("Progress", "Progresso"), App.L("World", "Mundo") };
            tabs.Picked += (s, e) => ShowPage();
            page = new PsCard { Location = new Point(410, 214), Size = new Size(670, 412) };
            Controls.Add(tabs); Controls.Add(page);

            write = new PsButton(App.L("Save the changes", "Gravar as mudanças"), true) { Location = new Point(406, 636) };
            write.Width = write.Fit(200);
            export = new PsButton(App.L("Export JSON...", "Exportar JSON..."), false) { Location = new Point(414 + write.Width, 636) };
            export.Width = export.Fit(140);
            import = new PsButton(App.L("Import JSON...", "Importar JSON..."), false) { Location = new Point(export.Right + 8, 636) };
            import.Width = import.Fit(140);
            var copies = new PsButton(App.L("Backups", "Cópias"), false) { Location = new Point(import.Right + 8, 636) };
            copies.Width = copies.Fit(110);
            write.Click += (s, e) => WriteAll();
            export.Click += (s, e) => ExportJson();
            import.Click += (s, e) => ImportJson();
            copies.Click += (s, e) => { Directory.CreateDirectory(Backups); Launch(Backups); };
            Controls.AddRange(new Control[] { write, export, import, copies });

            // Every value of the save, and a new slot made from this one.
            everything = new PsButton(App.L("Everything (every value)...", "Tudo (todos os valores)..."), false) { Location = new Point(406, 682) };
            everything.Width = everything.Fit(220);
            newSave = new PsButton(App.L("New save from this one...", "Novo save a partir deste..."), false) { Location = new Point(everything.Right + 8, 682) };
            newSave.Width = newSave.Fit(220);
            everything.Click += (s, e) => Everything();
            newSave.Click += (s, e) => NewSave();
            Controls.AddRange(new Control[] { everything, newSave });

            status = new PsLabel("", Ps.Ui(9f), Ps.Muted) { AutoSize = false, Location = new Point(40, 732), Size = new Size(1040, 20) };
            Controls.Add(status);

            // The credits: the trainer's, and Save Garage's line as its licence asks, unchanged and with its link.
            var modified = App.L(" (a modified version, not the official Save Garage). Support it: ", " (uma versão modificada, não o Save Garage oficial). Apoia-o: ");
            var credit = new LinkLabel
            {
                Text = SaveGarage + modified + SaveGarageSupport + "   ·   " + App.Credits,
                Font = Ps.Ui(8f), LinkColor = Ps.BlueLight, ActiveLinkColor = Ps.Text, ForeColor = Ps.Faint, BackColor = Color.Transparent,
                AutoSize = false, Location = new Point(40, 760), Size = new Size(1050, 36), UseMnemonic = false,
            };
            credit.Links.Clear();
            foreach (var url in new[] { "https://github.com/NotHGM/save-garage", SaveGarageSupport, App.Page })
            {
                int at = credit.Text.IndexOf(url, StringComparison.Ordinal);
                if (at >= 0) credit.Links.Add(at, url.Length, url);
            }
            credit.LinkClicked += (s, e) => Launch((string)e.Link.LinkData);
            Controls.Add(credit);
            ResumeLayout();
        }

        void Language(string code)
        {
            if (App.Lang == code) return;
            App.Lang = code;
            App.Set("lang", code);
            var dir = slot != null ? slot.Dir : startDir;
            int tab = tabs != null ? tabs.Selected : 0;
            Build();
            ShowKeys();
            ListSlots(dir);
            tabs.Selected = tab;
        }

        static void Launch(string what) { try { System.Diagnostics.Process.Start(what); } catch (Exception) { } }

        void Say(string text, bool bad) { status.Text = text; status.ForeColor = bad ? Ps.Bad : Ps.Muted; }

        // ---- keys ----

        void LoadKeys()
        {
            try { if (File.Exists(KeyFile)) keys = SaveKeys.Parse(File.ReadAllText(KeyFile)); } catch (Exception) { }
            ShowKeys();
        }

        void ShowKeys()
        {
            keyState.ForeColor = keys != null ? Ps.Good : Ps.Warn;
            keyState.Text = keys != null
                ? App.L("Save keys ready.", "Chaves dos saves prontas.")
                : App.L("The save keys are not part of this program. Download the file they are published in (alfizari's GTA-6-Save-decrypt on GitHub, checked before use) or load one you have.",
                        "As chaves dos saves não vêm com este programa. Descarrega o ficheiro onde estão publicadas (o GTA-6-Save-decrypt do alfizari no GitHub, verificado antes de usar) ou carrega um que tenhas.");
            getKeys.Visible = loadKeys.Visible = keys == null;
            if (slot != null && jsav == null && keys != null) Open(slot);
        }

        void UseKeys(string text, string from)
        {
            var k = SaveKeys.Parse(text);
            if (k == null)
            {
                MessageBox.Show(this, App.L("That file does not have the game's save keys in it.", "Esse ficheiro não tem as chaves dos saves do jogo.") + "\r\n" + from, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            keys = k;
            try { Directory.CreateDirectory(App.Home); File.WriteAllText(KeyFile, k.ToText()); } catch (Exception) { }
            ShowKeys();
        }

        void DownloadKeys()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                string text;
                using (var w = new WebClient())
                {
                    w.Headers[HttpRequestHeader.UserAgent] = "XboxGameTrainer/" + App.Version;
                    text = w.DownloadString(SaveKeys.SourceUrl);
                }
                // Only read as text: four lines of values are taken out of it, nothing in it runs.
                UseKeys(text, SaveKeys.SourceUrl);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, App.L("Could not download it: ", "Não deu para descarregar: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }

        void PickKeys()
        {
            using (var d = new OpenFileDialog { Title = App.L("A file with the save keys", "Um ficheiro com as chaves dos saves"), Filter = "gta6_save_tool.py, save-keys.txt|*.py;*.txt|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { UseKeys(File.ReadAllText(d.FileName), d.FileName); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        // ---- slots ----

        /// The slots found; the one in (or under) `pick` chosen, if any.
        void ListSlots(string pick)
        {
            slots.Items.Clear();
            var roots = SaveSlot.Roots();
            foreach (var s in SaveSlot.Find(roots)) slots.Items.Add(s);
            raw = jsav = null; slot = null;
            Say(slots.Items.Count == 0
                ? App.L("No saves found in: ", "Nenhum save em: ") + (roots.Count == 0 ? App.L("(no game folders yet)", "(ainda sem pastas do jogo)") : string.Join("; ", roots))
                : slots.Items.Count + App.L(" saves. Pick one.", " saves. Escolhe um."), slots.Items.Count == 0);
            ShowPage();
            if (!string.IsNullOrEmpty(pick))
            {
                var full = Path.GetFullPath(pick).TrimEnd('\\');
                for (int i = 0; i < slots.Items.Count; i++)
                {
                    var s = (SaveSlot)slots.Items[i];
                    var d = Path.GetFullPath(s.Dir);
                    if (d.StartsWith(full, StringComparison.OrdinalIgnoreCase) || full.StartsWith(Path.GetDirectoryName(d), StringComparison.OrdinalIgnoreCase)) { slots.SelectedIndex = i; break; }
                }
            }
        }

        void PickFolder()
        {
            using (var d = new FolderBrowserDialog { Description = App.L("The game's data folder (the one with the saves in it)", "A pasta de dados do jogo (a que tem os saves)") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var mine = (App.Get("save_dirs") ?? "").Split('|').Where(s => s.Length > 0).ToList();
                if (!mine.Contains(d.SelectedPath, StringComparer.OrdinalIgnoreCase)) mine.Add(d.SelectedPath);
                App.Set("save_dirs", string.Join("|", mine));
                ListSlots(d.SelectedPath);
            }
        }

        void Open(SaveSlot s)
        {
            Drop(); asked.Clear(); treeEdits.Clear();
            slot = s; raw = jsav = null; money = new List<MoneyLine>(); more = new MoreState();
            growth = null; weapons = null; items = null; cars = null; progress = null; world = null; unread.Clear();
            if (s == null) { ShowPage(); return; }
            try
            {
                raw = File.ReadAllBytes(Path.Combine(s.Dir, "0"));
                if (keys == null) { Say(App.L("Get the save keys first (above).", "Primeiro as chaves dos saves (em cima)."), true); ShowPage(); return; }
                jsav = SaveCodec.Decode(raw, keys);
                ReadAll();
                Say(s.Dir, false);
            }
            catch (Exception ex) { jsav = null; Say(App.L("Could not read this save: ", "Não deu para ler este save: ") + ex.Message, true); }
            ShowPage();
        }

        /// Every part of the open save read again. Money and the basic options must read; a part that does not is left
        /// out (its page says why) and the rest still work.
        void ReadAll()
        {
            money = SaveMoney.Read(jsav);
            more = SaveMore.Read(jsav);
            unread.Clear();
            growth = Part("growth", () => SaveGrowth.Read(jsav));
            weapons = Part("weapons", () => SaveWeapons.Read(jsav));
            items = Part("items", () => SaveItems.Read(jsav));
            cars = Part("cars", () => SaveVehicles.Read(jsav));
            progress = Part("progress", () => SaveProgress.Read(jsav));
            world = Part("world", () => SaveWorldProgress.Read(jsav));
        }

        T Part<T>(string name, Func<T> read) where T : class
        {
            try { return read(); }
            catch (Exception ex) { unread[name] = ex.Message; return null; }
        }

        // ---- the page of the chosen tab ----

        int rowY;

        /// A line of the page: what it is (and a muted note under it), and its control on the right.
        void Row(string what, string note, Control c)
        {
            page.Controls.Add(new PsLabel(what, Ps.Ui(11f), Ps.Text) { Location = new Point(24, rowY + (note == null ? 9 : 2)) });
            if (note != null) page.Controls.Add(new PsLabel(note, Ps.Ui(8.5f), Ps.Muted) { AutoSize = false, Location = new Point(25, rowY + 25), Size = new Size(430, 18) });
            if (c != null)
            {
                c.Location = new Point(page.Width - 24 - c.Width, rowY + (c is PsToggle ? 8 : 6));
                page.Controls.Add(c);
            }
            rowY += 48;
        }

        void Note(string text, Color color)
        {
            page.Controls.Add(new PsLabel(text, Ps.Ui(9f), color) { AutoSize = false, Location = new Point(24, rowY + 4), Size = new Size(page.Width - 48, 40) });
            rowY += 44;
        }

        /// The page's controls let go of (their values not kept).
        void Drop()
        {
            moneyFields.Clear();
            levelFields[0] = new PsNumber[3]; levelFields[1] = new PsNumber[3];
            skills[0] = skills[1] = special[0] = special[1] = consumables[0] = consumables[1] = null;
            health = hour = minute = rel = null; armour = map = null;
            startPlace = null; startAt = null;
            toggles.Clear(); numbers.Clear();
        }

        /// What the user asked for on another visit of a tab, or what the save holds.
        T Was<T>(string k, T save) { var v = Asked(k); return v is T ? (T)v : save; }

        void ShowPage()
        {
            Keep();
            page.SuspendLayout();
            page.Controls.Clear();
            Drop();
            bool open = jsav != null;
            write.Enabled = export.Enabled = import.Enabled = everything.Enabled = newSave.Enabled = open;
            rowY = 18;
            if (!open)
            {
                Note(App.L("Pick a save on the left.", "Escolhe um save à esquerda."), Ps.Muted);
                page.ResumeLayout();
                return;
            }
            int t = tabs.Selected;
            if (t == 0) MoneyPage();
            else if (t == 1 || t == 2) CharacterPage(t - 1);
            else if (t == 3) WeaponsPage();
            else if (t == 4) WardrobePage();
            else if (t == 5) CarsPage();
            else if (t == 6) ProgressPage();
            else WorldPage();
            page.ResumeLayout();
        }

        // ---- the newer pages' building blocks ----

        /// A toggle kept under `key` (on again if it was turned on before the tab changed).
        PsToggle Toggle(string key, bool can)
        {
            var t = new PsToggle { Enabled = can, On = can && Was(key, false) };
            toggles[key] = t;
            return t;
        }

        /// A number kept under `key`, from what the save holds.
        PsNumber Number(string key, int min, int max, int save, bool can)
        {
            var n = new PsNumber(min, max, can ? Was(key, save) : Math.Max(min, save)) { Width = 64, Enabled = can, Tag = save };
            numbers[key] = n;
            return n;
        }

        /// "Lucia" and "Jason" over the two columns of the pair rows below.
        void Columns()
        {
            page.Controls.Add(new PsLabel("Lucia", Ps.Semi(9.5f), Ps.Muted) { Location = new Point(page.Width - 24 - 52 - 120 + 6, rowY) });
            page.Controls.Add(new PsLabel("Jason", Ps.Semi(9.5f), Ps.Muted) { Location = new Point(page.Width - 24 - 52 + 4, rowY) });
            rowY += 26;
        }

        /// A line with one toggle per character: Lucia's in the left column, Jason's in the right.
        void Pair(string what, string note, string key, Func<int, bool> can)
        {
            Row(what, note, null);
            rowY -= 48;
            for (int c = 0; c < 2; c++)
            {
                var t = Toggle(key + c, can(c));
                t.Location = new Point(page.Width - 24 - t.Width - (c == 0 ? 120 : 0), rowY + 8);
                page.Controls.Add(t);
            }
            rowY += 48;
        }

        int halfAt;  // 0: the next Half goes on the left, 1: on the right

        /// Half a line: what it is, a note, its toggle; two of them make a line.
        void Half(string what, string note, string key, bool can)
        {
            int x = halfAt == 0 ? 24 : page.Width / 2 + 12, w = page.Width / 2 - 36;
            page.Controls.Add(new PsLabel(what, Ps.Ui(10.5f), Ps.Text) { AutoSize = false, Location = new Point(x, rowY + 2), Size = new Size(w - 60, 22) });
            if (note != null) page.Controls.Add(new PsLabel(note, Ps.Ui(8f), Ps.Muted) { AutoSize = false, Location = new Point(x + 1, rowY + 25), Size = new Size(w - 60, 18) });
            var t = Toggle(key, can);
            t.Location = new Point(x + w - t.Width, rowY + 8);
            page.Controls.Add(t);
            if (halfAt == 1) rowY += 48;
            halfAt ^= 1;
        }

        /// Why a part of the save can't be changed here, when it could not be read.
        bool Unread(string part)
        {
            string why;
            if (!unread.TryGetValue(part, out why)) return false;
            Note(App.L("This part of the save could not be read, so it can't be changed here: ", "Esta parte do save não deu para ler, por isso não se muda aqui: ") + why, Ps.Warn);
            return true;
        }

        static string Of(int have, int all) { return have < 0 || all < 0 ? "?" : have + "/" + all; }

        static string Both(Func<int, string> each) { return "Lucia " + each(0) + "  ·  Jason " + each(1); }

        // ---- weapons, wardrobe, cars, progress ----

        void WeaponsPage()
        {
            if (Unread("weapons")) return;
            var w = weapons;
            Columns();
            Pair(App.L("Fill the ammo", "Encher a munição"), App.L("every ammo they carry, to a full load", "toda a munição que levam, até à carga cheia"),
                 "w.fill", c => w.Ammo[c].Any(a => a.Full > 0 && a.Qty >= 0 && a.Qty < a.Full));
            Pair(App.L("Add the ammo types they lack", "Juntar os tipos de munição que faltam"),
                 Both(c => w.Ammo[c].Count(a => a.CanAdd).ToString()) + App.L(" missing", " em falta"),
                 "w.ammo", c => w.Ammo[c].Any(a => a.CanAdd));
            Pair(App.L("Add every gun", "Juntar todas as armas"),
                 Both(c => w.Problem[c] != null ? "-" : w.Guns[c].Count(g => g.Group == "verified" && g.State == "can_add").ToString()) + App.L(" to add (checked recipes)", " por juntar (receitas verificadas)"),
                 "w.guns", c => w.Problem[c] == null && w.Guns[c].Any(g => g.Group == "verified" && g.State == "can_add"));
            Pair(App.L("Every finish", "Todos os acabamentos"), App.L("the finishes seen in game saves, under the guns they have", "os acabamentos vistos em saves do jogo, nas armas que têm"),
                 "w.fin", c => w.Problem[c] == null && w.Finishes[c] > 0);
            Pair(App.L("Every extra part", "Todas as peças extra"), App.L("scopes, grips, magazines... under each gun", "miras, punhos, carregadores... em cada arma"),
                 "w.parts", c => w.Problem[c] == null && w.Parts[c] > 0);
            Row(App.L("Owned variants made usable", "Variantes que já tens tornadas usáveis"),
                w.UnlockProblem != null ? w.UnlockProblem : w.VariantsLocked <= 0 ? App.L("none locked in this save", "nenhuma bloqueada neste save") : w.VariantsLocked + App.L(" locked", " bloqueadas"),
                Toggle("w.variants", w.UnlockProblem == null && w.VariantsLocked > 0));
            Note(App.L("Guns come with their compendium entries, as the game gives them. Inventory now: ", "As armas vêm com as entradas do compêndio, como o jogo as dá. Inventário agora: ")
                 + Both(c => w.Items[c] < 0 ? "?" : w.Items[c].ToString()) + App.L(" entries.", " entradas."), Ps.Muted);
        }

        void WardrobePage()
        {
            if (Unread("items")) return;
            var s = items;
            Columns();
            Pair(App.L("Every piece of clothing", "Toda a roupa"),
                 Both(c => Of(s.WardrobeOwned[c], s.WardrobeTotal[c])) + App.L(" now", " agora"),
                 "i.clothes", c => s.Problem[c] == null && s.WardrobeOwned[c] >= 0 && s.WardrobeOwned[c] < s.WardrobeTotal[c]);
            Pair(App.L("The saved outfits", "As roupas guardadas"),
                 Both(c => s.Outfits[c].Count(o => o.State == "has") + "/" + s.Outfits[c].Count) + App.L(", into empty outfit slots", ", nos espaços de roupa vazios"),
                 "i.outfits", c => s.OutfitsProblem[c] == null && s.Outfits[c].Any(o => o.State == "add"));
            Note(App.L("Clothing: only pieces the game itself has written in a save are added. The outfits are experimental (Save Garage marks them so); a copy of the save is kept before every change.",
                       "Roupa: só se juntam peças que o próprio jogo já gravou num save. As roupas guardadas são experimentais (o Save Garage marca-as assim); antes de cada mudança fica uma cópia do save."), Ps.Warn);
        }

        void CarsPage()
        {
            if (Unread("cars")) return;
            var v = cars;
            if (v.Problem != null) { Note(v.Problem, Ps.Warn); return; }
            var list = v.Cars.Select(c => c.Label + (c.PropertyLabel != null ? " (" + c.PropertyLabel + ")" : "")).ToList();
            Note(v.Cars.Count + App.L(" vehicles: ", " veículos: ") + (list.Count == 0 ? "-" : string.Join(", ", list.Take(8)) + (list.Count > 8 ? ", ..." : "")), Ps.Muted);
            int give = v.Properties.Count(p => p.CanGive);
            Row(App.L("Every garage", "Todas as garagens"),
                give == 0 ? App.L("the save owns them all", "o save já as tem todas") : give + App.L(" not owned yet; their spots then take cars", " ainda por ter; os lugares passam a levar carros"),
                Toggle("v.give", give > 0));
            int up = v.Cars.Count(c => c.UpgradeEdit && c.CanAdd.Count > 0);
            Row(App.L("Turbo, transmission and nitrous", "Turbo, caixa e nitro"),
                up == 0 ? App.L("no parked car can take one", "nenhum carro estacionado pode levar") : up + App.L(" parked cars can take them", " carros estacionados podem levar"),
                Toggle("v.upgrade", up > 0));
            Note(App.L("Free garage spots: ", "Lugares livres nas garagens: ") + Math.Max(0, v.FreeSpots) + App.L(". Cars only upgrade where they are parked in a garage.", ". Os carros só melhoram estacionados numa garagem."), Ps.Muted);
        }

        void ProgressPage()
        {
            var p = progress; var w = world;
            if (p == null && w == null) { Unread("progress"); Unread("world"); return; }
            double overall = p != null ? p.Overall : w.Overall;
            var pick = new PsButton(App.L("Missions and choices...", "Miss\u00f5es e sele\u00e7\u00e3o..."), false) { Enabled = p != null };
            pick.Location = new Point(page.Width - 24 - pick.Width, rowY - 5);
            pick.Click += (sender, args) => ProgressChoices(p);
            page.Controls.Add(pick);
            var pct = overall < 0 ? "?" : overall.ToString("0.#", CultureInfo.CurrentCulture) + " %";
            var summary = new PsLabel(App.L("Progress  ", "Progresso  ") + pct, Ps.Semi(10f), Ps.Text) { Location = new Point(24, rowY + 4) };
            page.Controls.Add(summary);
            Action count = () =>
            {
                if (p == null) return;
                int n = Choices(p).Count(x => On(x.Key) || toggles[x.Key.StartsWith("challenge.") ? "p.challenges" : "p.cheats"].On);
                summary.Text = App.L("Progress  ", "Progresso  ") + pct + "     " + n + App.L(" choices", " selecionados");
            };
            rowY += 44;
            halfAt = 0;
            bool hp = p != null, hw = w != null;
            Half(App.L("Challenges", "Desafios"), hp ? Of(p.ChallengesDone, 80) : "-", "p.challenges", hp && p.Challenges.Any(c => c.Done < c.Of));
            Half(App.L("Profile awards", "Prémios do perfil"), hp ? Of(p.AwardsDone, p.AwardsOf) : "-", "p.awards", hp && p.AwardsDone >= 0 && p.AwardsDone < p.AwardsOf);
            Half(App.L("Stunts", "Acrobacias"), hp ? string.Join(" · ", p.Stunts.Select(s => s.Done + "/" + s.Count)) : "-", "p.stunts", hp && p.Stunts.Any(s => s.Done < s.Count));
            Half(App.L("Meditation spots", "Locais de meditação"), hp ? Of(p.MeditationDone, p.MeditationSpots) : "-", "p.meditation", hp && p.MeditationDone >= 0 && p.MeditationDone < p.MeditationSpots);
            Half(App.L("Activities (checked ones)", "Atividades (as verificadas)"), App.L("video games, shooting ranges", "jogos de vídeo, carreiras de tiro"), "p.activities", hp && Activities(p).Any());
            Half(App.L("The 62 cheats", "Os 62 cheats"), hp ? Of(p.CheatsUnlocked, 62) + App.L(" unlocked", " desbloqueados") : "-", "p.cheats", hp && p.CheatsUnlocked >= 0 && p.CheatsUnlocked < 62);
            Half(App.L("Cheats before the story ends", "Cheats antes do fim da história"), App.L("the story's own marker", "o marcador da própria história"), "p.early", hp && p.CheatsStoryFlag == 0);
            toggles["p.challenges"].Changed += (sender, args) => count();
            toggles["p.cheats"].Changed += (sender, args) => count();
            pick.Click += (sender, args) => count();
            count();
            Half(App.L("Collectibles", "Colecionáveis"), hw ? string.Join(" · ", Collectibles(w).Select(c => c.Found + "/" + c.Total)) : "-", "g.collect", hw && Collectibles(w).Any(c => c.Found < c.Total));
            Half(App.L("Map places", "Locais do mapa"), hw ? Of(w.Places.Count(x => x.State == "complete"), w.Places.Count) : "-", "g.places", hw && w.Places.Any(x => x.State != "complete"));
            Half(App.L("Robberies", "Assaltos"), hw ? Of(w.RobberyFullyHit, w.RobberyLocations) : "-", "g.robberies", hw && w.RobberyLocations > 0 && w.RobberyFullyHit < w.RobberyLocations);
            Half(App.L("Basketball hoops", "Cestos de basquetebol"), hw ? (w.HoopsLine < 0 ? "?" : w.HoopsLine + "/90") : "-", "g.hoops", hw && w.HoopsFound >= 0 && w.HoopsLine < 90);
            Half(App.L("Gym memberships", "Ginásios"), hw ? Of(w.Gyms.Count(g => g.Owned), w.Gyms.Count) : "-", "g.gyms", hw && w.Gyms.Any(g => !g.Owned && g.Confirmed));
            Half(App.L("Animals (compendium)", "Animais (compêndio)"), hw ? Of(w.AnimalsDiscovered, w.AnimalsTotal) : "-", "g.animals", hw && w.AnimalsTotal > 0 && w.AnimalsDiscovered < w.AnimalsTotal);
            Half(App.L("Weapons (compendium)", "Armas (compêndio)"), hw ? Of(w.WeaponsDiscovered, w.WeaponsTotal) : "-", "g.weapons", hw && w.WeaponsTotal > 0 && w.WeaponsDiscovered < w.WeaponsTotal);
        }

        // A mission medal alone does not advance scripts, contacts or checkpoints.
        // Mission IDs never enter ProgressEdit. Only writable, unfinished entries
        // read from the open slot are passed to the existing checked writers.
        static IEnumerable<KeyValuePair<string, string>> Choices(ProgressState p)
        {
            foreach (var category in p.Challenges)
                foreach (var c in category.Challenges.Where(c => !c.Done))
                    yield return new KeyValuePair<string, string>("challenge." + c.Id, category.Label + "  " + c.N + "   " + (c.Title ?? c.Id));
            foreach (var c in p.Cheats.Where(c => !c.Unlocked))
                yield return new KeyValuePair<string, string>("cheat." + c.Id, c.Name ?? c.Id);
        }

        static void AddChoices(ProgressState p, ProgressEdit edit, Func<string, bool> selected)
        {
            foreach (var option in Choices(p).Where(x => selected(x.Key)))
            {
                if (option.Key.StartsWith("challenge.")) edit.Challenges.Add(option.Key.Substring(10));
                else if (!edit.CheatsAll && option.Key.StartsWith("cheat.")) edit.Cheats.Add(option.Key.Substring(6));
            }
        }

        void ProgressChoices(ProgressState p)
        {
            if (p == null) return;
            using (var f = new PsForm { FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                    StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(740, 542), Text = App.L("Progress", "Progresso") })
            {
                var group = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Ps.Ui(11f), Location = new Point(22, 20), Width = 330 };
                group.Items.AddRange(new object[] { App.L("Missions (read only)", "Miss\u00f5es (s\u00f3 leitura)"),
                    App.L("Unfinished challenges", "Desafios por concluir"), App.L("Locked cheats", "Cheats bloqueados") });
                var filter = new TextBox { Font = Ps.Ui(11f), Location = new Point(454, 20), Width = 264 };
                f.Controls.Add(new PsLabel(App.L("Find", "Procurar"), Ps.Ui(10f), Ps.Text) { Location = new Point(372, 23) });
                var list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                    Location = new Point(22, 64), Size = new Size(696, 338), Font = Ps.Ui(10f), BackColor = Ps.Card, ForeColor = Ps.Text };
                list.Columns.Add(App.L("Name", "Nome"), 404);
                list.Columns.Add(App.L("Status", "Estado"), 168);
                list.Columns.Add("ID", 96);
                var hint = new PsLabel("", Ps.Ui(9.5f), Ps.Muted) { AutoSize = false, Location = new Point(22, 412), Size = new Size(696, 58) };
                var ok = new PsButton(App.L("Keep choices", "Manter sele\u00e7\u00e3o"), true) { Location = new Point(20, 478) };
                var cancel = new PsButton(App.L("Cancel", "Cancelar"), false) { Location = new Point(ok.Right + 10, 478) };
                var options = Choices(p).ToList();
                var selected = new HashSet<string>(options.Where(x => On(x.Key) ||
                    toggles[x.Key.StartsWith("challenge.") ? "p.challenges" : "p.cheats"].On).Select(x => x.Key));
                bool loading = false;
                Action describe = () => hint.Text = group.SelectedIndex == 0
                    ? App.L("Mission records are read only. A medal cannot safely advance the story.", "Os registos de miss\u00e3o s\u00e3o s\u00f3 de leitura. Uma medalha n\u00e3o permite avan\u00e7ar a hist\u00f3ria em seguran\u00e7a.")
                    : selected.Count + App.L(" selected across both lists. Keep your choices, then write the save to apply them.", " selecionados nas duas listas. Mant\u00e9m a sele\u00e7\u00e3o e depois grava o save para aplicar.");
                Action refresh = () =>
                {
                    loading = true;
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.CheckBoxes = group.SelectedIndex != 0;
                    string query = filter.Text.Trim();
                    Action<string, string, string, string> add = (name, state, id, key) =>
                    {
                        if ((name + " " + state + " " + id).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) return;
                        var item = new ListViewItem(new[] { name, state, id }) { Tag = key };
                        list.Items.Add(item);
                        if (key != null) item.Checked = selected.Contains(key);
                    };
                    if (group.SelectedIndex == 0)
                    {
                        foreach (var m in p.Missions.Concat(p.SideMissions).GroupBy(m => m.Id).Select(g => g.First()))
                        {
                            var state = m.State == "passed" ? App.L("Passed", "Conclu\u00edda") :
                                m.State == "not passed" || m.State == "not done" ? App.L("Pending", "Pendente") : m.State;
                            add(m.Title ?? m.Mission ?? m.Id, state, m.Id, null);
                        }
                    }
                    else
                    {
                        bool tasks = group.SelectedIndex == 1;
                        foreach (var x in options.Where(x => x.Key.StartsWith(tasks ? "challenge." : "cheat.")))
                            add(x.Value, tasks ? App.L("Complete", "Concluir") : App.L("Unlock", "Desbloquear"), x.Key.Split('.')[1], x.Key);
                    }
                    list.EndUpdate();
                    loading = false;
                    describe();
                };
                list.ItemChecked += (s, e) =>
                {
                    var key = e.Item.Tag as string;
                    if (loading || key == null) return;
                    if (e.Item.Checked) selected.Add(key); else selected.Remove(key);
                    describe();
                };
                group.SelectedIndexChanged += (s, e) => { filter.Clear(); refresh(); };
                filter.TextChanged += (s, e) => refresh();
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                cancel.Click += (s, e) => f.Close();
                f.Controls.AddRange(new Control[] { group, filter, list, hint, ok, cancel });
                group.SelectedIndex = 0;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                // Convert a bulk selection to individual entries if a row was deselected.
                foreach (var k in new[] { "p.challenges", "p.cheats" })
                {
                    string prefix = k == "p.challenges" ? "challenge." : "cheat.";
                    bool all = toggles[k].On && options.Where(x => x.Key.StartsWith(prefix)).All(x => selected.Contains(x.Key));
                    toggles[k].On = all;
                    foreach (var option in options.Where(x => x.Key.StartsWith(prefix))) asked[option.Key] = !all && selected.Contains(option.Key);
                }
            }
        }

        /// The activity lines a full set is offered for, as checked on game-written saves.
        static IEnumerable<int> Activities(ProgressState p)
        {
            for (int i = 0; i < SaveProgress.ActivityKeys.Length; i++)
            {
                var a = p.Activities.FirstOrDefault(x => x.Key == SaveProgress.ActivityKeys[i]);
                if (a != null && a.FullOffered && a.Confidence == "verified" && a.Percent < 100) yield return i;
            }
        }

        /// The collectible kinds the editor writes (the experimental sets left out).
        static List<WorldProgressCount> Collectibles(WorldProgressState w)
        {
            return w.Collectibles.Where(c => SaveWorldProgress.CollectibleKeys.Contains(c.Key) && !SaveWorldProgress.CollectibleExperimental.Contains(c.Key) && c.Total > 0).ToList();
        }

        void MoneyPage()
        {
            foreach (var m in money)
            {
                var f = new PsNumber(0, 50000000, Was("money" + m.Inventory + m.Kind, m.Value)) { ThousandsSeparator = true, Width = 190, Tag = m, Enabled = m.Rows > 0 };
                moneyFields.Add(f);
                Row(SaveMoney.Who[m.Inventory] + " · " + (m.Kind == "pocket" ? App.L("cash in the pocket", "dinheiro no bolso") : App.L("stash at home", "guardado em casa")),
                    m.Rows == 0 ? App.L("none in this save yet: get some cash in the game first", "ainda não há neste save: apanha dinheiro no jogo primeiro") : null, f);
            }
            if (money.Count == 0) Note(App.L("No money found in this save. Export the JSON to change it by hand.", "Nenhum dinheiro neste save. Exporta o JSON para mudar à mão."), Ps.Muted);
            Note(App.L("Up to $50,000,000 a box. Over $20,000 a character: start the game with the trainer on, or the game cuts it back when the save loads.",
                       "Até $50.000.000 por caixa. Mais de $20.000 por personagem: abre o jogo com o trainer ligado, senão o jogo corta-o ao carregar o save."), Ps.Warn);
        }

        void CharacterPage(int c)
        {
            var lv = more.Levels[c];
            // The three levels on one line: strength, cardio, focus.
            Row(App.L("Levels", "Níveis"), lv == null ? App.L("not where the editor expects them in this save", "não estão onde o editor espera neste save")
                : App.L("strength 1-5, cardio 1-4, focus 1-4", "força 1-5, cardio 1-4, foco 1-4"), null);
            for (int a = 2; a >= 0; a--)
            {
                int top = SaveMore.LevelMax[a] + 1;
                var mine = Asked("levels" + c) as int[];
                var f = new PsNumber(1, top, mine != null ? mine[a] + 1 : lv != null ? lv[a] + 1 : 1) { Width = 64, Enabled = lv != null };
                f.Location = new Point(page.Width - 24 - 64 - (2 - a) * 72, rowY - 48 + 6);
                page.Controls.Add(f);
                f.BringToFront();   // over the row's note
                levelFields[c][a] = f;
            }

            // The capacity bars (their length): health, stamina, melee stamina, focus, 0 to 100.
            var g = growth;
            bool canGrow = g != null && g.Problem == null;
            Row(App.L("Bars: health, stamina, melee, focus", "Barras: vida, fôlego, luta, foco"),
                g == null ? App.L("not readable in this save", "não deu para ler neste save") : g.Problem ?? App.L("their length, 0 to 100", "o comprimento, 0 a 100"), null);
            for (int k = 3; k >= 0; k--)
            {
                int now = g != null ? g.Value[c][k] : -1;
                var n = Number("cap" + c + k, 0, SaveGrowth.Max, Math.Max(0, now), canGrow && now >= 0);
                n.Location = new Point(page.Width - 24 - 64 - (3 - k) * 72, rowY - 48 + 6);
                page.Controls.Add(n);
                n.BringToFront();
            }

            skills[c] = new PsToggle { Enabled = more.Skills[c] >= 0 && more.Skills[c] < 99, On = Was("skills" + c, false) };
            Row(App.L("Skills to 99", "Skills a 99"), more.Skills[c] < 0 ? App.L("not found in this save", "não encontradas neste save")
                : App.L("lowest now: ", "a mais baixa agora: ") + more.Skills[c], skills[c]);
            special[c] = new PsToggle { Enabled = more.Special[c] >= 0 && more.Special[c] < 100, On = Was("special" + c, false) };
            Row(App.L("Special meter to 100", "Medidor especial a 100"), more.Special[c] < 0 ? App.L("not found in this save", "não encontrado neste save")
                : App.L("now: ", "agora: ") + more.Special[c], special[c]);
            var carried = more.Carried[c];
            consumables[c] = new PsToggle { Enabled = carried.Any(x => x.Qty < x.Most), On = Was("consumables" + c, false) };
            Row(App.L("Fill the consumables", "Encher os consumíveis"),
                carried.Count == 0 ? App.L("carries none: buy one in the game, then it can be filled", "não leva nenhum: compra um no jogo e depois dá para encher")
                : string.Join(" · ", carried.Select(x => x.Name + " " + x.Qty + "/" + x.Most)), consumables[c]);
        }

        void WorldPage()
        {
            health = new PsNumber(1, (decimal)SaveMore.HealthMax, (decimal)Was("health", more.Health > 0 ? Math.Round(more.Health) : 100.0)) { Width = 110, Enabled = more.Health > 0 };
            Row(App.L("Health", "Vida"), App.L("the character the save was made as, up to 250", "a personagem com que o save foi feito, até 250"), health);

            armour = new PsToggle { Enabled = more.ArmourMax > more.Armour, On = Was("armour", false) };
            Row(App.L("Fill the armour", "Encher o colete"), more.ArmourMax <= 0 ? App.L("no vest with armour in this save", "nenhum colete com armadura neste save")
                : App.L("now ", "agora ") + Math.Round(more.Armour) + " / " + Math.Round(more.ArmourMax), armour);

            var tm = Asked("time") as int[];
            hour = new PsNumber(0, 23, tm != null ? tm[0] : Math.Max(0, more.Hour)) { Width = 70, Enabled = more.Hour >= 0 };
            minute = new PsNumber(0, 59, tm != null ? tm[1] : more.Minute) { Width = 70, Enabled = more.Hour >= 0 };
            Row(App.L("Time of day", "Hora do dia"), App.L("hour and minute; the date stays", "hora e minuto; a data fica"), minute);
            hour.Location = new Point(minute.Left - 10 - hour.Width, minute.Top);
            page.Controls.Add(hour);

            rel = new PsNumber(Math.Max(0, more.RelLow), Math.Max(more.RelLow, more.RelCap), Was("rel", Math.Max(0, more.Rel))) { Width = 110, Enabled = more.Rel >= 0 && !more.RelLocked };
            Row(App.L("Lucia and Jason's relationship", "Relação da Lucia e do Jason"),
                more.Rel < 0 ? App.L("not found in this save", "não encontrada neste save")
                : more.RelLocked ? App.L("the story has locked it in this save", "a história bloqueou-a neste save")
                : App.L("from ", "de ") + more.RelLow + App.L(" to ", " a ") + more.RelCap + App.L(" at this point of the story", " neste ponto da história"), rel);

            map = new PsToggle { Enabled = more.MapHave >= 0 && more.MapMissing > 0, On = Was("map", false) };
            Row(App.L("Reveal the whole map", "Revelar o mapa todo"), more.MapHave < 0 ? App.L("not found in this save", "não encontrado neste save")
                : more.MapHave + " / " + SaveMore.MapTotal + App.L(" regions", " regiões"), map);

            // Where the save loads the player: a place (the F8 places included) or typed coordinates.
            var places = StartPlaces();
            startPlace = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, BackColor = Ps.Field, ForeColor = Ps.Text, FlatStyle = FlatStyle.Flat, Font = Ps.Ui(10f), Enabled = more.Start != null };
            startPlace.Items.Add(App.L("As in the save", "Como está no save"));
            foreach (var p in places) startPlace.Items.Add(p.Key);
            startAt = new TextBox { Width = 190, BackColor = Ps.Field, ForeColor = Ps.Text, BorderStyle = BorderStyle.FixedSingle, Font = Ps.Ui(10.5f), Enabled = more.Start != null };
            string here = more.Start != null ? XYZ(more.Start) : "";
            startAt.Text = Was("starttext", here);
            startPlace.SelectedIndex = 0;
            for (int i = 0; i < places.Count; i++) if (XYZ(places[i].Value) == startAt.Text) startPlace.SelectedIndex = i + 1;
            startPlace.SelectedIndexChanged += (s, e) =>
            {
                int i = startPlace.SelectedIndex;
                startAt.Text = i <= 0 ? here : XYZ(places[i - 1].Value);
            };
            Row(App.L("Where you start (experimental)", "Onde começas (experimental)"), more.Start == null ? App.L("not found in this save", "não encontrado neste save")
                : App.L("a place, or x y z typed below; load the save to check it", "um sítio, ou x y z escritos em baixo; carrega o save para confirmar"), startPlace);
            Row("x  y  z", App.L("metres on the map, as F8 shows them", "metros no mapa, como o F8 os mostra"), startAt);
        }

        /// The places a save may start at: the trainer's built-in ones, then the player's own F8 places (teleports.txt).
        static List<KeyValuePair<string, double[]>> StartPlaces()
        {
            var o = new List<KeyValuePair<string, double[]>>
            {
                new KeyValuePair<string, double[]>(App.L("Home: mailbox", "Casa: caixa do correio"), new[] { -2325.37, -5550.42, 2.94 }),
                new KeyValuePair<string, double[]>(App.L("Home: safe", "Casa: cofre"), new[] { -2352.34, -5533.29, 7.00 }),
                new KeyValuePair<string, double[]>(App.L("Product stash", "Esconderijo do produto"), new[] { -1841.14, -2886.64, 4.97 }),
            };
            try
            {
                var f = Path.Combine(App.Home, "teleports.txt");
                if (File.Exists(f))
                    foreach (var line0 in File.ReadAllLines(f))
                    {
                        var line = line0.Split('#')[0].Trim();
                        int bar = line.IndexOf('|');
                        double[] at;
                        if (bar <= 0 || !ParseXYZ(line.Substring(bar + 1), out at)) continue;
                        o.Add(new KeyValuePair<string, double[]>(line.Substring(0, bar).Trim(), at));
                        if (o.Count >= 200) break;
                    }
            }
            catch (Exception) { }
            return o;
        }

        static string XYZ(double[] v) { return string.Join("  ", v.Select(x => x.ToString("0.00", CultureInfo.InvariantCulture))); }

        /// Three numbers (spaces or commas between them, a dot for decimals) on the map, or false.
        static bool ParseXYZ(string s, out double[] at)
        {
            at = null;
            var parts = (s ?? "").Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3) return false;
            var v = new double[3];
            for (int i = 0; i < 3; i++) if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return false;
            if (!SaveMore.StartAllowed(v[0], v[1], v[2])) return false;
            at = v;
            return true;
        }

        // ---- writing ----

        bool GameRunning()
        {
            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                string n;
                try { n = p.ProcessName; } catch (Exception) { continue; }
                if (n.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0) return true;
            }
            return false;
        }

        /// A copy of the slot's version folder (0, 1, manifest) in the backups folder; its path.
        string Backup()
        {
            var to = Path.Combine(Backups, slot.Name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(slot.Dir)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            File.WriteAllText(Path.Combine(to, "from.txt"), slot.Dir);
            return to;
        }

        /// The new save in the slot, its header made again; a copy of the old one first.
        bool Put(byte[] newJsav, string what, List<string> log = null)
        {
            if (GameRunning() && MessageBox.Show(this, App.L("The game is open. It may write over this save. Write anyway?", "O jogo está aberto. Pode gravar por cima deste save. Gravar mesmo assim?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            try
            {
                var enc = SaveCodec.Encode(newJsav, raw, keys);
                // Read back before anything is written: the new file must decode to what was meant.
                if (!SaveCodec.Decode(enc, keys).SequenceEqual(newJsav)) throw new SaveException(App.L("the new save did not read back the same", "o save novo não voltou a ler igual"));
                var hdr = SaveCodec.SaveGameHeader(enc);
                var copy = Backup();
                var a = Path.Combine(slot.Dir, "0"); var b = Path.Combine(slot.Dir, "1");
                File.WriteAllBytes(a + ".new", enc);
                File.WriteAllBytes(b + ".new", hdr);
                File.Copy(a + ".new", a, true); File.Delete(a + ".new");
                File.Copy(b + ".new", b, true); File.Delete(b + ".new");
                if (log != null && log.Count > 0) File.WriteAllLines(Path.Combine(copy, "changes.txt"), log);
                raw = enc; jsav = newJsav; ReadAll();
                Drop(); asked.Clear(); treeEdits.Clear();
                ShowPage();
                Say(what + "  " + App.L("Copy of the old save: ", "Cópia do save antigo: ") + copy, false);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, App.L("Nothing was written: ", "Nada foi gravado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        // What the page's controls ask for, kept across tabs until the save is written.
        readonly Dictionary<string, object> asked = new Dictionary<string, object>();

        void Keep()
        {
            foreach (var f in moneyFields) { var m = (MoneyLine)f.Tag; asked["money" + m.Inventory + m.Kind] = (long)f.Value; }
            for (int c = 0; c < 2; c++)
            {
                if (levelFields[c][0] != null && levelFields[c][0].Enabled) asked["levels" + c] = levelFields[c].Select(x => (int)x.Value - 1).ToArray();
                if (skills[c] != null) asked["skills" + c] = skills[c].On;
                if (special[c] != null) asked["special" + c] = special[c].On;
                if (consumables[c] != null) asked["consumables" + c] = consumables[c].On;
            }
            if (health != null && health.Enabled) asked["health"] = (double)health.Value;
            if (armour != null) asked["armour"] = armour.On;
            if (hour != null && hour.Enabled) asked["time"] = new[] { (int)hour.Value, (int)minute.Value };
            if (rel != null && rel.Enabled) asked["rel"] = (int)rel.Value;
            if (map != null) asked["map"] = map.On;
            if (startAt != null && startAt.Enabled) asked["starttext"] = startAt.Text.Trim();
            foreach (var kv in toggles) if (kv.Value.Enabled) asked[kv.Key] = kv.Value.On;
            foreach (var kv in numbers) if (kv.Value.Enabled) asked[kv.Key] = (int)kv.Value.Value;
        }

        bool On(string k) { var v = Asked(k); return v is bool && (bool)v; }

        /// What the newer pages ask for, written after the money and the basic options; each part reads the save as the
        /// part before left it.
        byte[] ApplyParts(byte[] j, List<string> log)
        {
            if (growth != null && growth.Problem == null)
            {
                var e = new GrowthEdit();
                for (int c = 0; c < 2; c++)
                    for (int k = 0; k < 4; k++)
                    {
                        var v = Asked("cap" + c + k);
                        if (v is int && growth.Value[c][k] >= 0 && (int)v != growth.Value[c][k]) e.Value[c][k] = (int)v;
                    }
                if (e.Any) j = SaveGrowth.Apply(j, e, log);
            }
            if (weapons != null)
            {
                var e = new WeaponsEdit();
                for (int c = 0; c < 2; c++)
                {
                    e.AmmoFill[c] = On("w.fill" + c);
                    if (On("w.ammo" + c)) e.AmmoAdd[c] = new[] { "all" };
                    if (On("w.guns" + c)) e.Guns[c] = new[] { "all" };
                    e.Finishes[c] = On("w.fin" + c);
                    e.Parts[c] = On("w.parts" + c);
                }
                e.FixVariants = On("w.variants");
                if (e.Any) j = SaveWeapons.Apply(j, e, log);
            }
            if (items != null)
            {
                var e = new ItemsEdit { GameOnly = true };
                for (int c = 0; c < 2; c++)
                {
                    if (On("i.clothes" + c)) e.Categories[c] = new[] { "all" };
                    if (On("i.outfits" + c)) e.Outfits[c] = new[] { "all" };
                }
                if (e.Any) j = SaveItems.Apply(j, e, log);
            }
            if (cars != null && cars.Problem == null)
            {
                var e = new VehiclesEdit();
                if (On("v.give")) e.Give.AddRange(cars.Properties.Where(p => p.CanGive).Select(p => p.Id));
                if (On("v.upgrade"))
                    foreach (var c in cars.Cars.Where(c => c.UpgradeEdit && c.CanAdd.Count > 0)) e.Upgrades.Add(new VehiclesUpgrade { Key = c.Key, Add = c.CanAdd.ToList() });
                if (e.Any) j = SaveVehicles.Apply(j, e, log);
            }
            if (progress != null)
            {
                var p = progress;
                var e = new ProgressEdit();
                if (On("p.challenges")) for (int i = 0; i < e.ChallengeCategories.Length && i < p.Challenges.Count; i++) e.ChallengeCategories[i] = p.Challenges[i].Done < p.Challenges[i].Of;
                e.Awards = On("p.awards");
                if (On("p.stunts")) for (int i = 0; i < e.Stunts.Length && i < p.Stunts.Count; i++) e.Stunts[i] = p.Stunts[i].Done < p.Stunts[i].Count;
                e.Meditation = On("p.meditation");
                if (On("p.activities")) foreach (var i in Activities(p)) e.Activity[i] = 2;
                e.CheatsAll = On("p.cheats");
                AddChoices(p, e, On);
                e.CheatsStoryFlag = On("p.early");
                if (e.Any) j = SaveProgress.Apply(j, e, log);
            }
            if (world != null)
            {
                var w = world;
                var e = new WorldProgressEdit();
                if (On("g.collect")) e.Collectibles.AddRange(Collectibles(w).Where(c => c.Found < c.Total).Select(c => c.Key));
                e.DiscoverPlaces = On("g.places");
                e.Robberies = On("g.robberies");
                e.Hoops = On("g.hoops");
                e.Gyms = On("g.gyms");
                e.CompendiumAnimals = On("g.animals");
                e.CompendiumWeapons = On("g.weapons");
                if (e.Any) j = SaveWorldProgress.Apply(j, e, log);
            }
            return j;
        }

        object Asked(string k) { object v; return asked.TryGetValue(k, out v) ? v : null; }

        void WriteAll()
        {
            if (jsav == null) return;
            Keep();
            var log = new List<string>();
            byte[] j;
            try { j = Changes(jsav, log); }
            catch (Exception ex) { MessageBox.Show(this, App.L("Nothing was written: ", "Nada foi gravado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (log.Count == 0 || j.SequenceEqual(jsav)) { Say(App.L("Nothing changed.", "Nada mudou."), false); return; }
            // A long list (guns, cheats, garages) goes to changes.txt beside the copy of the old save; the first lines here.
            var shown = string.Join("; ", log.Take(3)) + (log.Count > 3 ? App.L("; and ", "; e mais ") + (log.Count - 3) + App.L(" more (changes.txt)", " (changes.txt)") : "");
            Put(j, App.L("Saved: ", "Gravado: ") + shown + ".", log);
        }

        /// The tree's edits after the tabs' options; a value both changed keeps the tree's, and the log says so.
        byte[] ApplyTree(byte[] before, byte[] j, List<string> log)
        {
            if (treeEdits.Count == 0) return j;
            if (!ReferenceEquals(before, j))
            {
                var a = SaveTree.Parse(SaveMoney.ExportJson(before));
                var b = SaveTree.Parse(SaveMoney.ExportJson(j));
                foreach (var e in treeEdits.Where(x => x.Op == "set"))
                {
                    TNode na = SaveTree.Find(a, e.Path), nb = SaveTree.Find(b, e.Path);
                    if (na != null && nb != null && a.Raw(na) != b.Raw(nb))
                        log.Add(App.L("also changed by a tab, the Everything value kept: ", "também mudado por uma aba, fica o valor do Tudo: ") + SaveTree.Pretty(e.Path));
                }
            }
            return SaveTree.Apply(j, treeEdits, log);
        }

        /// Everything asked for (money, the basic options, the newer tabs, then the Everything window) made on `j0`.
        byte[] Changes(byte[] j0, List<string> log)
        {
            var j = j0;
            {
                foreach (var m in money)
                {
                    var v = Asked("money" + m.Inventory + m.Kind);
                    if (v == null || m.Rows == 0 || (long)v == m.Value) continue;
                    j = SaveMoney.Set(j, m.Inventory, m.Kind, (long)v, log);
                }
                var e = new MoreEdit();
                for (int c = 0; c < 2; c++)
                {
                    var lv = Asked("levels" + c) as int[];
                    if (lv != null && more.Levels[c] != null && !lv.SequenceEqual(more.Levels[c])) e.Levels[c] = lv;
                    e.Skills[c] = Asked("skills" + c) is bool && (bool)Asked("skills" + c);
                    e.Special[c] = Asked("special" + c) is bool && (bool)Asked("special" + c);
                    e.Consumables[c] = Asked("consumables" + c) is bool && (bool)Asked("consumables" + c);
                }
                if (Asked("health") is double && Math.Abs((double)Asked("health") - Math.Round(more.Health)) > 0.5) e.Health = (double)Asked("health");
                e.Armour = Asked("armour") is bool && (bool)Asked("armour");
                var tm = Asked("time") as int[];
                if (tm != null && (tm[0] != more.Hour || tm[1] != more.Minute)) { e.Hour = tm[0]; e.Minute = tm[1]; }
                if (Asked("rel") is int && (int)Asked("rel") != more.Rel) e.Rel = (int)Asked("rel");
                e.Map = Asked("map") is bool && (bool)Asked("map");
                var stx = Asked("starttext") as string;
                if (stx != null && more.Start != null && stx != XYZ(more.Start))
                {
                    double[] at;
                    if (!ParseXYZ(stx, out at)) throw new SaveException(App.L("Where you start: three numbers, x y z, within the map.", "Onde começas: três números, x y z, dentro do mapa."));
                    if (Enumerable.Range(0, 3).Any(i => Math.Abs(at[i] - more.Start[i]) > 0.005)) e.Start = at;
                }
                if (e.Any) j = SaveMore.Apply(j, e, log);
                j = ApplyParts(j, log);
            }
            return ApplyTree(j0, j, log);
        }

        // ---- everything, and a new save ----

        void Everything()
        {
            if (jsav == null) return;
            Keep();
            using (var f = new SaveTreeForm(jsav, keys, treeEdits, slot.Name)) f.ShowDialog(this);
            Say(treeEdits.Count == 0 ? App.L("No change waiting from Everything.", "Nenhuma mudança do Tudo à espera.")
                : treeEdits.Count + App.L(" change(s) from Everything wait for \"Save the changes\".", " mudança(s) do Tudo à espera de \"Gravar as mudanças\"."), false);
        }

        /// Every option of the tabs at its most, where this save lets it (as the pages offer them); the experimental
        /// ones (saved outfits, the story's cheat marker) left out.
        void AskMost()
        {
            foreach (var m in money) if (m.Rows > 0) asked["money" + m.Inventory + m.Kind] = 50000000L;
            for (int c = 0; c < 2; c++)
            {
                if (more.Levels[c] != null) asked["levels" + c] = SaveMore.LevelMax.ToArray();
                asked["skills" + c] = more.Skills[c] >= 0 && more.Skills[c] < 99;
                asked["special" + c] = more.Special[c] >= 0 && more.Special[c] < 100;
                asked["consumables" + c] = more.Carried[c].Any(x => x.Qty < x.Most);
                if (growth != null && growth.Problem == null)
                    for (int k = 0; k < 4; k++) if (growth.Value[c][k] >= 0) asked["cap" + c + k] = SaveGrowth.Max;
            }
            if (more.Health > 0) asked["health"] = (double)SaveMore.HealthMax;
            asked["armour"] = more.ArmourMax > more.Armour;
            asked["map"] = more.MapHave >= 0 && more.MapMissing > 0;
            var w = weapons;
            if (w != null)
                for (int c = 0; c < 2; c++)
                {
                    asked["w.fill" + c] = w.Ammo[c].Any(a => a.Full > 0 && a.Qty >= 0 && a.Qty < a.Full);
                    asked["w.ammo" + c] = w.Ammo[c].Any(a => a.CanAdd);
                    asked["w.guns" + c] = w.Problem[c] == null && w.Guns[c].Any(g => g.Group == "verified" && g.State == "can_add");
                    asked["w.fin" + c] = w.Problem[c] == null && w.Finishes[c] > 0;
                    asked["w.parts" + c] = w.Problem[c] == null && w.Parts[c] > 0;
                }
            if (w != null) asked["w.variants"] = w.UnlockProblem == null && w.VariantsLocked > 0;
            var s = items;
            if (s != null)
                for (int c = 0; c < 2; c++) asked["i.clothes" + c] = s.Problem[c] == null && s.WardrobeOwned[c] >= 0 && s.WardrobeOwned[c] < s.WardrobeTotal[c];
            var v = cars;
            if (v != null && v.Problem == null)
            {
                asked["v.give"] = v.Properties.Any(p => p.CanGive);
                asked["v.upgrade"] = v.Cars.Any(c => c.UpgradeEdit && c.CanAdd.Count > 0);
            }
            var p2 = progress;
            if (p2 != null)
            {
                asked["p.challenges"] = p2.Challenges.Any(c => c.Done < c.Of);
                asked["p.awards"] = p2.AwardsDone >= 0 && p2.AwardsDone < p2.AwardsOf;
                asked["p.stunts"] = p2.Stunts.Any(x => x.Done < x.Count);
                asked["p.meditation"] = p2.MeditationDone >= 0 && p2.MeditationDone < p2.MeditationSpots;
                asked["p.activities"] = Activities(p2).Any();
                asked["p.cheats"] = p2.CheatsUnlocked >= 0 && p2.CheatsUnlocked < 62;
            }
            var wp = world;
            if (wp != null)
            {
                asked["g.collect"] = Collectibles(wp).Any(c => c.Found < c.Total);
                asked["g.places"] = wp.Places.Any(x => x.State != "complete");
                asked["g.robberies"] = wp.RobberyLocations > 0 && wp.RobberyFullyHit < wp.RobberyLocations;
                asked["g.hoops"] = wp.HoopsFound >= 0 && wp.HoopsLine < 90;
                asked["g.gyms"] = wp.Gyms.Any(x => !x.Owned && x.Confirmed);
                asked["g.animals"] = wp.AnimalsTotal > 0 && wp.AnimalsDiscovered < wp.AnimalsTotal;
                asked["g.weapons"] = wp.WeaponsTotal > 0 && wp.WeaponsDiscovered < wp.WeaponsTotal;
            }
        }

        void NewSave()
        {
            if (jsav == null) return;
            Keep();
            var dir = SaveCreator.SavesDir(slot.Dir);
            var free = SaveCreator.Free(dir);
            if (free.Count == 0) { MessageBox.Show(this, App.L("Every slot from 1 to 14 is in use here.", "Os espaços de 1 a 14 estão todos ocupados aqui."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            using (var f = new PsForm { FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(560, 330), Text = App.L("New save from this one", "Novo save a partir deste") })
            {
                f.Controls.Add(new PsLabel(App.L("New save from ", "Novo save a partir de ") + slot.Name, Ps.Light(18f), Ps.Text) { Location = new Point(22, 16) });
                f.Controls.Add(new PsLabel(App.L("Slot", "Espaço"), Ps.Ui(10.5f), Ps.Text) { Location = new Point(24, 72) });
                var num = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(200, 68), Width = 120, BackColor = Ps.Field, ForeColor = Ps.Text, FlatStyle = FlatStyle.Flat, Font = Ps.Ui(10.5f) };
                foreach (var n in free) num.Items.Add(SaveCreator.Name(n));
                num.SelectedIndex = 0;
                f.Controls.Add(new PsLabel(App.L("Name", "Nome"), Ps.Ui(10.5f), Ps.Text) { Location = new Point(24, 114) });
                var title = new TextBox { Location = new Point(200, 110), Width = 330, BackColor = Ps.Field, ForeColor = Ps.Text, BorderStyle = BorderStyle.FixedSingle, Font = Ps.Ui(10.5f), MaxLength = SaveCreator.TitleMax, Text = SaveCreator.DefaultTitle(slot.Title, slot.Name) };
                f.Controls.Add(new PsLabel(App.L("Everything at most", "Tudo no máximo"), Ps.Ui(10.5f), Ps.Text) { Location = new Point(24, 156) });
                var most = new PsToggle { Location = new Point(200, 152), On = true };
                f.Controls.Add(new PsLabel(App.L("$50M each, bars, skills, guns, clothes, garages, the progress and world options, the 62 cheats; plus what the tabs and Everything ask for now. This save is not changed.",
                                                 "$50M cada, barras, skills, armas, roupa, garagens, as opções de progresso e mundo, os 62 cheats; mais o que as abas e o Tudo pedem agora. Este save não muda."), Ps.Ui(8.5f), Ps.Muted)
                { AutoSize = false, Location = new Point(25, 190), Size = new Size(510, 50) });
                var go = new PsButton(App.L("Make the new save", "Criar o save novo"), true) { Location = new Point(20, 260) };
                go.Width = go.Fit(200);
                var cancel = new PsButton(App.L("Cancel", "Cancelar"), false) { Location = new Point(go.Right + 8, 260) };
                cancel.Width = cancel.Fit(110);
                cancel.Click += (s, e) => f.Close();
                go.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.AddRange(new Control[] { num, title, most, go, cancel });
                if (f.ShowDialog(this) != DialogResult.OK) return;

                var saved = new Dictionary<string, object>(asked);
                var log = new List<string>();
                string made;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    if (most.On) AskMost();
                    var j = Changes(jsav, log);
                    made = SaveCreator.Create(dir, raw, j, keys, free[num.SelectedIndex], title.Text.Trim());
                    if (log.Count > 0)
                    {
                        Directory.CreateDirectory(Backups);
                        File.WriteAllLines(Path.Combine(Backups, "new-" + SaveCreator.Name(free[num.SelectedIndex]) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt"), log);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, App.L("No save was made: ", "Nenhum save foi criado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                finally
                {
                    asked.Clear();
                    foreach (var kv in saved) asked[kv.Key] = kv.Value;
                    Cursor = Cursors.Default;
                }
                ListSlots(made);
                Say(App.L("New save made: ", "Save novo criado: ") + made + " (" + log.Count + App.L(" changes, listed in the backups folder). Load it from the game's menu; tell us if it does not show there.", " mudanças, listadas na pasta das cópias). Carrega-o no menu do jogo; avisa-nos se não aparecer lá."), false);
            }
        }

        void ExportJson()
        {
            if (jsav == null) return;
            using (var d = new SaveFileDialog { FileName = slot.Name + ".json", Filter = "JSON|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, SaveMoney.ExportJson(jsav), new UTF8Encoding(false)); Say(App.L("Exported: ", "Exportado: ") + d.FileName, false); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void ImportJson()
        {
            if (jsav == null) return;
            using (var d = new OpenFileDialog { Filter = "JSON|*.json|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                byte[] j;
                try { j = SaveMoney.ImportJson(jsav, File.ReadAllText(d.FileName, Encoding.UTF8)); }
                catch (Exception ex) { MessageBox.Show(this, App.L("Not imported: ", "Não importado: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                Put(j, App.L("Imported.", "Importado."));
            }
        }
    }
}
