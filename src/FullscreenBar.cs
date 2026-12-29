using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The small bar at the top of the screen in fullscreen: the grid, each game, and Exit.
    /// It shows for a moment when fullscreen starts, then hides; moving the mouse to the top middle
    /// of the screen brings it back. It never takes keyboard focus away from the game.
    /// </summary>
    internal class FullscreenBar : Form
    {
        class Item { public Rectangle R; public string Text, Hint, Glyph; public Tile Tile; public bool Exit; }

        readonly GridHost grid;
        readonly Action exit;
        readonly Func<bool> inFront;
        readonly Timer timer = new Timer { Interval = 30 };  // looks where the mouse is
        readonly FrameTimer fade;                            // runs only while the bar appears or goes away
        readonly System.Diagnostics.Stopwatch fadeClock = new System.Diagnostics.Stopwatch();
        const double InMs = 120, OutMs = 150;
        bool want;
        readonly List<Item> items = new List<Item>();
        Rectangle screen;
        DateTime keepUntil;
        Item hot;
        readonly Levels heat;

        public FullscreenBar(GridHost grid, Action exit, Func<bool> inFront)
        {
            this.grid = grid;
            this.exit = exit;
            this.inFront = inFront;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Surface;
            Text = "Fullscreen controls";
            Opacity = 0;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            timer.Tick += delegate { Step(); };
            heat = new Levels(this);
            fade = new FrameTimer(this);
            fade.Tick += Fade;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000000 /* NOACTIVATE */ | 0x80 /* TOOLWINDOW */ | 0x8 /* TOPMOST */;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21 /* WM_MOUSEACTIVATE */) { m.Result = (IntPtr)3 /* MA_NOACTIVATE */; return; }
            base.WndProc(ref m);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Menus.Round(Handle); }

        public void Open(Form owner, Rectangle screenBounds)
        {
            screen = screenBounds;
            Rebuild();
            keepUntil = DateTime.UtcNow.AddSeconds(3);
            Show(owner);
            timer.Start();
        }

        public void MoveTo(Rectangle screenBounds) { screen = screenBounds; Rebuild(); }

        /// <summary>Lays out the buttons again (games were added, closed or switched).</summary>
        public void Rebuild()
        {
            items.Clear();
            hot = null;
            int pad = Ui.S(6), h = Ui.S(32), max = screen.Width * 9 / 10;
            for (int pass = 0; pass < 2; pass++)
            {
                // second pass: too many games for full names, so numbers only
                items.Clear();
                int x = pad;
                if (grid.Tiles.Count > 1) x = Add(x, pad, h, new Item { Text = "Grid", Glyph = Ui.GGrid });
                foreach (var t in grid.Tiles)
                    x = Add(x, pad, h, new Item { Text = pass == 0 ? t.Caption : "", Hint = t.Index.ToString(), Tile = t });
                split = x + Ui.S(3);
                x = Add(x + Ui.S(8), pad, h, new Item { Text = "Exit", Glyph = Ui.GCollapse, Exit = true });
                var size = new Size(x - Ui.S(4) + pad, h + pad * 2);
                if (size.Width > max && pass == 0) continue;
                Bounds = new Rectangle(screen.X + (screen.Width - size.Width) / 2, screen.Y + Ui.S(8), size.Width, size.Height);
                break;
            }
            Invalidate();
        }

        int split; // where the line before Exit goes
        static int LeadW { get { return Ui.S(28); } } // the icon or number in front of the name

        int Add(int x, int y, int h, Item i)
        {
            int w = i.Text.Length == 0 ? Ui.S(32) : Math.Min(Ui.S(170), LeadW + TextRenderer.MeasureText(i.Text, Ui.Body).Width + Ui.S(8));
            i.R = new Rectangle(x, y, w, h);
            items.Add(i);
            return x + w + Ui.S(3);
        }

        void Step()
        {
            Point c = Cursor.Position;
            var zone = new Rectangle(Left, screen.Y, Width, Ui.S(3));
            var near = Rectangle.FromLTRB(Left - Ui.S(20), screen.Y, Right + Ui.S(20), Bottom + Ui.S(20));
            bool front = inFront();
            if (front && (zone.Contains(c) || (Opacity > 0 && near.Contains(c)))) keepUntil = DateTime.UtcNow.AddMilliseconds(500);
            want = DateTime.UtcNow < keepUntil;
            if (fade.Enabled || Opacity == (want ? 1 : 0)) return;
            fadeClock.Restart();
            fade.Start();
        }

        void Fade()
        {
            double ms = fadeClock.Elapsed.TotalMilliseconds;
            fadeClock.Restart();
            double o = !Ui.Motion ? (want ? 1 : 0) : Math.Max(0, Math.Min(1, Opacity + (want ? ms / InMs : -ms / OutMs)));
            if (o == (want ? 1 : 0)) fade.Stop();
            if (o == Opacity) return;
            Opacity = o;
            // fully hidden = really gone, so it can't catch clicks meant for the game
            bool show = o > 0;
            if (Native.IsWindowVisible(Handle) != show) Native.ShowWindow(Handle, show ? 4 /* SHOWNOACTIVATE */ : Native.SW_HIDE);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var h = items.FirstOrDefault(i => i.R.Contains(e.Location));
            if (h == hot) return;
            hot = h;
            Cursor = h == null ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { hot = null; Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var i = items.FirstOrDefault(x => x.R.Contains(e.Location));
            if (i == null || e.Button != MouseButtons.Left) return;
            if (i.Exit) exit();
            else if (i.Tile == null) grid.Unfocus();
            else { if (grid.FocusedTile != i.Tile) grid.ToggleFocus(i.Tile); else grid.Activate(i.Tile); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Surface);
            using (var p = new Pen(Ui.LineStrong))
            {
                if (!Menus.Rounded) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                g.DrawLine(p, split, Ui.S(13), split, Height - Ui.S(13));
            }
            foreach (var i in items)
            {
                object key = i.Exit ? "exit" : (object)i.Tile ?? "grid";
                float on = heat.Of(Tuple.Create(key), !i.Exit && grid.FocusedTile == i.Tile && grid.Tiles.Count > 1), lit = heat.Of(key, i == hot);
                if (on > 0 || lit > 0)
                    using (var path = Ui.Round(i.R, Ui.Sf(6)))
                    using (var b = new SolidBrush(Brand.Mix(Brand.Mix(Ui.Surface, Ui.Hover, lit), Ui.Accent, on))) g.FillPath(b, path);
                bool bare = i.Text.Length == 0;
                var lead = new Rectangle(i.R.X + (bare ? 0 : Ui.S(4)), i.R.Y, bare ? i.R.Width : LeadW - Ui.S(4), i.R.Height);
                Ui.DrawText(g, i.Glyph ?? i.Hint, i.Glyph != null ? Ui.IconSmall : bare ? Ui.Body : Ui.Small, Brand.Mix(Brand.Mix(Ui.Muted, Ui.Text, bare ? 1 : lit), Ui.OnAccent, on), lead,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Ui.DrawText(g, i.Text, Ui.Body, Brand.Mix(Brand.Mix(Ui.Muted, Ui.Text, i.Exit ? lit : 1), Ui.OnAccent, on), new Rectangle(i.R.X + LeadW - Ui.S(3), i.R.Y, i.R.Width - LeadW, i.R.Height),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); fade.Dispose(); heat.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
