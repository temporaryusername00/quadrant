using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The loading screen shown while an account is being added: the app tile, a short title and
    /// three dots that hop one after another. The still parts are painted once into a cached bitmap,
    /// so each frame only redraws the small strip with the dots. Animation is time-based (not
    /// frame-counted), so it stays smooth even if a frame arrives late.
    /// </summary>
    internal class LoadingView : Control
    {
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        Bitmap backdrop;
        Rectangle dotsRect;
        string title = "Opening Roblox sign-in", detail = "Just a moment";

        const double Period = 1.25;   // seconds for one full wave
        const double Stagger = 0.15;  // delay between dots
        const double Hop = 0.42;      // share of the period a dot spends in the air

        public LoadingView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            BackColor = Ui.Bg;
            Theme.Changed += OnThemeChanged;
            timer.Tick += delegate
            {
                if (!Visible || !IsHandleCreated) { timer.Stop(); return; }
                Invalidate(dotsRect);
            };
        }

        /// <summary>Sets the two lines of text.</summary>
        public void SetText(string title, string detail)
        {
            if (this.title == title && this.detail == detail) return;
            this.title = title;
            this.detail = detail;
            DropBackdrop();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) { clock.Restart(); timer.Start(); }
            else timer.Stop();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DropBackdrop();
        }

        void OnThemeChanged() { DropBackdrop(); Invalidate(); }

        void DropBackdrop()
        {
            if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
        }

        // ---------------------------------------------------------------- layout

        int TileSize { get { return Ui.S(60); } }
        int Dot { get { return Ui.S(8); } }
        int DotGap { get { return Ui.S(9); } }
        int Lift { get { return Ui.S(10); } }

        void BuildBackdrop()
        {
            var r = ClientRectangle;
            backdrop = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height));
            using (var g = Graphics.FromImage(backdrop))
            {
                g.Clear(Ui.Bg);
                Ui.Smooth(g);
                Brand.DrawStars(g, r, 99, 0.7f, Ui.Sf(1));

                int titleH = TextRenderer.MeasureText(g, "Ag", Ui.Title).Height;
                int detailH = TextRenderer.MeasureText(g, "Ag", Ui.Body).Height;
                int block = TileSize + Ui.S(26) + titleH + Ui.S(6) + detailH + Ui.S(22) + Lift + Dot;
                int top = (r.Height - block) / 2 - Ui.S(8);

                // a soft pool of light under the tile, then the tile itself
                float cx = r.Width / 2f;
                Brand.DrawGlow(g, new PointF(cx, top + TileSize / 2f), TileSize * 1.5f, Color.FromArgb(46, Ui.Accent));
                Brand.DrawTile(g, new RectangleF(cx - TileSize / 2f, top, TileSize, TileSize));

                int y = top + TileSize + Ui.S(26);
                Ui.DrawText(g, title, Ui.Title, Ui.Text, new Rectangle(0, y, r.Width, titleH), TextFormatFlags.HorizontalCenter);
                y += titleH + Ui.S(6);
                Ui.DrawText(g, detail, Ui.Body, Ui.Muted, new Rectangle(0, y, r.Width, detailH), TextFormatFlags.HorizontalCenter);
                y += detailH + Ui.S(22);

                int w = Dot * 3 + DotGap * 2;
                dotsRect = new Rectangle((r.Width - w) / 2 - Ui.S(4), y - Ui.S(2), w + Ui.S(8), Lift + Dot + Ui.S(6));
            }
        }

        // ---------------------------------------------------------------- paint

        protected override void OnPaint(PaintEventArgs e)
        {
            if (backdrop == null) BuildBackdrop();
            var g = e.Graphics;
            g.DrawImageUnscaled(backdrop, 0, 0);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            double t = clock.Elapsed.TotalSeconds;
            float baseY = dotsRect.Y + Ui.S(2) + Lift;          // resting position (top of the dot)
            float x = dotsRect.X + Ui.S(4);
            for (int i = 0; i < 3; i++)
            {
                double p = ((t - i * Stagger) % Period + Period) % Period / Period; // 0..1 in this dot's cycle
                double h = 0;
                if (p < Hop)
                {
                    double q = p / Hop;                 // 0..1 through the hop
                    h = Math.Sin(q * Math.PI);          // up and down
                    h = h * h * (3 - 2 * h);            // smoothstep: lingers at the top, lands softly
                }
                float y = baseY - (float)(h * Lift);
                int alpha = 120 + (int)(135 * h);
                Color c = Blend(Ui.Accent, Ui.AccentHi, (float)h);
                using (var b = new SolidBrush(Color.FromArgb(alpha, c)))
                    g.FillEllipse(b, x, y, Dot, Dot);
                x += Dot + DotGap;
            }
        }

        static Color Blend(Color a, Color b, float k)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Theme.Changed -= OnThemeChanged; timer.Dispose(); DropBackdrop(); }
            base.Dispose(disposing);
        }
    }
}
