// Julia's Launcher: the Custom preset (Advanced Tweaks) and its profile codes. A code ("VI1-...") is the
// profile's values, each held to the values the page offers, with a checksum: a pasted code can set
// nothing else and runs nothing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    class CustomProfile
    {
        public string Scale = "0.6666667";
        public int TextureMax = 2048, CardBuffersMb = 1536, RipeBlocks = 4, StageMb = 384, Fps = 60;
        public bool Guards, LevelsOnDemand;
        // The game's own quality settings (VIctory-Hydra's switches, victory_loader::engine): "0" leaves the game's.
        public string Shadows = "0", Lod = "0", Cull = "0", Volumetric = "0";
        // The engine's switches chosen on the page (Flags.cs), by key; a key not here is left as the preset sets it.
        public SortedDictionary<string, string> Flags = new SortedDictionary<string, string>();
        // People and traffic around (VICTORY_DENSITY, %); -1: as the Play page has it.
        public int Density = -1;

        // What each value may be (the page's choices); a code with anything else is refused.
        public static readonly string[] Scales = { "1.0", "0.85", "0.75", "0.6666667", "0.6", "0.5", "0.45", "0.4", "0.35" };
        public static readonly int[] TextureMaxes = { 0, 2048, 1024, 512, 256 };
        public static readonly int[] Buffers = { 256, 512, 768, 1024, 1536, 2048, 3072, 4096 };
        public static readonly int[] Ripes = { 1, 2, 4, 6 };
        public static readonly int[] Stages = { 32, 64, 128, 256, 384, 512 };
        // 30: the game's own clock; 1000: no cap.
        public static readonly int[] Fpses = { 30, 40, 45, 60, 120, 1000 };
        public static readonly string[] ShadowSizes = { "0", "1", "2" };      // the game's, 1280 px, 1024 px
        public static readonly string[] Lods = { "0", "0.35", "0.25" };       // the game's, nearer, nearest
        public static readonly string[] Culls = { "0", "2", "3" };            // the game's, fewer, far fewer small objects
        public static readonly string[] Volumetrics = { "0", "1" };           // the game's, 128 px

        public CustomProfile Copy()
        {
            var c = (CustomProfile)MemberwiseClone();
            c.Flags = new SortedDictionary<string, string>(Flags);
            return c;
        }

        public string Text()
        {
            var text = string.Format("s={0};t={1};b={2};r={3};g={4};f={5};m={6};l={7}", Scale, TextureMax, CardBuffersMb, RipeBlocks, StageMb, Fps, Guards ? 1 : 0, LevelsOnDemand ? 1 : 0);
            // The game's settings only when changed: a code that leaves them is the same as before 0.3.27, which
            // older launchers still read.
            if (Shadows != "0") text += ";sh=" + Shadows;
            if (Lod != "0") text += ";lo=" + Lod;
            if (Cull != "0") text += ";cu=" + Cull;
            if (Volumetric != "0") text += ";vo=" + Volumetric;
            if (Density >= 0) text += ";d=" + Density;
            // The switches (from 0.3.57), "x." and the key without VICTORY_; only those set to something.
            foreach (var kv in Flags.Where(kv => kv.Value != VIctoryLauncher.Flags.AsPreset))
                text += ";x." + kv.Key.Substring("VICTORY_".Length) + "=" + kv.Value;
            return text;
        }

        static string Check(string body)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.ASCII.GetBytes(body)).Take(3).Select(b => b.ToString("x2")).ToArray());
        }

        public string Code()
        {
            var body = Convert.ToBase64String(Encoding.ASCII.GetBytes(Text())).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "VI1-" + body + "-" + Check(body);
        }

        // The profile a code holds, or null with the reason.
        public static CustomProfile FromCode(string code, out string why)
        {
            why = null;
            code = (code ?? "").Trim();
            var parts = code.Split('-');
            if (parts.Length < 3 || parts[0] != "VI1") { why = "not a VI1 profile code"; return null; }
            var check = parts[parts.Length - 1];
            var body = string.Join("-", parts.Skip(1).Take(parts.Length - 2).ToArray());
            if (Check(body) != check) { why = "the code is damaged (checksum)"; return null; }
            string text;
            try
            {
                var b64 = body.Replace('-', '+').Replace('_', '/');
                while (b64.Length % 4 != 0) b64 += "=";
                text = Encoding.ASCII.GetString(Convert.FromBase64String(b64));
            }
            catch (Exception) { why = "the code is damaged"; return null; }
            return FromText(text, out why);
        }

        public static CustomProfile FromText(string text, out string why)
        {
            why = null;
            var p = new CustomProfile();
            foreach (var pair in (text ?? "").Split(';'))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0].StartsWith("x."))
                {
                    // Only a switch of the list, and only one of its values: a code still sets nothing else.
                    var flag = VIctoryLauncher.Flags.Find("VICTORY_" + kv[0].Substring(2));
                    if (flag == null || !flag.Allows(kv[1])) { why = "unknown switch " + kv[0].Substring(2); return null; }
                    p.Flags[flag.Key] = kv[1];
                    continue;
                }
                int n;
                bool num = int.TryParse(kv[1], out n);
                switch (kv[0])
                {
                    case "s": if (!Scales.Contains(kv[1])) { why = "unknown resolution"; return null; } p.Scale = kv[1]; break;
                    case "t": if (!num || !TextureMaxes.Contains(n)) { why = "unknown texture size"; return null; } p.TextureMax = n; break;
                    case "b": if (!num || !Buffers.Contains(n)) { why = "unknown buffer size"; return null; } p.CardBuffersMb = n; break;
                    case "r": if (!num || !Ripes.Contains(n)) { why = "unknown value"; return null; } p.RipeBlocks = n; break;
                    case "g": if (!num || !Stages.Contains(n)) { why = "unknown value"; return null; } p.StageMb = n; break;
                    case "f": if (!num || !Fpses.Contains(n)) { why = "unknown FPS clock"; return null; } p.Fps = n; break;
                    case "m": p.Guards = kv[1] == "1"; break;
                    case "l": p.LevelsOnDemand = kv[1] == "1"; break;
                    case "sh": if (!ShadowSizes.Contains(kv[1])) { why = "unknown shadow size"; return null; } p.Shadows = kv[1]; break;
                    case "lo": if (!Lods.Contains(kv[1])) { why = "unknown detail distance"; return null; } p.Lod = kv[1]; break;
                    case "cu": if (!Culls.Contains(kv[1])) { why = "unknown value"; return null; } p.Cull = kv[1]; break;
                    case "vo": if (!Volumetrics.Contains(kv[1])) { why = "unknown value"; return null; } p.Volumetric = kv[1]; break;
                    case "d": if (!num || n < 0 || n > 100) { why = "unknown density"; return null; } p.Density = n; break;
                    default: why = "unknown setting " + kv[0]; return null;
                }
            }
            return p;
        }
    }

    partial class LauncherForm
    {
        CustomProfile custom = new CustomProfile();
        ComboBox cScale, cTex, cBuf, cRipe, cStage, cFps, cShadows, cLod, cCull, cVol;
        CheckBox cGuards, cLevels;
        ComboBox cQuality;
        TrackBar cDensityBar;
        NumericUpDown cDensityNum;
        // The graphics quality choices: the game's four settings each sets (shadows, detail distance, small objects,
        // light in the air); the last, "your own", sets nothing.
        static readonly string[][] Qualities = {
            new[] { "0", "0", "0", "0" }, new[] { "0", "0", "2", "0" }, new[] { "1", "0", "2", "0" },
            new[] { "1", "0.35", "2", "1" }, new[] { "2", "0.25", "3", "1" },
        };
        TextBox pasteBox, codeBox;
        bool fillingCustom;

        string CustomTag()
        {
            double sc;
            double.TryParse(custom.Scale, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sc);
            return sc < 0.999 ? (int)Math.Round(1080 * sc) + "p" : "1080p";
        }

        void LoadCustom()
        {
            string why;
            var p = CustomProfile.FromText(ReadSetting("custom"), out why);
            if (p != null) custom = p;
        }

        void SaveCustom() { WriteSetting("custom", custom.Text()); }

        // The player's values over the preset's (Environment2 calls it last).
        void ApplyCustom(Dictionary<string, string> e)
        {
            var p = custom;
            if (p.Scale == "1.0") { e.Remove("VICTORY_RENDER_SCALE"); e.Remove("VICTORY_OWN_UPSCALER"); }
            else { e["VICTORY_RENDER_SCALE"] = p.Scale; e["VICTORY_OWN_UPSCALER"] = "1"; }
            if (p.TextureMax == 0) e.Remove("VICTORY_TEXTURE_MAX"); else e["VICTORY_TEXTURE_MAX"] = p.TextureMax.ToString();
            e["VICTORY_CARD_BUFFERS_MB"] = p.CardBuffersMb.ToString();
            e["VICTORY_RIPE_BLOCKS"] = p.RipeBlocks.ToString();
            e["VICTORY_TEXTURE_STAGE_MB"] = p.StageMb.ToString();
            if (p.Fps > 30) e["VICTORY_FPS_MAX"] = p.Fps.ToString(); else e.Remove("VICTORY_FPS_MAX");
            if (p.Guards) { e.Remove("VICTORY_PRESSURE_FREE_MB"); e.Remove("VICTORY_PRESSURE_CLEAR_MB"); e.Remove("VICTORY_TEXTURE_RAM_GUARD"); }
            e["VICTORY_LEVELS_ON_DEMAND"] = p.LevelsOnDemand ? "1" : "0";
            if (p.CardBuffersMb <= 768) e.Remove("VICTORY_WINDOWS_BAR_MB");
            GameQuality(e, p.Shadows, p.Lod, p.Cull, p.Volumetric);
            if (p.Density >= 0)
            {
                if (p.Density < 100) e["VICTORY_DENSITY"] = (p.Density / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                else e.Remove("VICTORY_DENSITY");
            }
            Flags.Apply(e, p.Flags);
        }

        // The game's own quality settings (victory_loader::engine, from VIctory-Hydra): "0" leaves the game's.
        static void GameQuality(Dictionary<string, string> e, string shadows, string lod, string cull, string volumetric)
        {
            Action<string, string> put = (k, v) => { if (v == "0") e.Remove(k); else e[k] = v; };
            put("VICTORY_LOW_SHADOWS", shadows);
            put("VICTORY_LOD_SCALE", lod);
            put("VICTORY_SMALL_CULL", cull);
            put("VICTORY_LOW_VOLUMETRIC", volumetric);
        }

        Panel CustomPage()
        {
            LoadCustom();
            var page = Page();
            const int X = 40, W = 900;
            int y = PageTop(page, L("Advanced Tweaks", "Ajustes avancados", "Réglages avancés"), L("Tweaks", "Ajustes", "Réglages"), L("of your own.", "so teus.", "à toi."), null);
            var intro = Kit.Text(L("Your own values. They count when the Custom card is picked on the Play page. Lower values use less memory and give a softer picture.",
                         "Os teus proprios valores. Contam quando o cartao Personalizado esta escolhido na pagina Jogar. Valores mais baixos usam menos memoria e dao uma imagem mais suave.",
                         "Tes propres valeurs. Elles comptent quand la carte Personnalisé est choisie sur la page Jouer. Des valeurs plus basses utilisent moins de mémoire et donnent une image plus douce."),
                         Theme.Ui(9.5f), Theme.Soft, Theme.Back, X, y, W);
            page.Controls.Add(intro);
            y += intro.Height + 14;

            // The six values on one card: name, drop-down, and what it does (wrapped, never cut).
            var values = new RoundCard { Location = new Point(X, y), Width = W };
            int vy = 10;
            const int labelW = 250, comboX = 284, comboW = 230, noteX = 534;
            Func<string, string, object[], ComboBox> row = (label, note, items) => {
                var nameFont = Theme.UiBold(9.5f);
                var noteFont = Theme.Ui(9f);
                int nameH = Kit.TextH(label, nameFont, labelW), noteH = Kit.TextH(note, noteFont, W - noteX - 20);
                int h = Math.Max(48, Math.Max(nameH, noteH) + 16);
                var nm = Kit.Text(label, nameFont, Theme.Text, Theme.Card, 20, vy + (h - nameH) / 2, labelW);
                var c = new Dropdown { Location = new Point(comboX, 0), Width = comboW };
                c.Top = vy + (h - c.Face) / 2;
                c.Items.AddRange(items);
                c.SelectedIndexChanged += (s, e) => ReadCustomFromPage();
                var nt = Kit.Text(note, noteFont, Theme.Dim, Theme.Card, noteX, vy + (h - noteH) / 2, W - noteX - 20);
                values.Controls.Add(nm); values.Controls.Add(c); values.Controls.Add(nt);
                vy += h;
                return c;
            };
            cScale = row(L("World resolution", "Resolucao do mundo", "Résolution du monde"), L("rebuilt to 1080p by the game's upscaler", "reconstruida para 1080p pelo upscaler do jogo", "reconstruite en 1080p par l'upscaler du jeu"),
                new object[] { "1080p (1.0)", "918p (0.85)", "810p (0.75)", "720p (0.667)", "648p (0.6)", "540p (0.5)", "486p (0.45)", "432p (0.4)", "378p (0.35)" });
            cTex = row(L("Largest texture", "Maior textura", "Plus grande texture"), L("smaller: less video memory", "menor: menos VRAM", "plus petite : moins de VRAM"), new object[] { L("no cap", "sem limite", "sans limite"), "2048", "1024", "512", "256" });
            cBuf = row(L("Game buffers on the card", "Buffers do jogo na placa", "Tampons du jeu sur la carte"), L("more: crowds and fights hold up", "mais: multidoes e lutas aguentam melhor", "plus : foules et combats tiennent mieux"), new object[] { "256 MB", "512 MB", "768 MB", "1024 MB", "1536 MB", "2048 MB", "3072 MB", "4096 MB" });
            cRipe = row(L("Texture blocks at once", "Blocos de texturas de cada vez", "Blocs de textures à la fois"), L("fewer: less memory, more: faster", "menos: menos memoria, mais: mais rapido", "moins : moins de mémoire, plus : plus rapide"), new object[] { "1", "2", "4", "6" });
            cStage = row(L("Texture batch size", "Tamanho do lote de texturas", "Taille du lot de textures"), L("smaller: less RAM", "menor: menos RAM", "plus petit : moins de RAM"), new object[] { "32 MB", "64 MB", "128 MB", "256 MB", "384 MB", "512 MB" });
            cFps = row(L("FPS clock", "Relogio de FPS", "Horloge FPS"), L("over 30 lets the game pass 30 FPS", "acima de 30 deixa o jogo passar dos 30 FPS", "au-dessus de 30 laisse le jeu dépasser 30 FPS"), new object[] { L("30 (the game's)", "30 (o do jogo)", "30 (celle du jeu)"), "40", "45", "60", "120", L("no cap", "sem limite", "sans limite") });
            {
                // People and traffic: a slider and the number beside it.
                var nameFont = Theme.UiBold(9.5f);
                var noteFont = Theme.Ui(9f);
                const int h = 52;
                values.Controls.Add(Kit.Text(L("People and traffic", "Pessoas e transito", "Gens et circulation"), nameFont, Theme.Text, Theme.Card, 20, vy + 16, labelW));
                cDensityBar = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10, AutoSize = false, Height = 34, Location = new Point(comboX - 8, vy + 9), Width = comboW - 64, BackColor = Theme.Card };
                cDensityNum = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 5, Location = new Point(comboX + comboW - 66, vy + 13), Width = 66, BackColor = Theme.Back, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(9.5f) };
                cDensityBar.ValueChanged += (s, e) => { if (cDensityNum.Value != cDensityBar.Value) cDensityNum.Value = cDensityBar.Value; };
                cDensityNum.ValueChanged += (s, e) => { if (cDensityBar.Value != (int)cDensityNum.Value) cDensityBar.Value = (int)cDensityNum.Value; ReadCustomFromPage(); };
                values.Controls.Add(cDensityBar); values.Controls.Add(cDensityNum);
                var dn = L("% of the usual people and cars around; fewer: more FPS (mission and story people stay)", "% das pessoas e carros habituais; menos: mais FPS (as pessoas das missoes ficam)", "% des gens et voitures habituels ; moins : plus de FPS (ceux des missions restent)");
                values.Controls.Add(Kit.Text(dn, noteFont, Theme.Dim, Theme.Card, noteX, vy + (h - Kit.TextH(dn, noteFont, W - noteX - 20)) / 2, W - noteX - 20));
                vy += h;
            }
            var stock = L("The game's", "Os do jogo", "Ceux du jeu");
            cQuality = row(L("Graphics quality", "Qualidade grafica", "Qualité graphique"), L("sets the four below at once", "acerta as quatro de baixo de uma vez", "règle les quatre du dessous d'un coup"),
                new object[] { L("Console (the game's)", "Consola (a do jogo)", "Console (celle du jeu)"), L("High", "Alta", "Haute"), L("Medium", "Media", "Moyenne"), L("Low", "Baixa", "Basse"), L("Lowest", "A mais baixa", "La plus basse"), L("Your own", "A tua", "La tienne") });
            cQuality.SelectedIndexChanged += (s, e) => {
                if (fillingCustom || cQuality.SelectedIndex < 0 || cQuality.SelectedIndex >= Qualities.Length) return;
                var q = Qualities[cQuality.SelectedIndex];
                fillingCustom = true;
                cShadows.SelectedIndex = Array.IndexOf(CustomProfile.ShadowSizes, q[0]);
                cLod.SelectedIndex = Array.IndexOf(CustomProfile.Lods, q[1]);
                cCull.SelectedIndex = Array.IndexOf(CustomProfile.Culls, q[2]);
                cVol.SelectedIndex = Array.IndexOf(CustomProfile.Volumetrics, q[3]);
                fillingCustom = false;
                ReadCustomFromPage();
            };
            cShadows = row(L("Shadow size", "Tamanho das sombras", "Taille des ombres"), L("smaller: more FPS, softer shadows", "menor: mais FPS, sombras mais suaves", "plus petit : plus de FPS, ombres plus douces"),
                new object[] { stock, "1280 px", "1024 px" });
            cLod = row(L("Detail distance", "Distancia do detalhe", "Distance des détails"), L("nearer: more FPS, less detail far away", "mais perto: mais FPS, menos detalhe ao longe", "plus près : plus de FPS, moins de détails au loin"),
                new object[] { stock, L("Nearer", "Mais perto", "Plus près"), L("Nearest", "O mais perto", "Au plus près") });
            cCull = row(L("Small objects far away", "Objetos pequenos ao longe", "Petits objets au loin"), L("fewer: more FPS, emptier distance", "menos: mais FPS, distancia mais vazia", "moins : plus de FPS, lointain plus vide"),
                new object[] { stock, L("Fewer", "Menos", "Moins"), L("Far fewer", "Muito menos", "Beaucoup moins") });
            cVol = row(L("Light in the air", "Luz no ar", "Lumière dans l'air"), L("low: more FPS, coarser haze and reflections", "baixa: mais FPS, neblina e reflexos mais grosseiros", "basse : plus de FPS, brume et reflets plus grossiers"),
                new object[] { stock, L("Low", "Baixa", "Basse") });
            values.Height = vy + 10;
            page.Controls.Add(values);
            y += values.Height + 14;

            int half = (W - 10) / 2;
            var guardsTitle = L("Memory guards", "Protecoes de memoria", "Protections mémoire");
            cGuards = new OptionCard { Text = guardsTitle, Line = L("Hold texture prefetch back early (16 GB of RAM or less)", "Travam cedo o pre-carregamento de texturas (16 GB de RAM ou menos)", "Retiennent tôt le préchargement des textures (16 Go de RAM ou moins)"), Location = new Point(X, y), Size = new Size(half, 72) };
            cLevels = new OptionCard { Text = L("Texture levels on demand", "Niveis de texturas a pedido", "Niveaux de textures à la demande"), Line = L("Less video memory, more pop-in", "Menos VRAM, mais texturas a aparecer tarde", "Moins de VRAM, plus d'apparitions tardives"), Location = new Point(X + half + 10, y), Size = new Size(half, 72) };
            cGuards.CheckedChanged += (s, e) => ReadCustomFromPage();
            cLevels.CheckedChanged += (s, e) => ReadCustomFromPage();
            page.Controls.Add(cGuards); page.Controls.Add(cLevels);
            y += 72 + 18;
            y = FlagsSection(page, X, y, W);

            // The actions: play with these, back, and the presets to start from.
            var useText = L("Play with these (Custom)", "Jogar com estes (Personalizado)", "Jouer avec ceux-ci (Personnalisé)");
            var use = new Pill { Main = true, Text = useText, Size = new Size(Kit.PillW(useText, 9.5f, 230), 40) };
            use.Click += (s, e) => { ManualChoice(); SelectMode(ModeCustom); SaveSettings(); Show(PagePlay); };
            var back = new Pill { Text = L("Back to Play", "Voltar a Jogar", "Retour à Jouer"), Size = new Size(150, 40) };
            back.Click += (s, e) => Show(PagePlay);
            Func<int, string> name = k => modes[k].Name;
            var from = new Dropdown { Width = 270 };
            from.Items.Add(L("Start from a preset...", "Partir de uma predefinicao...", "Partir d'un préréglage..."));
            foreach (var k in new[] { 0, 1, 2, ModeUltraLow, 3 }) from.Items.Add(name(k));
            from.SelectedIndex = 0;
            from.SelectedIndexChanged += (s, e) => {
                if (from.SelectedIndex <= 0) return;
                var k = new[] { 0, 1, 2, ModeUltraLow, 3 }[from.SelectedIndex - 1];
                custom = PresetProfile(k);
                SaveCustom(); RefreshCustom();
                from.SelectedIndex = 0;
            };
            int ny = Kit.Row(page, X, y, W - from.Width - 10, use, back);
            from.Location = new Point(X + W - from.Width, y + (40 - from.Face) / 2);
            page.Controls.Add(from);
            y = ny + 22;

            page.Controls.Add(new Heading(L("Share a profile", "Partilhar um perfil", "Partager un profil")) { Location = new Point(X, y), Width = W });
            y += 34;
            var share = new RoundCard { Location = new Point(X, y), Width = W };
            int sy = 18;
            var copyText = L("Copy my profile", "Copiar o meu perfil", "Copier mon profil");
            var applyText = L("Apply", "Aplicar", "Appliquer");
            int btnW = Math.Max(Kit.PillW(copyText, 9.5f, 160), Kit.PillW(applyText, 9.5f, 160));
            share.Controls.Add(Kit.Text(L("My profile code:", "O meu codigo de perfil:", "Mon code de profil :"), Theme.UiBold(9f), Theme.Dim, Theme.Card, 20, sy, W - 40));
            sy += 24;
            codeBox = new TextBox { ReadOnly = true, ForeColor = Theme.Cyan, Font = Theme.Mono(9.5f) };
            Kit.Field(share, codeBox, 20, sy, W - 40 - btnW - 12);
            var copy = new Pill { Text = copyText, Size = new Size(btnW, 36), Location = new Point(W - 20 - btnW, sy) };
            copy.Click += (s, e) => { Clipboard.SetText(custom.Code()); Log(L("Profile code copied: ", "Codigo do perfil copiado: ", "Code du profil copié : ") + custom.Code()); };
            share.Controls.Add(copy);
            sy += 36 + 20;
            share.Controls.Add(Kit.Text(L("Paste a profile code here:", "Cola aqui um codigo de perfil:", "Colle un code de profil ici :"), Theme.UiBold(9f), Theme.Dim, Theme.Card, 20, sy, W - 40));
            sy += 24;
            pasteBox = new TextBox { ForeColor = Theme.Text, Font = Theme.Mono(9.5f) };
            Kit.Field(share, pasteBox, 20, sy, W - 40 - btnW - 12);
            var apply = new Pill { Main = true, Text = applyText, Size = new Size(btnW, 36), Location = new Point(W - 20 - btnW, sy) };
            apply.Click += (s, e) => ApplyPasted();
            share.Controls.Add(apply);
            sy += 36 + 14;
            var shareNote = Kit.Text(L("A code only holds the values on this page; the launcher shows what changes before it applies one.", "Um codigo so tem os valores desta pagina; o launcher mostra o que muda antes de o aplicar.", "Un code ne contient que les valeurs de cette page ; le launcher montre ce qui change avant d'en appliquer un."),
                Theme.Ui(9f), Theme.Dim, Theme.Card, 20, sy, W - 40);
            share.Controls.Add(shareNote);
            share.Height = sy + shareNote.Height + 16;
            page.Controls.Add(share);
            page.Controls.Add(new Label { Location = new Point(X, y + share.Height + 10), Size = new Size(10, 14), BackColor = Theme.Back });
            return page;
        }

        // A switch's control on the page: what it holds now ("" as the preset; "-" off) and how to show a value.
        class FlagControl
        {
            public Flag F;
            public Func<string> Get;
            public Action<string> Set;
        }

        readonly List<FlagControl> flagControls = new List<FlagControl>();

        string FlagTitle(Flag f) { return L(f.Title[0], f.Title[1], f.Title[2]); }

        static readonly Color WarnRed = Color.FromArgb(235, 87, 87);

        // Before a base switch goes off: what it costs, in red; "Turn off anyway" after 5 seconds. True to turn it off.
        bool ConfirmBaseOff(Flag f)
        {
            const int wait = 5;
            var form = new Form { Text = "Julia's Launcher", ClientSize = new Size(620, 280), BackColor = Theme.Back, ForeColor = Theme.Text, Font = Theme.Ui(9.75f),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Icon = Icon };
            form.Controls.Add(new Label { Text = "\u26A0  " + L("This switch is needed for good FPS", "Este interruptor e preciso para bons FPS", "Cet interrupteur est nécessaire pour de bons FPS"),
                Location = new Point(20, 18), Size = new Size(580, 30), ForeColor = WarnRed, BackColor = Theme.Back, Font = Theme.UiBold(13f) });
            form.Controls.Add(new Label { Text = FlagTitle(f) + "\r\n\r\n" + L(f.What[0], f.What[1], f.What[2]) + "\r\n\r\n" +
                    L("Every preset turns it on. Off, the game is likely to run slower or worse. Only turn it off to test something.",
                      "Todas as predefinicoes o ligam. Desligado, o jogo deve correr mais devagar ou pior. So o desligues para testar alguma coisa.",
                      "Tous les préréglages l'activent. Désactivé, le jeu risque de tourner plus lentement ou moins bien. Ne le désactive que pour tester."),
                Location = new Point(20, 58), Size = new Size(580, 150), ForeColor = WarnRed, BackColor = Theme.Back });
            var keep = new Pill { Main = true, Text = L("Keep it on", "Manter ligado", "Le garder"), Location = new Point(20, 222), Size = new Size(220, 40) };
            var off = new Pill { Location = new Point(250, 226), Size = new Size(240, 34), Enabled = false };
            Func<int, string> offText = left => L("Turn off anyway", "Desligar mesmo assim", "Désactiver quand même") + (left > 0 ? " (" + left + ")" : "");
            int remaining = wait;
            off.Text = offText(remaining);
            var tick = new Timer { Interval = 1000 };
            tick.Tick += (s, e) => { remaining--; off.Text = offText(remaining); if (remaining <= 0) { tick.Stop(); off.Enabled = true; } };
            bool turnOff = false;
            keep.Click += (s, e) => form.Close();
            off.Click += (s, e) => { turnOff = true; form.Close(); };
            form.FormClosed += (s, e) => tick.Dispose();
            form.Controls.Add(keep); form.Controls.Add(off);
            tick.Start();
            form.ShowDialog(this);
            return turnOff;
        }

        // The engine's switches (Flags.cs): first the base ones every preset turns on, then the others: name with its
        // tag, a slider and number or a drop-down, and what it does. "Recommended values" puts every switch at ours.
        int FlagsSection(Panel page, int X, int y, int W)
        {
            flagControls.Clear();
            var nameFont = Theme.UiBold(9f);
            var noteFont = Theme.Ui(8.75f);

            // The base switches: on; off only after the warning.
            page.Controls.Add(new Heading(L("Needed for good FPS (base switches)", "Necessarios para bons FPS (interruptores base)", "Nécessaires pour de bons FPS (interrupteurs de base)")) { Location = new Point(X, y), Width = W });
            y += 38;
            var baseIntro = Kit.Text(L("Every preset turns these on: they are what makes the game run at good FPS. You can untick one to test something; a red warning explains what it costs first.",
                "Todas as predefinicoes ligam estes: sao o que faz o jogo correr com bons FPS. Podes desmarcar um para testar alguma coisa; antes aparece um aviso vermelho a explicar o que custa.",
                "Tous les préréglages les activent : ce sont eux qui font tourner le jeu à de bons FPS. Tu peux en décocher un pour tester ; un avertissement rouge explique d'abord ce que ça coûte."),
                Theme.Ui(9f), Theme.Soft, Theme.Back, X, y, W);
            page.Controls.Add(baseIntro);
            y += baseIntro.Height + 10;
            // Under Wine: which switches the engine sets by itself there, left out below (Linux.cs).
            var wineNote = WineCustomNote();
            if (wineNote != null)
            {
                var wl = Kit.Text(wineNote, Theme.Ui(9f), Theme.Cyan, Theme.Back, X, y, W);
                page.Controls.Add(wl);
                y += wl.Height + 10;
            }
            var baseCard = new RoundCard { Location = new Point(X, y), Width = W };
            int by = 10;
            const int boxW = 330, whatX = 360;
            foreach (var f in Flags.Base.Where(f => !Wine.Forces(f.Key)))
            {
                var flag = f;
                var what = L(f.What[0], f.What[1], f.What[2]);
                int noteH = Kit.TextH(what, noteFont, W - whatX - 20);
                int h = Math.Max(40, noteH + 14);
                var box = new Toggle { Text = FlagTitle(f), Checked = true, Location = new Point(20, by + (h - 24) / 2), Size = new Size(boxW, 24), ForeColor = Theme.Text, BackColor = Theme.Card, Font = nameFont };
                box.CheckedChanged += (s, e) => {
                    if (fillingCustom) return;
                    if (!box.Checked && !ConfirmBaseOff(flag)) { fillingCustom = true; box.Checked = true; fillingCustom = false; return; }
                    box.ForeColor = box.Checked ? Theme.Text : WarnRed;
                    ReadCustomFromPage();
                };
                baseCard.Controls.Add(box);
                baseCard.Controls.Add(Kit.Text(what, noteFont, Theme.Dim, Theme.Card, whatX, by + (h - noteH) / 2, W - whatX - 20));
                flagControls.Add(new FlagControl {
                    F = f,
                    Get = () => box.Checked ? Flags.AsPreset : Flags.Unset,
                    Set = v => { box.Checked = v != Flags.Unset; box.ForeColor = box.Checked ? Theme.Text : WarnRed; },
                });
                by += h;
            }
            baseCard.Height = by + 10;
            page.Controls.Add(baseCard);
            y += baseCard.Height + 22;

            // The others.
            page.Controls.Add(new Heading(L("Engine switches (flags)", "Interruptores do motor (flags)", "Interrupteurs du moteur (flags)")) { Location = new Point(X, y), Width = W - 230 });
            var recText = L("Recommended values", "Valores recomendados", "Valeurs recommandées");
            var rec = new Pill { Text = recText, Location = new Point(X + W - 220, y - 3), Size = new Size(220, 32) };
            rec.Click += (s, e) => {
                foreach (var f in Flags.Base) custom.Flags.Remove(f.Key);
                foreach (var f in Flags.All.Where(f => f.Recommended != null)) custom.Flags[f.Key] = f.Recommended;
                SaveCustom(); RefreshCustom(); Refresh2();
            };
            page.Controls.Add(rec);
            y += 38;
            var intro = Kit.Text(L("Each switch says what it does. \u2605 Recommended: what we use. \u25CB Worth trying: tried, it depends on the PC. \u26A0 Experimental: may break the picture. Untick \"own\" (or pick \"preset\") to leave it as the mode sets it.",
                "Cada interruptor diz o que faz. \u2605 Recomendado: o que usamos. \u25CB Vale a pena experimentar: testado, depende do PC. \u26A0 Experimental: pode estragar a imagem. Desmarca \"meu\" (ou escolhe \"preset\") para deixar como o modo o poe.",
                "Chaque interrupteur dit ce qu'il fait. \u2605 Recommandé : ce que nous utilisons. \u25CB À essayer : testé, ça dépend du PC. \u26A0 Expérimental : peut abîmer l'image. Décoche « mien » (ou choisis « preset ») pour le laisser comme le mode le met."),
                Theme.Ui(9f), Theme.Soft, Theme.Back, X, y, W);
            page.Controls.Add(intro);
            y += intro.Height + 10;
            var card = new RoundCard { Location = new Point(X, y), Width = W };
            int cy = 10;
            const int nameW = 290, ctlX = 318, noteX = 540;
            foreach (var f in Flags.All.Where(f => !Wine.Forces(f.Key)))
            {
                var flag = f;
                var tag = f.Level == 0 ? "\u2605 " : f.Level == 1 ? "\u25CB " : "\u26A0 ";
                var name = tag + FlagTitle(f) + (f.Recommended != null ? "  (" + L("recommended: ", "recomendado: ", "recommandé : ") + f.Label(f.Recommended) + ")" : "");
                var what = L(f.What[0], f.What[1], f.What[2]);
                int nameH = Kit.TextH(name, nameFont, nameW), noteH = Kit.TextH(what, noteFont, W - noteX - 20);
                int h = Math.Max(48, Math.Max(nameH, noteH) + 14);
                var color = f.Level == 0 ? Theme.Text : f.Level == 1 ? Theme.Soft : Theme.Dim;
                card.Controls.Add(Kit.Text(name, nameFont, color, Theme.Card, 20, cy + (h - nameH) / 2, nameW));
                if (f.Numeric)
                {
                    // Own value or the preset's; a slider and the number beside it, kept together.
                    int steps = (int)Math.Round((f.Max - f.Min) / f.Step);
                    var own = new CheckBox { Text = L("own", "meu", "mien"), Location = new Point(ctlX, cy + (h - 22) / 2), Size = new Size(56, 22), ForeColor = Theme.Soft, BackColor = Theme.Card, Font = Theme.Ui(8.5f) };
                    var bar = new TrackBar { Minimum = 0, Maximum = steps, TickStyle = TickStyle.None, AutoSize = false, Height = 30, Location = new Point(ctlX + 56, cy + (h - 30) / 2), Width = 92, BackColor = Theme.Card, Enabled = false };
                    var num = new NumericUpDown { Minimum = (decimal)f.Min, Maximum = (decimal)f.Max, Increment = (decimal)f.Step, DecimalPlaces = f.Decimals, Location = new Point(ctlX + 150, cy + (h - 26) / 2), Width = 66,
                        BackColor = Theme.Back, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Ui(9f), Enabled = false };
                    Func<double> fromBar = () => f.Min + bar.Value * f.Step;
                    bar.ValueChanged += (s, e) => { var d = (decimal)fromBar(); if (num.Value != d) num.Value = Math.Max(num.Minimum, Math.Min(num.Maximum, d)); };
                    num.ValueChanged += (s, e) => { int t = (int)Math.Round(((double)num.Value - f.Min) / f.Step); t = Math.Max(0, Math.Min(steps, t)); if (bar.Value != t) bar.Value = t; ReadCustomFromPage(); };
                    own.CheckedChanged += (s, e) => { bar.Enabled = num.Enabled = own.Checked; ReadCustomFromPage(); };
                    card.Controls.Add(own); card.Controls.Add(bar); card.Controls.Add(num);
                    if (f.Unit.Length > 0) card.Controls.Add(Kit.Text(f.Unit, Theme.Ui(8.5f), Theme.Dim, Theme.Card, ctlX + 220, cy + (h - 18) / 2, 40));
                    flagControls.Add(new FlagControl {
                        F = f,
                        Get = () => own.Checked ? flag.Format((double)num.Value) : Flags.AsPreset,
                        Set = v => {
                            double d = 0;
                            bool mine = v != Flags.AsPreset && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
                            if (!mine) d = double.Parse(flag.Default ?? flag.Recommended ?? flag.Format(flag.Min), System.Globalization.CultureInfo.InvariantCulture);
                            own.Checked = mine;
                            bar.Enabled = num.Enabled = mine;
                            num.Value = Math.Max(num.Minimum, Math.Min(num.Maximum, (decimal)d));
                        },
                    });
                }
                else
                {
                    var c = new Dropdown { Location = new Point(ctlX, 0), Width = 210 };
                    c.Top = cy + (h - c.Face) / 2;
                    c.Items.AddRange(f.Labels.Select(l => (object)l).ToArray());
                    c.SelectedIndexChanged += (s, e) => ReadCustomFromPage();
                    card.Controls.Add(c);
                    flagControls.Add(new FlagControl {
                        F = f,
                        Get = () => flag.Values[Math.Max(0, c.SelectedIndex)],
                        Set = v => { c.SelectedIndex = Math.Max(0, Array.IndexOf(flag.Values, v)); },
                    });
                }
                card.Controls.Add(Kit.Text(what, noteFont, Theme.Dim, Theme.Card, noteX, cy + (h - noteH) / 2, W - noteX - 20));
                cy += h;
            }
            card.Height = cy + 10;
            page.Controls.Add(card);
            return y + card.Height + 18;
        }

        // A preset's values as a profile, to start from.
        CustomProfile PresetProfile(int k)
        {
            var p = new CustomProfile();
            var m = modes[k];
            p.Scale = m.Scale ?? "1.0";
            p.Fps = m.UltraLow ? 30 : 60;
            // (As Environment2 sets them: no texture levels on demand, and not under 1024 MB of buffers on the card.)
            int smallCard = vramGb > 6.5 ? 1536 : 1024;
            if (m.UltraLow) { p.TextureMax = 512; p.CardBuffersMb = smallCard; p.RipeBlocks = 2; p.StageMb = 64; p.Guards = true; p.LevelsOnDemand = false; p.Shadows = UltraLowShadows; p.Lod = UltraLowLod; p.Cull = UltraLowCull; }
            else if (m.Modest) { p.TextureMax = 1024; p.CardBuffersMb = vramGb == 0 ? 1536 : smallCard; p.RipeBlocks = 2; p.StageMb = 128; p.Guards = true; p.LevelsOnDemand = false; p.Shadows = ModestShadows; }
            else { p.TextureMax = 2048; p.CardBuffersMb = 1536; p.RipeBlocks = 4; p.StageMb = 384; p.Guards = ramGb > 0 && ramGb < 24; p.LevelsOnDemand = false; }
            return p;
        }

        void RefreshCustom()
        {
            if (cScale == null) return;
            fillingCustom = true;
            cScale.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Scales, custom.Scale));
            cTex.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.TextureMaxes, custom.TextureMax));
            cBuf.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Buffers, custom.CardBuffersMb));
            cRipe.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Ripes, custom.RipeBlocks));
            cStage.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Stages, custom.StageMb));
            cFps.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Fpses, custom.Fps));
            cGuards.Checked = custom.Guards;
            cLevels.Checked = custom.LevelsOnDemand;
            cShadows.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.ShadowSizes, custom.Shadows));
            cLod.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Lods, custom.Lod));
            cCull.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Culls, custom.Cull));
            cVol.SelectedIndex = Math.Max(0, Array.IndexOf(CustomProfile.Volumetrics, custom.Volumetric));
            foreach (var fc in flagControls)
            {
                string v;
                if (!custom.Flags.TryGetValue(fc.F.Key, out v)) v = Flags.AsPreset;
                fc.Set(v);
            }
            {
                int d = custom.Density >= 0 ? custom.Density : DensityNow();
                cDensityNum.Value = d; cDensityBar.Value = d;
                int q = Array.FindIndex(Qualities, x => x[0] == custom.Shadows && x[1] == custom.Lod && x[2] == custom.Cull && x[3] == custom.Volumetric);
                cQuality.SelectedIndex = q >= 0 ? q : Qualities.Length;
            }
            codeBox.Text = custom.Code();
            fillingCustom = false;
        }

        void ReadCustomFromPage()
        {
            if (fillingCustom || cScale.SelectedIndex < 0) return;
            custom.Scale = CustomProfile.Scales[cScale.SelectedIndex];
            custom.TextureMax = CustomProfile.TextureMaxes[Math.Max(0, cTex.SelectedIndex)];
            custom.CardBuffersMb = CustomProfile.Buffers[Math.Max(0, cBuf.SelectedIndex)];
            custom.RipeBlocks = CustomProfile.Ripes[Math.Max(0, cRipe.SelectedIndex)];
            custom.StageMb = CustomProfile.Stages[Math.Max(0, cStage.SelectedIndex)];
            custom.Fps = CustomProfile.Fpses[Math.Max(0, cFps.SelectedIndex)];
            custom.Guards = cGuards.Checked;
            custom.LevelsOnDemand = cLevels.Checked;
            custom.Shadows = CustomProfile.ShadowSizes[Math.Max(0, cShadows.SelectedIndex)];
            custom.Lod = CustomProfile.Lods[Math.Max(0, cLod.SelectedIndex)];
            custom.Cull = CustomProfile.Culls[Math.Max(0, cCull.SelectedIndex)];
            custom.Volumetric = CustomProfile.Volumetrics[Math.Max(0, cVol.SelectedIndex)];
            foreach (var fc in flagControls)
            {
                var v = fc.Get();
                if (v == Flags.AsPreset) custom.Flags.Remove(fc.F.Key); else custom.Flags[fc.F.Key] = v;
            }
            custom.Density = (int)cDensityNum.Value;
            {
                // The quality choice follows the four it sets ("your own" when they match none).
                int q = Array.FindIndex(Qualities, x => x[0] == custom.Shadows && x[1] == custom.Lod && x[2] == custom.Cull && x[3] == custom.Volumetric);
                fillingCustom = true;
                cQuality.SelectedIndex = q >= 0 ? q : Qualities.Length;
                fillingCustom = false;
            }
            codeBox.Text = custom.Code();
            SaveCustom();
            Refresh2();
        }

        // A pasted code: what it changes first, then the values on a yes.
        void ApplyPasted()
        {
            string why;
            var p = CustomProfile.FromCode(pasteBox.Text, out why);
            if (p == null) { MessageBox.Show(this, L("This code cannot be used: ", "Este codigo nao serve: ") + why + ".", "Julia's Launcher", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var changes = new List<string>();
            Action<string, string, string> diff = (what, a, b) => { if (a != b) changes.Add("  •  " + what + ": " + a + "  →  " + b); };
            diff(L("World resolution", "Resolucao do mundo"), custom.Scale, p.Scale);
            diff(L("Largest texture", "Maior textura"), custom.TextureMax == 0 ? "-" : custom.TextureMax.ToString(), p.TextureMax == 0 ? "-" : p.TextureMax.ToString());
            diff(L("Game buffers on the card", "Buffers do jogo na placa"), custom.CardBuffersMb + " MB", p.CardBuffersMb + " MB");
            diff(L("Texture blocks at once", "Blocos de texturas de cada vez"), custom.RipeBlocks.ToString(), p.RipeBlocks.ToString());
            diff(L("Texture batch size", "Tamanho do lote de texturas"), custom.StageMb + " MB", p.StageMb + " MB");
            diff(L("FPS clock", "Relogio de FPS"), custom.Fps.ToString(), p.Fps.ToString());
            diff(L("Memory guards", "Protecoes de memoria"), custom.Guards ? "on" : "off", p.Guards ? "on" : "off");
            diff(L("Texture levels on demand", "Niveis de texturas a pedido"), custom.LevelsOnDemand ? "on" : "off", p.LevelsOnDemand ? "on" : "off");
            Func<string, string> game = v => v == "0" ? "-" : v;
            diff(L("Shadow size", "Tamanho das sombras", "Taille des ombres"), game(custom.Shadows), game(p.Shadows));
            diff(L("Detail distance", "Distancia do detalhe", "Distance des détails"), game(custom.Lod), game(p.Lod));
            diff(L("Small objects far away", "Objetos pequenos ao longe", "Petits objets au loin"), game(custom.Cull), game(p.Cull));
            diff(L("Light in the air", "Luz no ar", "Lumière dans l'air"), game(custom.Volumetric), game(p.Volumetric));
            diff(L("People and traffic", "Pessoas e transito", "Gens et circulation"), custom.Density < 0 ? "-" : custom.Density + "%", p.Density < 0 ? "-" : p.Density + "%");
            foreach (var f in Flags.Base.Concat(Flags.All))
            {
                string a, b;
                if (!custom.Flags.TryGetValue(f.Key, out a)) a = Flags.AsPreset;
                if (!p.Flags.TryGetValue(f.Key, out b)) b = Flags.AsPreset;
                diff(FlagTitle(f), f.Label(a), f.Label(b));
            }
            if (changes.Count == 0) { MessageBox.Show(this, L("This profile is the same as yours.", "Este perfil e igual ao teu."), "Julia's Launcher"); return; }
            var ask = L("This code changes:\r\n\r\n", "Este codigo muda:\r\n\r\n") + string.Join("\r\n", changes.ToArray()) + L("\r\n\r\nApply it and play with Custom?", "\r\n\r\nAplicar e jogar com Personalizado?");
            if (MessageBox.Show(this, ask, "Julia's Launcher", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            custom = p;
            SaveCustom();
            RefreshCustom();
            SelectMode(ModeCustom);
            SaveSettings();
            pasteBox.Text = "";
            Log(L("Profile applied: ", "Perfil aplicado: ") + custom.Code());
        }
    }
}
