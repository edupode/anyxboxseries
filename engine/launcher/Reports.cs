// Julia's Launcher: "Report a problem", one window: where (game or launcher), what happened (ticks), up to
// three pictures (the last problem marks' taken in the game, a file, or the launcher itself), a line in the
// player's words, and Send. The launcher puts the right files in a zip on the Desktop (user name taken out
// of every path) and sends a compact copy to the Cloudflare Worker (POST /v1/report), which only takes it
// in; with the box ticked a public GitHub issue gets the summary too. Nothing is sent before Send.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        void ReportErrors()
        {
            var f = new Form { Text = L("Report a problem", "Reportar um problema", "Signaler un problème"), ClientSize = new Size(640, 700), BackColor = Theme.Back, ForeColor = Theme.Text,
                Font = Theme.Ui(9.75f), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Icon = Icon };
            const int X = 20, W = 600;
            int y = 14;
            // What happens, said once at the top.
            f.Controls.Add(Small(L("One click sends edupode your game's logs, your settings and up to 3 pictures, so the problem can be fixed. Your Windows user name is taken out. Nothing is sent before you press Send.",
                                   "Um clique envia ao edupode os logs do jogo, as tuas definicoes e ate 3 fotos, para o problema poder ser corrigido. O teu nome de utilizador do Windows e retirado. Nada e enviado antes de carregares em Enviar.",
                                   "Un clic envoie à edupode les logs du jeu, tes réglages et jusqu'à 3 images, pour corriger le problème. Ton nom d'utilisateur Windows est retiré. Rien n'est envoyé avant Envoyer."), X, y, W));
            y += 46;
            f.Controls.Add(new Heading(L("1. Where is the problem?", "1. Onde esta o problema?", "1. Où est le problème ?")) { Location = new Point(X, y), Width = W });
            y += 30;
            var gameKind = new OptionCard { Text = L("In the game", "No jogo", "Dans le jeu"), Line = L("Closes, freezes, low FPS, black squares", "Fecha, congela, FPS baixos, quadrados pretos", "Ferme, gèle, FPS bas, carrés noirs"), Location = new Point(X, y), Size = new Size(296, 58), Checked = true };
            var launcherKind = new OptionCard { Text = L("In the launcher", "No launcher", "Dans le lanceur"), Line = L("A button, Setup or an update fails", "Um botao, o Preparar ou um update falha", "Un bouton, la préparation ou une mise à jour échoue"), Location = new Point(X + 304, y), Size = new Size(296, 58) };
            launcherKind.CheckedChanged += (s, e) => { if (launcherKind.Checked) gameKind.Checked = false; else if (!gameKind.Checked) launcherKind.Checked = true; };
            gameKind.CheckedChanged += (s, e) => { if (gameKind.Checked) launcherKind.Checked = false; else if (!launcherKind.Checked) gameKind.Checked = true; };
            f.Controls.Add(launcherKind); f.Controls.Add(gameKind);
            y += 68;
            f.Controls.Add(new Heading(L("2. What happened? (tick any)", "2. O que aconteceu? (marca o que for)", "2. Que s'est-il passé ? (coche)")) { Location = new Point(X, y), Width = W });
            y += 30;
            string[] picks = {
                L("The game closes or crashes", "O jogo fecha ou crasha", "Le jeu se ferme ou plante"),
                L("Low FPS or stutter", "FPS baixos ou engasgos", "FPS bas ou saccades"),
                L("Black squares or wrong colours", "Quadrados pretos ou cores erradas", "Carrés noirs ou mauvaises couleurs"),
                L("Textures missing or blurry", "Texturas em falta ou desfocadas", "Textures manquantes ou floues"),
                L("PLAY does nothing / stays grey", "O JOGAR nao faz nada / fica cinzento", "JOUER ne fait rien"),
                L("Preparing shaders fails", "Preparar os shaders falha", "La préparation des shaders échoue"),
                L("Frame generation looks wrong", "A geracao de frames fica mal", "La génération d'images est mauvaise"),
                L("Something else", "Outra coisa", "Autre chose"),
            };
            var boxes = new List<Toggle>();
            for (int i = 0; i < picks.Length; i++)
            {
                var t = new Toggle { Text = picks[i], Location = new Point(X + (i % 2) * 300, y + (i / 2) * 30), Width = 296 };
                boxes.Add(t); f.Controls.Add(t);
            }
            y += (picks.Length + 1) / 2 * 30 + 6;
            // Pictures: the last problem marks' (Numpad/Alt + 1-9 in the game) are picked already; more from a file or of the launcher.
            f.Controls.Add(new Heading(L("3. Pictures (up to 3)", "3. Fotos (ate 3)", "3. Images (jusqu'à 3)")) { Location = new Point(X, y), Width = W });
            y += 26;
            f.Controls.Add(Small(L("In the game, press Numpad 1-9 (or Alt + 1-9) when you see the problem: a picture is taken and shows up here.",
                                   "No jogo, carrega no Numpad 1-9 (ou Alt + 1-9) quando vires o problema: e tirada uma foto que aparece aqui.",
                                   "Dans le jeu, appuie sur Pavé num. 1-9 (ou Alt + 1-9) quand tu vois le problème : une image est prise et apparaît ici."), X, y, W));
            y += 24;
            var photos = MarkPhotos(DateTime.Now.AddDays(-1), DateTime.Now, 3);
            var slots = new List<PictureBox>();
            Action showPhotos = null;
            for (int i = 0; i < 3; i++)
            {
                var pb = new PictureBox { Location = new Point(X + i * 204, y), Size = new Size(192, 108), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Card, Cursor = Cursors.Hand };
                int at = i;
                pb.Click += (s, e) => { if (at < photos.Count) { photos.RemoveAt(at); showPhotos(); } };
                slots.Add(pb); f.Controls.Add(pb);
            }
            showPhotos = () => {
                for (int i = 0; i < 3; i++)
                {
                    var old = slots[i].Image; slots[i].Image = null; if (old != null) old.Dispose();
                    if (i < photos.Count) { try { using (var img = Image.FromFile(photos[i])) slots[i].Image = new Bitmap(img); } catch (Exception) { } }
                }
            };
            showPhotos();
            y += 114;
            var addFile = new Pill { Text = L("Add a picture...", "Juntar uma foto...", "Ajouter une image..."), Location = new Point(X, y), Size = new Size(170, 32) };
            var addLauncher = new Pill { Text = L("Picture of the launcher", "Foto do launcher", "Image du lanceur"), Location = new Point(X + 180, y), Size = new Size(190, 32) };
            f.Controls.Add(Small(L("Click a picture to take it out.", "Clica numa foto para a tirar.", "Clique une image pour la retirer."), X + 380, y + 7, 220));
            addFile.Click += (s, e) => {
                if (photos.Count >= 3) { photos.RemoveAt(0); }
                using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp", Title = L("A picture of the problem", "Uma foto do problema", "Une image du problème") })
                    if (d.ShowDialog(f) == DialogResult.OK) { photos.Add(d.FileName); showPhotos(); }
            };
            addLauncher.Click += (s, e) => {
                try
                {
                    if (photos.Count >= 3) photos.RemoveAt(0);
                    var shot = Path.Combine(PhotosDir(), "launcher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                    using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(shot, ImageFormat.Png); }
                    photos.Add(shot); showPhotos();
                }
                catch (Exception) { }
            };
            f.Controls.Add(addFile); f.Controls.Add(addLauncher);
            y += 44;
            f.Controls.Add(new Heading(L("4. In your words (optional)", "4. Por palavras tuas (opcional)", "4. Avec tes mots (facultatif)")) { Location = new Point(X, y), Width = W });
            y += 28;
            var words = new TextBox { Location = new Point(X, y), Size = new Size(W, 60), Multiline = true, BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(9.5f) };
            f.Controls.Add(words);
            y += 70;
            var open = new Toggle { Text = L("Also post it on GitHub (public: the summary only, no logs or pictures)", "Publicar tambem no GitHub (publico: so o resumo, sem logs nem fotos)", "Publier aussi sur GitHub (public : le résumé seulement)"), Location = new Point(X, y), Width = W };
            f.Controls.Add(open);
            y += 36;
            var send = new Pill { Main = true, Text = L("Send", "Enviar", "Envoyer"), Location = new Point(X + W - 180, y), Size = new Size(180, 42) };
            var cancel = new Pill { Text = L("Cancel", "Cancelar", "Annuler"), Location = new Point(X + W - 310, y + 4), Size = new Size(120, 34) };
            cancel.Click += (s, e) => f.Close();
            f.FormClosed += (s, e) => { foreach (var pb in slots) if (pb.Image != null) pb.Image.Dispose(); };
            send.Click += (s, e) => {
                send.Enabled = false; send.Text = L("Sending...", "A enviar...", "Envoi...");
                bool game = gameKind.Checked, pub = open.Checked;
                var ticked = boxes.Where(b => b.Checked).Select(b => b.Text).ToList();
                var said = words.Text.Trim();
                var pics = photos.ToList();
                new Thread(() => {
                    string zip = null, summary = null, error = null;
                    try { zip = MakeReport(game, ticked, said, pics, out summary); }
                    catch (Exception ex) { error = ex.Message; }
                    try
                    {
                        BeginInvoke(new Action(() => {
                            try { if (!f.IsDisposed) f.Close(); } catch (Exception) { }
                            if (zip == null) { MessageBox.Show(this, L("The report could not be made: ", "Nao deu para criar o relatorio: ", "Le rapport n'a pas pu être fait : ") + error, "Julia's Launcher"); return; }
                            SendReport(zip, game, pub);
                        }));
                    }
                    catch (Exception) { }
                }) { IsBackground = true }.Start();
            };
            f.Controls.Add(send); f.Controls.Add(cancel);
            f.ClientSize = new Size(640, y + 58);
            f.ShowDialog(this);
        }

        // The package: a folder and its zip on the Desktop. Returns the zip's path.
        string MakeReport(bool game, List<string> ticked, string said, List<string> photos, out string summary)
        {
            var h = hw ?? ReadHardware();
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var name = "VI-" + (game ? "game" : "launcher") + "-errors-" + h.Id.Replace("VI-", "") + "-" + stamp;
            var dir = Path.Combine(desktop, name);
            Directory.CreateDirectory(dir);
            string activity = "", options = "";
            Invoke(new Action(() => {
                activity = logBox.Text;
                options = string.Join("\r\n", Environment2().Where(kv => kv.Key != "VICTORY_GAME_DIR").Select(kv => kv.Key + "=" + kv.Value).ToArray());
            }));
            var missing = Missing();
            var sb = new StringBuilder();
            sb.AppendLine("Julia's Launcher error report");
            sb.AppendLine("ID: " + h.Id);
            sb.AppendLine("Kind: " + (game ? "game errors" : "launcher errors"));
            sb.AppendLine("Launcher: v" + Updater.Version + "   Engine: " + EngineName + "   Preset: " + PresetKey);
            sb.AppendLine("GPU: " + h.Gpu + " (" + h.VramMb / 1024 + " GB, driver " + h.Driver + ")   " + RebarText() + "   VIctory runs on: " + probeAdapter);
            sb.AppendLine("GPU type: " + (integratedOnly ? "integrated only" : "dedicated") + "   Adapters: " + string.Join("; ", adapters.ConvertAll(a => a.VendorName + " " + a.Name + " (" + a.DedicatedMb + " MB own, " + a.SharedMb + " MB shared" + (a.Integrated ? ", integrated" : "") + ")").ToArray()));
            sb.AppendLine("CPU: " + h.Cpu + "   RAM: " + h.RamGb + " GB   Board: " + h.BoardMaker + " " + h.Board);
            sb.AppendLine("Windows: " + h.Os + "   Disk: " + h.Disk + (h.Laptop ? "   laptop" : ""));
            sb.AppendLine("Missing: " + (missing.Count == 0 ? "nothing" : string.Join(", ", missing.ToArray())));
            sb.AppendLine("Shaders cached: " + shaderFiles + (exeProblem != null ? "   Game file: " + exeProblem : "") + (dumpWarning != null ? "   Incomplete game: " + dumpWarning : ""));
            sb.AppendLine(ExeLine());
            if (ticked.Count > 0) sb.AppendLine("Ticked: " + string.Join("; ", ticked.ToArray()));
            if (said.Length > 0) sb.AppendLine("In their words: " + said);
            summary = Scrub(sb.ToString());
            File.WriteAllText(Path.Combine(dir, "summary.txt"), summary + "\r\nOptions:\r\n" + Scrub(options));
            File.WriteAllText(Path.Combine(dir, "launcher-activity.txt"), Scrub(activity));
            CopyScrubbed(settingsFile, Path.Combine(dir, "launcher.ini"));
            CopyScrubbed(Program.ErrorFile, Path.Combine(dir, "launcher-errors.txt"));
            var logs = Path.Combine(dataRoot, "logs");
            if (Directory.Exists(logs))
            {
                // Launcher errors: the builds and preparations; game errors: also the last three sessions.
                var wanted = Directory.GetFiles(logs, "*.log").Where(p => !Path.GetFileName(p).StartsWith("session-")).ToList();
                if (game) wanted.AddRange(Directory.GetFiles(logs, "session-*.log").OrderByDescending(File.GetLastWriteTime).Take(3));
                foreach (var p in wanted) CopyScrubbed(p, Path.Combine(dir, Path.GetFileName(p)));
            }
            if (game)
            {
                // The game folder as it is (names and sizes, paths relative to it) and what `victory gpu` says.
                string listing = "";
                try
                {
                    string folder = null;
                    Invoke(new Action(() => folder = gameBox.Text.Trim()));
                    listing = GameFolderListing(folder, true);
                }
                catch (Exception) { }
                File.WriteAllText(Path.Combine(dir, "game-folder.txt"), listing);
                if (OwnVictoryExe != null) File.WriteAllText(Path.Combine(dir, "victory-gpu.txt"), Scrub(RunCapture(OwnVictoryExe, "gpu")));
            }
            // The pictures the player kept (problem marks, files, the launcher), small JPEGs.
            int k = 0;
            foreach (var p in photos ?? new List<string>())
            {
                var jpg = PhotoJpeg(p);
                if (jpg != null) File.WriteAllBytes(Path.Combine(dir, "photo-" + (++k) + ".jpg"), jpg);
            }
            var zip = dir + ".zip";
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(dir, zip, CompressionLevel.Optimal, false);
            return zip;
        }

        // The game's folder for a report, paths relative to it (no user name): its size and file count; each
        // folder at its top with its files and size; and, in full, every file at its top and every .rpf below.
        // Two PCs whose games stopped where others start (a component of the game that did not start) are
        // compared with one that plays from this (28/11/2026). Compact: one line, for every game's summary.
        static string GameFolderListing(string folder, bool full)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return full ? "(no game folder)\r\n" : "Game folder: none";
            long total = 0; int files = 0; bool cut = false;
            var tops = new SortedDictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
            var rpfs = new List<string>();
            long rpfBytes = 0; int rpfCount = 0;
            var root = folder.TrimEnd('\\') + "\\";
            try
            {
                foreach (var p in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (++files > 200000) { cut = true; break; }
                    long len = 0;
                    try { len = new FileInfo(p).Length; } catch (Exception) { }
                    total += len;
                    var rel = p.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? p.Substring(root.Length) : Path.GetFileName(p);
                    var slash = rel.IndexOf('\\');
                    var top = slash < 0 ? "" : rel.Substring(0, slash);
                    long[] t;
                    if (!tops.TryGetValue(top, out t)) tops[top] = t = new long[2];
                    t[0]++; t[1] += len;
                    if (rel.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase))
                    {
                        rpfCount++; rpfBytes += len;
                        if (full && rpfs.Count < 800) rpfs.Add(string.Format("{0,16:N0}  {1}", len, rel));
                    }
                }
            }
            catch (Exception) { cut = true; }
            Func<long, string> gb = b => (b / 1073741824.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " GB";
            if (!full)
                return string.Format("Game folder: {0:N0} files, {1}{2}; .rpf: {3:N0} ({4}); folders: {5}", files, gb(total), cut ? " (cut)" : "", rpfCount, gb(rpfBytes),
                    string.Join(", ", tops.Where(kv => kv.Key.Length > 0).Select(kv => kv.Key + " " + kv.Value[0] + "/" + gb(kv.Value[1])).ToArray()));
            var sb = new StringBuilder();
            sb.AppendLine(string.Format("{0:N0} files, {1}{2}; .rpf: {3:N0} files, {4}", files, gb(total), cut ? " (listing cut)" : "", rpfCount, gb(rpfBytes)));
            sb.AppendLine();
            sb.AppendLine("Files at the top:");
            try
            {
                foreach (var p in Directory.GetFiles(folder).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                    sb.AppendLine(string.Format("{0,16:N0}  {1}", new FileInfo(p).Length, Path.GetFileName(p)));
            }
            catch (Exception) { }
            sb.AppendLine();
            sb.AppendLine("Folders at the top (files, size):");
            foreach (var kv in tops.Where(kv => kv.Key.Length > 0))
                sb.AppendLine(string.Format("{0,8:N0}  {1,10}  {2}", kv.Value[0], gb(kv.Value[1]), kv.Key));
            sb.AppendLine();
            sb.AppendLine(".rpf files:");
            foreach (var l in rpfs) sb.AppendLine(l);
            if (rpfCount > rpfs.Count) sb.AppendLine("  ... " + (rpfCount - rpfs.Count) + " more");
            return sb.ToString();
        }

        public const string ReportEndpoint = "https://vi-hardware.edupodept.workers.dev/v1/report";
        const int MaxUpload = 1800 * 1024;

        // A compact copy of the package (text files whole, the last part of each log) sent to the
        // Worker, which keeps it for edupode only. Says the report's number, or why it failed.
        void SendReport(string zip, bool game, bool open)
        {
            var dir = zip.Substring(0, zip.Length - 4);
            var hwNow = hw;
            new Thread(() => {
                string said, issue = null, viId = "";
                bool sent = false;
                try
                {
                    viId = (hwNow ?? ReadHardware()).Id;
                    byte[] data = null;
                    foreach (var tail in new[] { 400 * 1024, 150 * 1024, 40 * 1024 })
                    {
                        data = CompactZip(dir, tail);
                        if (data.Length <= MaxUpload) break;
                    }
                    if (data.Length > MaxUpload) throw new Exception(L("the package is too big to send; use the GitHub issue", "o pacote e grande demais; usa a issue do GitHub"));
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    var req = (HttpWebRequest)WebRequest.Create(ReportEndpoint);
                    req.Method = "POST";
                    req.ContentType = "application/zip";
                    req.UserAgent = "Julias-Launcher";
                    req.Timeout = 60000;
                    req.Headers["X-VI-Id"] = viId;
                    req.Headers["X-VI-Kind"] = game ? "game" : "launcher";
                    if (open) req.Headers["X-VI-Public"] = "1";
                    req.ContentLength = data.Length;
                    using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                    string answer;
                    using (var r = (HttpWebResponse)req.GetResponse())
                    using (var rd = new StreamReader(r.GetResponseStream())) answer = rd.ReadToEnd();
                    var n = System.Text.RegularExpressions.Regex.Match(answer, @"""n""\s*:\s*(\d+)").Groups[1].Value;
                    // The public issue's address, when the box opened one (it answers {"n":…, "issue":"https://github.com/…"}).
                    var m = System.Text.RegularExpressions.Regex.Match(answer, @"""issue""\s*:\s*""(https://github\.com/[^""]+)""");
                    issue = m.Success ? m.Groups[1].Value : null;
                    said = issue != null
                        ? string.Format(L("Report #{0} sent. Its public bug report is on GitHub: {1}\r\n\r\nYour hardware ID is {2} (copied).",
                                          "Relatorio n.o {0} enviado. O relatorio publico esta no GitHub: {1}\r\n\r\nO teu ID de hardware e {2} (copiado).",
                                          "Rapport n° {0} envoyé. Son rapport public est sur GitHub : {1}\r\n\r\nTon ID matériel est {2} (copié)."), n, issue, viId)
                        : string.Format(L("Sent to edupode: report #{0}.\r\n\r\nYour hardware ID is {1} (copied). Paste it on Discord, in \"{2}\", so edupode can find your reports.",
                                          "Enviado ao edupode: relatorio n.o {0}.\r\n\r\nO teu ID de hardware e {1} (copiado). Cola-o no Discord, em \"{2}\", para o edupode encontrar os teus relatorios."), n, viId, DiscordChannel);
                    sent = true;
                }
                catch (WebException e)
                {
                    var r = e.Response as HttpWebResponse;
                    said = r != null && (int)r.StatusCode == 429
                        ? L("Too many reports this hour: try again later, or use the GitHub issue.", "Demasiados relatorios nesta hora: tenta mais tarde, ou usa a issue do GitHub.")
                        : L("Could not send the report: ", "Nao deu para enviar o relatorio: ") + e.Message;
                    if (r != null) r.Close();
                }
                catch (Exception e) { said = L("Could not send the report: ", "Nao deu para enviar o relatorio: ") + e.Message; }
                SafeLog(said);
                try
                {
                    BeginInvoke(new Action(() => {
                        if (sent) { try { Clipboard.SetText(viId); } catch (Exception) { } }
                        if (sent && issue != null)
                        {
                            if (MessageBox.Show(this, said + L("\r\n\r\nOpen it now?", "\r\n\r\nAbrir agora?", "\r\n\r\nL'ouvrir maintenant ?"), "Julia's Launcher", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                                OpenUrl(issue);
                        }
                        else if (sent && MessageBox.Show(this, said + L("\r\n\r\nOpen Discord now?", "\r\n\r\nAbrir o Discord agora?"), "Julia's Launcher", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                            OpenUrl(DiscordInvite);
                        else if (!sent) MessageBox.Show(this, said, "Julia's Launcher");
                    }));
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        // The package's text files whole and the last `tail` bytes of each log, zipped in memory.
        static byte[] CompactZip(string dir, int tail)
        {
            using (var mem = new MemoryStream())
            {
                using (var z = new ZipArchive(mem, ZipArchiveMode.Create, true))
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        var bytes = File.ReadAllBytes(f);
                        if (f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && bytes.Length > tail)
                            bytes = bytes.Skip(bytes.Length - tail).ToArray();
                        var e = z.CreateEntry(Path.GetFileName(f), CompressionLevel.Optimal);
                        using (var s = e.Open()) s.Write(bytes, 0, bytes.Length);
                    }
                return mem.ToArray();
            }
        }

        // A new issue on edupode's repository, filled in through the address (title, body, label): GitHub
        // opens it for the player to attach the zip and submit. The summary is already scrubbed of the user
        // name; the address stays under the length browsers and GitHub take.
        static string IssueUrl(bool game, List<string> ticked, string said, string summary, string zipName)
        {
            var first = ticked.Count > 0 ? ticked[0] : said.Length > 0 ? said : (game ? "Game problem" : "Launcher problem");
            if (first.Length > 70) first = first.Substring(0, 70) + "...";
            var title = "[" + (game ? "game" : "launcher") + "] " + first;
            var text = new StringBuilder();
            text.AppendLine("<!-- Drag " + zipName + " from your Desktop into this box before submitting. -->");
            text.AppendLine("**Package:** drag `" + zipName + "` (on your Desktop) here.");
            text.AppendLine();
            text.AppendLine("```text");
            text.AppendLine(summary.Length > 4500 ? summary.Substring(0, 4500) + "\n..." : summary.TrimEnd());
            text.AppendLine("```");
            return "https://github.com/edupode/cold-project-vi/issues/new?labels=" + Uri.EscapeDataString(game ? "bug,game" : "bug,launcher")
                + "&title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(text.ToString());
        }

        // Paths name the player (C:\Users\<name>): the name is taken out.
        static string Scrub(string text)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var t = (text ?? "").Replace(home, "%USERPROFILE%");
            // Other spellings of the profile path (C:/Users/<name>, a short name); a bare word is left
            // alone (the name may be part of other words).
            return System.Text.RegularExpressions.Regex.Replace(t, @"(?i)([\\/]Users[\\/])[^\\/\r\n""']+", "$1<user>");
        }

        // At most the last 20 MB of a log, scrubbed.
        static void CopyScrubbed(string from, string to)
        {
            try
            {
                if (!File.Exists(from)) return;
                using (var f = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (f.Length > (20L << 20)) f.Seek(-(20L << 20), SeekOrigin.End);
                    File.WriteAllText(to, Scrub(new StreamReader(f).ReadToEnd()));
                }
            }
            catch (Exception) { }
        }
    }
}
