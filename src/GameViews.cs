using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>One game as shown on a card or in the game menu.</summary>
    internal class GameCard
    {
        public SavedGame Saved;     // null = the chosen game, which isn't saved
        public long PlaceId;
        public string Name, Note;
        public bool On;             // the chosen one
    }

    /// <summary>The game in the top bar: its picture, name and server. Click it to change the game.</summary>
    internal class GameButton : FlatButton
    {
        public long PlaceId;
        public string Sub = "";

        public GameButton() : base("", ButtonKind.Secondary) { Radius = 8; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            using (var path = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.Sf(Radius)))
            using (var b = new SolidBrush(down ? Ui.Raised : hover ? Ui.Pill : Ui.Surface))
            using (var p = new Pen(On || (Focused && ShowFocusCues) ? Ui.Accent : hover ? Ui.PillLine : Ui.LineStrong))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int ph = Height - Ui.S(14), pw = ph * 16 / 9, x = Ui.S(7);
            GameArt.Draw(g, PlaceId, new Rectangle(x, Ui.S(7), pw, ph), Ui.Sf(5));
            x += pw + Ui.S(11);
            int w = Width - x - Ui.S(34), mid = Height / 2;
            Ui.DrawText(g, Text, Ui.BodyBold, Ui.Text, new Rectangle(x, mid - Ui.S(20), w, Ui.S(20)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, Sub, Ui.Small, Ui.Muted, new Rectangle(x, mid, w, Ui.S(18)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            float cx = Width - Ui.Sf(18), cy = mid, a = Ui.Sf(4);
            using (var p = new Pen(Ui.Muted, Ui.Sf(1.6f))) g.DrawLines(p, new[] { new PointF(cx - a, cy - a / 2), new PointF(cx, cy + a / 2), new PointF(cx + a, cy - a / 2) });
        }
    }

    /// <summary>What the window shows while nothing is running: the saved games as picture cards.</summary>
    internal class HomeView : ScrollableControl
    {
        List<GameCard> cards = new List<GameCard>();
        int hot = -1, cursor = -1;      // under the mouse / reached with the arrow keys. cards.Count = "Add a game"
        public Action<GameCard> Picked;
        public Action<GameCard, Point> MenuRequested;
        public Action AddRequested;
        /// <summary>Paints the starry background of the grid behind the cards.</summary>
        public Action<Graphics> PaintBack;

        public HomeView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AutoScroll = true;
            AccessibleName = "Your games";
            Ui.DarkScrollbars(this);
        }

        public void SetCards(List<GameCard> list)
        {
            if (list.Count != cards.Count) cursor = hot = -1;
            cards = list;
            Measure();
            Invalidate();
        }

        // ---------------------------------------------------------------- geometry

        static int Pad { get { return Ui.S(24); } }
        static int Gap { get { return Ui.S(14); } }
        static int Top0 { get { return Ui.S(52); } }
        int Cols { get { return ClientSize.Width < Ui.S(1120) ? 3 : Math.Min(6, ClientSize.Width / Ui.S(290)); } }
        int CardW { get { return Math.Max(Ui.S(60), (ClientSize.Width - Pad * 2 - Gap * (Cols - 1)) / Cols); } }
        int PicH { get { return CardW * 9 / 16; } }
        int CardH { get { return PicH + Ui.S(52); } }

        Rectangle CardRect(int i)
        {
            int c = i % Cols, r = i / Cols;
            return new Rectangle(Pad + c * (CardW + Gap), Top0 + r * (CardH + Gap) + AutoScrollPosition.Y, CardW, CardH);
        }

        void Measure()
        {
            int rows = cards.Count / Cols + 1;
            var want = new Size(0, Top0 + rows * (CardH + Gap) + Ui.S(6));
            if (AutoScrollMinSize != want) AutoScrollMinSize = want;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Measure(); }

        int HitTest(Point p)
        {
            for (int i = 0; i <= cards.Count; i++) if (CardRect(i).Contains(p)) return i;
            return -1;
        }

        // ---------------------------------------------------------------- input

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h != hot) { hot = h; Cursor = h < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = HitTest(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left) { cursor = -1; Choose(i); }
            else if (i >= 0 && i < cards.Count && e.Button == MouseButtons.Right && MenuRequested != null) MenuRequested(cards[i], e.Location);
            base.OnMouseDown(e);
        }

        void Choose(int i)
        {
            if (i == cards.Count) { if (AddRequested != null) AddRequested(); }
            else if (Picked != null) Picked(cards[i]);
        }

        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -Cols : e.KeyCode == Keys.Down ? Cols : 0;
            if (step != 0)
            {
                int to = cursor < 0 ? 0 : cursor + step;
                if (to >= 0 && to <= cards.Count) cursor = to;
                if (cursor < 0) return;
                var r = CardRect(cursor);
                if (r.Top < 0 || r.Bottom > ClientSize.Height) AutoScrollPosition = new Point(0, r.Top - AutoScrollPosition.Y - Ui.S(12));
                Invalidate();
            }
            else if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && cursor >= 0)
            {
                Choose(cursor);
                Invalidate();
            }
            else if (e.KeyCode == Keys.Apps && cursor >= 0 && cursor < cards.Count && MenuRequested != null)
                MenuRequested(cards[cursor], new Point(CardRect(cursor).X + Ui.S(20), CardRect(cursor).Y + Ui.S(20)));
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (PaintBack != null) PaintBack(g); else g.Clear(Ui.Bg);
            Ui.Smooth(g);
            Ui.DrawText(g, cards.Count == 0 ? "Add a game to start" : "Your games", Ui.Title, Ui.Text, new Rectangle(Pad - Ui.S(3), Ui.S(12) + AutoScrollPosition.Y, Width - Pad * 2, Ui.S(28)), TextFormatFlags.VerticalCenter);
            for (int i = 0; i <= cards.Count; i++)
            {
                var r = CardRect(i);
                if (r.Bottom < 0 || r.Top > Height) continue;
                if (i < cards.Count) DrawCard(g, cards[i], r, i == hot || i == cursor);
                else DrawAdd(g, r, i == hot || i == cursor);
            }
        }

        void DrawCard(Graphics g, GameCard c, Rectangle r, bool lit)
        {
            float rad = Ui.Sf(10);
            using (var path = Ui.Round(r, rad))
            using (var b = new SolidBrush(c.On ? Ui.Raised : Ui.Surface)) g.FillPath(b, path);

            // the picture has the card's round corners at the top and square ones below
            var pic = new Rectangle(r.X, r.Y, r.Width, PicH);
            var old = g.Clip;
            g.SetClip(pic, CombineMode.Intersect);
            GameArt.Draw(g, c.PlaceId, new Rectangle(r.X, r.Y, r.Width, PicH + (int)rad), rad);
            g.Clip = old;

            using (var path = Ui.Round(RectangleF.Inflate(r, -Ui.Sf(0.8f), -Ui.Sf(0.8f)), rad))
            using (var p = new Pen(c.On ? Ui.Accent : lit ? Ui.PillLine : Ui.Line, Ui.Sf(c.On ? 2f : 1.4f))) g.DrawPath(p, path);

            int tx = r.X + Ui.S(10), tw = r.Width - Ui.S(20);
            Ui.DrawText(g, c.Name, Ui.BodyBold, Ui.Text, new Rectangle(tx, pic.Bottom + Ui.S(7), tw, Ui.S(20)), TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, c.Note, Ui.Small, Ui.Muted, new Rectangle(tx, pic.Bottom + Ui.S(26), tw, Ui.S(18)), TextFormatFlags.EndEllipsis);

            if (!c.On) return;
            int d = Ui.S(26);
            var tick = new Rectangle(r.Right - d - Ui.S(10), r.Y + Ui.S(10), d, d);
            using (var b = new SolidBrush(Ui.Accent)) g.FillEllipse(b, tick);
            Ui.DrawText(g, Ui.GCheck, Ui.Icon, Ui.OnAccent, tick, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        void DrawAdd(Graphics g, Rectangle r, bool lit)
        {
            using (var path = Ui.Round(RectangleF.Inflate(r, -1, -1), Ui.Sf(10)))
            using (var p = new Pen(lit ? Ui.AccentHi : Ui.LineStrong, Ui.Sf(1.6f)) { DashPattern = new[] { 4f, 3f } })
            {
                if (lit) using (var b = new SolidBrush(Color.FromArgb(70, Ui.Pill))) g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int mid = r.Y + r.Height / 2;
            Ui.DrawText(g, Ui.GAdd, Ui.Icon, Ui.AccentHi, new Rectangle(r.X, mid - Ui.S(26), r.Width, Ui.S(26)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Ui.DrawText(g, "Add a game", Ui.Body, lit ? Ui.Text : Ui.Muted, new Rectangle(r.X, mid, r.Width, Ui.S(24)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>A borderless window for a menu that has text boxes in it. Clicking anywhere else, or Esc, closes it.</summary>
    internal class PopupForm : BaseForm
    {
        bool closing;

        public PopupForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true; // running games are windows above the app: stay above those too
            BackColor = Ui.LineStrong; // shows as a one pixel border around the content
            Padding = new Padding(1);
            Deactivate += delegate { if (!closing && IsHandleCreated) BeginInvoke((Action)Close); };
            FormClosing += delegate { closing = true; };
        }

        public void Fill(Control c)
        {
            ClientSize = new Size(c.Width + 2, c.Height + 2);
            c.Dock = DockStyle.Fill;
            Controls.Add(c);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x80; // TOOLWINDOW: not in Alt+Tab
                p.ClassStyle |= 0x20000; // DROPSHADOW
                return p;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }
    }

    /// <summary>The game menu under the top bar's game button: paste a link, set a server, or pick a saved game.</summary>
    internal class GamePicker : Panel
    {
        public readonly TextField Link = new TextField("https://www.roblox.com/games/...") { AccessibleName = "Game link" };
        public readonly TextField Server = new TextField("Leave empty for any server") { AccessibleName = "Server ID" };
        readonly FlatButton use = new FlatButton("Use this game", ButtonKind.Primary);
        readonly FlatButton save = new FlatButton("Save it", ButtonKind.Secondary) { Glyph = Ui.GStar };
        readonly Label error = new Label();

        public GamePicker(string link, string server, List<GameCard> saved, bool canSave, Action useIt, Action saveIt, Action<GameCard> pick, Action<GameCard, Point> menu)
        {
            BackColor = Ui.Raised;
            int pad = Ui.S(14), w = Ui.S(370), y = Ui.S(12), inner = w - pad * 2;
            y = Caption("Paste a game link or place ID", pad, y);
            Link.SetBounds(pad, y, inner, Ui.S(36)); y += Ui.S(44);
            y = Caption("Server ID, to put everyone in the same server (optional)", pad, y);
            Server.SetBounds(pad, y, inner, Ui.S(36)); y += Ui.S(40);
            error.SetBounds(pad, y, inner, Ui.S(18)); y += Ui.S(20);
            error.Font = Ui.Small; error.ForeColor = Ui.Red; error.UseMnemonic = false;
            use.Font = Ui.BodyBold;
            use.SetBounds(pad, y, inner - Ui.S(8) - Ui.S(104), Ui.S(36));
            save.SetBounds(w - pad - Ui.S(104), y, Ui.S(104), Ui.S(36));
            y += Ui.S(48);
            Link.Text = link;
            Server.Text = server;
            save.Enabled = canSave || link.Length == 0;
            Link.Box.TextChanged += delegate { save.Enabled = true; error.Text = ""; };
            Server.Box.TextChanged += delegate { error.Text = ""; };
            use.Click += delegate { useIt(); };
            save.Click += delegate { saveIt(); };
            foreach (var f in new[] { Link, Server })
                f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; useIt(); } };
            Controls.AddRange(new Control[] { Link, Server, error, use, save });

            if (saved.Count > 0)
            {
                Controls.Add(new Panel { BackColor = Ui.LineStrong, Bounds = new Rectangle(pad, y, inner, 1) });
                y = Caption("Saved games", pad, y + Ui.S(9));
                var rows = new SavedRows(saved, pick, menu);
                rows.SetBounds(Ui.S(6), y, w - Ui.S(12), Math.Min(6, saved.Count) * SavedRows.RowH);
                Controls.Add(rows);
                y = rows.Bottom + Ui.S(8);
            }
            Size = new Size(w, y);
        }

        int Caption(string text, int x, int y)
        {
            Controls.Add(new Label { Text = text, Font = Ui.Small, ForeColor = Ui.Muted, AutoSize = true, Location = new Point(x - Ui.S(3), y) });
            return y + Ui.S(21);
        }

        public void ShowError(string text) { error.Text = text; }

        /// <summary>The saved games: click to pick, the dots (or a right-click) for rename and remove.</summary>
        class SavedRows : ScrollableControl
        {
            public static int RowH { get { return Ui.S(40); } }
            readonly List<GameCard> items;
            readonly Action<GameCard> pick;
            readonly Action<GameCard, Point> menu;
            int hot = -1, cursor = -1; // under the mouse / reached with the arrow keys
            bool dots;

            public SavedRows(List<GameCard> items, Action<GameCard> pick, Action<GameCard, Point> menu)
            {
                this.items = items; this.pick = pick; this.menu = menu;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
                TabStop = true;
                BackColor = Ui.Raised;
                AutoScroll = true;
                AutoScrollMinSize = new Size(0, items.Count * RowH);
                AccessibleName = "Saved games";
                Ui.DarkScrollbars(this);
            }

            int DotsLeft { get { return ClientSize.Width - Ui.S(34); } }
            int HitTest(Point p) { int i = (p.Y - AutoScrollPosition.Y) / RowH; return p.Y >= 0 && i < items.Count ? i : -1; }

            protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
            protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { if (cursor < 0) cursor = 0; Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { cursor = -1; Invalidate(); base.OnLostFocus(e); }
            protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (cursor < 0) return;
                if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
                {
                    cursor = Math.Max(0, Math.Min(items.Count - 1, cursor + (e.KeyCode == Keys.Up ? -1 : 1)));
                    int top = cursor * RowH + AutoScrollPosition.Y;
                    if (top < 0 || top + RowH > ClientSize.Height) AutoScrollPosition = new Point(0, cursor * RowH);
                    Invalidate();
                }
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) pick(items[cursor]);
                else if (e.KeyCode == Keys.Apps) menu(items[cursor], PointToScreen(new Point(Ui.S(64), (cursor + 1) * RowH + AutoScrollPosition.Y)));
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int i = HitTest(e.Location);
                bool d = i >= 0 && e.X >= DotsLeft;
                if (i != hot || d != dots) { hot = i; dots = d; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                int i = HitTest(e.Location);
                if (i < 0) return;
                if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && e.X >= DotsLeft)) menu(items[i], PointToScreen(e.Location));
                else if (e.Button == MouseButtons.Left) pick(items[i]);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                Ui.Smooth(g);
                for (int i = 0; i < items.Count; i++)
                {
                    var r = new Rectangle(0, i * RowH + AutoScrollPosition.Y, ClientSize.Width - 1, RowH - Ui.S(2));
                    if (r.Bottom < 0 || r.Top > Height) continue;
                    if (i == hot || i == cursor)
                        using (var path = Ui.Round(r, Ui.Sf(6)))
                        using (var b = new SolidBrush(Ui.Hover)) g.FillPath(b, path);
                    int ph = Ui.S(27), pw = Ui.S(48);
                    GameArt.Draw(g, items[i].PlaceId, new Rectangle(Ui.S(8), r.Y + (r.Height - ph) / 2, pw, ph), Ui.Sf(4));
                    int tx = Ui.S(64), right = DotsLeft;
                    if (items[i].On)
                    {
                        int cw = Ui.S(22);
                        Ui.DrawText(g, Ui.GCheck, Ui.IconSmall, Ui.AccentHi, new Rectangle(right - cw, r.Y, cw, r.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                        right -= cw;
                    }
                    Ui.DrawText(g, items[i].Name, Ui.Body, Ui.Text, new Rectangle(tx, r.Y, right - tx, r.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    Ui.DrawText(g, Ui.GMore, Ui.IconSmall, i == hot && dots ? Ui.Text : Ui.Muted, new Rectangle(DotsLeft, r.Y, Ui.S(28), r.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
            }
        }
    }
}
