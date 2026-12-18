using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The theme popup: one row of color circles (the last one picks any custom color) and a Matte switch.
    /// Clicking a circle applies it right away and the popup stays open, so themes are easy to try.
    /// </summary>
    internal class ThemePicker : Control
    {
        readonly string[] keys;
        readonly ToolTip tips = new ToolTip();
        int hot = -1;
        bool matteHot;
        string tipShown;

        /// <summary>Called with (theme name, custom color, matte).</summary>
        public Action<string, Color, bool> Picked;
        /// <summary>Called when the custom circle is clicked (opens a color dialog).</summary>
        public Action PickCustom;

        int D { get { return Ui.S(26); } }      // circle size
        int Gap { get { return Ui.S(12); } }
        int Pad { get { return Ui.S(14); } }

        public ThemePicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            keys = new string[Theme.Presets.Length + 1];
            Array.Copy(Theme.Presets, keys, Theme.Presets.Length);
            keys[keys.Length - 1] = Theme.CustomName;
            Font = Ui.Body;
            Cursor = Cursors.Hand;
            Size = new Size(Pad * 2 + keys.Length * D + (keys.Length - 1) * Gap, Pad + D + Ui.S(14) + Ui.S(1) + Ui.S(40));
            Theme.Changed += OnThemeChanged;
        }

        void OnThemeChanged() { Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Theme.Changed -= OnThemeChanged; tips.Dispose(); }
            base.Dispose(disposing);
        }

        Rectangle CircleRect(int i) { return new Rectangle(Pad + i * (D + Gap), Pad, D, D); }
        Rectangle MatteRow { get { int top = Pad + D + Ui.S(14) + Ui.S(1); return new Rectangle(0, top, Width, Height - top); } }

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
            bool m = MatteRow.Contains(e.Location);
            if (h != hot || m != matteHot) { hot = h; matteHot = m; Invalidate(); }
            string tip = h < 0 ? null : keys[h] == Theme.CustomName ? "Custom color" : keys[h];
            if (tip != tipShown)
            {
                tipShown = tip;
                if (tip == null) tips.Hide(this);
                else { var r = CircleRect(h); tips.Show(tip, this, r.Left, r.Bottom + Ui.S(4), 1500); }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = -1; matteHot = false; tipShown = null; tips.Hide(this); Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int h = HitCircle(e.Location);
            if (h >= 0)
            {
                if (keys[h] == Theme.CustomName) { if (PickCustom != null) PickCustom(); }
                else if (Picked != null) Picked(keys[h], Theme.CustomColor, Theme.Matte);
            }
            else if (MatteRow.Contains(e.Location) && Picked != null)
                Picked(Theme.Current, Theme.CustomColor, !Theme.Matte);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.Raised);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            for (int i = 0; i < keys.Length; i++)
            {
                var r = CircleRect(i);
                bool custom = keys[i] == Theme.CustomName;
                bool on = Theme.Current == keys[i];
                if (on || i == hot)
                {
                    // selection ring a little outside the circle
                    var ring = RectangleF.Inflate(r, Ui.Sf(4), Ui.Sf(4));
                    using (var p = new Pen(on ? Ui.Text : Ui.LineStrong, Ui.Sf(on ? 2f : 1.5f))) g.DrawEllipse(p, ring);
                }
                if (custom) DrawCustom(g, r, on);
                else using (var b = new SolidBrush(Theme.Swatch(keys[i]))) g.FillEllipse(b, r);
            }

            // divider and the Matte switch
            var row = MatteRow;
            using (var p = new Pen(Ui.Line)) g.DrawLine(p, 0, row.Top - 1, Width, row.Top - 1);
            if (matteHot) using (var b = new SolidBrush(Ui.Hover)) g.FillRectangle(b, row);
            Ui.DrawText(g, "Matte finish", Ui.Body, Ui.Text, new Rectangle(Pad, row.Top, Width - Pad * 2, row.Height), TextFormatFlags.VerticalCenter);

            int sw = Ui.S(34), sh = Ui.S(18);
            var track = new RectangleF(Width - Pad - sw, row.Top + (row.Height - sh) / 2f, sw, sh);
            using (var path = Ui.Round(track, sh / 2f))
            {
                if (Theme.Matte) using (var b = new SolidBrush(Ui.Accent)) g.FillPath(b, path);
                else using (var p = new Pen(Ui.LineStrong, Ui.Sf(1.4f))) g.DrawPath(p, path);
            }
            float k = sh - Ui.Sf(8);
            float kx = Theme.Matte ? track.Right - Ui.Sf(4) - k : track.X + Ui.Sf(4);
            using (var b = new SolidBrush(Theme.Matte ? Ui.OnAccent : Ui.Muted))
                g.FillEllipse(b, kx, track.Y + Ui.Sf(4), k, k);
        }

        /// <summary>The custom circle: the picked color when it is in use, otherwise a color wheel with a plus.</summary>
        void DrawCustom(Graphics g, Rectangle r, bool on)
        {
            if (on)
            {
                using (var b = new SolidBrush(Ui.Accent)) g.FillEllipse(b, r);
                return;
            }
            int n = 12;
            for (int i = 0; i < n; i++)
                using (var b = new SolidBrush(FromHue(i * 360f / n)))
                    g.FillPie(b, r.X, r.Y, r.Width, r.Height, i * 360f / n - 90, 360f / n + 1);
            float inner = r.Width * 0.5f;
            var c = new RectangleF(r.X + (r.Width - inner) / 2f, r.Y + (r.Height - inner) / 2f, inner, inner);
            using (var b = new SolidBrush(Ui.Raised)) g.FillEllipse(b, c);
            using (var p = new Pen(Ui.Text, Ui.Sf(1.6f)))
            {
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, a = inner * 0.28f;
                g.DrawLine(p, cx - a, cy, cx + a, cy);
                g.DrawLine(p, cx, cy - a, cx, cy + a);
            }
        }

        static Color FromHue(float h)
        {
            float x = 1 - Math.Abs((h / 60f) % 2 - 1);
            float r = 0, g = 0, b = 0;
            if (h < 60) { r = 1; g = x; } else if (h < 120) { r = x; g = 1; } else if (h < 180) { g = 1; b = x; }
            else if (h < 240) { g = x; b = 1; } else if (h < 300) { r = x; b = 1; } else { r = 1; b = x; }
            return Color.FromArgb((int)(r * 215 + 30), (int)(g * 215 + 30), (int)(b * 215 + 30));
        }
    }
}
