using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>One saved group in the sidebar, as a small tile: its name and how many are in it. Lights up while exactly its accounts are ticked.</summary>
    internal class GroupTile : FlatButton
    {
        readonly int count;
        /// <summary>Asks for the tile's menu, at a point in the tile.</summary>
        public Action<Point> MenuRequested;
        bool overDots;

        public GroupTile(string name, int count) : base(name, ButtonKind.Secondary) { this.count = count; }

        Rectangle Dots { get { int d = Ui.S(24); return new Rectangle(Width - d - Ui.S(4), (Height - d) / 2, d, d); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = Dots.Contains(e.Location);
            if (over != overDots) { overDots = over; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { overDots = false; base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            var m = e as MouseEventArgs;
            if (m != null && (m.Button == MouseButtons.Right || (m.Button == MouseButtons.Left && Dots.Contains(m.Location))))
            {
                if (MenuRequested != null) MenuRequested(m.Button == MouseButtons.Right ? m.Location : new Point(Dots.Left, Height + Ui.S(4)));
                return;
            }
            if (m == null || m.Button == MouseButtons.Left) base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            using (var path = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.Sf(6)))
            using (var b = new SolidBrush(down ? Ui.Raised : Brand.Mix(Ui.Surface, Ui.Pill, Math.Max(Heat, Lit))))
            using (var p = new Pen(Brand.Mix(Brand.Mix(Ui.Line, Ui.PillLine, Heat), Ui.Accent, Focused && ShowFocusCues ? 1 : Lit)))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            // the number makes way for the menu dots under the mouse
            if (hover) Ui.DrawText(g, Ui.GMore, Ui.IconSmall, overDots ? Ui.Text : Ui.Muted, Dots, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            else Ui.DrawText(g, count.ToString(), Ui.Small, On ? Ui.AccentHi : Ui.Muted, Dots, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Ui.DrawText(g, Text, Ui.Body, Ui.Text, new Rectangle(Ui.S(8), 0, Dots.Left - Ui.S(8), Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>The Groups part of the sidebar: a heading with New, then small tiles in two columns. Three rows at most, the rest scrolls.</summary>
    internal class GroupPanel : Panel
    {
        const int Cols = 2, FullRows = 3;
        public readonly FlatButton New = new FlatButton("New", ButtonKind.Secondary) { Glyph = Ui.GAdd, AccessibleName = "New group" };
        readonly Panel view = new Panel();      // only what is inside it shows
        readonly Slider slider;
        List<GroupTile> tiles = new List<GroupTile>();
        int offset;

        static int HeadH { get { return Ui.S(52); } }
        static int Side { get { return Ui.S(14); } }
        static int TileH { get { return Ui.S(32); } }
        static int Gap { get { return Ui.S(6); } }
        int RowCount { get { return (tiles.Count + Cols - 1) / Cols; } }
        int ContentH { get { return RowCount * (TileH + Gap) - Gap; } }
        int MaxOffset { get { return Math.Max(0, ContentH - view.Height); } }

        public GroupPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Bg;
            AccessibleName = "Groups";
            New.Size = new Size(Ui.S(74), Ui.S(32));
            view.BackColor = Ui.Bg;
            slider = new Slider(this);
            Controls.AddRange(new Control[] { New, view, slider });
        }

        public void SetTiles(List<GroupTile> list)
        {
            foreach (var t in tiles) t.Dispose();
            tiles = list;
            foreach (var t in tiles)
            {
                var tile = t;
                tile.GotFocus += delegate { Reveal(tile); }; // reached with the Tab key
                view.Controls.Add(tile);
            }
            PerformLayout();
            Invalidate();
        }

        /// <summary>Its height: only what the groups need, and never more than three rows and a bit of the next.</summary>
        public int Wanted
        {
            get
            {
                if (tiles.Count == 0) return HeadH + Ui.S(46);
                return HeadH + (RowCount <= FullRows ? ContentH : FullRows * (TileH + Gap) + TileH / 2) + Ui.S(12);
            }
        }

        void Reveal(Control t)
        {
            if (t.Top < 0) ScrollTo(offset + t.Top);
            else if (t.Bottom > view.Height) ScrollTo(offset + t.Bottom - view.Height);
        }

        void ScrollTo(int y)
        {
            y = Math.Max(0, Math.Min(MaxOffset, y));
            if (y == offset) return;
            offset = y;
            Place();
        }

        void Place()
        {
            int w = (view.Width - Gap * (Cols - 1)) / Cols;
            view.SuspendLayout();
            for (int i = 0; i < tiles.Count; i++)
                tiles[i].SetBounds(i % Cols * (w + Gap), i / Cols * (TileH + Gap) - offset, w, TileH);
            view.ResumeLayout();
            view.Update();
            slider.Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (slider == null) return;
            New.Location = new Point(Width - New.Width - Side, (HeadH - New.Height) / 2);
            view.SetBounds(Side, HeadH, Math.Max(0, Width - Side * 2), Math.Max(0, Height - HeadH - Ui.S(12)));
            view.Visible = tiles.Count > 0;
            slider.Visible = tiles.Count > 0 && MaxOffset > 0;
            slider.SetBounds(Width - Ui.S(11), view.Top, Ui.S(8), view.Height); // in the margin, so the tiles keep their width
            offset = Math.Min(offset, MaxOffset);
            Place();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollTo(offset - e.Delta * (TileH + Gap) / 120);
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            using (var p = new Pen(Ui.Line)) g.DrawLine(p, Side, 0, Width - Side, 0);
            Ui.DrawText(g, "Groups", Ui.Title, Ui.Text, new Rectangle(Side, 0, Width - Ui.S(110), HeadH), TextFormatFlags.VerticalCenter);
            if (tiles.Count == 0)
                Ui.DrawText(g, "Tick some accounts, then choose New to pick them all with one click later.", Ui.Small, Ui.Muted,
                    new Rectangle(Ui.S(16), HeadH, Width - Ui.S(32), Ui.S(40)), TextFormatFlags.WordBreak);
        }

        /// <summary>The slim bar at the edge: shows where you are, and can be dragged.</summary>
        class Slider : Control
        {
            readonly GroupPanel of;
            bool hover;
            int grab = -1;

            public Slider(GroupPanel of)
            {
                this.of = of;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                AccessibleName = "Scroll groups";
                levels = new Levels(this);
            }

            readonly Levels levels;
            protected override void Dispose(bool disposing) { if (disposing) levels.Dispose(); base.Dispose(disposing); }

            int Len { get { return Math.Max(Ui.S(20), Height * of.view.Height / Math.Max(1, of.ContentH)); } }
            int Pos { get { return of.MaxOffset == 0 ? 0 : (Height - Len) * of.offset / of.MaxOffset; } }
            void MoveTo(int top) { of.ScrollTo(top * of.MaxOffset / Math.Max(1, Height - Len)); }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { grab = -1; Invalidate(); }
            protected override void OnMouseMove(MouseEventArgs e) { if (grab >= 0) MoveTo(e.Y - grab); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                bool on = e.Y >= Pos && e.Y < Pos + Len;
                grab = on ? e.Y - Pos : Len / 2;
                if (!on) MoveTo(e.Y - grab);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                float lit = levels.Of("hover", hover || grab >= 0), w = Ui.Sf(3 + 2 * lit);
                using (var path = Ui.Round(new RectangleF((Width - w) / 2, Pos, w, Len - 1), w / 2))
                using (var b = new SolidBrush(Brand.Mix(Ui.LineStrong, Ui.Muted, lit))) e.Graphics.FillPath(b, path);
            }
        }
    }
}
