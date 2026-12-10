// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The save editor's "Everything" window: every value of the open save in a tree (names where our sources know the
// hash), search, set a value, copy or remove a list item, and compare with another save. The changes are queued in the
// editor and written by its "Save the changes", after the tabs' options, with the same backup first.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace XboxGameTrainer
{
    sealed class SaveTreeForm : PsForm
    {
        readonly byte[] jsav;
        readonly SaveKeys keys;
        readonly List<TreeEdit> edits;   // the editor's queue, changed here
        string text;
        TDoc doc;
        List<TNode> flat;
        int hit = -1;
        List<string[]> rows = new List<string[]>();

        TreeView tree;
        TextBox find, value;
        PsLabel where, info, explain;
        ListBox queue;
        ListView diffs;
        PsButton set, copy, remove, undo;

        public SaveTreeForm(byte[] jsav, SaveKeys keys, List<TreeEdit> edits, string slotName)
        {
            this.jsav = jsav; this.keys = keys; this.edits = edits;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1200, 780);
            MinimumSize = new Size(1000, 640);
            Text = App.L("Everything in the save", "Tudo no save") + " - " + slotName + " - Julia's Trainer Mod Loader " + App.Version + " - by edupode";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            text = SaveMoney.ExportJson(jsav);
            foreach (var e in edits) text = SaveTree.ApplyText(text, e);
            SharedNames.LoadKept();
            Build();
            Reload(null);
            // The names everyone shares, from the trainer's repository: the tree shows them once they came.
            Shown += (s, e) => SharedNames.Fetch(t =>
            {
                try { BeginInvoke(new Action(() => { if (!IsDisposed && SaveTree.AddShared(t) > 0) Reload(Selected != null ? SaveTree.Path(Selected) : null); })); }
                catch (Exception) { }
            });
        }

        static TextBox Box(int w)
        {
            return new TextBox { Width = w, BackColor = Ps.Field, ForeColor = Ps.Text, BorderStyle = BorderStyle.FixedSingle, Font = Ps.Ui(10.5f) };
        }

        void Build()
        {
            Controls.Add(new PsLabel(App.L("Everything in the save", "Tudo no save"), Ps.Light(22f), Ps.Text) { Location = new Point(22, 14) });
            info = new PsLabel("", Ps.Ui(9f), Ps.Muted) { AutoSize = false, Location = new Point(26, 56), Size = new Size(1150, 34) };
            Controls.Add(info);

            find = Box(470); find.Location = new Point(26, 98);
            find.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Next(); } };
            var next = new PsButton(App.L("Find next", "Procurar a seguir"), false) { Location = new Point(504, 92) };
            next.Width = next.Fit(150);
            next.Click += (s, e) => Next();
            Controls.AddRange(new Control[] { find, next });

            tree = new TreeView
            {
                Location = new Point(26, 140), Size = new Size(640, 616), BackColor = Ps.Field, ForeColor = Ps.Text, BorderStyle = BorderStyle.None,
                Font = Ps.Ui(9.5f), HideSelection = false, FullRowSelect = true, LineColor = Ps.Faint, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
            };
            tree.BeforeExpand += (s, e) => Fill(e.Node);
            tree.AfterSelect += (s, e) => Picked();
            Controls.Add(tree);

            int x = 688;
            where = new PsLabel("", Ps.Semi(10f), Ps.Text) { AutoSize = false, Location = new Point(x, 140), Size = new Size(490, 40) };
            // What the value is: SaveExplain, from what the editor's tabs know.
            Controls.Add(new PsLabel(App.L("What this is", "O que é isto"), Ps.Semi(9f), Ps.Muted) { Location = new Point(x, 182) });
            explain = new PsLabel("", Ps.Ui(9f), Ps.Text) { AutoSize = false, Location = new Point(x, 202), Size = new Size(490, 126) };
            Controls.Add(explain);
            value = Box(490); value.Location = new Point(x, 334);
            value.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Do("set"); } };
            set = new PsButton(App.L("Set", "Mudar"), true) { Location = new Point(x - 4, 368) };
            set.Width = set.Fit(100);
            copy = new PsButton(App.L("Copy item", "Copiar entrada"), false) { Location = new Point(set.Right + 6, 368) };
            copy.Width = copy.Fit(130);
            remove = new PsButton(App.L("Remove item", "Apagar entrada"), false) { Location = new Point(copy.Right + 6, 368) };
            remove.Width = remove.Fit(130);
            set.Click += (s, e) => Do("set");
            copy.Click += (s, e) => Do("copy");
            remove.Click += (s, e) => Do("remove");
            Controls.AddRange(new Control[] { where, value, set, copy, remove });

            Controls.Add(new PsLabel(App.L("Changes waiting for \"Save the changes\"", "Mudanças à espera de \"Gravar as mudanças\""), Ps.Semi(10f), Ps.Muted) { Location = new Point(x, 414) });
            queue = new ListBox { Location = new Point(x, 438), Size = new Size(490, 70), BackColor = Ps.Field, ForeColor = Ps.Text, BorderStyle = BorderStyle.None, Font = Ps.Ui(9f), IntegralHeight = false };
            undo = new PsButton(App.L("Undo the last", "Desfazer a última"), false) { Location = new Point(x - 4, 510) };
            undo.Width = undo.Fit(150);
            undo.Click += (s, e) => Undo();
            Controls.AddRange(new Control[] { queue, undo });

            var cmp = new PsButton(App.L("Compare with another save...", "Comparar com outro save..."), false) { Location = new Point(x - 4, 554) };
            cmp.Width = cmp.Fit(240);
            cmp.Click += (s, e) => Compare();
            var suggest = new PsButton(App.L("Suggest a name...", "Sugerir um nome..."), false) { Location = new Point(cmp.Right + 6, 554) };
            suggest.Width = suggest.Fit(170);
            suggest.Click += (s, e) => Suggest();
            Controls.Add(suggest);
            diffs = new ListView
            {
                Location = new Point(x, 598), Size = new Size(490, 158), View = View.Details, FullRowSelect = true, BackColor = Ps.Field, ForeColor = Ps.Text,
                BorderStyle = BorderStyle.None, Font = Ps.Ui(8.5f), HeaderStyle = ColumnHeaderStyle.Nonclickable, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
            };
            diffs.Columns.Add(App.L("Value", "Valor"), 250);
            diffs.Columns.Add(App.L("This save", "Este save"), 115);
            diffs.Columns.Add(App.L("The other", "O outro"), 115);
            diffs.DoubleClick += (s, e) =>
            {
                if (diffs.SelectedIndices.Count == 0) return;
                var r = (string[])diffs.Items[diffs.SelectedIndices[0]].Tag;
                var n = SaveTree.Find(doc, r[0]);
                if (n != null) Reveal(n);
            };
            Controls.AddRange(new Control[] { cmp, diffs });
            foreach (var e in edits) queue.Items.Add(e);
        }

        // ---- the tree ----

        void Reload(string reveal)
        {
            doc = SaveTree.Parse(text);
            flat = null; hit = -1;
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var k in doc.Root.Kids) tree.Nodes.Add(Make(k));
            tree.EndUpdate();
            info.Text = App.L("Every value of the save. The keys are the game's hashes; ", "Todos os valores do save. As chaves são hashes do jogo; ")
                + SaveTree.NameCount + App.L(" names are known (from the editor's own tables and the names players share) and shown where they match. A value with no known meaning can break the save: a backup is made before every write.",
                                             " nomes são conhecidos (das tabelas do próprio editor e dos nomes que os jogadores partilham) e aparecem onde batem. Um valor sem significado conhecido pode estragar o save: fica uma cópia antes de cada gravação.");
            if (reveal != null)
            {
                var n = SaveTree.Find(doc, reveal);
                if (n != null) Reveal(n);
            }
            Picked();
        }

        string Caption(TNode n)
        {
            string key = n.Parent == null ? "" : n.Parent.Kind == TKind.Arr ? "[" + n.Index + "]" : SaveTree.Label(n.Key) + (n.Dup > 1 ? " #" + n.Dup : "");
            string v = SaveTree.Shown(doc, n);
            if (n.Kind == TKind.Str) v = "\"" + (v.Length > 80 ? v.Substring(0, 80) + "…" : v) + "\"";
            var name = SaveTree.ValueName(doc, n);
            var what = n.Parent != null && n.Parent.Kind != TKind.Arr && SaveTree.Label(n.Key) == n.Key ? SaveExplain.Short(n) : null;
            return key + (what != null ? " [" + what + "]" : "") + "    " + v + (name != null ? "  (" + name + ")" : "");
        }

        TreeNode Make(TNode n)
        {
            var t = new TreeNode(Caption(n)) { Tag = n };
            if (n.Kids != null && n.Kids.Count > 0) t.Nodes.Add(new TreeNode("…"));
            return t;
        }

        void Fill(TreeNode t)
        {
            if (t.Nodes.Count != 1 || t.Nodes[0].Tag != null) return;
            var n = (TNode)t.Tag;
            tree.BeginUpdate();
            t.Nodes.Clear();
            t.Nodes.AddRange(n.Kids.Select(Make).ToArray());
            tree.EndUpdate();
        }

        void Reveal(TNode n)
        {
            var chain = new List<TNode>();
            for (var x = n; x.Parent != null; x = x.Parent) chain.Add(x);
            chain.Reverse();
            TreeNodeCollection at = tree.Nodes;
            TreeNode found = null;
            foreach (var c in chain)
            {
                found = at.Cast<TreeNode>().FirstOrDefault(t => t.Tag == c);
                if (found == null) return;
                if (c != n) { Fill(found); found.Expand(); at = found.Nodes; }
            }
            if (found != null) { tree.SelectedNode = found; found.EnsureVisible(); }
        }

        TNode Selected { get { return tree.SelectedNode != null ? tree.SelectedNode.Tag as TNode : null; } }

        void Picked()
        {
            var n = Selected;
            bool leaf = n != null && n.Kids == null;
            where.Text = n == null ? App.L("Pick a value in the tree.", "Escolhe um valor na árvore.") : SaveTree.Pretty(SaveTree.Path(n));
            value.Text = leaf ? SaveTree.Shown(doc, n) : "";
            explain.Text = n == null ? "" : SaveExplain.Explain(doc, n);
            value.Enabled = set.Enabled = leaf;
            copy.Enabled = remove.Enabled = n != null && n.Parent != null && n.Parent.Kind == TKind.Arr && n.Parent.Parent != doc.Root;
            undo.Enabled = edits.Count > 0;
        }

        // ---- search ----

        static IEnumerable<TNode> All(TNode n)
        {
            yield return n;
            if (n.Kids != null) foreach (var k in n.Kids) foreach (var x in All(k)) yield return x;
        }

        void Next()
        {
            var q = find.Text.Trim();
            if (q.Length == 0) return;
            if (flat == null) flat = All(doc.Root).Skip(1).ToList();
            for (int step = 1; step <= flat.Count; step++)
            {
                int i = (hit + step) % flat.Count;
                var n = flat[i];
                string key = n.Key != null ? SaveTree.Label(n.Key) + " " + (SaveExplain.Short(n) ?? "") : "";
                string v = n.Kids == null ? SaveTree.Shown(doc, n) : "";
                string vn = n.Kids == null ? SaveTree.ValueName(doc, n) : null;
                if (key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || (vn != null && vn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    hit = i;
                    Reveal(n);
                    return;
                }
            }
            info.Text = App.L("Not found: ", "Não encontrado: ") + q;
        }

        // ---- changes ----

        void Do(string op)
        {
            var n = Selected;
            if (n == null) return;
            var e = new TreeEdit { Path = SaveTree.Path(n), Op = op, Value = op == "set" ? value.Text : null };
            string nt;
            try { nt = SaveTree.ApplyText(text, e); }
            catch (SaveException ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            text = nt;
            edits.Add(e);
            queue.Items.Add(e);
            string parent = SaveTree.Path(n.Parent ?? n);
            Reload(op == "set" ? e.Path : op == "copy" ? parent + "/[" + n.Parent.Kids.Count + "]" : parent);
        }

        void Undo()
        {
            if (edits.Count == 0) return;
            edits.RemoveAt(edits.Count - 1);
            queue.Items.RemoveAt(queue.Items.Count - 1);
            text = SaveMoney.ExportJson(jsav);
            foreach (var e in edits) text = SaveTree.ApplyText(text, e);
            Reload(null);
        }

        // ---- suggest a name ----

        /// A line for the shared names file from what the player knows of the selected key, sent as an issue.
        void Suggest()
        {
            var n = Selected;
            uint h;
            if (n == null || n.Key == null || !n.Key.StartsWith("$0x") || n.Key.Length != 11 || SaveTree.Label(n.Key) != n.Key
                || !uint.TryParse(n.Key.Substring(3), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out h))
            {
                MessageBox.Show(this, App.L("Pick a value whose key is a hash with no name yet (\"$0x...\").", "Escolhe um valor cuja chave é um hash ainda sem nome (\"$0x...\")."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var said = Ask(App.L("What is ", "O que é ") + n.Key.Substring(1) + "?",
                App.L("The game's own name if you know it (lower case, like bank_checking: it is checked against the hash), or a few words in English on what it holds (like \"chapter reached\"). Compare with a save from before and after something helps find it.",
                      "O nome do próprio jogo se o souberes (minúsculas, como bank_checking: é verificado contra o hash), ou poucas palavras em inglês sobre o que guarda (como \"chapter reached\"). Comparar com um save de antes e depois de algo ajuda a descobrir."));
            if (said == null) return;
            said = said.Trim();
            string line = SaveCodec.Joaat(said) == h ? said : "0x" + h.ToString("x8") + " " + said;
            uint lh; string ln;
            if (said.Length == 0 || !SaveTree.SharedLine(line, out lh, out ln) || lh != h)
            {
                MessageBox.Show(this, App.L("Up to 60 letters, digits, spaces and _ - . , ' ( ) / & +, please.", "Até 60 letras, algarismos, espaços e _ - . , ' ( ) / & +, por favor."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var path = SaveTree.Path(n);
            var details = new System.Text.StringBuilder();
            details.Append(SaveCodec.Joaat(said) == h ? "The name matches the hash.\n" : "A description (the game's name is not known).\n");
            details.Append("Where: " + SaveTree.Pretty(path) + "\n");
            if (n.Kids == null) details.Append("Value in my save: " + SaveTree.Shown(doc, n) + "\n");
            foreach (var r in rows) if (r[0] == path || r[0].StartsWith(path + "/")) { details.Append("Compared: " + SaveTree.Pretty(r[0]) + " " + r[1] + " -> " + r[2] + "\n"); if (details.Length > 1500) break; }
            details.Append("Julia's Trainer Mod Loader " + App.Version);
            try { Clipboard.SetText(line + "\r\n\r\n" + details.ToString().Replace("\n", "\r\n")); } catch (Exception) { }
            SaveTree.AddShared(line);
            Reload(path);
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SharedNames.IssueUrl(line, details.ToString())) { UseShellExecute = true }); } catch (Exception) { }
            info.Text = App.L("Shown here from now on, copied, and an issue page opened to share it (a GitHub account is needed to send it).",
                              "Aparece aqui a partir de agora, copiado, e aberta uma página de issue para o partilhar (é preciso uma conta GitHub para o enviar).");
        }

        /// One line of text asked in a small window; null when it is closed.
        string Ask(string title, string help)
        {
            using (var f = new PsForm { FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(560, 230), Text = title, MaximizeBox = false, MinimizeBox = false })
            {
                f.Controls.Add(new PsLabel(title, Ps.Semi(12f), Ps.Text) { Location = new Point(20, 14) });
                f.Controls.Add(new PsLabel(help, Ps.Ui(9f), Ps.Muted) { AutoSize = false, Location = new Point(20, 44), Size = new Size(520, 80) });
                var box = Box(520); box.Location = new Point(20, 130); box.MaxLength = 64;
                var ok = new PsButton("OK", true) { Location = new Point(16, 172) };
                ok.Width = ok.Fit(90);
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.OK; f.Close(); } };
                f.Controls.AddRange(new Control[] { box, ok });
                return f.ShowDialog(this) == DialogResult.OK ? box.Text : null;
            }
        }

        // ---- compare ----

        void Compare()
        {
            using (var d = new OpenFileDialog { Title = App.L("The other save: its file \"0\" (a slot's version folder, or a backup)", "O outro save: o ficheiro \"0\" (na pasta de versão de um espaço, ou numa cópia)"), Filter = App.L("Save (0)|0|Every file|*.*", "Save (0)|0|Todos os ficheiros|*.*") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    var other = SaveCodec.Decode(File.ReadAllBytes(d.FileName), keys);
                    rows = SaveTree.CompareText(text, SaveMoney.ExportJson(other));
                    diffs.BeginUpdate();
                    diffs.Items.Clear();
                    foreach (var r in rows.Take(5000))
                        diffs.Items.Add(new ListViewItem(new[] { SaveTree.Pretty(r[0]), r[1], r[2] }) { Tag = r });
                    diffs.EndUpdate();
                    info.Text = rows.Count + App.L(" values differ from ", " valores diferentes de ") + d.FileName + (rows.Count > 5000 ? App.L(" (the first 5000 listed)", " (as primeiras 5000 na lista)") : "")
                        + App.L(". Double-click one to see it in the tree.", ". Duplo clique numa para a ver na árvore.");
                }
                catch (Exception ex) { MessageBox.Show(this, App.L("Could not read that save: ", "Não deu para ler esse save: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                finally { Cursor = Cursors.Default; }
            }
        }
    }
}
