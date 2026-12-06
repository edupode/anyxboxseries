// Julia's Launcher: a standard log of each game, sent when the game closes. On unless the player turned it off
// (edupode, 29/11/2026: every player's logs, to find what breaks on PCs we do not have): launcher.ini's
// share_logs=0 is off, and stays so, also a no given to an earlier text. Once, before a game, a window says it is
// on, what is sent and why (share_logs_v=3 once seen); turning it off there or on Hardware & ID first says why it
// helps, and "Turn off anyway" can be pressed after 5 seconds. Apart from hardware sharing (which never sends logs).
// The package is small and the same every time: a summary (hardware, preset, options, how long the game ran,
// how it ended) and the last part of the session's log, the user name taken out of every path. It goes to
// the same private report box as "Send errors" (POST /v1/report, kind "session"), read by edupode and the
// project's team (server/hardware-worker/src/team.js).
using System;
using System.Collections.Generic;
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
        const int SessionTail = 256 * 1024;

        const string LogsConsent = "3";

        // On unless the player turned them off.
        bool SessionLogsOn { get { return ReadSetting("share_logs") != "0"; } }

        static Form LogsWindow(string title, int height, Icon icon)
        {
            return new Form { Text = title, ClientSize = new Size(660, height), BackColor = Theme.Back, ForeColor = Theme.Text,
                Font = Theme.Ui(9.75f), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Icon = icon };
        }

        // Once, before a game: the logs are on, what is sent and why; keep them on or turn them off.
        void AskSessionLogs()
        {
            if (ReadSetting("share_logs") == "0" || ReadSetting("share_logs_v") == LogsConsent) return;
            var f = LogsWindow(L("Game logs", "Logs do jogo", "Logs du jeu"), 470, Icon);
            f.Controls.Add(new Heading(L("Game logs are on: they make the game better for everyone", "As logs do jogo estao ligadas: tornam o jogo melhor para todos", "Les logs du jeu sont activés : ils rendent le jeu meilleur pour tous")) { Location = new Point(20, 16), Width = 620 });
            var text = new Label { Location = new Point(20, 50), Size = new Size(620, 340), ForeColor = Theme.Text, BackColor = Theme.Back };
            text.Text = string.Join("\r\n", Pt ? new[] {
                "Quando o jogo fecha, o Julia's Launcher envia ao edupode uma log padrao dessa sessao.",
                "",
                "PORQUE AJUDA",
                "   As logs mostram onde o jogo fica lento, que shaders falham e porque fecha, em PCs que nao",
                "   temos. E assim que as proximas otimizacoes sao escolhidas, para todos os jogadores.",
                "",
                "O QUE E ENVIADO, CADA VEZ QUE O JOGO FECHA",
                "   Um resumo (placa grafica, processador, RAM, Windows, predefinicao e opcoes, quanto tempo",
                "   correu, como acabou) e a parte final da log do jogo (cerca de 256 KB).",
                "   O teu nome de utilizador e tirado de todos os caminhos. Leem as logs o edupode e a equipa do",
                "   projeto (os colaboradores do felicienradio/cold-project-vi); cada leitura fica registada.",
                "",
                "NUNCA E ENVIADO",
                "   Os teus ficheiros, os teus saves, o teu IP.",
                "",
                "Podes desligar aqui ou quando quiseres em Hardware e ID.",
            } : Fr ? new[] {
                "Quand le jeu se ferme, Julia's Launcher envoie à edupode un log standard de la partie.",
                "",
                "POURQUOI ÇA AIDE",
                "   Les logs montrent où le jeu ralentit, quels shaders échouent et pourquoi il se ferme, sur des PC",
                "   que nous n'avons pas. C'est ainsi que les prochaines optimisations sont choisies, pour tous.",
                "",
                "CE QUI EST ENVOYÉ, À CHAQUE FERMETURE DU JEU",
                "   Un résumé (carte graphique, processeur, RAM, Windows, préréglage et options, durée de la",
                "   partie, comment elle a fini) et la fin du log du jeu (environ 256 Ko).",
                "   Ton nom d'utilisateur est retiré de tous les chemins. Les logs sont lus par edupode et l'équipe",
                "   du projet (les collaborateurs de felicienradio/cold-project-vi) ; chaque lecture est enregistrée.",
                "",
                "JAMAIS ENVOYÉ",
                "   Tes fichiers, tes sauvegardes, ton adresse IP.",
                "",
                "Tu peux les désactiver ici ou à tout moment dans Matériel et ID.",
            } : new[] {
                "When the game closes, Julia's Launcher sends edupode a standard log of that game.",
                "",
                "WHY IT HELPS",
                "   Logs show where the game slows down, which shaders fail and why it closes, on PCs we do not",
                "   have. That is how the next optimizations are chosen, for every player.",
                "",
                "WHAT IS SENT, EACH TIME THE GAME CLOSES",
                "   A summary (graphics card, processor, RAM, Windows, preset and options, how long the game ran,",
                "   how it ended) and the last part of the game's log (about 256 KB).",
                "   Your user name is taken out of every path. edupode and the project's team (the collaborators",
                "   of felicienradio/cold-project-vi) read the logs; every read is recorded.",
                "",
                "NEVER SENT",
                "   Your files, your saves, your IP address.",
                "",
                "You can turn them off here, or any time on Hardware & ID.",
            });
            f.Controls.Add(text);
            var keep = new Pill { Main = true, Text = L("Keep them on", "Manter ligadas", "Les garder"), Location = new Point(20, 408), Size = new Size(250, 42) };
            var off = new Pill { Text = L("Turn off", "Desligar", "Désactiver"), Location = new Point(280, 412), Size = new Size(160, 34) };
            bool answered = false;
            keep.Click += (s, e) => { answered = true; SetSessionLogs(true); f.Close(); };
            off.Click += (s, e) => { if (!ConfirmLogsOff(f)) return; answered = true; SetSessionLogs(false); f.Close(); };
            // Closed with its X: seen, and on as it was.
            f.FormClosed += (s, e) => { if (!answered) SetSessionLogs(true); };
            f.Controls.Add(keep); f.Controls.Add(off);
            f.ShowDialog(this);
        }

        // Before the logs are turned off: why they help; "Turn off anyway" after 5 seconds. True to turn them off.
        bool ConfirmLogsOff(IWin32Window owner)
        {
            const int wait = 5;
            var f = LogsWindow(L("Turn off game logs?", "Desligar as logs do jogo?", "Désactiver les logs du jeu ?"), 300, Icon);
            f.Controls.Add(new Heading(L("Turn off game logs?", "Desligar as logs do jogo?", "Désactiver les logs du jeu ?")) { Location = new Point(20, 16), Width = 620 });
            f.Controls.Add(new Label { Location = new Point(20, 54), Size = new Size(620, 170), ForeColor = Theme.Text, BackColor = Theme.Back,
                Text = string.Join("\r\n", Pt ? new[] {
                    "As logs sao a forma de vermos o que corre mal em PCs como o teu: FPS baixos, texturas,",
                    "engasgos, o jogo a fechar. Cada log ajuda a melhorar a gameplay para todos os jogadores,",
                    "tambem para ti.",
                    "",
                    "Nao levam os teus ficheiros, saves nem IP, e o teu nome de utilizador e tirado.",
                } : Fr ? new[] {
                    "Les logs sont notre seul moyen de voir ce qui ne va pas sur des PC comme le tien : FPS bas,",
                    "textures, saccades, le jeu qui se ferme. Chaque log aide à améliorer le jeu pour tous les",
                    "joueurs, toi aussi.",
                    "",
                    "Ni tes fichiers, ni tes sauvegardes, ni ton IP, et ton nom d'utilisateur est retiré.",
                } : new[] {
                    "Logs are how we see what goes wrong on PCs like yours: low FPS, textures, stutters, the game",
                    "closing. Each log helps make the gameplay better for every player, you too.",
                    "",
                    "They never carry your files, saves or IP, and your user name is taken out.",
                }) });
            var keep = new Pill { Main = true, Text = L("Keep them on", "Manter ligadas", "Les garder"), Location = new Point(20, 238), Size = new Size(250, 42) };
            var off = new Pill { Location = new Point(280, 242), Size = new Size(220, 34), Enabled = false };
            Func<int, string> offText = left => left > 0
                ? L("Turn off anyway", "Desligar mesmo assim", "Désactiver quand même") + " (" + left + ")"
                : L("Turn off anyway", "Desligar mesmo assim", "Désactiver quand même");
            int remaining = wait;
            off.Text = offText(remaining);
            var tick = new System.Windows.Forms.Timer { Interval = 1000 };
            tick.Tick += (s, e) => { remaining--; off.Text = offText(remaining); if (remaining <= 0) { tick.Stop(); off.Enabled = true; } };
            bool turnOff = false;
            keep.Click += (s, e) => f.Close();
            off.Click += (s, e) => { turnOff = true; f.Close(); };
            f.FormClosed += (s, e) => tick.Dispose();
            f.Controls.Add(keep); f.Controls.Add(off);
            tick.Start();
            f.ShowDialog(owner);
            return turnOff;
        }

        void SetSessionLogs(bool on)
        {
            WriteSetting("share_logs", on ? "1" : "0");
            WriteSetting("share_logs_v", LogsConsent);
            if (logsBox != null && logsBox.Checked != on) logsBox.Checked = on;
            Log(on ? L("Game logs: one is sent to edupode when each game closes. Thank you!", "Logs do jogo: uma e enviada ao edupode quando cada jogo fecha. Obrigado!", "Logs du jeu : un est envoyé à edupode à la fin de chaque partie. Merci !")
                   : L("Game logs are not sent.", "As logs do jogo nao sao enviadas.", "Les logs du jeu ne sont pas envoyés."));
        }

        // The player's problem marks (Numpad/Alt + 1-9) and the engine's own HITCH and FPS DROP lines, from the whole
        // log: the summary always arrives whole, while the log sent is only its end (victory-gpu host/marks.rs).
        // Whether the player closed the game's window (the engine notes "window closed: suspending the title"): it
        // can end with code 1 when the title's DLLs do not let go in time, which is no error of the engine's.
        internal static bool ClosedByPlayer(string log)
        {
            if (string.IsNullOrEmpty(log) || !File.Exists(log)) return false;
            try
            {
                using (var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    // The end of the log is enough: the line is among the last ones.
                    if (f.Length > 1 << 20) f.Seek(-(1 << 20), SeekOrigin.End);
                    using (var r = new StreamReader(f))
                        return r.ReadToEnd().Contains("window closed: suspending the title");
                }
            }
            catch (Exception) { return false; }
        }

        static string ProblemMarks(string log)
        {
            if (string.IsNullOrEmpty(log) || !File.Exists(log)) return "";
            var kinds = new SortedDictionary<string, int>();
            var marks = new List<string>();
            int hitches = 0, hitchFrames = 0, drops = 0;
            double longest = 0;
            // The engine's 5-second frame lines in play (1,500 draws a frame and more, after the first 90 s), from
            // the whole log: the log sent is only its end, a few seconds of play when the engine says much.
            var fps = new List<double>(); var prep = new List<double>(); var gpu = new List<double>(); var draws = new List<double>();
            DateTime first = DateTime.MinValue;
            var frameLine = new System.Text.RegularExpressions.Regex(@"(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)\.\d+Z\s+INFO victory_gpu::host: ([\d.]+) fps, [\d.]+ ms/frame \(([\d.]+) preparing.*?; ([\d.]+) on the GPU.*?(\d+) draws/frame");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                using (var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(f))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        int at = line.IndexOf("MARK ", StringComparison.Ordinal);
                        if (at >= 0 && line.Contains("a player's mark"))
                        {
                            var text = System.Text.RegularExpressions.Regex.Replace(line.Substring(at), @"\x1b\[[0-9;]*m", "");
                            var m = System.Text.RegularExpressions.Regex.Match(text, @"^MARK (\d) ([A-Z ]+?) at");
                            if (m.Success) { var k = m.Groups[1].Value + " " + m.Groups[2].Value; int n; kinds.TryGetValue(k, out n); kinds[k] = n + 1; }
                            marks.Add(text.Length > 200 ? text.Substring(0, 200) : text);
                            continue;
                        }
                        if (line.Contains(" fps, ") && line.Contains("victory_gpu::host"))
                        {
                            var fm = frameLine.Match(System.Text.RegularExpressions.Regex.Replace(line, @"\[[0-9;]*m", ""));
                            DateTime t;
                            if (fm.Success && DateTime.TryParse(fm.Groups[1].Value, inv, System.Globalization.DateTimeStyles.None, out t))
                            {
                                if (first == DateTime.MinValue) first = t;
                                double d = double.Parse(fm.Groups[5].Value, inv);
                                if ((t - first).TotalSeconds >= 90 && d >= 1500)
                                {
                                    fps.Add(double.Parse(fm.Groups[2].Value, inv)); prep.Add(double.Parse(fm.Groups[3].Value, inv));
                                    gpu.Add(double.Parse(fm.Groups[4].Value, inv)); draws.Add(d);
                                }
                            }
                            continue;
                        }
                        if (line.Contains("HITCH at "))
                        {
                            hitches++;
                            var fm = System.Text.RegularExpressions.Regex.Match(line, @": (\d+) frames over");
                            int frames;
                            hitchFrames += fm.Success && int.TryParse(fm.Groups[1].Value, out frames) ? frames : 1;
                            var m = System.Text.RegularExpressions.Regex.Match(line, @"the longest (\d+) ms");
                            double ms;
                            if (m.Success && double.TryParse(m.Groups[1].Value, out ms) && ms > longest) longest = ms;
                        }
                        else if (line.Contains("FPS DROP at ")) drops++;
                    }
                }
            }
            catch (Exception) { return ""; }
            var sb = new StringBuilder();
            sb.AppendLine("Problem marks: " + (kinds.Count == 0 ? "none" : string.Join(", ", kinds.Select(kv => kv.Key + " x" + kv.Value).ToArray())));
            sb.AppendLine(string.Format("Hitches: {0} frames in {1} lines (the longest {2:0} ms)   FPS drops: {3}", hitchFrames, hitches, longest, drops));
            Func<List<double>, double, double> pick = (v, q) => { var o = v.OrderBy(x => x).ToList(); return o[Math.Min(o.Count - 1, (int)(q * o.Count))]; };
            if (fps.Count >= 3)
                sb.AppendLine(string.Format(inv, "FPS in play: median {0:0.0}, slowest 5% {1:0.0}, best 5% {2:0.0} ({3} lines)   CPU preparing {4:0} ms, GPU {5:0.0} ms, {6:0} draws a frame",
                    pick(fps, 0.5), pick(fps, 0.05), pick(fps, 0.95), fps.Count, pick(prep, 0.5), pick(gpu, 0.5), pick(draws, 0.5)));
            else sb.AppendLine("FPS in play: not enough (" + fps.Count + " lines)");
            foreach (var m in marks.Skip(Math.Max(0, marks.Count - 20))) sb.AppendLine("  " + m);
            return sb.ToString();
        }

        OptionCard logsBox;

        // The switch on Hardware & ID, under hardware sharing.
        int SessionLogsSection(Panel page, int X, int y, int W)
        {
            logsBox = new OptionCard { Text = L("Send a log of each game to edupode", "Enviar uma log de cada jogo ao edupode", "Envoyer un log de chaque partie à edupode"),
                Line = L("When the game closes: a summary and the end of its log, your user name taken out. Read by edupode and the project's team.", "Quando o jogo fecha: um resumo e o fim da log, sem o teu nome de utilizador. Lida pelo edupode e pela equipa do projeto.", "À la fermeture du jeu : un résumé et la fin du log, sans ton nom d'utilisateur. Lu par edupode et l'équipe du projet."),
                Location = new Point(X, y), Size = new Size(W, 58), Checked = SessionLogsOn };
            logsBox.CheckedChanged += (s, e) => {
                if (logsBox.Checked == SessionLogsOn) return;
                // Turning them off first says why they help (and back on if the player keeps them).
                if (logsBox.Checked || ConfirmLogsOff(this)) SetSessionLogs(logsBox.Checked);
                else logsBox.Checked = true;
            };
            page.Controls.Add(logsBox);
            return y + 66;
        }

        // After a game: the package, sent in the background. Nothing is shown unless it was asked for.
        void SendSessionLog(string log, int code, DateTime started, DateTime ended)
        {
            if (!SessionLogsOn) return;
            string summary;
            try { summary = SessionSummary(code, started, ended, log); }
            catch (Exception) { return; }
            var hwNow = hw;
            new Thread(() => {
                try
                {
                    // (Read here, not before the thread: this can be the thread that waits for the game, and it must not throw.)
                    var viId = (hwNow ?? ReadHardware()).Id;
                    // With the pictures first; a report box that still takes 400 KB (before 0.3.52) answers 413, and the
                    // log goes again without them.
                    foreach (var withPhotos in new[] { true, false })
                    {
                        byte[] data;
                        using (var mem = new MemoryStream())
                        {
                            using (var z = new ZipArchive(mem, ZipArchiveMode.Create, true))
                            {
                                Put(z, "summary.txt", Encoding.UTF8.GetBytes(summary));
                                Put(z, Path.GetFileName(log), Encoding.UTF8.GetBytes(Scrub(Tail(log, SessionTail))));
                                // The pictures of this game's problem marks, at most three (the last ones), small JPEGs.
                                int k = 0;
                                if (withPhotos)
                                    foreach (var p in MarkPhotos(started, ended, 3))
                                    {
                                        var jpg = PhotoJpeg(p);
                                        if (jpg != null) Put(z, "photo-" + (++k) + "-" + Path.GetFileNameWithoutExtension(p) + ".jpg", jpg);
                                    }
                            }
                            data = mem.ToArray();
                        }
                        if (data.Length > MaxSessionUpload) continue;
                        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                        var req = (HttpWebRequest)WebRequest.Create(ReportEndpoint);
                        req.Method = "POST";
                        req.ContentType = "application/zip";
                        req.UserAgent = "Julias-Launcher";
                        req.Timeout = 60000;
                        req.Headers["X-VI-Id"] = viId;
                        req.Headers["X-VI-Kind"] = "session";
                        req.ContentLength = data.Length;
                        try
                        {
                            using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                            using (var r = (HttpWebResponse)req.GetResponse()) { }
                        }
                        catch (WebException e)
                        {
                            var r = e.Response as HttpWebResponse;
                            bool tooBig = r != null && (int)r.StatusCode == 413;
                            if (r != null) r.Close();
                            if (tooBig && withPhotos) continue;
                            throw;
                        }
                        break;
                    }
                    SafeLog(L("Game log sent to edupode.", "Log do jogo enviada ao edupode.", "Log du jeu envoyé à edupode."));
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        // What the report box takes for a game's log (server/hardware-worker MAX_SESSION).
        const int MaxSessionUpload = 1000 * 1024;

        // Where the game saves a picture of each problem mark (VICTORY_MARK_SHOTS); pictures older than 14 days go.
        string PhotosDir()
        {
            var dir = Path.Combine(dataRoot, "photos");
            try
            {
                Directory.CreateDirectory(dir);
                foreach (var p in Directory.GetFiles(dir))
                    if (File.GetLastWriteTime(p) < DateTime.Now.AddDays(-14)) File.Delete(p);
            }
            catch (Exception) { }
            return dir;
        }

        // The pictures of problem marks taken between `from` and `to`, the last `most` of them, oldest first.
        List<string> MarkPhotos(DateTime from, DateTime to, int most)
        {
            try
            {
                return Directory.GetFiles(PhotosDir(), "mark-*.png")
                    .Where(p => { var t = File.GetLastWriteTime(p); return t >= from.AddSeconds(-5) && t <= to.AddSeconds(30); })
                    .OrderBy(File.GetLastWriteTime).Reverse().Take(most).Reverse().ToList();
            }
            catch (Exception) { return new List<string>(); }
        }

        // A picture as a JPEG at most 960 pixels wide (about 60-120 KB), for a report; null if it cannot be read.
        static byte[] PhotoJpeg(string path)
        {
            try
            {
                using (var src = Image.FromFile(path))
                {
                    double k = Math.Min(1.0, 960.0 / src.Width);
                    int w = Math.Max(1, (int)(src.Width * k)), h = Math.Max(1, (int)(src.Height * k));
                    using (var bmp = new Bitmap(w, h))
                    {
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.DrawImage(src, 0, 0, w, h);
                        }
                        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                        var ps = new EncoderParameters(1);
                        ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
                        using (var mem = new MemoryStream())
                        {
                            bmp.Save(mem, codec, ps);
                            return mem.ToArray();
                        }
                    }
                }
            }
            catch (Exception) { return null; }
        }

        static void Put(ZipArchive z, string name, byte[] bytes)
        {
            var e = z.CreateEntry(name, CompressionLevel.Optimal);
            using (var s = e.Open()) s.Write(bytes, 0, bytes.Length);
        }

        static string Tail(string file, int bytes)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (f.Length > bytes) f.Seek(-bytes, SeekOrigin.End);
                    return new StreamReader(f).ReadToEnd();
                }
            }
            catch (Exception) { return ""; }
        }

        // The same first lines as an error report, and how the game went.
        string SessionSummary(int code, DateTime started, DateTime ended, string log = null)
        {
            var h = hw ?? ReadHardware();
            string options = "", folder = null;
            Invoke(new Action(() => {
                options = string.Join("\r\n", Environment2().Where(kv => kv.Key != "VICTORY_GAME_DIR").Select(kv => kv.Key + "=" + kv.Value).ToArray());
                folder = gameBox.Text.Trim();
            }));
            var sb = new StringBuilder();
            sb.AppendLine("Julia's Launcher game log");
            sb.AppendLine("ID: " + h.Id);
            sb.AppendLine("Kind: session");
            sb.AppendLine("Launcher: v" + Updater.Version + "   Engine: " + EngineName + "   Preset: " + PresetKey + "   Output: " + OutputHeight + "p");
            sb.AppendLine("GPU: " + h.Gpu + " (" + h.VramMb / 1024 + " GB, driver " + h.Driver + ")   " + RebarText() + "   VIctory runs on: " + probeAdapter);
            sb.AppendLine("CPU: " + h.Cpu + "   RAM: " + h.RamGb + " GB   Board: " + h.BoardMaker + " " + h.Board);
            sb.AppendLine("Windows: " + h.Os + "   Disk: " + h.Disk + (h.Laptop ? "   laptop" : ""));
            sb.AppendLine("Shaders cached: " + shaderFiles);
            // The launcher's own measures (from 0.3.52): the PC test and the frame generation the game ran with.
            sb.AppendLine("PC test: " + (pcTest != null ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} (one core {1:0}, all cores {2:0}, copies {3:0.0} GB/s; edupode's PC = 100)", pcTest.Score, pcTest.Single, pcTest.Multi, pcTest.Copy) : "not run")
                + "   Frame generation: " + (lastFrameGen ?? "?") + "   Automatic settings: " + (AutoOn ? "on" : "off") + "   Logical cores: " + Environment.ProcessorCount);
            sb.AppendLine(ExeLine());
            sb.AppendLine(GameFolderListing(folder, false));
            if (dumpWarning != null) sb.AppendLine("Incomplete game: " + dumpWarning);
            sb.Append(ProblemMarks(log));
            sb.AppendLine(string.Format("Played: {0:0.0} min   Ended: {1}", (ended - started).TotalMinutes, code == 0 ? "normally (code 0)" : ClosedByPlayer(log) ? "closed by the player (code " + code + ")" : RanOutOfMemory(log) ? "out of memory, RAM plus virtual memory (code " + code + ")" : "with an error (code " + code + ")"));
            return Scrub(sb.ToString()) + "\r\nOptions:\r\n" + Scrub(options);
        }
    }
}
