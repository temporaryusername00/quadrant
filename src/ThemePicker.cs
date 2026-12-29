using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The theme popup: one row of circles, each showing its theme's blend, and the Matte and Playing glow switches.
    /// Clicking a circle applies it right away and the popup stays open, so themes are easy to try.
    /// </summary>
    internal class ThemePicker : Control
    {
        readonly string[] keys = Theme.Presets;
        int hot = -1;
        int hotRow = -1;   // 0 = Matte finish, 1 = Playing glow

        /// <summary>Called with (theme name, matte).</summary>
        public Action<string, bool> Picked;
        /// <summary>Called when the Playing glow switch is clicked, with its new state.</summary>
        public Action<bool> GlowPicked;
        /// <summary>State of the Playing glow switch.</summary>
        public bool Glow;

        int D { get { return Ui.S(26); } }      // circle size
        int Gap { get { return Ui.S(12); } }
        int Pad { get { return Ui.S(18); } }
        int HeadH { get { return Ui.S(46); } }
        int RowH { get { return Ui.S(38); } }
        int RowsTop { get { return HeadH + D + Ui.S(22); } }

        public ThemePicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Ui.Body;
            Cursor = Cursors.Hand;
            Size = new Size(Pad * 2 + keys.Length * D + (keys.Length - 1) * Gap, RowsTop + RowH * 2 + Ui.S(6));
            Theme.Changed += OnThemeChanged;
            levels = new Levels(this, 150);
        }

        readonly Levels levels;

        void OnThemeChanged() { Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Theme.Changed -= OnThemeChanged; levels.Dispose(); }
            base.Dispose(disposing);
        }

        Rectangle CircleRect(int i) { return new Rectangle(Pad + i * (D + Gap), HeadH, D, D); }
        Rectangle RowRect(int i) { return new Rectangle(0, RowsTop + i * RowH, Width, RowH); }
        int HitRow(Point p) { return RowRect(0).Contains(p) ? 0 : RowRect(1).Contains(p) ? 1 : -1; }

        int HitCircle(Point p)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                var r = CircleRect(i);
                r.Inflate(Gap / 2, Ui.S(6));
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitCircle(e.Location);
            int row = HitRow(e.Location);
            if (h != hot || row != hotRow) { hot = h; hotRow = row; Invalidate(); }

        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = -1; hotRow = -1; Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int h = HitCircle(e.Location);
            int row = HitRow(e.Location);
            if (h >= 0) { if (Picked != null) Picked(keys[h], Theme.Matte); }
            else if (row == 0) { if (Picked != null) Picked(Theme.Current, !Theme.Matte); }
            else if (row == 1) { Glow = !Glow; Invalidate(); if (GlowPicked != null) GlowPicked(Glow); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.Raised);
            Ui.Smooth(g);

            // the name of the circle under the mouse, or of the theme in use
            var head = new Rectangle(Pad - Ui.S(3), 0, Width - Pad * 2 + Ui.S(6), HeadH - Ui.S(4));
            Ui.DrawText(g, "Theme", Ui.BodyBold, Ui.Text, head, TextFormatFlags.VerticalCenter);
            Ui.DrawText(g, hot >= 0 ? keys[hot] : Theme.Current, Ui.Body, hot >= 0 ? Ui.Text : Ui.Muted, head, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);

            for (int i = 0; i < keys.Length; i++)
                DrawCircle(g, CircleRect(i), keys[i], levels.Of(i, i == hot), levels.Of(keys[i], keys[i] == Theme.Current));

            using (var p = new Pen(Ui.Line)) g.DrawLine(p, Pad, RowsTop - Ui.S(5), Width - Pad, RowsTop - Ui.S(5));
            DrawSwitch(g, 0, "Matte finish", Theme.Matte);
            DrawSwitch(g, 1, "Playing glow", Glow);
        }

        /// <summary>One theme's circle, with a ring around the theme in use and the one under the mouse.</summary>
        public static void DrawCircle(Graphics g, Rectangle r, string theme, float hot, float on)
        {
            float show = Math.Max(on, hot);
            if (show > 0)
            {
                // selection ring a little outside the circle, growing out of it
                float out1 = Ui.Sf(1 + 3 * show);
                using (var p = new Pen(Color.FromArgb((int)(255 * show), Brand.Mix(Ui.LineStrong, Ui.Text, on)), Ui.Sf(1.5f + 0.5f * on))) g.DrawEllipse(p, RectangleF.Inflate(r, out1, out1));
            }
            using (var b = new LinearGradientBrush(Rectangle.Inflate(r, 1, 1), Color.White, Color.Black, LinearGradientMode.ForwardDiagonal))
            {
                b.InterpolationColors = new ColorBlend { Colors = Theme.Blend(theme), Positions = new[] { 0f, 0.36f, 0.68f, 1f } };
                g.FillEllipse(b, r);
            }
        }

        void DrawSwitch(Graphics g, int i, string text, bool on)
        {
            var row = RowRect(i);
            float lit = levels.Of("row" + i, hotRow == i);
            if (lit > 0)
                using (var path = Ui.Round(new RectangleF(Ui.S(6), row.Top + 1, Width - Ui.S(12), row.Height - 2), Ui.Sf(6)))
                using (var b = new SolidBrush(Brand.Mix(Ui.Raised, Ui.Hover, lit))) g.FillPath(b, path);
            Ui.DrawText(g, text, Ui.Body, Ui.Text, new Rectangle(Pad - Ui.S(3), row.Top, Width - Pad * 2, row.Height), TextFormatFlags.VerticalCenter);
            Menus.DrawSwitch(g, new RectangleF(Pad, row.Top, Width - Pad * 2, row.Height), levels.Of(text, on));
        }
    }
}
