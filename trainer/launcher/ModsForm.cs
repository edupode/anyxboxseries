// Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode: https://github.com/edupode/Xbox-game-trainer
// The Mods window: the signed catalog's mods, installed into every mods folder of the game's builds with one
// click, removed, updated or switched off the same way. While a game runs nothing is changed (its loader may hold
// the files). Builds that load no mods folder get the mods that are on put in by the launcher, after the trainer.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace XboxGameTrainer
{
    /// Where mods go and how the launcher puts them in a game.
    static class Mods
    {
        public static string Home { get { return Path.Combine(App.Home, "mods"); } }
        public static string Record { get { return Path.Combine(Home, "installed.json"); } }
        public static string Cache { get { return Path.Combine(Home, "catalog"); } }
        public const string CatalogUrl = "https://raw.githubusercontent.com/" + App.Repo + "/main/catalog/";
        /// larp builds (LarpCity, gamingwithhomie, larp-amd) load the DLLs of this folder.
        public static string LarpMods { get { return Path.Combine(App.Local, "larp", "mods"); } }
        const long MaxSize = 64L << 20;

        /// The mods folders a mod is copied into: the shared one (NV, NV-Next, Foxhound load it; the launcher puts
        /// mods in other builds from it), the build's own when its engine has a mods folder, and larp's when larp
        /// is on this computer.
        public static List<string> Folders(string engineExe)
        {
            var list = new List<string> { App.SharedMods };
            if (engineExe != null && Builds.Of(engineExe) == Build.ModsFolder) list.Add(Path.Combine(Path.GetDirectoryName(engineExe), "mods"));
            if (Directory.Exists(Path.GetDirectoryName(LarpMods))) list.Add(LarpMods);
            return list;
        }

        /// Whether a game (or its launcher's engine) is running: mods are not changed then.
        public static bool GameRunning()
        {
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                string n;
                try { n = p.ProcessName; } catch (Exception) { continue; }
                if (p.Id == me) continue;
                if (n.StartsWith("larp", StringComparison.OrdinalIgnoreCase) || n.IndexOf("gta6", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0) return true;
            }
            return false;
        }

        /// Puts every installed mod that is on into the game `p` (a build that loads no mods folder), from the
        /// shared folder. Returns a line for the log: what went in and what did not.
        public static string InjectInto(Process p)
        {
            var notes = new List<string>();
            foreach (var m in Catalog.Read(Record).Where(x => x.On))
            {
                var dll = Path.Combine(App.SharedMods, m.Id + ".dll");
                if (!File.Exists(dll)) continue;
                // Only our own recorded copy, still as it was written: a file of that name the player put there (or
                // changed since) is never loaded.
                if (!Catalog.Verified(m, dll)) { notes.Add(m.Id + " not in (the file there is not the one installed)"); continue; }
                var why = Inject.Into(p, dll);
                notes.Add(m.Id + (why == null ? " in" : " not in (" + why + ")"));
            }
            return notes.Count == 0 ? null : "mods: " + string.Join(", ", notes);
        }

        public static byte[] Fetch(string url)
        {
            using (var w = new WebClient())
            {
                w.Headers.Add("User-Agent", "JuliasTrainerModLoader");
                var b = w.DownloadData(url);
                if (b.LongLength > MaxSize) throw new IOException("the file is too big");
                return b;
            }
        }
    }

    sealed class ModsForm : PsForm
    {
        class Row
        {
            public CatalogMod Mod;
            public Installed Have;
            public string Id { get { return Mod != null ? Mod.Id : Have.Id; } }
        }

        readonly string engineExe;
        readonly PsList list;
        readonly PsLabel title, sub, name, details, status;
        readonly Label about;
        readonly PsButton install, removeBtn, toggle, refresh, folder;
        readonly System.Windows.Forms.Timer watch;
        CatalogList catalog;
        bool busy, running;

        public ModsForm(string engineExe)
        {
            this.engineExe = engineExe;
            Text = "Mods - Julia's Trainer Mod Loader " + App.Version;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(820, 560);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            title = new PsLabel("Mods", Ps.Light(22f), Ps.Text) { Location = new Point(28, 16) };
            sub = new PsLabel("", Ps.Ui(9.5f), Ps.Muted) { Location = new Point(32, 60) };
            list = new PsList { Location = new Point(32, 92), Size = new Size(360, 370) };
            list.Line1 = o => { var r = (Row)o; return r.Mod != null ? r.Mod.Name(App.Lang) + "  " + r.Mod.Version : r.Have.Id; };
            list.Line2 = o => State((Row)o);
            list.SelectedIndexChanged += (s, e) => ShowSelected();

            var card = new PsCard { Location = new Point(408, 92), Size = new Size(380, 370) };
            name = new PsLabel("", Ps.Semi(13f), Ps.Text) { AutoSize = false, Location = new Point(18, 14), Size = new Size(344, 28) };
            about = new Label { AutoSize = false, Location = new Point(18, 48), Size = new Size(344, 200), ForeColor = Ps.Text, BackColor = Ps.Card, Font = Ps.Ui(9.5f), UseMnemonic = false };
            details = new PsLabel("", Ps.Ui(8.5f), Ps.Muted) { AutoSize = false, Location = new Point(18, 256), Size = new Size(344, 100) };
            card.Controls.AddRange(new Control[] { name, about, details });

            install = new PsButton("", true) { Location = new Point(29, 474) };
            removeBtn = new PsButton("", false) { Location = new Point(29, 474) };
            toggle = new PsButton("", false) { Location = new Point(29, 474) };
            refresh = new PsButton("", false) { Location = new Point(29, 474) };
            folder = new PsButton("", false) { Location = new Point(29, 474) };
            status = new PsLabel("", Ps.Ui(9f), Ps.Muted) { AutoSize = false, Location = new Point(32, 522), Size = new Size(756, 30) };
            install.Click += (s, e) => Install();
            removeBtn.Click += (s, e) => Remove();
            toggle.Click += (s, e) => Toggle();
            refresh.Click += (s, e) => LoadCatalog();
            folder.Click += (s, e) => { Directory.CreateDirectory(App.SharedMods); try { Process.Start(App.SharedMods); } catch (Exception) { } };
            Controls.AddRange(new Control[] { title, sub, list, card, install, removeBtn, toggle, refresh, folder, status });

            watch = new System.Windows.Forms.Timer { Interval = 1500 };
            watch.Tick += (s, e) => { bool r = Mods.GameRunning(); if (r != running) { running = r; Buttons(); } };
            Texts();
            running = Mods.GameRunning();
            Buttons();
            Shown += (s, e) => { watch.Start(); LoadCatalog(); };
            FormClosed += (s, e) => watch.Stop();
        }

        void Texts()
        {
            sub.Text = App.L("Mods made for the game by edupode. They go into every build on this computer.", "Mods feitos para o jogo pelo edupode. Entram em todas as builds deste computador.");
            removeBtn.Text = App.L("Remove", "Remover");
            refresh.Text = App.L("Refresh", "Atualizar lista");
            folder.Text = App.L("Open folder", "Abrir pasta");
            Buttons();
        }

        Row Selected { get { return list.SelectedItem as Row; } }

        string State(Row r)
        {
            if (r.Have == null) return App.L("Not installed", "Nao instalado");
            var s = r.Have.On ? App.L("Installed, on", "Instalado, ligado") : App.L("Installed, off", "Instalado, desligado");
            if (r.Mod != null && r.Mod.Version != r.Have.Version) s += " - " + App.L("update to ", "atualizar para a ") + r.Mod.Version;
            if (r.Mod == null) s += " - " + App.L("no longer in the catalog", "ja nao esta no catalogo");
            return s + " (" + r.Have.Version + ")";
        }

        void Buttons()
        {
            var r = Selected;
            bool can = !busy && !running;
            bool tooOld = r != null && r.Mod != null && Catalog.TooOld(r.Mod.MinLauncher, App.Version);
            install.Text = r != null && r.Have != null ? App.L("Update", "Atualizar") : App.L("Install", "Instalar");
            install.Enabled = can && r != null && r.Mod != null && !tooOld && (r.Have == null || r.Have.Version != r.Mod.Version);
            removeBtn.Enabled = can && r != null && r.Have != null;
            toggle.Text = r != null && r.Have != null && !r.Have.On ? App.L("Switch on", "Ligar") : App.L("Switch off", "Desligar");
            toggle.Enabled = can && r != null && r.Have != null;
            refresh.Enabled = !busy;
            int x = 29;
            foreach (var b in new[] { install, removeBtn, toggle, refresh, folder })
            {
                b.Width = b.Fit(110);
                b.Left = x;
                x = b.Right + 6;
            }
            if (running && !busy) Say(App.L("Close the game to install, remove or switch mods.", "Fecha o jogo para instalar, remover ou ligar mods."), false);
        }

        void ShowSelected()
        {
            var r = Selected;
            if (r == null) { name.Text = ""; about.Text = ""; details.Text = ""; Buttons(); return; }
            if (r.Mod == null)
            {
                name.Text = r.Have.Id;
                about.Text = App.L("This mod is no longer in the catalog. You can still remove it or switch it off.", "Este mod ja nao esta no catalogo. Podes remove-lo ou desliga-lo na mesma.");
                details.Text = "";
            }
            else
            {
                var m = r.Mod;
                name.Text = m.Name(App.Lang);
                var keys = m.Keys(App.Lang);
                about.Text = m.Description(App.Lang) + (keys.Length > 0 ? "\r\n\r\n" + App.L("How to use: ", "Como usar: ") + keys : "");
                details.Text = App.L("By ", "Por ") + m.Credit + " - " + m.License + "\r\n"
                    + App.L("For the game ", "Para o jogo ") + string.Join(", ", m.GameExe) + "\r\n"
                    + (Catalog.TooOld(m.MinLauncher, App.Version) ? App.L("Needs Julia's Trainer Mod Loader ", "Precisa do Julia's Trainer Mod Loader ") + m.MinLauncher + "\r\n" : "")
                    + App.L("Source: ", "Codigo: ") + m.Source;
            }
            Buttons();
        }

        void Say(string text, bool bad)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => Say(text, bad))); return; }
            status.Text = text;
            status.ForeColor = bad ? Ps.Bad : Ps.Muted;
        }

        void Fill()
        {
            var keep = Selected != null ? Selected.Id : null;
            var have = Catalog.Read(Mods.Record);
            var rows = new List<Row>();
            if (catalog != null) foreach (var m in catalog.Mods) rows.Add(new Row { Mod = m, Have = have.FirstOrDefault(h => h.Id == m.Id) });
            foreach (var h in have) if (!rows.Any(r => r.Id == h.Id)) rows.Add(new Row { Have = h });
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var r in rows) list.Items.Add(r);
            list.EndUpdate();
            var again = rows.FindIndex(r => r.Id == keep);
            list.SelectedIndex = again >= 0 ? again : rows.Count > 0 ? 0 : -1;
            ShowSelected();
        }

        void Work(string doing, Action job)
        {
            busy = true;
            Buttons();
            Say(doing, false);
            new Thread(() =>
            {
                try { job(); }
                catch (Exception e) { Say(e.Message, true); }
                BeginInvoke(new Action(() => { busy = false; Fill(); }));
            }) { IsBackground = true }.Start();
        }

        void LoadCatalog()
        {
            Work(App.L("Reading the catalog...", "A ler o catalogo..."), () =>
            {
                string why;
                var c = Catalog.Load(Mods.Cache, n => Mods.Fetch(Mods.CatalogUrl + n), out why);
                catalog = c;
                if (c == null) Say(App.L("The catalog could not be read: ", "Nao deu para ler o catalogo: ") + why, true);
                else Say(why == null ? c.Mods.Count + App.L(" mods in the catalog.", " mods no catalogo.") : App.L("Showing the catalog kept from before: ", "A mostrar o catalogo guardado: ") + why, why != null);
            });
        }

        void Install()
        {
            var r = Selected;
            if (r == null || r.Mod == null) return;
            var m = r.Mod;
            var clash = Catalog.Read(Mods.Record).Select(h => h.Id).Intersect(m.Conflicts).ToList();
            if (clash.Count > 0) { Say(App.L("Remove these mods first, they do not work together: ", "Remove estes mods primeiro, nao funcionam juntos: ") + string.Join(", ", clash), true); return; }
            Work(App.L("Downloading ", "A descarregar ") + m.Name(App.Lang) + "...", () =>
            {
                var file = Mods.Fetch(m.File);
                var res = Catalog.Install(m, file, Mods.Folders(engineExe), Mods.Record);
                if (!res.Ok) { Say(res.Why, true); return; }
                var said = App.L("Installed in ", "Instalado em ") + string.Join(" + ", res.Written.Select(Path.GetDirectoryName));
                if (res.Skipped.Count > 0) said += App.L(". Skipped (a file of that name that is not ours): ", ". Saltado (um ficheiro com esse nome que nao e nosso): ") + string.Join(", ", res.Skipped);
                Say(said, false);
            });
        }

        void Remove()
        {
            var r = Selected;
            if (r == null || r.Have == null) return;
            Work(App.L("Removing...", "A remover..."), () =>
            {
                var why = Catalog.Remove(r.Id, Mods.Record);
                Say(why == null ? App.L("Removed.", "Removido.") : why, why != null);
            });
        }

        void Toggle()
        {
            var r = Selected;
            if (r == null || r.Have == null) return;
            bool on = !r.Have.On;
            Work("...", () =>
            {
                var why = Catalog.SetOn(r.Id, on, Mods.Record);
                Say(why ?? (on ? App.L("Switched on.", "Ligado.") : App.L("Switched off: the builds will not load it.", "Desligado: as builds nao o vao carregar.")), why != null);
            });
        }
    }
}
