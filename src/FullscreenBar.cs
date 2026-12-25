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
        class Item { public Rectangle R; public string Text; public Tile Tile; public bool Exit; }

        readonly GridHost grid;
        readonly Action exit;
        readonly Func<bool> inFront;
        readonly Timer timer = new Timer { Interval = 30 };
        readonly List<Item> items = new List<Item>();
        Rectangle screen;
        DateTime keepUntil;
        Item hot;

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
                if (grid.Tiles.Count > 1) x = Add(x, pad, h, "Grid", null, false);
                foreach (var t in grid.Tiles)
                    x = Add(x, pad, h, t.Index + (pass == 0 ? "  " + t.Caption : ""), t, false);
                x = Add(x, pad, h, pass == 0 ? "Exit  (Ctrl+Alt+F)" : "Exit", null, true);
                var size = new Size(x - Ui.S(4) + pad, h + pad * 2);
                if (size.Width > max && pass == 0) continue;
                Bounds = new Rectangle(screen.X + (screen.Width - size.Width) / 2, screen.Y + Ui.S(8), size.Width, size.Height);
                break;
            }
            Invalidate();
        }

        int Add(int x, int y, int h, string text, Tile tile, bool isExit)
        {
            int w = Math.Min(Ui.S(170), TextRenderer.MeasureText(text, Ui.Body).Width + Ui.S(20));
            items.Add(new Item { R = new Rectangle(x, y, w, h), Text = text, Tile = tile, Exit = isExit });
            return x + w + Ui.S(4);
        }

        void Step()
        {
            Point c = Cursor.Position;
            var zone = new Rectangle(Left, screen.Y, Width, Ui.S(3));
            var near = Rectangle.FromLTRB(Left - Ui.S(20), screen.Y, Right + Ui.S(20), Bottom + Ui.S(20));
            bool front = inFront();
            if (front && (zone.Contains(c) || (Opacity > 0 && near.Contains(c)))) keepUntil = DateTime.UtcNow.AddMilliseconds(500);
            bool want = DateTime.UtcNow < keepUntil;
            double o = Math.Max(0, Math.Min(1, Opacity + (want ? 0.25 : -0.2)));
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
            using (var p = new Pen(Ui.LineStrong)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            foreach (var i in items)
            {
                bool on = !i.Exit && grid.FocusedTile == i.Tile && grid.Tiles.Count > 1;
                if (on || i == hot)
                    using (var path = Ui.Round(i.R, Ui.Sf(6)))
                    using (var b = new SolidBrush(on ? Ui.Accent : Ui.Hover)) g.FillPath(b, path);
                Ui.DrawText(g, i.Text, Ui.Body, on ? Ui.OnAccent : i.Exit ? Ui.Muted : Ui.Text, i.R,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
