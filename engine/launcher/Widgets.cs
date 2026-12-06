// The launcher's own drawn controls. The default "console" theme is quiet near-black greys, cards one shade up
// with a 1 px border, 6 px corners and colour only for state; the other themes keep the PayDrop style (a deep
// plum window, round corners, one butter-yellow accent) and its posters.
// Plain GDI+, .NET Framework 4, C# 5.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class Theme
    {
        // PayDrop palette: deep plum, a magenta glow, butter yellow as the one accent (the main button,
        // switches on), peach and hot pink beside it, white hairlines and orbit rings.
        public static Color Back = Color.FromArgb(36, 12, 32);
        public static Color Side = Color.FromArgb(28, 9, 25);
        public static Color Card = Color.FromArgb(46, 17, 41);
        public static Color CardHover = Color.FromArgb(58, 22, 52);
        public static Color Selected = Color.FromArgb(82, 26, 68);
        public static Color Line = Color.FromArgb(82, 55, 77);
        // The one accent (the names stay from the older themes: Pink, Cyan are the accent, Violet its pressed side).
        public static Color Pink = Color.FromArgb(255, 244, 163);
        public static Color Violet = Color.FromArgb(236, 220, 120);
        public static Color Cyan = Color.FromArgb(255, 244, 163);
        public static Color AccentHover = Color.FromArgb(255, 249, 200);
        // Text drawn on the accent.
        public static Color OnAccent = Color.FromArgb(42, 10, 36);
        public static Color Text = Color.FromArgb(255, 246, 252);
        public static Color Dim = Color.FromArgb(214, 186, 206);
        // Text between the two: descriptions that still need to read well.
        public static Color Soft = Color.FromArgb(236, 220, 231);
        public static Color Good = Color.FromArgb(255, 244, 163);
        public static Color Warn = Color.FromArgb(255, 150, 136);
        public static Color Bad = Color.FromArgb(255, 110, 140);
        // PayDrop's other colours: the hot pink and the peach of its milestone dots.
        public static Color HotPink = Color.FromArgb(255, 79, 184);
        public static Color Peach = Color.FromArgb(255, 178, 166);
        public static Color Plum = Color.FromArgb(106, 20, 80);
        // Switches: the track when off, hovered, disabled; a disabled knob.
        public static Color TrackOff = Color.FromArgb(96, 58, 90);
        public static Color TrackHover = Color.FromArgb(116, 72, 108);
        public static Color TrackDisabled = Color.FromArgb(62, 34, 57);
        public static Color KnobDisabled = Color.FromArgb(124, 98, 118);
        // A quiet fill (an unpicked pill, a segmented track) and a stronger hairline (hover, outlined buttons).
        public static Color Quiet = Color.FromArgb(74, 36, 66);
        public static Color LineStrong = Color.FromArgb(150, 112, 142);
        // The "Tested" badge.
        public static Color BadgeBack = Color.FromArgb(92, 28, 76);
        public static Color BadgeText = Color.FromArgb(255, 168, 222);
        // Hover fill of a side-bar button, a checked option's border, the lilac of the charts' fourth colour.
        public static Color NavHover = Color.FromArgb(44, 16, 40);
        public static Color CardOn = Color.FromArgb(150, 92, 134);
        public static Color Lilac = Color.FromArgb(206, 164, 255);
        // A faint white wash (chips, zebra rows), a switch knob, the soft shadow under it.
        public static Color Wash = Color.FromArgb(34, 255, 255, 255);
        public static Color Stripe = Color.FromArgb(14, 255, 255, 255);
        public static Color Knob = Color.White;
        public static Color Shadow = Color.FromArgb(46, 0, 0, 0);
        // The backdrop's glows and rings.
        public static Color GlowMagenta = Color.FromArgb(224, 64, 168);
        public static Color GlowPeach = Color.FromArgb(255, 170, 160);
        public static Color Ring = Color.FromArgb(150, 255, 255, 255);
        // Hairlines and quiet text of the editorial look: a rule on the plum page, a white hairline for the posters,
        // the thin outline of a ghost button, the muted lavender of a label's second line, an even fainter one.
        public static Color Rule = Color.FromArgb(66, 42, 61);
        public static Color HairWhite = Color.FromArgb(58, 255, 255, 255);
        public static Color Outline = Color.FromArgb(120, 255, 255, 255);
        public static Color Muted = Color.FromArgb(182, 152, 176);
        public static Color Faint = Color.FromArgb(142, 114, 136);
        // The base of overlays drawn over the page (hover washes, glass chips, rings): white on the dark
        // themes, black on the light one.
        public static Color Ink = Color.White;
        // A third glow of the page's backdrop.
        public static Color Glow2 = Color.FromArgb(246, 74, 196);
        // Whether the theme is dark (the window's title bar follows it), and whether the headline's second
        // run is the italic serif (Plum's editorial look) or the interface's own type.
        public static bool Dark = true, SerifAccent = true;
        public static string Current = "plum";
        // The console look (the default theme): the page heads fade down from a deeper blue with a soft light at the top
        // right, the big titles are thin, and the selection marks are white.
        public static bool PsLook;
        // The top of a page head's fade (the page's own colour on the other themes).
        public static Color BackTop = Color.FromArgb(36, 12, 32);
        // The main button (fill, hovered, pressed, its text), a switch that is on (track, hovered, pressed, knob) and the
        // mark of what is picked (a tab's underline, a picked preset's ring): the accent on the other themes.
        public static Color MainFill = Color.FromArgb(255, 244, 163), MainHover = Color.FromArgb(255, 249, 200), MainPressed = Color.FromArgb(236, 220, 120), MainInk = Color.FromArgb(42, 10, 36);
        public static Color SwitchOn = Color.FromArgb(255, 244, 163), SwitchHover = Color.FromArgb(255, 249, 200), SwitchPressed = Color.FromArgb(236, 220, 120), KnobOn = Color.FromArgb(42, 10, 36);
        public static Color Mark = Color.FromArgb(255, 244, 163);

        // ---------------------------------------------------------------- themes
        // launcher.ini's theme=. The colours above are Plum's; Use sets the others before any window is made
        // (Program.Main), and the picker in the side bar restarts the launcher to change it. Console is the default.
        public static readonly string[] Names = { "console", "plum", "midnight", "vice", "graphite", "daylight" };
        public const string Default = "console";

        public static string Label(string name, int lang)
        {
            switch (name)
            {
                case "console": return new[] { "Console", "Consola", "Console" }[lang];
                case "plum": return new[] { "Plum", "Ameixa", "Prune" }[lang];
                case "midnight": return new[] { "Midnight", "Meia-noite", "Minuit" }[lang];
                case "vice": return "Vice";
                case "graphite": return new[] { "Graphite", "Grafite", "Graphite" }[lang];
                case "daylight": return new[] { "Daylight", "Dia", "Jour" }[lang];
                default: return new[] { "Plum", "Ameixa", "Prune" }[lang];
            }
        }

        // The two colours the picker shows for a theme: its page and its accent.
        public static Color PreviewBack(string name)
        {
            switch (name)
            {
                case "midnight": return C(12, 17, 27);
                case "vice": return C(16, 10, 24);
                case "graphite": return C(20, 20, 22);
                case "daylight": return C(246, 247, 250);
                case "console": return C(17, 18, 20);
                default: return C(36, 12, 32);
            }
        }
        public static Color PreviewAccent(string name)
        {
            switch (name)
            {
                case "console": return C(226, 227, 230);
                case "midnight": return C(56, 189, 248);
                case "vice": return C(255, 92, 170);
                case "graphite": return C(255, 145, 60);
                case "daylight": return C(37, 99, 235);
                default: return C(255, 244, 163);
            }
        }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        static Color A(int a, int r, int g, int b) { return Color.FromArgb(a, r, g, b); }

        public static void Use(string name)
        {
            if (Array.IndexOf(Names, name) < 0) name = Default;
            Current = name;
            switch (name)
            {
                case "console":
                    // A quiet console: near-black neutral greys, cards one step up with a 1 px border, white type, almost
                    // no colour (green for what is ready, amber for what is missing), one solid white main button, 6 px corners.
                    Set(C(17, 18, 20), C(22, 23, 26), C(23, 24, 27), C(29, 30, 34), C(38, 39, 44), C(35, 36, 40),
                        C(226, 227, 230), C(196, 197, 201), C(244, 244, 246), C(17, 18, 20),
                        C(236, 237, 239), C(158, 160, 166), C(206, 207, 211), C(84, 200, 124), C(228, 176, 84), C(232, 104, 100),
                        C(222, 128, 112), C(210, 176, 128), C(40, 41, 46),
                        C(50, 51, 56), C(62, 63, 69), C(30, 31, 35), C(84, 86, 92), C(30, 31, 35), C(62, 64, 70),
                        C(24, 40, 30), C(120, 206, 150), C(28, 29, 33), C(200, 201, 205), C(150, 176, 160),
                        C(17, 18, 20), C(17, 18, 20), C(17, 18, 20), C(35, 36, 40), C(140, 142, 149), C(100, 102, 108), true);
                    SerifAccent = false;
                    PsLook = true;
                    MaxRadius = 6;
                    BackTop = C(17, 18, 20);
                    MainFill = Color.White; MainHover = C(232, 232, 234); MainPressed = C(206, 207, 210); MainInk = C(10, 10, 12);
                    SwitchOn = C(226, 227, 230); SwitchHover = C(242, 242, 244); SwitchPressed = C(200, 201, 204); KnobOn = C(17, 18, 20);
                    Knob = C(168, 170, 176);
                    Mark = C(206, 207, 211);
                    HairWhite = C(35, 36, 40);
                    Wash = A(12, 255, 255, 255);
                    Stripe = A(7, 255, 255, 255);
                    Shadow = A(0, 0, 0, 0);
                    Ring = A(60, 255, 255, 255);
                    Outline = A(64, 255, 255, 255);
                    break;
                case "midnight":
                    // Night navy, one clear cyan.
                    Set(C(12, 17, 27), C(9, 13, 21), C(19, 26, 39), C(26, 35, 52), C(20, 52, 74), C(37, 48, 66),
                        C(56, 189, 248), C(14, 145, 210), C(125, 211, 252), C(4, 20, 32),
                        C(232, 238, 246), C(148, 163, 184), C(203, 213, 225), C(74, 222, 128), C(251, 191, 36), C(248, 113, 113),
                        C(244, 114, 182), C(147, 197, 253), C(30, 58, 95),
                        C(51, 65, 85), C(71, 85, 105), C(30, 41, 59), C(100, 116, 139), C(30, 41, 59), C(100, 116, 139),
                        C(12, 64, 96), C(125, 211, 252), C(17, 24, 36), C(56, 130, 170), C(167, 139, 250),
                        C(14, 116, 190), C(99, 102, 241), C(56, 189, 248), C(30, 39, 54), C(148, 163, 184), C(100, 116, 139), true);
                    SerifAccent = false;
                    break;
                case "vice":
                    // A Vice City night: deep purple-black, hot pink, a teal second colour, a sunset glow.
                    Set(C(16, 10, 24), C(11, 7, 17), C(27, 18, 40), C(36, 24, 52), C(58, 22, 66), C(56, 40, 74),
                        C(255, 92, 170), C(230, 60, 145), C(255, 140, 200), C(28, 6, 20),
                        C(250, 242, 255), C(190, 170, 205), C(228, 214, 238), C(64, 232, 214), C(255, 184, 92), C(255, 96, 120),
                        C(255, 112, 96), C(64, 232, 214), C(70, 28, 96),
                        C(72, 52, 94), C(92, 68, 118), C(44, 30, 60), C(120, 100, 140), C(48, 32, 66), C(140, 110, 165),
                        C(70, 24, 72), C(255, 160, 210), C(24, 16, 36), C(180, 80, 150), C(64, 232, 214),
                        C(236, 52, 160), C(255, 130, 70), C(40, 200, 220), C(44, 30, 60), C(176, 154, 196), C(130, 110, 150), true);
                    SerifAccent = false;
                    break;
                case "graphite":
                    // Neutral charcoal with a warm orange.
                    Set(C(20, 20, 22), C(15, 15, 17), C(30, 30, 33), C(40, 40, 44), C(64, 42, 22), C(50, 50, 55),
                        C(255, 145, 60), C(232, 118, 36), C(255, 178, 110), C(32, 16, 4),
                        C(242, 242, 244), C(160, 160, 168), C(212, 212, 218), C(120, 220, 150), C(255, 196, 90), C(255, 108, 108),
                        C(255, 108, 96), C(255, 196, 140), C(60, 44, 32),
                        C(62, 62, 68), C(80, 80, 88), C(40, 40, 44), C(110, 110, 118), C(44, 44, 48), C(110, 110, 118),
                        C(70, 44, 20), C(255, 190, 130), C(26, 26, 29), C(180, 110, 50), C(170, 150, 255),
                        C(200, 90, 30), C(90, 90, 100), C(255, 140, 50), C(38, 38, 42), C(150, 150, 158), C(108, 108, 116), true);
                    SerifAccent = false;
                    break;
                case "daylight":
                    // Light: white cards on a soft grey page, one blue.
                    Set(C(246, 247, 250), C(236, 238, 243), C(255, 255, 255), C(241, 243, 247), C(225, 236, 255), C(218, 222, 230),
                        C(37, 99, 235), C(29, 78, 216), C(59, 130, 246), C(255, 255, 255),
                        C(17, 24, 39), C(100, 110, 125), C(55, 65, 81), C(22, 163, 74), C(217, 119, 6), C(220, 38, 38),
                        C(219, 39, 119), C(96, 165, 250), C(219, 234, 254),
                        C(203, 213, 225), C(176, 190, 210), C(226, 232, 240), C(148, 163, 184), C(233, 236, 242), C(148, 163, 184),
                        C(219, 234, 254), C(29, 78, 216), C(229, 232, 239), C(96, 165, 250), C(139, 92, 246),
                        C(147, 197, 253), C(196, 181, 253), C(191, 219, 254), C(226, 230, 236), C(107, 114, 128), C(156, 163, 175), false);
                    SerifAccent = false;
                    break;
                default:
                    break; // Plum: the colours as declared above.
            }
        }

        // Every colour of a theme at once, in the order the fields are declared above (the accent is Pink and
        // Cyan both; the washes and hairlines follow the theme's lightness).
        static void Set(Color back, Color side, Color card, Color cardHover, Color selected, Color line,
            Color accent, Color pressed, Color accentHover, Color onAccent,
            Color text, Color dim, Color soft, Color good, Color warn, Color bad,
            Color hotPink, Color peach, Color plum,
            Color trackOff, Color trackHover, Color trackDisabled, Color knobDisabled, Color quiet, Color lineStrong,
            Color badgeBack, Color badgeText, Color navHover, Color cardOn, Color lilac,
            Color glow1, Color glow2, Color glow3, Color rule, Color muted, Color faint, bool dark)
        {
            Back = back; Side = side; Card = card; CardHover = cardHover; Selected = selected; Line = line;
            Pink = accent; Cyan = accent; Violet = pressed; AccentHover = accentHover; OnAccent = onAccent;
            Text = text; Dim = dim; Soft = soft; Good = good; Warn = warn; Bad = bad;
            HotPink = hotPink; Peach = peach; Plum = plum;
            TrackOff = trackOff; TrackHover = trackHover; TrackDisabled = trackDisabled; KnobDisabled = knobDisabled; Quiet = quiet; LineStrong = lineStrong;
            BadgeBack = badgeBack; BadgeText = badgeText; NavHover = navHover; CardOn = cardOn; Lilac = lilac;
            GlowMagenta = glow1; GlowPeach = glow2; Glow2 = glow3; Rule = rule; Muted = muted; Faint = faint;
            Dark = dark;
            Ink = dark ? Color.White : Color.Black;
            Knob = Color.White;
            Wash = dark ? A(30, 255, 255, 255) : A(14, 0, 0, 0);
            Stripe = dark ? A(12, 255, 255, 255) : A(8, 0, 0, 0);
            Shadow = dark ? A(50, 0, 0, 0) : A(34, 0, 0, 0);
            Ring = dark ? A(110, 255, 255, 255) : A(60, 0, 0, 0);
            HairWhite = dark ? A(42, 255, 255, 255) : A(30, 0, 0, 0);
            Outline = dark ? A(110, 255, 255, 255) : A(70, 0, 0, 0);
            PsLook = false;
            MaxRadius = 0;
            BackTop = back;
            MainFill = accent; MainHover = accentHover; MainPressed = pressed; MainInk = onAccent;
            SwitchOn = accent; SwitchHover = accentHover; SwitchPressed = pressed; KnobOn = onAccent;
            Mark = accent;
        }

        // A card of the console look: the card colour slightly see-through, a faint white line round it.
        public static void Card2(Graphics g, RectangleF r, Color fill, float radius)
        {
            if (PsLook) { Panel(g, r, fill, Line, radius); return; }
            Panel(g, r, Color.FromArgb(Math.Min((int)fill.A, Dark ? 220 : 250), fill), Dark ? A(40, 255, 255, 255) : Line, radius);
        }

        // What a control paints first: the glow of the poster it sits on, or its parent's colour.
        public static void ClearBack(Control c, Graphics g)
        {
            var bd = c.Parent as IBackdrop;
            if (bd != null)
            {
                var st = g.Save();
                g.TranslateTransform(-c.Left, -c.Top);
                bd.PaintBackdrop(g, c.Bounds);
                g.Restore(st);
            }
            else g.Clear(c.Parent != null ? c.Parent.BackColor : Back);
        }

        // A soft elliptical glow: `alpha` at its centre, nothing at its edge.
        public static void Glow(Graphics g, float cx, float cy, float rx, float ry, Color c, int alpha)
        {
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
                using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(alpha, c), SurroundColors = new[] { Color.FromArgb(0, c) } })
                    g.FillPath(b, p);
            }
        }

        // The width of a text without GDI+'s side padding.
        public static float TextW(Graphics g, string text, Font f)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces })
                return g.MeasureString(text, f, PointF.Empty, sf).Width;
        }

        // Letter-spaced text (negative spacing tightens it, as PayDrop's heavy headline is); returns where it ended.
        public static float TrackedWidth(Graphics g, string text, Font f, float spacing)
        {
            float x = 0;
            foreach (char ch in text ?? "") x += TextW(g, ch.ToString(), f) + spacing;
            return x;
        }
        public static float Tracked(Graphics g, string text, Font f, Brush b, float x, float y, float spacing)
        {
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces })
                foreach (char ch in text ?? "")
                {
                    var s = ch.ToString();
                    g.DrawString(s, f, b, x, y, sf);
                    x += g.MeasureString(s, f, PointF.Empty, sf).Width + spacing;
                }
            return x;
        }

        // From the top of a line to its baseline, in pixels.
        public static float AscentPx(Graphics g, Font f)
        {
            var fam = f.FontFamily;
            return f.SizeInPoints * g.DpiY / 72f * fam.GetCellAscent(f.Style) / fam.GetEmHeight(f.Style);
        }

        // A tiny two-line label: the label in white, its value under it in a muted colour.
        public static void Meta(Graphics g, string label, string value, Color valueColor, RectangleF box, StringAlignment align)
        {
            var f = Fx.MetaFont;
            using (var sf = new StringFormat { Alignment = align, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                // The label quiet, the value (what is read) in the text colour unless it carries a meaning of its own.
                using (var b = new SolidBrush(Muted)) g.DrawString(label ?? "", f, b, new RectangleF(box.X, box.Y, box.Width, 16), sf);
                using (var vf = Theme.UiBold(8.75f))
                using (var b = new SolidBrush(valueColor == Muted || valueColor == Dim || valueColor == Soft ? Text : valueColor)) g.DrawString(value ?? "", vf, b, new RectangleF(box.X, box.Y + 16, box.Width, 18), sf);
            }
        }

        // The badge an option tested by the developers shows (set to the form's language).
        public static string TestedText = "Tested";
        public static string ExperimentalText = "Experimental";

        // A keyboard focus ring (Tab) just inside a control's edge.
        public static void FocusRing(Graphics g, RectangleF r, float radius, Color c)
        {
            using (var p = new Pen(Color.FromArgb(210, c), 1.5f))
            using (var path = Round(r, radius)) g.DrawPath(p, path);
        }

        // PayDrop's backdrop inside `r` (a card's own rectangle): a magenta glow at the left, a peach one
        // at the top right, two thin orbit rings at the right with its four milestone dots on them.
        public static void DrawOrbits(Graphics g, RectangleF r)
        {
            Action<float, float, float, Color, int> glow = (cx, cy, radius, color, alpha) => {
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(cx - radius, cy - radius, radius * 2, radius * 2);
                    using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(alpha, color), SurroundColors = new[] { Color.FromArgb(0, color) } })
                        g.FillPath(b, p);
                }
            };
            glow(r.X + r.Width * 0.16f, r.Y + r.Height * 0.70f, r.Height * 2.2f, GlowMagenta, 120);
            glow(r.Right - r.Width * 0.04f, r.Y + r.Height * 0.05f, r.Height * 1.3f, GlowPeach, 80);
            float ox = r.X + r.Width * 0.80f, oy = r.Y + r.Height * 0.62f;
            float[] rings = { r.Height * 1.05f, r.Height * 0.66f };
            using (var pen = new Pen(Ring, 1f))
                foreach (var rr in rings) g.DrawEllipse(pen, ox - rr, oy - rr, rr * 2, rr * 2);
            // The dots, as on PayDrop's milestone orbit: hot pink, plum, peach, butter.
            var dots = new[] {
                Tuple.Create(rings[0], 200f, HotPink), Tuple.Create(rings[1], 300f, Plum),
                Tuple.Create(rings[1], 150f, Peach), Tuple.Create(rings[0], 330f, Cyan),
            };
            foreach (var d in dots)
            {
                double a = d.Item2 * Math.PI / 180.0;
                float x = ox + (float)Math.Cos(a) * d.Item1, y = oy + (float)Math.Sin(a) * d.Item1;
                using (var halo = new SolidBrush(Color.FromArgb(60, Theme.Ink))) g.FillEllipse(halo, x - 9, y - 9, 18, 18);
                using (var b = new SolidBrush(d.Item3)) g.FillEllipse(b, x - 6, y - 6, 12, 12);
            }
        }

        static string mono;
        // Cascadia Mono where Windows has it, Consolas otherwise.
        public static string MonoName
        {
            get
            {
                if (mono != null) return mono;
                mono = "Consolas";
                try
                {
                    using (var fonts = new InstalledFontCollection())
                        foreach (var f in fonts.Families)
                            if (f.Name == "Cascadia Mono") { mono = f.Name; break; }
                }
                catch (Exception) { }
                return mono;
            }
        }
        public static Font Mono(float size) { return new Font(MonoName, size); }
        public static Font Ui(float size) { return new Font("Segoe UI", size); }
        public static Font UiBold(float size) { return new Font("Segoe UI Semibold", size); }

        // The largest corner the theme draws (0: none set, every shape as it asks). The console look keeps 6 px
        // corners everywhere; Capsule is for what stays round whatever the theme (a switch's track).
        public static float MaxRadius;
        public static GraphicsPath Capsule(RectangleF r)
        {
            float keep = MaxRadius;
            MaxRadius = 0;
            try { return Round(r, r.Height / 2f); }
            finally { MaxRadius = keep; }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            if (MaxRadius > 0 && radius > MaxRadius) radius = MaxRadius;
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Panel(Graphics g, RectangleF r, Color fill, Color border) { Panel(g, r, fill, border, 14); }

        public static void Panel(Graphics g, RectangleF r, Color fill, Color border, float radius)
        {
            using (var path = Round(r, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(border)) g.DrawPath(p, path);
            }
        }
    }

    // A theme in the side bar's picker: a circle of the theme's page colour with its accent inside, a ring
    // around the one in use, a lighter ring on hover. Its name is its tooltip.
    class ThemeDot : Control
    {
        public string ThemeName = "plum";
        bool hover;
        public ThemeDot()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(30, 30);
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Side);
            Theme.Smooth(g);
            bool on = ThemeName == Theme.Current;
            var outer = new RectangleF(2, 2, Width - 5, Height - 5);
            if (on || hover)
                using (var p = new Pen(on ? Theme.Mark : Theme.LineStrong, on ? 2f : 1.2f)) g.DrawEllipse(p, outer);
            var disc = new RectangleF(6, 6, Width - 13, Height - 13);
            using (var b = new SolidBrush(Theme.PreviewBack(ThemeName))) g.FillEllipse(b, disc);
            using (var p = new Pen(Color.FromArgb(70, Theme.Ink))) g.DrawEllipse(p, disc);
            // The accent as the lower right half of the disc.
            using (var b = new SolidBrush(Theme.PreviewAccent(ThemeName))) g.FillPie(b, disc.X, disc.Y, disc.Width, disc.Height, -45f, 180f);
        }
    }

    // Colour, easing and cached fonts of the animated controls.
    static class Fx
    {
        public static Color Lerp(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        // The same colour with its opacity scaled (k 0..1).
        public static Color Alpha(Color c, float k) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * k))), c.R, c.G, c.B); }
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static float SmoothStep(float e0, float e1, float x)
        {
            float t = Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
        // Ease-out (fast start, soft landing) and ease-in-out.
        public static float Out(float p) { float q = 1f - p; return 1f - q * q * q; }
        public static float InOut(float p) { return p * p * (3f - 2f * p); }
        // Fonts the animated paths use every frame (never disposed).
        static Font meta, chipName, chipDetail;
        public static Font MetaFont { get { if (meta == null) meta = Theme.Ui(8.5f); return meta; } }
        public static Font ChipName { get { if (chipName == null) chipName = Theme.UiBold(9f); return chipName; } }
        public static Font ChipDetail { get { if (chipDetail == null) chipDetail = Theme.Ui(8f); return chipDetail; } }
    }

    // A value that eases toward a target (hover, press, a switch's knob, a fade). It is stepped by the shared
    // clock only while it moves; when animations are off, or the window is hidden, minimised or a game is
    // running, it jumps to its target at once.
    sealed class Mix
    {
        public float V;
        float a, b;
        long t0;
        int dur;
        bool run;
        readonly Action inval;
        public Mix(Control owner) { inval = delegate { if (!owner.IsDisposed) owner.Invalidate(); }; }
        public Mix(Action invalidate) { inval = invalidate; }
        public bool Running { get { return run; } }
        public float Target { get { return b; } }
        public void Set(float v) { V = a = b = v; run = false; }
        public void To(float target, int ms)
        {
            if (target == b && (run || V == target)) return;
            b = target;
            if (ms <= 0 || !Anim.Live) { V = target; run = false; inval(); return; }
            a = V; t0 = Anim.Now; dur = ms;
            if (!run) { run = true; Anim.Add(this); }
            Anim.Wake();
        }
        internal bool Step(long now)
        {
            if (!run) return false;
            float p = Math.Min(1f, (now - t0) / (float)dur);
            V = a + (b - a) * Fx.Out(p);
            inval();
            if (p >= 1f) { V = b; run = false; return false; }
            return true;
        }
        internal void Finish() { if (V != b || run) { V = b; run = false; inval(); } }
    }

    // THE animation clock: one System.Windows.Forms.Timer for the whole launcher. It runs only while something
    // moves and the window is shown (not minimised), animations are on and no game is running. Idle ambient
    // animations (orbits, glows, the PLAY shimmer) also need the launcher to be the foreground window and
    // are asked for a frame about every 50 ms; the timer sleeps for as long as nothing wants one.
    static class Anim
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);

        public static bool UserOn = true;          // launcher.ini: animations=0 turns everything off
        static bool systemOn = true;               // Windows: Show animations (SPI_GETCLIENTAREAANIMATION)
        public static volatile bool GameRunning;   // a game is running: no ticks at all
        static Form host;
        static Timer clock;
        static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        static readonly List<Mix> mixes = new List<Mix>();

        sealed class Ambient { public Control C; public bool NeedsFocus; public Func<double, int> Step; public long Due; }
        static readonly List<Ambient> ambients = new List<Ambient>();

        public static long Now { get { return watch.ElapsedMilliseconds; } }

        public static bool Live
        {
            get { return UserOn && systemOn && host != null && host.IsHandleCreated && host.Visible && host.WindowState != FormWindowState.Minimized && !GameRunning; }
        }

        static bool Foreground { get { return Form.ActiveForm == host; } }

        static void ReadSystem()
        {
            try
            {
                int v = 1;
                systemOn = SystemParametersInfo(0x1042, 0, ref v, 0) ? v != 0 : SystemInformation.UIEffectsEnabled;
            }
            catch (Exception) { systemOn = true; }
        }

        public static void Attach(Form f, bool userOn)
        {
            host = f; UserOn = userOn;
            ReadSystem();
            f.Activated += (s, e) => Wake();
            f.Deactivate += (s, e) => Wake();
            f.Resize += (s, e) => Wake();
            f.VisibleChanged += (s, e) => Wake();
            try
            {
                Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => {
                    try { if (!f.IsDisposed && f.IsHandleCreated) f.BeginInvoke(new Action(() => { ReadSystem(); Wake(); })); } catch (Exception) { }
                };
            }
            catch (Exception) { }
        }

        internal static void Add(Mix m) { mixes.Add(m); }

        // An idle ambient animation of a control: `step(seconds)` returns the milliseconds until it wants the
        // next call (0: the next frame), and repaints only what changed.
        public static void Register(Control c, bool needsFocus, Func<double, int> step)
        {
            var a = new Ambient { C = c, NeedsFocus = needsFocus, Step = step, Due = 0 };
            ambients.Add(a);
            c.Disposed += (s, e) => ambients.Remove(a);
            Wake();
        }

        // Something changed that an ambient animation should notice now.
        public static void Poke(Control c)
        {
            foreach (var a in ambients) if (a.C == c) a.Due = 0;
            Wake();
        }

        public static void Wake()
        {
            try
            {
                if (host == null || host.IsDisposed) return;
                if (!Live) { Settle(); return; }
                if (clock == null) { clock = new Timer { Interval = 16 }; clock.Tick += Tick; }
                if (!clock.Enabled) { clock.Interval = 16; clock.Start(); }
                // Asleep for a long while (only slow ambient animations): something moves now, so the next tick is soon.
                else if (clock.Interval > 16) clock.Interval = 16;
            }
            catch (Exception) { }
        }

        static void Stop() { if (clock != null && clock.Enabled) clock.Stop(); }

        // Not live: every moving value lands on its target and the timer stops.
        static void Settle()
        {
            foreach (var m in mixes.ToArray()) m.Finish();
            mixes.Clear();
            Stop();
        }

        static void Tick(object sender, EventArgs e)
        {
            try
            {
                if (!Live) { Settle(); return; }
                long now = Now;
                int next = int.MaxValue;
                for (int i = mixes.Count - 1; i >= 0; i--)
                    if (!mixes[i].Step(now)) mixes.RemoveAt(i);
                if (mixes.Count > 0) next = 16;
                bool fg = Foreground;
                for (int i = 0; i < ambients.Count; i++)
                {
                    var a = ambients[i];
                    if (a.C.IsDisposed || !a.C.Visible || (a.NeedsFocus && !fg)) continue;
                    if (now < a.Due) { next = Math.Min(next, (int)(a.Due - now)); continue; }
                    int wait = a.Step(now / 1000.0);
                    if (wait <= 0) wait = 50;
                    a.Due = now + wait;
                    next = Math.Min(next, wait);
                }
                if (next == int.MaxValue) Stop();
                else clock.Interval = Math.Max(15, Math.Min(next, 5000));
            }
            catch (Exception) { Stop(); }
        }
    }


    // A switch with its text to the right; Checked as a CheckBox.
    class Toggle : CheckBox
    {
        readonly Mix hv, dn, kn;
        public Toggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            hv = new Mix(this); dn = new Mix(this); kn = new Mix(this);
            AutoSize = false;
            Height = 30;
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
        }
        protected override void OnMouseEnter(EventArgs e) { hv.To(1, 140); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hv.To(0, 200); dn.To(0, 120); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { dn.To(1, 70); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dn.To(0, 140); base.OnMouseUp(e); }
        protected override void OnCheckedChanged(EventArgs e) { kn.To(Checked ? 1f : 0f, 190); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        public static void DrawSwitch(Graphics g, RectangleF track, bool on, bool hover, bool enabled) { DrawSwitch(g, track, on ? 1f : 0f, hover ? 1f : 0f, enabled, 0f); }
        public static void DrawSwitch(Graphics g, RectangleF track, bool on, bool hover, bool enabled, bool pressed) { DrawSwitch(g, track, on ? 1f : 0f, hover ? 1f : 0f, enabled, pressed ? 1f : 0f); }
        // `on` 0..1 is where the knob is (and how far the track has turned butter); hover and pressed 0..1.
        public static void DrawSwitch(Graphics g, RectangleF track, float on, float hover, bool enabled, float pressed)
        {
            Color off = Fx.Lerp(Theme.TrackOff, Theme.TrackHover, hover);
            Color acc = Fx.Lerp(Fx.Lerp(Theme.SwitchOn, Theme.SwitchHover, hover), Theme.SwitchPressed, pressed);
            using (var path = Theme.Capsule(track))
            using (var b = new SolidBrush(!enabled ? Theme.TrackDisabled : Fx.Lerp(off, acc, on))) g.FillPath(b, path);
            float k = track.Height - 4;
            // The knob stretches a little while it is pressed, as a real switch does.
            float kw = enabled ? k + 3 * pressed : k;
            float kx = track.X + 2 + (track.Width - kw - 4) * on;
            if (enabled && Theme.Shadow.A > 0)
                using (var sb = new SolidBrush(Theme.Shadow)) g.FillEllipse(sb, kx, track.Y + 3, kw, k);
            using (var b = new SolidBrush(!enabled ? Theme.KnobDisabled : Fx.Lerp(Theme.Knob, Theme.KnobOn, on))) g.FillEllipse(b, kx, track.Y + 2, kw, k);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (!kn.Running) kn.Set(Checked ? 1f : 0f);
            var track = new RectangleF(2, (int)((Height - 20) / 2), 36, 20);
            if (Focused && ShowFocusCues && Enabled) Theme.FocusRing(g, new RectangleF(track.X - 2, track.Y - 2, track.Width + 4, track.Height + 4), 12, Theme.Mark);
            DrawSwitch(g, track, kn.V, hv.V, Enabled, dn.V);
            var text = new RectangleF(48, 0, Math.Max(0, Width - 50), Height);
            using (var b = new SolidBrush(Enabled ? ForeColor : Theme.Dim))
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                g.DrawString(Text ?? "", Font, b, text, f);
        }
    }


    // A launch option as a flat row of the page: the title (with a small butter "tested" mark, a title
    // starting with "★ "), up to two muted lines saying what it does, the switch at the right and a hairline under
    // it. No card, no border.
    class OptionCard : CheckBox
    {
        public string Line = "";
        readonly Mix hv, dn, kn;
        public OptionCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            hv = new Mix(this); dn = new Mix(this); kn = new Mix(this);
            AutoSize = false;
            Size = new Size(400, 70);
            Cursor = Cursors.Hand;
            Font = Theme.UiBold(10f);
            ForeColor = Theme.Text;
        }
        protected override void OnMouseEnter(EventArgs e) { hv.To(1, 140); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hv.To(0, 200); dn.To(0, 120); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { dn.To(1, 70); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dn.To(0, 140); base.OnMouseUp(e); }
        protected override void OnCheckedChanged(EventArgs e) { kn.To(Checked ? 1f : 0f, 190); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (!kn.Running) kn.Set(Checked ? 1f : 0f);
            float h = Enabled ? hv.V : 0f, d = Enabled ? dn.V : 0f;
            if (h > 0.01f || d > 0.01f)
                using (var path = Theme.Round(new RectangleF(0, 2, Width - 1, Height - 5), 10))
                using (var b = new SolidBrush(Color.FromArgb((int)(14 * h + 10 * d), Theme.Ink))) g.FillPath(b, path);
            using (var p = new Pen(Fx.Lerp(Theme.Rule, Theme.LineStrong, h * 0.5f))) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            if (Focused && ShowFocusCues && Enabled) Theme.FocusRing(g, new RectangleF(1.5f, 1.5f, Width - 3f, Height - 4f), 10, Theme.Mark);
            const int sw = 38;
            var title = Text ?? "";
            bool tested = title.StartsWith("★");
            // "◇": not tested in the game yet, marked EXPERIMENTAL in the warning colour.
            bool trial = !tested && title.StartsWith("◇");
            if (tested) title = title.TrimStart('★', ' ');
            if (trial) title = title.TrimStart('◇', ' ');
            // The switch a little high, and the mark (TESTED, EXPERIMENTAL) under it at the right: the title has the
            // whole width beside the switch (the Portuguese and French ones are long).
            bool marked = (tested || trial) && Enabled;
            // The switch level with the title; the mark under it.
            float swY = 8;
            Toggle.DrawSwitch(g, new RectangleF(Width - sw - 4, swY, sw, 22), kn.V, h, Enabled, d);
            float textW = Math.Max(20, Width - sw - 4 - 16);
            float markW = 0;
            using (var tf = Theme.PsLook ? Theme.Mono(7f) : Theme.UiBold(6.5f))
            {
                string mark = tested ? Theme.TestedText : trial ? Theme.ExperimentalText : "";
                mark = Theme.PsLook ? mark.ToLowerInvariant() : mark.ToUpperInvariant();
                float spacing = Theme.PsLook ? 0f : 0.9f;
                if (marked)
                {
                    markW = Theme.TrackedWidth(g, mark, tf, spacing);
                    float mx = Width - 4 - markW, my = swY + 22 + 9;
                    var mc = tested ? (Theme.PsLook ? Theme.Good : Theme.Cyan) : Theme.Warn;
                    using (var db = new SolidBrush(mc)) g.FillEllipse(db, mx - 9, my + 3.5f, 5, 5);
                    using (var mb = new SolidBrush(mc)) Theme.Tracked(g, mark, tf, mb, mx, my, spacing);
                    markW += 12;
                }
            }
            // The title as large as fits (down to 8.5 pt), then cut with "..." only if it still does not.
            using (var b = new SolidBrush(Enabled ? Theme.Text : Theme.Dim))
            using (var f = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Near, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                var font = Font;
                Font smaller = null;
                for (float size = Font.Size - 0.25f; size >= 8.5f && Theme.TextW(g, title, font) > textW; size -= 0.25f)
                {
                    if (smaller != null) smaller.Dispose();
                    font = smaller = new Font(Font.FontFamily, size, Font.Style);
                }
                g.DrawString(title, font, b, new RectangleF(2, 10, textW + 2, 22), f);
                if (smaller != null) smaller.Dispose();
            }
            // The description: whole lines only (no half-cut second line), the last one ends with "...". It stops
            // short of the mark under the switch.
            float lineW = Math.Max(20, Width - Math.Max(sw + 4, markW + 4) - 14);
            using (var lf = Theme.Ui(8.5f))
            using (var b = new SolidBrush(Enabled ? Fx.Lerp(Theme.Muted, Theme.Soft, h * 0.6f) : Theme.KnobDisabled))
            using (var f = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
                g.DrawString(Line ?? "", lf, b, new RectangleF(2, 32, lineW, Math.Max(10, Height - 35)), f);
        }
    }

    // A preset to pick, set as type: the name large (butter with a butter underline when picked, muted otherwise),
    // the resolution small under it, one more muted line. No box.
    class ModeCard : Control
    {
        public string Title, Tag2, Line;
        // The console look: one of a row of equal cards, the name in semibold, the resolution in monospace, a muted
        // tag; the picked one lighter with a light border.
        void PaintFlat(Graphics g)
        {
            float s = sel.V, h = Math.Max(hv.V, dn.V) * (1f - s);
            var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.Panel(g, card, Fx.Lerp(Fx.Lerp(Theme.Card, Theme.CardHover, h), Theme.Selected, s), Fx.Lerp(Fx.Lerp(Theme.Line, Theme.LineStrong, h), Theme.Mark, s), 6);
            const float pad = 11;
            float inner = Math.Max(10, Width - 2 * pad);
            using (var nf = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                float size = 10f;
                Font tf = Theme.UiBold(size);
                while (size > 8f && Theme.TextW(g, Title ?? "", tf) > inner) { tf.Dispose(); size -= 0.25f; tf = Theme.UiBold(size); }
                using (tf)
                using (var b = new SolidBrush(!Enabled ? Theme.Dim : Fx.Lerp(Theme.Soft, Theme.Text, Math.Max(h, s))))
                    g.DrawString(Title ?? "", tf, b, new RectangleF(pad, 13, inner, 20), nf);
                size = 8.5f;
                Font mf = Theme.Mono(size);
                while (size > 7f && Theme.TextW(g, Tag2 ?? "", mf) > inner) { mf.Dispose(); size -= 0.25f; mf = Theme.Mono(size); }
                using (mf)
                using (var b = new SolidBrush(Fx.Lerp(Theme.Dim, Theme.Text, Math.Max(s, h * 0.5f))))
                    g.DrawString(Tag2 ?? "", mf, b, new RectangleF(pad, 36, inner, 16), nf);
                size = 8f;
                Font lf = Theme.Ui(size);
                while (size > 6.25f && Theme.TextW(g, Line ?? "", lf) > inner) { lf.Dispose(); size -= 0.25f; lf = Theme.Ui(size); }
                using (lf)
                using (var b = new SolidBrush(Theme.Muted))
                    g.DrawString(Line ?? "", lf, b, new RectangleF(pad, 54, inner + 2, 16), nf);
            }
        }
        bool selected;
        readonly Mix hv, dn, sel;
        public bool Selected { get { return selected; } set { if (selected == value) return; selected = value; sel.To(value ? 1f : 0f, 240); Invalidate(); } }
        public ModeCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            hv = new Mix(this); dn = new Mix(this); sel = new Mix(this);
            Cursor = Cursors.Hand;
            Size = new Size(120, 78);
            Font = Theme.Mono(8.5f);
        }
        protected override void OnMouseEnter(EventArgs e) { hv.To(1, 140); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hv.To(0, 200); dn.To(0, 120); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { dn.To(1, 70); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dn.To(0, 140); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (!sel.Running) sel.Set(selected ? 1f : 0f);
            if (Theme.PsLook) { PaintFlat(g); return; }
            float s = sel.V, h = Math.Max(hv.V, dn.V);
            // A tile, as a console's list of saves: the card lighter on hover, lighter still with a white ring when picked.
            var card = new RectangleF(2, 2, Width - 5, Height - 5);
            Theme.Card2(g, card, Fx.Lerp(Fx.Lerp(Theme.Card, Theme.CardHover, h), Theme.Selected, s), 12);
            if (s > 0.01f)
                using (var path = Theme.Round(new RectangleF(1, 1, Width - 3, Height - 3), 13))
                using (var p = new Pen(Fx.Alpha(Theme.Mark, s), 2f)) g.DrawPath(p, path);
            const float pad = 9;
            float inner = Math.Max(10, Width - 2 * pad);
            // A smaller font where a line would be cut (the translations are longer), down to 7 pt.
            Func<string, float, Font> fit = (text, start) => {
                float pt = start;
                var f = Theme.Ui(pt);
                while (pt > 6.75f && Theme.TextW(g, text ?? "", f) > inner) { f.Dispose(); pt -= 0.25f; f = Theme.Ui(pt); }
                return f;
            };
            using (var nf = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                // The name as large as fits (the translations are longer).
                float size = 12.5f;
                Font tf = Theme.UiBold(size);
                while (size > 8.5f && Theme.TextW(g, Title ?? "", tf) > inner) { tf.Dispose(); size -= 0.5f; tf = Theme.UiBold(size); }
                using (tf)
                using (var b = new SolidBrush(!Enabled ? Theme.Dim : Fx.Lerp(Theme.Soft, Theme.Text, Math.Max(h, s))))
                    g.DrawString(Title ?? "", tf, b, new RectangleF(pad, 11, inner, 24), nf);
                using (var pf = fit(Tag2, 8.75f))
                using (var b = new SolidBrush(Fx.Lerp(Theme.Muted, Theme.Soft, Math.Max(s, h * 0.6f))))
                    g.DrawString(Tag2 ?? "", pf, b, new RectangleF(pad, 37, inner, 16), nf);
                using (var lf = fit(Line, 8f))
                using (var b = new SolidBrush(Theme.Muted))
                    g.DrawString(Line ?? "", lf, b, new RectangleF(pad, 54, inner, 16), nf);
            }
        }
    }

    // A button: the butter fill for the main action, a thin light outline otherwise (nothing behind it: it
    // takes what is under it, a card, the page or a poster's glow). Link: just the words (butter and underlined
    // when Main, i.e. picked), for choices that read as type. Shine: a soft sweep of light now and then (PLAY).
    class Pill : Button
    {
        public bool Link;
        bool main, shine, shineReg;
        float sweep = -1f;
        readonly Mix hv, dn, mn;
        public bool Main { get { return main; } set { if (main == value) return; main = value; mn.To(value ? 1f : 0f, 170); Invalidate(); if (shine) Anim.Poke(this); } }
        public bool Shine
        {
            get { return shine; }
            set
            {
                if (shine == value) return;
                shine = value;
                if (value && !shineReg) { shineReg = true; Anim.Register(this, true, Frame); }
            }
        }
        public Pill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            hv = new Mix(this); dn = new Mix(this); mn = new Mix(this);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.5f);
            Height = 34;
        }
        // The sweep: about a second of light every 5.5 s while the button can be pressed; no frames in between.
        int Frame(double t)
        {
            if (!Enabled || !main || Link || Theme.PsLook) { if (sweep >= 0) { sweep = -1f; Invalidate(); } return 5000; }
            const double period = 5.5;
            double p = t % period;
            if (p < 1.05) { sweep = (float)(p / 1.05); Invalidate(); return 33; }
            if (sweep >= 0) { sweep = -1f; Invalidate(); }
            return (int)((period - p) * 1000) + 5;
        }
        protected override void OnMouseEnter(EventArgs e) { hv.To(1, 140); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hv.To(0, 200); dn.To(0, 120); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { dn.To(1, 70); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dn.To(0, 150); base.OnMouseUp(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) dn.To(1, 70); base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) dn.To(0, 150); base.OnKeyUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) { hv.Set(0f); dn.Set(0f); sweep = -1f; } else if (shine) Anim.Poke(this); Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        // The console look: 6 px corners, a 1 px border, no glow and no sweep. The one primary button (Shine: PLAY)
        // is solid white with black type and a play triangle; a picked choice is a lighter fill with a light border;
        // the others a card-coloured fill with a quiet border. A Link is a segment: the picked one a filled row.
        void PaintFlat(Graphics g)
        {
            float h = Enabled ? hv.V : 0f, d = Enabled ? dn.V : 0f, m = mn.V;
            var label = Text ?? "";
            var r = new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f);
            bool focus = Focused && ShowFocusCues && Enabled;
            Color ink;
            if (Link)
            {
                float k = Math.Max(m, h * 0.5f);
                if (k > 0.01f)
                    using (var path = Theme.Round(r, 6))
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1f, k)), Theme.Selected))) g.FillPath(b, path);
                ink = !Enabled ? Theme.Faint : Fx.Lerp(Fx.Lerp(Theme.Muted, Theme.Text, h), Theme.Text, m);
            }
            else
            {
                bool primary = shine;
                Color fill, border;
                if (!Enabled) { fill = Color.FromArgb(0, Theme.Back); border = Theme.Line; ink = Theme.Faint; }
                else if (primary)
                {
                    var ghost = Fx.Lerp(Theme.Card, Theme.CardHover, h);
                    var solid = Fx.Lerp(Fx.Lerp(Theme.MainFill, Theme.MainHover, h), Theme.MainPressed, d);
                    fill = Fx.Lerp(ghost, solid, m); border = Fx.Lerp(Fx.Lerp(Theme.Line, Theme.LineStrong, h), solid, m);
                    ink = Fx.Lerp(Theme.Text, Theme.MainInk, m);
                }
                else
                {
                    var ghost = Fx.Lerp(Fx.Lerp(Theme.Card, Theme.CardHover, h), Theme.Selected, d);
                    var picked = Fx.Lerp(Theme.Selected, Theme.Quiet, d);
                    fill = Fx.Lerp(ghost, picked, m);
                    border = Fx.Lerp(Fx.Lerp(Theme.Line, Theme.LineStrong, h), Theme.Mark, m);
                    ink = Fx.Lerp(Fx.Lerp(ForeColor == Theme.Text ? Theme.Soft : ForeColor, Theme.Text, h), Theme.Text, m);
                }
                using (var path = Theme.Round(r, 6))
                {
                    if (fill.A > 0) using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                    using (var p = new Pen(border)) g.DrawPath(p, path);
                }
            }
            if (focus)
                using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 7))
                using (var p = new Pen(Color.FromArgb(200, Theme.Mark), 1.5f)) g.DrawPath(p, path);
            // PLAY (and "Close and play"): the arrow becomes a play triangle before the word, in capitals.
            bool play = shine && !Link && label.TrimEnd().EndsWith("→");
            if (play) label = label.TrimEnd().TrimEnd('→').TrimEnd().ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            var font = Font;
            Font smaller = null;
            float tri = play ? 16 : 0;
            float room = Math.Max(10, r.Width - 20 - tri);
            for (float size = Font.Size - 0.5f; size >= 7.5f && g.MeasureString(label, font).Width > room; size -= 0.5f)
            {
                if (smaller != null) smaller.Dispose();
                font = smaller = new Font(Font.FontFamily, size, Font.Style);
            }
            using (var b = new SolidBrush(ink))
            using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                if (play)
                {
                    float tw = Math.Min(room, Theme.TextW(g, label, font));
                    float x0 = r.X + (r.Width - tw - tri) / 2f, cy = r.Y + r.Height / 2f;
                    using (var path = new GraphicsPath())
                    {
                        path.AddPolygon(new[] { new PointF(x0, cy - 5.5f), new PointF(x0 + 9.5f, cy), new PointF(x0, cy + 5.5f) });
                        g.FillPath(b, path);
                    }
                    using (var lf = new StringFormat(f) { Alignment = StringAlignment.Near })
                        g.DrawString(label, font, b, new RectangleF(x0 + tri - 2, r.Y, tw + 8, r.Height), lf);
                }
                else if (g.MeasureString(label, font).Width > room && r.Height >= 32)
                    // Still too long at the smallest size (a French label in the side bar): two lines.
                    using (var wf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                    using (var two = new Font(Font.FontFamily, Math.Max(7.5f, Font.Size - 0.5f), Font.Style))
                        g.DrawString(label, two, b, new RectangleF(r.X + 8, r.Y, Math.Max(10, r.Width - 16), r.Height), wf);
                else g.DrawString(label, font, b, new RectangleF(r.X + 6, r.Y, Math.Max(10, r.Width - 12), r.Height), f);
            }
            if (smaller != null) smaller.Dispose();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (Theme.PsLook) { PaintFlat(g); return; }
            float h = hv.V, d = dn.V, m = mn.V, hd = Math.Max(h, d);
            var label = Text ?? "";
            float ring = !Enabled ? 0f : Focused && ShowFocusCues ? 1f : h;
            if (Link)
            {
                // Text as a tab: the picked one bright and semibold with a short line under it, the others quiet.
                using (var b = new SolidBrush(!Enabled ? Theme.KnobDisabled : Fx.Lerp(Fx.Lerp(Theme.Muted, Theme.Text, hd), Theme.Text, m)))
                using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                {
                    bool bold = m >= 0.5f;
                    var font = bold ? new Font("Segoe UI Semibold", Font.Size) : Font;
                    g.DrawString(label, font, b, new RectangleF(0, 0, Width, Height - 4), f);
                    float u = Math.Max(m, h * 0.6f);
                    if (u > 0.01f && Enabled)
                    {
                        float tw = Math.Min(Width - 2, Math.Max(18f, Theme.TextW(g, label, font) * 0.35f)) * Fx.Out(u);
                        using (var path = Theme.Round(new RectangleF((Width - tw) / 2f, Height - 5, tw, 3), 1.5f))
                        using (var ub = new SolidBrush(Fx.Lerp(Color.FromArgb(120, Theme.Ink), Theme.Mark, m))) g.FillPath(ub, path);
                    }
                    if (bold) font.Dispose();
                }
                if (Focused && ShowFocusCues && Enabled) Theme.FocusRing(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8, Theme.Mark);
                return;
            }
            // A whole pill a little inside the edge, so the ring of hover and focus fits around it.
            float sh = d * 1f;
            var r = new RectangleF(3f + sh, 3f + sh * 0.6f, Width - 7f - 2 * sh, Height - 7f - 1.2f * sh);
            float pr = r.Height / 2f;
            if (!Enabled)
            {
                using (var path = Theme.Round(r, pr))
                using (var b = new SolidBrush(Color.FromArgb(22, Theme.Ink))) g.FillPath(b, path);
            }
            else
            {
                // Glass for the others (the page shows through), solid white (the theme's main colour) for the main action.
                Color ghostFill = Color.FromArgb((int)(34 + 30 * h + 26 * d), Theme.Ink);
                Color mainFill = Fx.Lerp(Fx.Lerp(Theme.MainFill, Theme.MainHover, h), Theme.MainPressed, d);
                using (var path = Theme.Round(r, pr))
                {
                    if (m < 0.99f) using (var b = new SolidBrush(ghostFill)) g.FillPath(b, path);
                    if (m > 0.01f) using (var b = new SolidBrush(Fx.Alpha(mainFill, m))) g.FillPath(b, path);
                }
                if (sweep >= 0f && m > 0.9f)
                {
                    using (var path = Theme.Round(r, pr))
                    {
                        var st = g.Save();
                        g.SetClip(path, CombineMode.Intersect);
                        float bw = r.Height * 1.7f;
                        float x = r.X - bw + (r.Width + bw) * Fx.InOut(sweep);
                        var lit = Theme.PsLook ? Theme.Cyan : Color.White;
                        var blend = new ColorBlend(3) { Positions = new[] { 0f, 0.5f, 1f }, Colors = new[] { Color.FromArgb(0, lit), Color.FromArgb(Theme.PsLook ? 60 : 104, lit), Color.FromArgb(0, lit) } };
                        using (var b = new LinearGradientBrush(new RectangleF(x, r.Y, bw, r.Height), Color.White, Color.White, LinearGradientMode.Horizontal) { InterpolationColors = blend })
                            g.FillRectangle(b, x, r.Y - 1, bw, r.Height + 2);
                        g.Restore(st);
                    }
                }
                // Hover and keyboard focus: a white ring round the pill.
                if (ring > 0.02f)
                    using (var path = Theme.Round(new RectangleF(1f, 1f, Width - 3f, Height - 3f), (Height - 3f) / 2f))
                    using (var p = new Pen(Color.FromArgb((int)(ring * (main ? 170 : 225)), Theme.Ink), 2f)) g.DrawPath(p, path);
            }
            using (var b = new SolidBrush(Enabled ? Fx.Lerp(ForeColor, Theme.MainInk, m) : Theme.Faint))
            using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                // A label longer than the button (Portuguese and French ones often are) gets a smaller font
                // before it is cut with "...".
                var font = Font;
                Font smaller = null;
                float room = Math.Max(10, r.Width - Math.Min(24, r.Height * 0.6f));
                for (float size = Font.Size - 0.5f; size >= 7.5f && g.MeasureString(label, font).Width > room; size -= 0.5f)
                {
                    if (smaller != null) smaller.Dispose();
                    font = smaller = new Font(Font.FontFamily, size, Font.Style);
                }
                g.DrawString(label, font, b, new RectangleF(r.X + 6, r.Y, Math.Max(10, r.Width - 12), r.Height), f);
                if (smaller != null) smaller.Dispose();
            }
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }


    // A key (or a controller button) drawn as a key cap: "Left Ctrl / C" becomes two caps with a slash between.
    class KeyCap : Control
    {
        public bool Pad;
        public KeyCap()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // The console look labels its keys in the interface's type, as a console's button prompts.
            Font = Theme.PsLook ? new Font("Segoe UI Semibold", 8.75f) : Theme.Mono(8.75f);
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            var text = Text ?? "";
            using (var mid = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            using (var capFmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                if (text == "-" || text.Length == 0)
                {
                    using (var b = new SolidBrush(Theme.Dim)) g.DrawString("—", Font, b, new RectangleF(4, 0, Math.Max(10, Width - 4), Height), mid);
                    return;
                }
                float x = 0;
                var parts = text.Split(new[] { " / ", " + " }, StringSplitOptions.None);
                var joins = new List<string>();
                for (int i = 0, at = 0; i < parts.Length - 1; i++)
                {
                    int found = text.IndexOf(parts[i], at, StringComparison.Ordinal);
                    at = (found < 0 ? at : found) + parts[i].Length;
                    joins.Add(at + 3 <= text.Length ? text.Substring(at, 3).Trim() : "/");
                }
                for (int i = 0; i < parts.Length; i++)
                {
                    var w = (float)Math.Ceiling(g.MeasureString(parts[i], Font).Width) + 12;
                    if (x + w > Width) w = Math.Max(20, Width - x - 1);
                    var r = new RectangleF(x + 0.5f, 1.5f, w, Height - 4f);
                    Theme.Panel(g, r, Pad ? Theme.Back : Theme.Card, Pad ? Theme.Line : Theme.LineStrong, 7);
                    using (var b = new SolidBrush(Pad ? Theme.Dim : Theme.Text))
                        g.DrawString(parts[i], Font, b, r, capFmt);
                    x += w + 4;
                    if (i < joins.Count)
                    {
                        var jw = g.MeasureString(joins[i], Font).Width;
                        using (var b = new SolidBrush(Theme.Dim)) g.DrawString(joins[i], Font, b, new RectangleF(x, 0, jw + 4, Height), mid);
                        x += jw + 2;
                    }
                    if (x >= Width) break;
                }
            }
        }
    }

    // A button of the side bar, as a console's menu: the name only (Glyph, its number, is kept but not drawn), the
    // active one white and semibold with a short white line under it, the others quiet; a soft wash answers a hover.
    class NavButton : Control
    {
        public string Glyph;
        // The console look's line icon before the name (Icons.Draw: play, gauge, layers, pad, check, chip, download, help).
        public string Icon;
        // A smaller, quieter row (the side bar's links).
        public bool Small;
        bool active;
        readonly Mix hv, dn, act;
        public bool Active { get { return active; } set { if (active == value) return; active = value; act.To(value ? 1f : 0f, 220); Invalidate(); } }
        static Font semi, light;
        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            hv = new Mix(this); dn = new Mix(this); act = new Mix(this);
            Cursor = Cursors.Hand;
            Size = new Size(196, 38);
            Font = Theme.Ui(11f);
        }
        protected override void OnMouseEnter(EventArgs e) { hv.To(1, 140); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hv.To(0, 200); dn.To(0, 120); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { dn.To(1, 70); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { dn.To(0, 140); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        static Font flatFont, flatSmall;
        // The console look: a line icon and the name; the active row filled, a hovered one half way to it.
        void PaintFlat(Graphics g)
        {
            if (flatFont == null) { flatFont = Theme.Ui(10f); flatSmall = Theme.Ui(9f); }
            float a = act.V, h = Math.Max(hv.V, dn.V) * (1f - a);
            var back = Parent != null ? Parent.BackColor : Theme.Side;
            if (a > 0.01f || h > 0.01f)
                using (var path = Theme.Round(new RectangleF(0, 1, Width - 1, Height - 3), 6))
                using (var b = new SolidBrush(Fx.Lerp(back, Theme.Selected, Math.Max(a, h * 0.55f)))) g.FillPath(b, path);
            var c = Fx.Lerp(Fx.Lerp(Small ? Theme.Muted : Theme.Dim, Theme.Text, h), Theme.Text, a);
            float x = 12;
            if (!string.IsNullOrEmpty(Icon))
            {
                Icons.Draw(g, Icon, new RectangleF(x, (Height - 2) / 2f - 8, 16, 16), c);
                x += 28;
            }
            using (var b = new SolidBrush(c))
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                g.DrawString(Text ?? "", Small ? flatSmall : flatFont, b, new RectangleF(x, 0, Math.Max(10, Width - x - 6), Height - 2), f);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Side);
            Theme.Smooth(g);
            if (!act.Running) act.Set(active ? 1f : 0f);
            if (Theme.PsLook) { PaintFlat(g); return; }
            if (semi == null) { semi = new Font("Segoe UI Semibold", 11.5f); light = new Font("Segoe UI", 11.5f); }
            float a = act.V, h = Math.Max(hv.V, dn.V) * (1f - a);
            if (h > 0.02f)
                using (var path = Theme.Round(new RectangleF(4, 3, Width - 9, Height - 7), 10))
                using (var b = new SolidBrush(Color.FromArgb((int)(18 * h), Theme.Ink))) g.FillPath(b, path);
            var font = a >= 0.5f ? semi : light;
            const float x = 18;
            using (var b = new SolidBrush(Fx.Lerp(Fx.Lerp(Theme.Muted, Theme.Text, h), Theme.Text, a)))
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                g.DrawString(Text ?? "", font, b, new RectangleF(x, 0, Math.Max(10, Width - x - 8), Height - 4), f);
            // The line under the active one grows from its left when the page becomes this one.
            if (a > 0.02f)
                using (var path = Theme.Round(new RectangleF(x + 3, Height - 7, 22f * Fx.Out(a), 3), 1.5f))
                using (var b = new SolidBrush(Theme.Mark)) g.FillPath(b, path);
        }
    }

    // The console look's line icons, 16 px, drawn with a 1.5 px pen in one colour.
    static class Icons
    {
        public static void Draw(Graphics g, string name, RectangleF r, Color c)
        {
            float x = r.X, y = r.Y, s = r.Width / 16f;
            Func<float, float, PointF> P = (px, py) => new PointF(x + px * s, y + py * s);
            using (var p = new Pen(c, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(c))
            {
                switch (name)
                {
                    case "play":
                        using (var path = new GraphicsPath())
                        {
                            path.AddPolygon(new[] { P(4, 2.5f), P(13.5f, 8), P(4, 13.5f) });
                            g.FillPath(b, path);
                            using (var thin = new Pen(c, 1f) { LineJoin = LineJoin.Round }) g.DrawPath(thin, path);
                        }
                        break;
                    case "gauge":
                        g.DrawArc(p, x + 1.5f * s, y + 2.5f * s, 13 * s, 13 * s, 160, 220);
                        g.DrawLine(p, P(8, 9), P(11.5f, 5.5f));
                        g.FillEllipse(b, x + 6.6f * s, y + 7.6f * s, 2.8f * s, 2.8f * s);
                        break;
                    case "layers":
                        g.DrawPolygon(p, new[] { P(8, 2), P(14.5f, 5.5f), P(8, 9), P(1.5f, 5.5f) });
                        g.DrawLines(p, new[] { P(1.5f, 9), P(8, 12.5f), P(14.5f, 9) });
                        break;
                    case "pad":
                        using (var path = Theme.Round(new RectangleF(x + 0.75f * s, y + 3.5f * s, 14.5f * s, 9.5f * s), 4 * s)) g.DrawPath(p, path);
                        g.DrawLine(p, P(4.5f, 8.25f), P(7.5f, 8.25f));
                        g.DrawLine(p, P(6, 6.75f), P(6, 9.75f));
                        g.FillEllipse(b, x + 10.2f * s, y + 6.2f * s, 1.9f * s, 1.9f * s);
                        g.FillEllipse(b, x + 11.6f * s, y + 8.4f * s, 1.9f * s, 1.9f * s);
                        break;
                    case "check":
                        g.DrawEllipse(p, x + 1.25f * s, y + 1.25f * s, 13.5f * s, 13.5f * s);
                        g.DrawLines(p, new[] { P(5, 8.2f), P(7.2f, 10.4f), P(11, 6) });
                        break;
                    case "chip":
                        using (var path = Theme.Round(new RectangleF(x + 3.5f * s, y + 3.5f * s, 9 * s, 9 * s), 1.5f * s)) g.DrawPath(p, path);
                        foreach (var k in new[] { 6f, 10f })
                        {
                            g.DrawLine(p, P(k, 1), P(k, 3.5f)); g.DrawLine(p, P(k, 12.5f), P(k, 15));
                            g.DrawLine(p, P(1, k), P(3.5f, k)); g.DrawLine(p, P(12.5f, k), P(15, k));
                        }
                        break;
                    case "download":
                        g.DrawLine(p, P(8, 2), P(8, 10.5f));
                        g.DrawLines(p, new[] { P(4.5f, 7.5f), P(8, 11), P(11.5f, 7.5f) });
                        g.DrawLine(p, P(2.5f, 14), P(13.5f, 14));
                        break;
                    case "help":
                        g.DrawEllipse(p, x + 1.25f * s, y + 1.25f * s, 13.5f * s, 13.5f * s);
                        g.DrawArc(p, x + 5.6f * s, y + 4.2f * s, 4.8f * s, 4.4f * s, 180, 250);
                        g.DrawLine(p, P(8, 8.7f), P(8, 9.6f));
                        g.FillEllipse(b, x + 7.15f * s, y + 11.1f * s, 1.7f * s, 1.7f * s);
                        break;
                    case "external":
                        g.DrawLines(p, new[] { P(6.5f, 3), P(13, 3), P(13, 9.5f) });
                        g.DrawLine(p, P(13, 3), P(4, 12));
                        break;
                    case "send":
                        g.DrawPolygon(p, new[] { P(1.5f, 7.5f), P(14.5f, 2), P(10, 14), P(7.5f, 9) });
                        g.DrawLine(p, P(7.5f, 9), P(14.5f, 2));
                        break;
                }
            }
        }
    }

    // What a control drawn over a poster's glow asks it for: the glow behind a rectangle (poster coordinates).
    interface IBackdrop { void PaintBackdrop(Graphics g, Rectangle area); }

    // A full-width header painted on its own glow: deep plum, a soft magenta glow at the left and a peach one at
    // the top right that fades out at the bottom, so nothing shows where it ends. Buttons placed on it take the
    // glow behind them (IBackdrop) instead of a flat colour. The glow is painted once into a bitmap (again only
    // when its size or its drift changes), so repainting a button or a ring is a plain copy.
    class Poster : Control, IBackdrop
    {
        Bitmap bg;
        int bgW, bgH, bgKey = int.MinValue;
        // The glows' drift (pixels, in steps of 3) and breath (-8..8), set by a poster that animates them.
        protected int gMx, gMy, gPx, gPy, gBreath;
        protected readonly Mix intro;
        public Poster()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = 900;
            intro = new Mix(this);
            intro.Set(1f);
        }
        // 0..1: how far the headline has faded and slid in (a page was just opened).
        protected float Intro { get { return intro.V; } }
        public void PlayIntro() { intro.Set(0f); intro.To(1f, 240); }
        protected int BackKey() { return unchecked(gMx * 73856093 ^ gMy * 19349663 ^ gPx * 83492791 ^ gPy * 2654435 ^ gBreath * 97); }

        void Rebuild(int key)
        {
            if (bg == null || bgW != Width || bgH != Height)
            {
                if (bg != null) bg.Dispose();
                bg = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                bgW = Width; bgH = Height;
            }
            bgKey = key;
            float br = gBreath / 8f;
            float ak = 1f + 0.05f * br, rk = 1f + 0.03f * br, bk = 1f - 0.05f * br, sk = 1f - 0.03f * br;
            using (var g = Graphics.FromImage(bg))
            {
                if (Theme.PsLook)
                {
                    // The console's backdrop: the page itself, flat (no gradient, no glow).
                    g.Clear(Theme.Back);
                    return;
                }
                g.Clear(Theme.Back);
                Theme.Smooth(g);
                Theme.Glow(g, Width * 0.20f + gMx, Height * 0.62f + gMy, Width * 0.55f * rk, Height * 0.98f * rk, Theme.GlowMagenta, (int)(170 * ak));
                Theme.Glow(g, Width * 0.17f + gMx * 1.5f, Height * 0.68f + gMy * 1.5f, Width * 0.26f * rk, Height * 0.60f * rk, Theme.Glow2, (int)(120 * ak));
                Theme.Glow(g, Width * 0.98f + gPx, Height * 0.02f + gPy, Width * 0.32f * sk, Height * 0.80f * sk, Theme.GlowPeach, (int)(112 * bk));
                int fade = Math.Min(96, Height / 2);
                using (var b = new LinearGradientBrush(new Rectangle(0, Height - fade, Math.Max(1, Width), fade + 1), Color.FromArgb(0, Theme.Back), Theme.Back, 90f))
                    g.FillRectangle(b, 0, Height - fade, Width, fade + 1);
            }
        }

        public virtual void PaintBackdrop(Graphics g, Rectangle area)
        {
            if (Width <= 0 || Height <= 0) return;
            int key = BackKey();
            if (bg == null || bgW != Width || bgH != Height || bgKey != key) Rebuild(key);
            var r = Rectangle.Intersect(area, new Rectangle(0, 0, Width, Height));
            if (r.Width <= 0 || r.Height <= 0) return;
            g.DrawImage(bg, r, r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && bg != null) { bg.Dispose(); bg = null; }
            base.Dispose(disposing);
        }
        // The headline's big type: the heavy word then (a line under it, or after it) the italic serif run in butter.
        // The console look writes both runs thin (Segoe UI Light), as a console's titles are.
        public static Font Heavy(float pt) { return new Font(Theme.PsLook ? "Segoe UI Light" : "Segoe UI Black", pt); }
        // Plum keeps its italic serif; the other themes write the second run in the interface's own type.
        public static Font Serif(float pt) { return Theme.SerifAccent ? new Font("Georgia", pt, FontStyle.Italic) : new Font(Theme.PsLook ? "Segoe UI Light" : "Segoe UI Semibold", pt); }
        // The letter spacing of the heavy run (tight for the black type, almost none for the thin one).
        public static float Track { get { return Theme.PsLook ? -0.4f : -1.5f; } }
    }

    // The head of the Play page, as a poster: tiny two-line labels along the top and bottom rules, the giant
    // headline (a heavy word, an italic serif line in butter), one status sentence, the readiness steps as
    // milestone chips on two thin orbit rings. The PLAY button and the others sit on it as child controls.
    // Alive: the rings turn, the chips drift on them, the glows breathe and wander, and a liquid blob of
    // white, butter and peach in the middle leans toward the cursor (all of it only while the launcher is
    // the window in front and no game runs: Anim).
    class Hero : Poster
    {
        public const int Rows = 362, TopRule = 62, BottomRule = 314;
        public string Brand = "", BrandValue = "", RightLabel = "", RightValue = "";
        public string Title = "", Accent = "", Status = "";
        // The facts along the bottom rule: label, value, colour.
        public string[] FactLabels = new string[0], FactValues = new string[0];
        public Color[] FactColors = new Color[0];
        // The milestones: a name, what it says now, 1 done / 0 missing / -1 unknown.
        public string[] StepNames = new string[0], Steps = new string[0];
        int[] states = new int[0];
        bool statesSeen;
        readonly Mix[] dot = new Mix[4], burst = new Mix[4];
        public int[] States { get { return states; } set { SetStates(value); } }

        double orbitT;
        float leanX, leanY, tLeanX, tLeanY;
        long rippleAt = -100000;
        Bitmap blob;
        readonly byte[] blobBuf = new byte[BN * BN * 4];
        readonly float[] bx = new float[3], by = new float[3], br2 = new float[3];
        const int BN = 64;
        static readonly Pen ringPen = new Pen(Theme.Ring, 1f);
        static readonly Pen arcSoft = new Pen(Color.FromArgb(64, Theme.Ink), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        static readonly Pen arcBright = new Pen(Color.FromArgb(200, Theme.Ink), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

        public Hero()
        {
            Height = Rows;
            for (int i = 0; i < 4; i++) { dot[i] = new Mix(InvalOrbit); burst[i] = new Mix(InvalOrbit); }
            Anim.Register(this, true, Frame);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && blob != null) { blob.Dispose(); blob = null; }
            base.Dispose(disposing);
        }

        // The readiness card at the right of the headline (it used to be the orbit; the name stays for the
        // invalidations that animate it).
        public string StepsTitle = "Ready to play";
        const int CardW = 360;
        RectangleF StepsRect() { return new RectangleF(Width - 40 - CardW, TopRule + 26, CardW, BottomRule - TopRule - 52); }
        Rectangle OrbitRect()
        {
            var r = StepsRect();
            return Rectangle.Inflate(Rectangle.Round(r), 26, 8);
        }
        void InvalOrbit() { if (!IsDisposed) Invalidate(OrbitRect()); }

        // A milestone that turns done fills its dot and sends a ring out of it; one that was done from the start just is.
        void SetStates(int[] value)
        {
            var old = states;
            states = value ?? new int[0];
            for (int i = 0; i < 4 && i < states.Length; i++)
            {
                bool done = states[i] == 1, was = i < old.Length && old[i] == 1;
                if (!statesSeen) dot[i].Set(done ? 1f : 0f);
                else
                {
                    dot[i].To(done ? 1f : 0f, 480);
                    if (done && !was) { burst[i].Set(0f); burst[i].To(1f, 950); }
                }
            }
            if (states.Length > 0) statesSeen = true;
        }

        // PLAY was pressed: one soft ripple through the blob.
        public void Ripple() { if (!Anim.Live) return; rippleAt = Anim.Now; Anim.Poke(this); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            float dx = e.X - (Width - 200), dy = e.Y - (TopRule + BottomRule) / 2f - 38;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d < 1f) { tLeanX = tLeanY = 0; }
            else { float k = Math.Min(10f, d * 0.03f); tLeanX = dx / d * k; tLeanY = dy / d * k; }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { tLeanX = tLeanY = 0; base.OnMouseLeave(e); }

        static int Q(double v) { return (int)Math.Round(v / 3.0) * 3; }

        // One ambient frame (about every 50 ms while the window is in front).
        int Frame(double t)
        {
            // The console look is still: nothing breathes or drifts.
            if (Theme.PsLook) return 5000;
            orbitT = t;
            int before = BackKey();
            const double tau = 2 * Math.PI;
            gBreath = (int)Math.Round(8 * Math.Sin(t * tau / 11.0));
            gMx = Q(Width * 0.030 * Math.Sin(t * tau / 37.0) + Width * 0.012 * Math.Sin(t * tau / 23.0 + 1.3));
            gMy = Q(Height * 0.060 * Math.Sin(t * tau / 31.0 + 0.7) + Height * 0.020 * Math.Sin(t * tau / 19.0));
            gPx = Q(-Width * 0.024 * Math.Sin(t * tau / 43.0 + 2.1) + Width * 0.010 * Math.Sin(t * tau / 27.0));
            gPy = Q(Height * 0.080 * Math.Sin(t * tau / 41.0 + 0.2));
            leanX += (tLeanX - leanX) * 0.16f; leanY += (tLeanY - leanY) * 0.16f;
            // Only the glows breathe now: the page is redrawn when they moved, nothing otherwise.
            if (BackKey() != before) Invalidate();
            return 50;
        }

        // The liquid blob: three soft circles that orbit slowly and merge and part (a metaball field on a 64 x 64 grid),
        // white, butter and peach; a faint halo where the field is weak. Drawn into a small bitmap, then scaled up.
        void UpdateBlob(double t)
        {
            if (blob == null) blob = new Bitmap(BN, BN, PixelFormat.Format32bppPArgb);
            double s = (Anim.Now - rippleAt) / 1000.0;
            float rip = s < 1.8 ? (float)(Math.Exp(-s * 2.4) * Math.Sin(s * 12.0)) : 0f;
            float lx = leanX / 10f, ly = leanY / 10f;
            double[] per = { 26, 19, 15 }, orb = { 0.18, 0.33, 0.30 }, ph = { 0.4, 2.2, 4.1 };
            float[] rad = { 0.45f, 0.35f, 0.27f };
            for (int i = 0; i < 3; i++)
            {
                double w = t * 2 * Math.PI / per[i] * (i == 2 ? -1 : 1) + ph[i];
                bx[i] = (float)(Math.Cos(w) * orb[i]) + lx * 0.05f * (i + 1);
                by[i] = (float)(Math.Sin(w * 0.85 + i) * orb[i] * 0.9) + ly * 0.05f * (i + 1);
                float r = rad[i] * (1f + 0.05f * (float)Math.Sin(t * 0.9 + i * 2.0) + 0.07f * rip);
                br2[i] = r * r;
            }
            const float rw = 255, gw = 246, bw = 252, rb = 255, gb = 244, bb = 163, rp = 255, gp = 178, bp = 166;
            for (int y = 0; y < BN; y++)
            {
                float v = (y + 0.5f) / BN * 2f - 1f;
                for (int x = 0; x < BN; x++)
                {
                    float u = (x + 0.5f) / BN * 2f - 1f;
                    float f = 0, w0 = 0, w1 = 0, w2 = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        float dx = u - bx[i], dy = v - by[i];
                        float fi = br2[i] / (dx * dx + dy * dy + 0.0006f);
                        f += fi;
                        float wi = fi * fi;
                        if (i == 0) w0 = wi; else if (i == 1) w1 = wi; else w2 = wi;
                    }
                    int o = (y * BN + x) * 4;
                    float edge = 1f - Fx.SmoothStep(0.55f, 0.98f, (float)Math.Sqrt(u * u + v * v));
                    float a = Fx.SmoothStep(0.80f, 1.12f, f) * edge, halo = Fx.SmoothStep(0.35f, 1.0f, f) * 0.13f * edge;
                    float A = Math.Max(a, halo);
                    if (A <= 0.002f) { blobBuf[o] = blobBuf[o + 1] = blobBuf[o + 2] = blobBuf[o + 3] = 0; continue; }
                    float ws = w0 + w1 + w2 + 1e-6f;
                    float r = (w0 * rw + w1 * rb + w2 * rp) / ws, g = (w0 * gw + w1 * gb + w2 * gp) / ws, b = (w0 * bw + w1 * bb + w2 * bp) / ws;
                    float hi = Fx.SmoothStep(1.9f, 3.6f, f) * 0.4f;
                    r += (255 - r) * hi; g += (246 - g) * hi; b += (252 - b) * hi;
                    // Toward peach in the faint halo.
                    r += (rp - r) * (1f - a); g += (gp - g) * (1f - a); b += (bp - b) * (1f - a);
                    blobBuf[o] = (byte)(b * A); blobBuf[o + 1] = (byte)(g * A); blobBuf[o + 2] = (byte)(r * A); blobBuf[o + 3] = (byte)(A * 255f);
                }
            }
            var data = blob.LockBits(new Rectangle(0, 0, BN, BN), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            System.Runtime.InteropServices.Marshal.Copy(blobBuf, 0, data.Scan0, blobBuf.Length);
            blob.UnlockBits(data);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var clip = e.ClipRectangle;
            PaintBackdrop(g, clip);
            Theme.Smooth(g);
            if (Theme.PsLook) { PaintFlat(g); return; }
            float lx = 40, rx = Width - 40, k = Intro;
            if (clip.Top < TopRule)
            {
                Theme.Meta(g, Brand, BrandValue, Theme.Muted, new RectangleF(lx, 15, 320, 34), StringAlignment.Near);
                if (!string.IsNullOrEmpty(RightLabel)) Theme.Meta(g, RightLabel, RightValue, Theme.Muted, new RectangleF(rx - 320, 15, 320, 34), StringAlignment.Far);
            }
            using (var p = new Pen(Theme.HairWhite))
            {
                g.DrawLine(p, 0, TopRule, Width, TopRule);
                g.DrawLine(p, 0, BottomRule, Width, BottomRule);
            }
            if (clip.IntersectsWith(OrbitRect())) DrawSteps(g);
            if (clip.IntersectsWith(new Rectangle(0, TopRule, Math.Max(10, Width - 440), BottomRule - TopRule)))
            {
                g.TranslateTransform(0, (1f - k) * 10f);
                DrawHeadline(g, lx, k);
                using (var f = Theme.Ui(10.5f))
                using (var b = new SolidBrush(Fx.Alpha(Theme.Soft, k)))
                using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                    g.DrawString(Status ?? "", f, b, new RectangleF(lx, 204, Math.Max(100, Math.Min(440, Width - 446 - lx)), 44), sf);
                g.ResetTransform();
            }
            // The facts along the bottom rule: the first at the left, the last at the right, the others between.
            int n = FactLabels.Length;
            if (n > 0 && clip.Bottom > BottomRule)
            {
                float slot = (rx - lx) / n;
                for (int i = 0; i < n; i++)
                {
                    var al = i == 0 ? StringAlignment.Near : i == n - 1 ? StringAlignment.Far : StringAlignment.Center;
                    var c = i < FactColors.Length ? FactColors[i] : Theme.Muted;
                    Theme.Meta(g, FactLabels[i], i < FactValues.Length ? FactValues[i] : "", c, new RectangleF(lx + i * slot, BottomRule + 10, slot - 10, 34), al);
                }
            }
        }

        // ---------------------------------------------------------------- the console look's head of the Play page
        // The app's icon, its name with the build in a small code chip and what it runs, a monospace line of the
        // hardware, a thin rule; then a card with a check mark for each step the launcher has verified (and its
        // two buttons at the right, child controls placed by the page), and a tinted banner with the headline
        // and the one sentence of status. No glow, no gradient.
        public const int FlatRows = 276, FlatCardY = 140, FlatCardH = 52, FlatBannerY = 208, FlatBannerH = 60;
        public static int RowsNow { get { return Theme.PsLook ? FlatRows : Rows; } }
        public string AppName = "Julia's Launcher", Build = "";
        // The hardware as short values ("12 GB VRAM"), in the colours of FactColors.
        public string[] FactShort = new string[0];
        // The banner's tone: 1 ready (green), 0 something missing (amber), -1 neither (a task, the game running).
        public int Tone = 1;
        // Room at the right of the checks' card that its buttons take.
        public int CardButtonsW = 0;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, int[] ids, uint n, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);
        static Bitmap appIcon;
        static bool appIconTried;
        // The program's own icon, large (the window's icon is only 32 px).
        static Bitmap AppIcon()
        {
            if (appIconTried) return appIcon;
            appIconTried = true;
            try
            {
                var h = new IntPtr[1];
                var ids = new int[1];
                if (PrivateExtractIcons(Application.ExecutablePath, 0, 128, 128, h, ids, 1, 0) > 0 && h[0] != IntPtr.Zero)
                {
                    using (var ic = Icon.FromHandle(h[0])) appIcon = ic.ToBitmap();
                    DestroyIcon(h[0]);
                }
            }
            catch (Exception) { appIcon = null; }
            return appIcon;
        }

        static Font flatName, flatChip, flatMono, flatCheck, flatBannerTitle, flatBannerText, flatTile;
        void PaintFlat(Graphics g)
        {
            if (flatName == null)
            {
                flatName = Theme.Ui(10.5f); flatChip = Theme.Mono(8.75f); flatMono = Theme.Mono(9f); flatCheck = Theme.Ui(9f);
                flatBannerTitle = Theme.UiBold(10f); flatBannerText = Theme.Ui(9f); flatTile = new Font("Segoe UI Semibold", 20f);
            }
            float lx = 40, rx = Width - 40;
            const float icon = 64, top = 32;
            var icoRect = new RectangleF(lx, top, icon, icon);
            var bmp = AppIcon();
            if (bmp != null)
            {
                var st = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, icoRect);
                g.Restore(st);
            }
            else
            {
                Theme.Panel(g, icoRect, Theme.Card, Theme.Line, 6);
                using (var b = new SolidBrush(Theme.Text))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("VI", flatTile, b, icoRect, sf);
            }
            float tx = lx + icon + 22, room = Math.Max(40, rx - tx);
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                // The name line: the name, the build in a code chip, what it runs.
                float y = top + 9, x = tx;
                float nameAsc = Theme.AscentPx(g, flatName), chipAsc = Theme.AscentPx(g, flatChip);
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(AppName ?? "", flatName, b, x, y, sf);
                x += Theme.TextW(g, AppName ?? "", flatName);
                Action<string> dot = sep => {
                    using (var b = new SolidBrush(Theme.Faint)) g.DrawString(sep, flatName, b, x, y, sf);
                    x += Theme.TextW(g, sep, flatName);
                };
                if (!string.IsNullOrEmpty(Build))
                {
                    dot("  ·  ");
                    float cw = Theme.TextW(g, Build, flatChip) + 14;
                    var chip = new RectangleF(x, y - 3, cw, 22);
                    Theme.Panel(g, chip, Theme.Back, Theme.Line, 4);
                    using (var b = new SolidBrush(Theme.Text)) g.DrawString(Build, flatChip, b, x + 7, y + nameAsc - chipAsc, sf);
                    x += cw;
                }
                if (!string.IsNullOrEmpty(RightValue) && x + 40 < rx)
                {
                    dot("  ·  ");
                    using (var b = new SolidBrush(Theme.Soft)) g.DrawString(RightValue, flatName, b, new RectangleF(x, y, Math.Max(10, rx - x), 22), sf);
                }
                // The hardware, monospace, quiet; a value that holds the game back keeps its warning colour.
                y = top + 38; x = tx;
                for (int i = 0; i < FactShort.Length; i++)
                {
                    var text = FactShort[i] ?? "";
                    if (text.Length == 0) continue;
                    if (x > tx)
                    {
                        using (var b = new SolidBrush(Theme.Faint)) g.DrawString("  ·  ", flatMono, b, x, y, sf);
                        x += Theme.TextW(g, "  ·  ", flatMono);
                    }
                    float w = Theme.TextW(g, text, flatMono);
                    if (x + w > rx) w = Math.Max(0, rx - x);
                    if (w < 12) break;
                    var c = i < FactColors.Length && FactColors[i] == Theme.Warn ? Theme.Warn : Theme.Muted;
                    using (var b = new SolidBrush(c)) g.DrawString(text, flatMono, b, new RectangleF(x, y, w + 2, 20), sf);
                    x += w;
                }
            }
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, lx, top + icon + 22, rx, top + icon + 22);

            // The checks: only what the launcher has verified gets a check mark.
            var card = new RectangleF(lx, FlatCardY, rx - lx, FlatCardH);
            Theme.Panel(g, card, Theme.Card, Theme.Line, 6);
            float cx = card.X + 18, limit = card.Right - CardButtonsW - 16, mid = card.Y + card.Height / 2f;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, LineAlignment = StringAlignment.Center, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                for (int i = 0; i < Steps.Length; i++)
                {
                    int state = i < states.Length ? states[i] : -1;
                    var text = Steps[i] ?? "";
                    float w = Theme.TextW(g, text, flatCheck);
                    if (cx + 18 + w > limit) break;
                    var c = state == 1 ? Theme.Good : state == 0 ? Theme.Warn : Theme.Faint;
                    if (state == 1)
                        using (var p = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(p, new[] { new PointF(cx, mid), new PointF(cx + 3.5f, mid + 3.5f), new PointF(cx + 10, mid - 4) });
                    else if (state == 0)
                    {
                        using (var p = new Pen(c, 1.4f)) g.DrawEllipse(p, cx, mid - 5.5f, 11, 11);
                        using (var p = new Pen(c, 1.4f)) { g.DrawLine(p, cx + 5.5f, mid - 3, cx + 5.5f, mid + 0.8f); g.DrawLine(p, cx + 5.5f, mid + 2.4f, cx + 5.5f, mid + 2.9f); }
                    }
                    else using (var b = new SolidBrush(c)) g.FillEllipse(b, cx + 3, mid - 2.5f, 5, 5);
                    using (var b = new SolidBrush(state == 0 ? Theme.Warn : Theme.Soft))
                        g.DrawString(text, flatCheck, b, new RectangleF(cx + 17, card.Y, w + 4, card.Height), sf);
                    cx += 17 + w + 26;
                }

            // The banner: the headline in one line, then the status sentence.
            var tone = Tone == 1 ? Theme.Good : Tone == 0 ? Theme.Warn : Theme.Muted;
            var ban = new RectangleF(lx, FlatBannerY, rx - lx, FlatBannerH);
            Theme.Panel(g, ban, Fx.Lerp(Theme.Back, tone, Tone < 0 ? 0.05f : 0.07f), Fx.Lerp(Theme.Back, tone, Tone < 0 ? 0.25f : 0.38f), 6);
            float ix = ban.X + 18, iy = ban.Y + ban.Height / 2f - 8;
            using (var b = new SolidBrush(Fx.Lerp(Theme.Back, tone, 0.85f))) g.FillEllipse(b, ix, iy, 16, 16);
            using (var p = new Pen(Theme.Back, 1.8f))
            {
                g.DrawLine(p, ix + 8, iy + 7, ix + 8, iy + 12);
                g.DrawLine(p, ix + 8, iy + 4, ix + 8, iy + 4.6f);
            }
            float bx = ix + 30, bw = Math.Max(20, ban.Right - 18 - bx);
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                var head = ((Title ?? "") + " " + (Accent ?? "")).Trim();
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(head, flatBannerTitle, b, new RectangleF(bx, ban.Y + 11, bw, 20), sf);
                using (var b = new SolidBrush(Theme.Dim)) g.DrawString(Status ?? "", flatBannerText, b, new RectangleF(bx, ban.Y + 32, bw, 18), sf);
            }
        }

        // "Ready" in heavy type, "when you are." under it in the italic serif, both as large as fit left of the rings.
        void DrawHeadline(Graphics g, float lx, float k)
        {
            float maxW = Math.Max(160, Width - 446 - lx - 16);
            float pt = 44f;
            Font hf = Heavy(pt), af = Serif(pt);
            while (pt > 24f && (Theme.TrackedWidth(g, Title ?? "", hf, Track) > maxW || Theme.TextW(g, Accent ?? "", af) > maxW))
            {
                pt -= 2f; hf.Dispose(); af.Dispose(); hf = Heavy(pt); af = Serif(pt);
            }
            float scale = pt / 44f;
            float baseline = 130;
            using (hf) using (af)
            {
                using (var b = new SolidBrush(Fx.Alpha(Theme.Text, k))) Theme.Tracked(g, Title ?? "", hf, b, lx - 1, baseline - Theme.AscentPx(g, hf), Track);
                using (var b = new SolidBrush(Fx.Alpha(Theme.Cyan, k)))
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(Accent ?? "", af, b, lx - 1, baseline + 56 * scale - Theme.AscentPx(g, af), sf);
            }
        }

        // The readiness card: a title with "3/4" and a thin progress bar, then the four steps as rows. A step's
        // circle fills with the accent and shows a tick when it is done (a ring spreads from it the moment it
        // turns done), is outlined in the warning colour while it is missing, faint while not known.
        static Font stepTitleFont, stepNameFont, stepDetailFont, tickFont;
        void DrawSteps(Graphics g)
        {
            if (stepTitleFont == null) { stepTitleFont = Theme.UiBold(11f); stepNameFont = Theme.UiBold(9.75f); stepDetailFont = Theme.Ui(8.75f); tickFont = Theme.UiBold(8f); }
            var r = StepsRect();
            if (r.Width < 120 || r.Height < 120) return;
            // A soft shadow, then the card.
            using (var path = Theme.Round(new RectangleF(r.X, r.Y + 6, r.Width, r.Height), 14))
            using (var b = new SolidBrush(Theme.Shadow)) g.FillPath(b, path);
            Theme.Card2(g, r, Theme.Card, 14);
            int n = Math.Min(4, Steps.Length), done = 0;
            for (int i = 0; i < n && i < states.Length; i++) if (states[i] == 1) done++;
            float pad = 20;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(StepsTitle ?? "", stepTitleFont, b, new RectangleF(r.X + pad, r.Y + 16, r.Width - 2 * pad - 50, 22), sf);
                var count = done + "/" + n;
                using (var b = new SolidBrush(done == n && n > 0 ? Theme.Cyan : Theme.Muted))
                using (var far = new StringFormat(sf) { Alignment = StringAlignment.Far })
                    g.DrawString(count, stepTitleFont, b, new RectangleF(r.Right - pad - 60, r.Y + 16, 60, 22), far);
            }
            // The progress bar.
            var track = new RectangleF(r.X + pad, r.Y + 44, r.Width - 2 * pad, 4);
            using (var path = Theme.Round(track, 2)) using (var b = new SolidBrush(Theme.Quiet)) g.FillPath(b, path);
            float part = n == 0 ? 0f : 0f;
            for (int i = 0; i < n && i < 4; i++) part += dot[i].V / n;
            if (part > 0.005f)
                using (var path = Theme.Round(new RectangleF(track.X, track.Y, Math.Max(4, track.Width * part), track.Height), 2))
                using (var b = new SolidBrush(Theme.Cyan)) g.FillPath(b, path);
            // The rows.
            float top = r.Y + 60, rowH = (r.Bottom - 10 - top) / Math.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                float y = top + i * rowH, cy = y + rowH / 2f;
                if (i > 0) using (var p = new Pen(Theme.Rule)) g.DrawLine(p, r.X + pad, y, r.Right - pad, y);
                int state = i < states.Length ? states[i] : -1;
                float fill = i < 4 ? dot[i].V : 0f, cx = r.X + pad + 9;
                if (i < 4 && burst[i].Running)
                {
                    float rr = 9f + 10f * Fx.Out(burst[i].V);
                    using (var p = new Pen(Fx.Alpha(Theme.Cyan, 1f - burst[i].V), 2f)) g.DrawEllipse(p, cx - rr, cy - rr, rr * 2, rr * 2);
                }
                var ring = state == 0 ? Theme.HotPink : state == 1 ? Theme.Cyan : Theme.Faint;
                using (var p = new Pen(ring, 1.6f)) g.DrawEllipse(p, cx - 9, cy - 9, 18, 18);
                if (fill > 0.01f)
                {
                    float d = 18f * fill;
                    using (var b = new SolidBrush(Theme.Cyan)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
                    if (fill > 0.6f)
                        using (var b = new SolidBrush(Fx.Alpha(Theme.OnAccent, (fill - 0.6f) / 0.4f)))
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString("✓", tickFont, b, new RectangleF(cx - 9, cy - 9, 18, 18), sf);
                }
                else if (state == 0)
                    using (var b = new SolidBrush(Fx.Alpha(Theme.HotPink, 0.18f))) g.FillEllipse(b, cx - 9, cy - 9, 18, 18);
                float tx = cx + 20;
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
                {
                    var name = i < StepNames.Length ? StepNames[i] : "";
                    float nameW = Math.Min(110, Theme.TextW(g, name, stepNameFont) + 4);
                    using (var b = new SolidBrush(Theme.Text)) g.DrawString(name, stepNameFont, b, new RectangleF(tx, cy - 11, nameW, 22), sf);
                    using (var b = new SolidBrush(state == 0 ? Theme.HotPink : Theme.Muted))
                    using (var far = new StringFormat(sf) { Alignment = StringAlignment.Far })
                        g.DrawString(Steps[i] ?? "", stepDetailFont, b, new RectangleF(tx + nameW + 8, cy - 11, r.Right - pad - (tx + nameW + 8), 22), far);
                }
            }
        }
    }

    // The head of the other pages: the same poster, smaller. Two tiny labels on the rule, the headline (heavy word
    // and italic serif run on one line), and a short quiet line under it. Pills may sit on it. The headline and
    // the line under it fade and slide in (about 200 ms) when the page opens.
    class PageHead : Poster
    {
        public string Eye = "", EyeValue = "", RightLabel = "", RightValue = "";
        public Color RightColor = Theme.Muted;
        public string Title = "", Accent = "", Sub = "";
        public int SubWidth = 540;
        public PageHead() { Height = 150; }
        // The console look's head is short: the title on one line, the quiet line under it, a rule at its foot.
        public const int FlatSubY = 62;
        // Where a button placed on the head sits (its top), and how tall it is.
        public static int ButtonY { get { return Theme.PsLook ? FlatSubY - 2 : 84; } }
        public static int ButtonH { get { return Theme.PsLook ? 36 : 46; } }
        // The head's height for a quiet line `subH` tall (0: none).
        public static int HeightFor(int subH)
        {
            if (Theme.PsLook) return subH > 0 ? Math.Max(FlatSubY + subH + 20, FlatSubY + ButtonH + 18) : FlatSubY + 8;
            return 150 + (subH > 0 ? subH + 8 : 0);
        }
        static Font flatTitle, flatRight, flatRightValue;
        void PaintFlat(Graphics g)
        {
            if (flatTitle == null) { flatTitle = Theme.UiBold(15f); flatRight = Theme.Ui(8.5f); flatRightValue = Theme.UiBold(9f); }
            float lx = 40, rx = Width - 40;
            float rightW = 0;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                // What the page reports at the right (Setup's progress): a quiet label over its value.
                if (!string.IsNullOrEmpty(RightLabel))
                {
                    rightW = Math.Min(320, Math.Max(Theme.TextW(g, RightLabel, flatRight), Theme.TextW(g, RightValue ?? "", flatRightValue)) + 4);
                    using (var far = new StringFormat(sf) { Alignment = StringAlignment.Far })
                    {
                        using (var b = new SolidBrush(Theme.Muted)) g.DrawString(RightLabel, flatRight, b, new RectangleF(rx - rightW, 22, rightW, 16), far);
                        var vc = RightColor == Theme.Muted || RightColor == Theme.Dim || RightColor == Theme.Soft ? Theme.Text : RightColor;
                        using (var b = new SolidBrush(vc)) g.DrawString(RightValue ?? "", flatRightValue, b, new RectangleF(rx - rightW, 39, rightW, 18), far);
                    }
                }
                // The title: the page's word, then its second run quieter, on one line.
                float x = lx, y = 24, room = Math.Max(40, rx - lx - (rightW > 0 ? rightW + 24 : 0));
                var t1 = (Title ?? "").Trim();
                var t2 = (Accent ?? "").Trim();
                float w1 = Math.Min(room, Theme.TextW(g, t1, flatTitle));
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(t1, flatTitle, b, new RectangleF(x, y, w1 + 2, 30), sf);
                x += w1 + Theme.TextW(g, " ", flatTitle);
                if (t2.Length > 0 && x + 20 < lx + room)
                    using (var b = new SolidBrush(Theme.Muted)) g.DrawString(t2, flatTitle, b, new RectangleF(x, y, lx + room - x, 30), sf);
            }
            if (!string.IsNullOrEmpty(Sub))
                using (var f = Theme.Ui(9.5f))
                    TextRenderer.DrawText(g, Sub, f, new Rectangle((int)lx, FlatSubY, SubWidth, Math.Max(20, Height - FlatSubY)), Theme.Dim, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, lx, Height - 1, rx, Height - 1);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            PaintBackdrop(g, e.ClipRectangle);
            Theme.Smooth(g);
            if (Theme.PsLook) { PaintFlat(g); return; }
            float lx = 40, rx = Width - 40, k = Intro, dy = (1f - k) * 10f;
            Theme.Meta(g, Eye, EyeValue, Theme.Muted, new RectangleF(lx, 15, 320, 34), StringAlignment.Near);
            if (!string.IsNullOrEmpty(RightLabel)) Theme.Meta(g, RightLabel, RightValue, RightColor, new RectangleF(rx - 320, 15, 320, 34), StringAlignment.Far);
            using (var p = new Pen(Theme.HairWhite)) g.DrawLine(p, 0, Hero.TopRule, Width, Hero.TopRule);
            float maxW = Math.Max(200, Width - 2 * lx - (Controls.Count > 0 ? 250 : 0));
            float pt = Theme.PsLook ? 32f : 38f;
            Font hf = Heavy(pt), af = Serif(pt);
            while (pt > 22f && Theme.TrackedWidth(g, Title ?? "", hf, Track) + 14 + Theme.TextW(g, Accent ?? "", af) > maxW)
            {
                pt -= 2f; hf.Dispose(); af.Dispose(); hf = Heavy(pt); af = Serif(pt);
            }
            float baseline = 122 + dy;
            using (hf) using (af)
            {
                float x;
                using (var b = new SolidBrush(Fx.Alpha(Theme.Text, k))) x = Theme.Tracked(g, Title ?? "", hf, b, lx - 1, baseline - Theme.AscentPx(g, hf), Track);
                using (var b = new SolidBrush(Fx.Alpha(Theme.Cyan, k)))
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(Accent ?? "", af, b, x + 12, baseline - Theme.AscentPx(g, af), sf);
            }
            if (!string.IsNullOrEmpty(Sub))
                using (var f = Theme.Ui(10f))
                    TextRenderer.DrawText(g, Sub, f, new Rectangle((int)lx, (int)(142 + dy), SubWidth, Math.Max(20, Height - 142)), Fx.Lerp(Theme.Back, Theme.Soft, k), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);
        }
    }


    // The foot of the window: a thin rule and the state, the preset, the engine and the hardware as tiny
    // two-line labels (the PLAY button, on the other pages, sits at its right).
    class FootMeta : Control
    {
        public string State = "", Preset = "", Engine = "", Hardware = "", Why = "";
        public string[] Labels = { "State", "Preset", "Engine", "Hardware", "Next step" };
        public Color StateColor = Theme.Good;
        public FootMeta()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        public void Set(string state, Color stateColor, string preset, string engine, string hardware, string why)
        {
            State = state; StateColor = stateColor; Preset = preset; Engine = engine; Hardware = hardware; Why = why ?? "";
            Invalidate();
        }
        static Font flatState, flatRest;
        // The console look: one dark monospace field, the state in capitals in its colour, then what will run
        // (or the next step, while PLAY cannot be pressed).
        void PaintFlat(Graphics g)
        {
            if (flatState == null) { flatState = new Font(Theme.MonoName, 9f, FontStyle.Bold); flatRest = Theme.Mono(9f); }
            var field = new RectangleF(40.5f, 12.5f, Math.Max(60, Width - 41.5f - 4), 40);
            Theme.Panel(g, field, Fx.Lerp(Theme.Back, Color.Black, 0.28f), Theme.Line, 6);
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                var state = (State ?? "").ToUpper(System.Globalization.CultureInfo.CurrentCulture);
                float x = field.X + 16, sw = Theme.TextW(g, state, flatState);
                using (var b = new SolidBrush(StateColor)) g.DrawString(state, flatState, b, new RectangleF(x, field.Y, sw + 4, field.Height), sf);
                x += sw + 16;
                string rest;
                if (Why.Length > 0) rest = Why;
                else
                {
                    var parts = new List<string>();
                    foreach (var part in new[] { Preset, Engine, Hardware }) if (!string.IsNullOrEmpty(part)) parts.Add(part.Replace("  ·  ", " · "));
                    rest = string.Join("  ·  ", parts.ToArray());
                }
                using (var b = new SolidBrush(Why.Length > 0 ? Theme.Soft : Theme.Dim))
                    g.DrawString(rest, flatRest, b, new RectangleF(x, field.Y, Math.Max(10, field.Right - 14 - x), field.Height), sf);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Smooth(g);
            if (Theme.PsLook) { PaintFlat(g); return; }
            float y = 13;
            Theme.Meta(g, Labels[0], State, StateColor, new RectangleF(40, y, 140, 34), StringAlignment.Near);
            if (Why.Length > 0)
            {
                Theme.Meta(g, Labels[4], Why, Theme.Dim, new RectangleF(200, y, Math.Max(40, Width - 200 - 12), 34), StringAlignment.Near);
                return;
            }
            float room = Width - 200 - 12;
            float w1 = Math.Min(240, room * 0.34f), w2 = Math.Min(190, room * 0.26f);
            Theme.Meta(g, Labels[1], Preset, Theme.Dim, new RectangleF(200, y, w1 - 14, 34), StringAlignment.Near);
            Theme.Meta(g, Labels[2], Engine, Theme.Dim, new RectangleF(200 + w1, y, w2 - 14, 34), StringAlignment.Near);
            if (room > 560) Theme.Meta(g, Labels[3], Hardware, Theme.Dim, new RectangleF(200 + w1 + w2, y, room - w1 - w2, 34), StringAlignment.Near);
        }
    }


    // "Ready to play" and its checks ("✓ Game verified  ✓ Binary ready ..."), drawn in a bordered panel.
    class StatusStrip : Control
    {
        public string[] Items = new string[0];
        public int[] States = new int[0];   // 1 good, 0 bad, -1 neutral
        public string ReadyText = "Ready to play", NotReadyText = "Not ready yet";
        // Room kept at the right for the strip's own buttons.
        public int RightRoom = 232;
        public StatusStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 52;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            Theme.Panel(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Line, 14);
            bool ready = Items.Length > 0;
            for (int i = 0; i < Items.Length; i++) if ((i < States.Length ? States[i] : -1) != 1) ready = false;
            var dot = ready ? Theme.Good : Theme.Warn;
            using (var b = new SolidBrush(Color.FromArgb(60, dot))) g.FillEllipse(b, 14, Height / 2f - 8, 16, 16);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, 17, Height / 2f - 5, 10, 10);
            float x = 38;
            float limit = Width - RightRoom;
            using (var tf = Theme.UiBold(10.5f))
            using (var b = new SolidBrush(Theme.Text))
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                var title = ready ? ReadyText : NotReadyText;
                float tw = (float)Math.Ceiling(g.MeasureString(title, tf).Width);
                float room = Math.Max(40, Math.Min(tw, limit - x));
                g.DrawString(title, tf, b, new RectangleF(x, 0, room, Height), f);
                x += room + 14;
            }
            using (var f = Theme.Ui(9f))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                for (int i = 0; i < Items.Length; i++)
                {
                    int s = i < States.Length ? States[i] : -1;
                    var mark = s == 1 ? "✓" : s == 0 ? "!" : "•";
                    var text = mark + "  " + Items[i];
                    var w = (float)Math.Ceiling(g.MeasureString(text, f).Width);
                    if (x + w > limit) break;
                    using (var b = new SolidBrush(s == 1 ? Theme.Soft : s == 0 ? Theme.Warn : Theme.Dim))
                        g.DrawString(text, f, b, new RectangleF(x, 0, w + 4, Height), sf);
                    x += w + 12;
                }
        }
    }

    // A loading bar with its text. The fill eases to each new value (the percentage counts with it) and, while
    // work is under way, a soft sheen slides along the filled part.
    class LoadBar : Control
    {
        float done, sheen = -1f;
        readonly Mix shown;
        public LoadBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.PsLook ? Theme.Ui(9f) : Theme.Mono(8.75f);
            shown = new Mix(this);
            Anim.Register(this, false, Frame);
        }
        public void Set(float part, string text)
        {
            float was = done;
            done = Math.Max(0f, Math.Min(1f, part));
            Text = text;
            // Hidden, or starting over: no animation from the old value.
            if (!Visible || done < was - 0.001f) { shown.Set(done); Invalidate(); }
            else shown.To(done, 280);
            Anim.Poke(this);
        }
        int Frame(double t)
        {
            if (shown.V > 0.002f && shown.V < 0.998f && done < 0.999f)
            {
                sheen = (float)((t % 1.7) / 1.7);
                Invalidate(new Rectangle(0, Math.Max(0, Height - 9), Width, 9));
                return 40;
            }
            if (sheen >= 0f) { sheen = -1f; Invalidate(new Rectangle(0, Math.Max(0, Height - 9), Width, 9)); }
            return 5000;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (!shown.Running && shown.V != done) shown.Set(done);
            float v = shown.V;
            float trackW = Math.Max(6, Width - 1);
            var track = new RectangleF(0, Height - 7, trackW, 6);
            using (var path = Theme.Round(track, 3f))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, path);
            if (v > 0.001f)
            {
                var fill = new RectangleF(0, Height - 7, Math.Min(trackW, Math.Max(6, trackW * v)), 6);
                using (var path = Theme.Round(fill, 3f))
                {
                    using (var b = new SolidBrush(Theme.Cyan)) g.FillPath(b, path);
                    if (sheen >= 0f)
                    {
                        var st = g.Save();
                        g.SetClip(path, CombineMode.Intersect);
                        float bw = 90f, x = fill.X - bw + (fill.Width + bw) * sheen;
                        var blend = new ColorBlend(3) { Positions = new[] { 0f, 0.5f, 1f }, Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(140, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) } };
                        using (var b = new LinearGradientBrush(new RectangleF(x, fill.Y, bw, fill.Height), Color.White, Color.White, LinearGradientMode.Horizontal) { InterpolationColors = blend })
                            g.FillRectangle(b, x, fill.Y - 1, bw, fill.Height + 2);
                        g.Restore(st);
                    }
                }
            }
            var pct = ((int)(v * 100 + 0.5f)).ToString() + "%";
            float pw = (float)Math.Ceiling(g.MeasureString(pct, Font).Width);
            float textH = Math.Max(10, Height - 9);
            // The text gives way (with "...") to the percentage instead of running under it.
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                using (var b = new SolidBrush(Theme.Text)) g.DrawString(Text ?? "", Font, b, new RectangleF(0, 0, Math.Max(10, Width - pw - 10), textH), f);
                using (var b = new SolidBrush(Theme.Dim))
                using (var rf = new StringFormat(f) { Alignment = StringAlignment.Far })
                    g.DrawString(pct, Font, b, new RectangleF(Width - pw - 4, 0, pw + 4, textH), rf);
            }
        }
    }


    // A section title ("Quality preset"), with an optional quiet note at the right and a hairline under it.
    class Heading : Control
    {
        public string Note = "";
        public bool Hair = true;
        public Heading(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            Height = 26;
            Font = Theme.UiBold(11.5f);
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (Theme.PsLook)
            {
                // The console look: a small label in quiet capitals, the note quiet at the right.
                using (var f = Theme.Ui(8.25f))
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                {
                    float nw = string.IsNullOrEmpty(Note) ? 0 : Math.Min(Theme.TextW(g, Note, f) + 2, Math.Max(0, Width * 0.6f));
                    var cap = (Text ?? "").ToUpper(System.Globalization.CultureInfo.CurrentCulture);
                    float ty = (Height - 2) / 2f - Theme.AscentPx(g, f) * 0.62f;
                    using (var b = new SolidBrush(Theme.Dim))
                    {
                        var st = g.Save();
                        g.SetClip(new RectangleF(0, 0, Math.Max(10, Width - nw - (nw > 0 ? 16 : 0)), Height));
                        Theme.Tracked(g, cap, f, b, 0, ty, 0.6f);
                        g.Restore(st);
                    }
                    if (nw > 0)
                        using (var b = new SolidBrush(Theme.Muted))
                        using (var far = new StringFormat(sf) { Alignment = StringAlignment.Far })
                            g.DrawString(Note, f, b, new RectangleF(Width - nw - 2, ty, nw + 2, 18), far);
                }
                if (Hair) using (var p = new Pen(Theme.Rule)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
                return;
            }
            float noteW = 0;
            Font nf = null;
            if (!string.IsNullOrEmpty(Note))
            {
                nf = Theme.Ui(8.5f);
                noteW = Math.Min((float)Math.Ceiling(g.MeasureString(Note, nf).Width), Math.Max(0, Width * 0.5f));
            }
            using (var f = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
            {
                using (var b = new SolidBrush(Theme.Text))
                    g.DrawString(Text ?? "", Font, b, new RectangleF(-1, 0, Math.Max(10, Width - noteW - (noteW > 0 ? 12 : 0)), Height - 2), f);
                if (nf != null)
                {
                    using (var b = new SolidBrush(Theme.Muted)) g.DrawString(Note, nf, b, new RectangleF(Width - noteW - 2, 0, noteW + 2, Height - 2), f);
                    nf.Dispose();
                }
            }
            if (Hair) using (var p = new Pen(Theme.Rule)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    // A small letter-spaced uppercase label ("DISPLAY"), with an optional hairline under it.
    class Eyebrow : Control
    {
        public bool Hair = true;
        public Color Tint = Theme.Muted;
        public Eyebrow(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            Height = 24;
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            if (Theme.PsLook)
            {
                // The console look: the group's name in semibold, sentence case.
                using (var f = Theme.UiBold(9f))
                using (var b = new SolidBrush(Tint == Theme.Muted ? Theme.Soft : Tint))
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                    g.DrawString(Text ?? "", f, b, new RectangleF(0, 1, Width, Height - 2), sf);
            }
            else
            using (var f = Theme.UiBold(7.5f))
            using (var b = new SolidBrush(Tint))
                Theme.Tracked(g, (Text ?? "").ToUpperInvariant(), f, b, 0, 2, 1.3f);
            if (Hair) using (var p = new Pen(Theme.Rule)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }
    }

    // A card of monospace chips: the settings a run will use ("1280×720 → 1080p", "60 FPS"...). Buttons placed on it
    // by the page sit in RightRoom at its right.
    class ChipRow : Control
    {
        string[] chips = new string[0];
        public int RightRoom;
        public string[] Chips { get { return chips; } set { chips = value ?? new string[0]; Invalidate(); } }
        public ChipRow()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 52;
            Font = Theme.Mono(8.75f);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.ClearBack(this, g);
            Theme.Smooth(g);
            Theme.Panel(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Line, 6);
            float x = 14, limit = Width - RightRoom - 14, ch = 26, y = (Height - ch) / 2f;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                foreach (var c in chips)
                {
                    if (string.IsNullOrEmpty(c)) continue;
                    float w = Theme.TextW(g, c, Font) + 20;
                    if (x + w > limit) break;
                    Theme.Panel(g, new RectangleF(x + 0.5f, y + 0.5f, w - 1, ch - 1), Fx.Lerp(Theme.Card, Theme.Back, 0.5f), Theme.LineStrong, 4);
                    using (var b = new SolidBrush(Theme.Soft)) g.DrawString(c, Font, b, new RectangleF(x + 10, y, w - 18, ch), sf);
                    x += w + 8;
                }
        }
    }

    // A segmented switch (the side bar's language): the picked segment filled, the others quiet; a click calls Picked.
    class Segmented : Control
    {
        string[] items = new string[0];
        int picked = -1, hot = -1;
        public Action<int> Picked;
        public string[] Items { get { return items; } set { items = value ?? new string[0]; Invalidate(); } }
        public int Selected { get { return picked; } set { picked = value; Invalidate(); } }
        public Segmented()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 30;
            Cursor = Cursors.Hand;
            Font = Theme.Ui(8.75f);
        }
        int At(int x) { return items.Length == 0 ? -1 : Math.Max(0, Math.Min(items.Length - 1, (int)((x - 3) / Math.Max(1f, (Width - 6) / (float)items.Length)))); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.X); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { int k = At(e.X); if (k >= 0 && Picked != null) Picked(k); base.OnMouseClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Side);
            Theme.Smooth(g);
            var track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.Panel(g, track, Fx.Lerp(Theme.Back, Color.Black, 0.2f), Theme.Line, 6);
            if (items.Length == 0) return;
            float w = (Width - 6) / (float)items.Length;
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None })
                for (int i = 0; i < items.Length; i++)
                {
                    var r = new RectangleF(3 + i * w, 3, w, Height - 6);
                    if (i == picked || i == hot)
                        using (var path = Theme.Round(r, 4))
                        using (var b = new SolidBrush(i == picked ? Theme.Selected : Fx.Lerp(Theme.Back, Theme.Selected, 0.5f))) g.FillPath(b, path);
                    using (var b = new SolidBrush(i == picked ? Theme.Text : i == hot ? Theme.Soft : Theme.Muted))
                        g.DrawString(items[i], Font, b, r, sf);
                }
        }
    }

    // A one-pixel hairline.
    class Rule : Control
    {
        public Rule() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Height = 1; }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Theme.Rule); }
    }
}
