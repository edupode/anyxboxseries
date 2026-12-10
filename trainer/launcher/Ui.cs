// Julia's Trainer Mod Loader, by edupode: https://github.com/edupode/Xbox-game-trainer (GPL-3.0 with attribution, LICENSE 7(b)).
//
// The look of the windows: a console home screen. A deep blue that fades down, thin white type, rounded cards,
// and a white ring around what has the focus. Every control here paints itself, so the windows look the same on every
// Windows theme.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XboxGameTrainer
{
    static class Ps
    {
        public static readonly Color Top = Color.FromArgb(10, 22, 52);          // the background, top
        public static readonly Color Bottom = Color.FromArgb(4, 8, 20);         // and bottom
        public static readonly Color Card = Color.FromArgb(22, 34, 66);
        public static readonly Color CardHover = Color.FromArgb(32, 48, 88);
        public static readonly Color CardOn = Color.FromArgb(44, 64, 112);
        public static readonly Color Field = Color.FromArgb(14, 24, 50);
        public static readonly Color Text = Color.FromArgb(244, 246, 252);
        public static readonly Color Muted = Color.FromArgb(146, 160, 196);
        public static readonly Color Faint = Color.FromArgb(84, 100, 140);
        public static readonly Color Blue = Color.FromArgb(0, 112, 224);         // the accent
        public static readonly Color BlueLight = Color.FromArgb(80, 170, 255);
        public static readonly Color Good = Color.FromArgb(110, 214, 150);
        public static readonly Color Warn = Color.FromArgb(255, 196, 92);
        public static readonly Color Bad = Color.FromArgb(255, 112, 112);

        public static Font Light(float size) { return new Font("Segoe UI Light", size); }
        public static Font Semi(float size) { return new Font("Segoe UI Semibold", size); }
        public static Font Ui(float size) { return new Font("Segoe UI", size); }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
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
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        /// The background of a window or panel: the blue fading down, and a soft light at the top right.
        public static void Backdrop(Graphics g, Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var b = new LinearGradientBrush(r, Top, Bottom, LinearGradientMode.Vertical)) g.FillRectangle(b, r);
            using (var glow = new GraphicsPath())
            {
                var e = new RectangleF(r.Width * 0.45f, -r.Height * 0.55f, r.Width * 0.9f, r.Height * 1.0f);
                glow.AddEllipse(e);
                using (var pb = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(70, 40, 110, 230), SurroundColors = new[] { Color.FromArgb(0, 40, 110, 230) } })
                    g.FillPath(pb, glow);
            }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// A dark title bar (Windows 10 1809 and later; nothing on older ones).
        public static void DarkTitle(Form f)
        {
            try { int on = 1; if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref on, 4); }
            catch (Exception) { }
        }
    }

    /// A form with the console background, painted once per size.
    class PsForm : Form
    {
        public PsForm()
        {
            DoubleBuffered = true;
            BackColor = Ps.Bottom;
            ForeColor = Ps.Text;
            Font = Ps.Ui(10f);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ps.DarkTitle(this); }
        protected override void OnPaintBackground(PaintEventArgs e) { Ps.Smooth(e.Graphics); Ps.Backdrop(e.Graphics, ClientRectangle); }
    }

    /// A label that lets the background show through.
    class PsLabel : Label
    {
        public PsLabel(string text, Font font, Color color)
        {
            Text = text; Font = font; ForeColor = color; BackColor = Color.Transparent; AutoSize = true; UseMnemonic = false;
        }
    }

    /// A rounded card; controls go on it.
    class PsCard : Panel
    {
        public float Radius = 14;
        public Color Fill = Ps.Card;
        public PsCard()
        {
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // What is behind: the form's backdrop, at this card's place.
            var f = FindForm();
            Ps.Smooth(e.Graphics);
            if (f != null)
            {
                var at = f.PointToClient(PointToScreen(Point.Empty));
                e.Graphics.TranslateTransform(-at.X, -at.Y);
                Ps.Backdrop(e.Graphics, f.ClientRectangle);
                e.Graphics.ResetTransform();
            }
            using (var p = Ps.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius))
            using (var b = new SolidBrush(Color.FromArgb(220, Fill)))
            using (var line = new Pen(Color.FromArgb(40, 255, 255, 255)))
            {
                e.Graphics.FillPath(b, p);
                e.Graphics.DrawPath(line, p);
            }
        }
    }

    /// A pill button: white with dark text for the main action, glass for the rest; a white ring on hover and focus.
    class PsButton : Control
    {
        public bool Main;
        bool hot, down;

        public PsButton(string text, bool main)
        {
            Text = text; Main = main;
            Font = Ps.Semi(10f);
            Height = 40;
            Cursor = Cursors.Hand;
            TabStop = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
        }

        public int Fit(int min) { return Math.Max(min, TextRenderer.MeasureText(Text, Font).Width + 44); }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ps.Smooth(g);
            var r = new RectangleF(3, 3, Width - 7, Height - 7);
            Color fill, ink;
            if (!Enabled) { fill = Color.FromArgb(60, 255, 255, 255); ink = Ps.Faint; }
            else if (Main) { fill = down ? Color.FromArgb(210, 220, 236) : Color.White; ink = Color.FromArgb(10, 18, 40); }
            else { fill = down ? Color.FromArgb(90, 255, 255, 255) : hot ? Color.FromArgb(64, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255); ink = Ps.Text; }
            using (var p = Ps.Round(r, r.Height / 2))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (Enabled && (hot || Focused))
                    using (var ring = Ps.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), (Height - 2) / 2f))
                    using (var pen = new Pen(Color.FromArgb(Main ? 160 : 230, 255, 255, 255), 2f)) g.DrawPath(pen, ring);
            }
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// An on / off switch.
    class PsToggle : Control
    {
        bool on;
        public event EventHandler Changed;
        public bool On { get { return on; } set { if (on == value) return; on = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); } }

        public PsToggle()
        {
            Size = new Size(52, 28);
            Cursor = Cursors.Hand;
            TabStop = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
        }

        protected override void OnClick(EventArgs e) { if (Enabled) On = !On; Focus(); base.OnClick(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) On = !On; base.OnKeyUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ps.Smooth(g);
            var r = new RectangleF(2, 3, Width - 5, Height - 7);
            using (var p = Ps.Round(r, r.Height / 2))
            {
                var fill = !Enabled ? Color.FromArgb(40, 255, 255, 255) : on ? Ps.Blue : Color.FromArgb(56, 255, 255, 255);
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (Focused) using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 1.6f)) g.DrawPath(pen, p);
            }
            float d = r.Height - 6;
            float x = on ? r.Right - d - 3 : r.X + 3;
            using (var b = new SolidBrush(Enabled ? Color.White : Ps.Faint)) g.FillEllipse(b, x, r.Y + 3, d, d);
        }
    }

    /// Text tabs along the top, as a console's home screen has them: the chosen one white, with a line under it.
    class PsTabs : Control
    {
        public string[] Items = new string[0];
        int sel, hot = -1;
        public event EventHandler Picked;
        public int Selected { get { return sel; } set { sel = value; Invalidate(); if (Picked != null) Picked(this, EventArgs.Empty); } }

        public PsTabs()
        {
            Height = 44;
            Font = Ps.Ui(13f);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        Rectangle Cell(int i)
        {
            int x = 0;
            for (int k = 0; k < i; k++) x += TextRenderer.MeasureText(Items[k], Font).Width + 30;
            return new Rectangle(x, 0, TextRenderer.MeasureText(Items[i], Font).Width + 8, Height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < Items.Length; i++) if (Cell(i).Contains(e.Location)) h = i;
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { for (int i = 0; i < Items.Length; i++) if (Cell(i).Contains(e.Location)) Selected = i; base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ps.Smooth(g);
            for (int i = 0; i < Items.Length; i++)
            {
                var c = Cell(i);
                var ink = i == sel ? Ps.Text : i == hot ? Color.FromArgb(210, 220, 240) : Ps.Muted;
                using (var f = i == sel ? Ps.Semi(13f) : Ps.Light(13f))
                    TextRenderer.DrawText(g, Items[i], f, new Rectangle(c.X, 4, c.Width + 20, 28), ink, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                if (i == sel)
                    using (var p = Ps.Round(new RectangleF(c.X + 2, Height - 8, c.Width - 12, 3), 1.5f))
                    using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
            }
        }
    }

    /// A list drawn as cards: a title line and a muted line under it; the chosen one lighter with a white ring.
    class PsList : ListBox
    {
        public Func<object, string> Line1 = o => o.ToString(), Line2 = o => "";

        public PsList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 58;
            BorderStyle = BorderStyle.None;
            BackColor = Ps.Field;
            ForeColor = Ps.Text;
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            var g = e.Graphics;
            using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, e.Bounds);
            if (e.Index < 0 || e.Index >= Items.Count) return;
            Ps.Smooth(g);
            bool on = (e.State & DrawItemState.Selected) != 0;
            var r = new RectangleF(e.Bounds.X + 4, e.Bounds.Y + 3, e.Bounds.Width - 9, e.Bounds.Height - 7);
            using (var p = Ps.Round(r, 10))
            {
                using (var b = new SolidBrush(on ? Ps.CardOn : Ps.Card)) g.FillPath(b, p);
                if (on) using (var pen = new Pen(Color.White, 2f)) g.DrawPath(pen, p);
            }
            var item = Items[e.Index];
            using (var f1 = Ps.Semi(10.5f)) TextRenderer.DrawText(g, Line1(item), f1, new Rectangle((int)r.X + 14, (int)r.Y + 7, (int)r.Width - 24, 22), Ps.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (var f2 = Ps.Ui(8.5f)) TextRenderer.DrawText(g, Line2(item), f2, new Rectangle((int)r.X + 14, (int)r.Y + 28, (int)r.Width - 24, 18), Ps.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnSelectedIndexChanged(EventArgs e) { Invalidate(); base.OnSelectedIndexChanged(e); }
    }

    /// A number box in the console's colours.
    class PsNumber : NumericUpDown
    {
        public PsNumber(decimal min, decimal max, decimal value)
        {
            Minimum = min; Maximum = max; Value = Math.Min(max, Math.Max(min, value));
            BackColor = Ps.Field; ForeColor = Ps.Text; BorderStyle = BorderStyle.FixedSingle;
            Font = Ps.Ui(11f); Width = 150; TextAlign = HorizontalAlignment.Right;
        }
    }
}
