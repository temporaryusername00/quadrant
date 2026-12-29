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
        /// <summary>Room kept free on the right, for a button inside.</summary>
        public int Reserve;

        public GameButton() : base("", ButtonKind.Secondary) { Radius = 8; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            using (var path = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.Sf(Radius)))
            using (var b = new SolidBrush(down ? Ui.Raised : Brand.Mix(Ui.Surface, Ui.Pill, Heat)))
            using (var p = new Pen(Brand.Mix(Brand.Mix(Ui.LineStrong, Ui.PillLine, Heat), Ui.Accent, Focused && ShowFocusCues ? 1 : Lit)))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int ph = Height - Ui.S(14), pw = ph * 16 / 9, x = Ui.S(7);
            GameArt.Draw(g, PlaceId, new Rectangle(x, Ui.S(7), pw, ph), Ui.Sf(5));
            x += pw + Ui.S(11);
            int end = Width - Reserve, w = end - x - Ui.S(38), mid = Height / 2;
            Ui.DrawText(g, Text, Ui.BodyBold, Ui.Text, new Rectangle(x, mid - Ui.S(20), w, Ui.S(20)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, Sub, Ui.Small, Ui.Muted, new Rectangle(x, mid, w, Ui.S(18)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            float cx = end - Ui.Sf(20), cy = mid, a = Ui.Sf(4);
            using (var p = new Pen(Ui.Muted, Ui.Sf(1.6f))) g.DrawLines(p, new[] { new PointF(cx - a, cy - a / 2), new PointF(cx, cy + a / 2), new PointF(cx + a, cy - a / 2) });
        }
    }

    /// <summary>What the window shows while nothing is running: the saved games as picture cards.</summary>
    internal partial class HomeView : ScrollableControl
    {
        List<GameCard> cards = new List<GameCard>();
        int hot = -1, cursor = -1;      // under the mouse / reached with the arrow keys. cards.Count = "Add a game"
        public Action<GameCard> Picked;
        public Action<GameCard, Point> MenuRequested;
        public Action AddRequested;
        /// <summary>The user dragged the saved games into this order.</summary>
        public Action<List<SavedGame>> Reordered;
        /// <summary>Paints the starry background of the grid behind the cards.</summary>
        public Action<Graphics> PaintBack;
        /// <summary>The same, see-through, over one card that is only partly there yet.</summary>
        public Action<Graphics, Rectangle, float> PaintVeil;

        public HomeView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AutoScroll = true;
            AccessibleName = "Your games";
            Ui.DarkScrollbars(this);
            slides = new Slides(this) { Dragging = ScrollAtEdge };
            heat = new Levels(this);
            marks = new Levels(this, 160);
            here = new Levels(this, 260);
        }

        readonly Levels heat, marks, here; // under the mouse / the chosen game / cards that are new

        protected override void Dispose(bool disposing)
        {
            if (disposing) { slides.Dispose(); heat.Dispose(); marks.Dispose(); here.Dispose(); }
            base.Dispose(disposing);
        }

        // ---------------------------------------------------------------- dragging cards into another order

        readonly Slides slides;
        int pressed = -1;           // the card the left button went down on
        Point pressedAt;
        GameCard held;              // being dragged
        Size grip;                  // from the card's corner to the mouse
        List<GameCard> before, waiting; // the order when the drag began / a new list that came in meanwhile

        /// <summary>The first card that can move: a chosen game that isn't saved stays in front.</summary>
        int First { get { return cards.Count > 0 && cards[0].Saved == null ? 1 : 0; } }

        void StartDrag()
        {
            held = cards[pressed];
            before = new List<GameCard>(cards);
            var r = CardRect(pressed);
            grip = new Size(pressedAt.X - r.X, pressedAt.Y - r.Y);
            hot = cursor = -1;
            slides.PickUp(held.Saved);
            slides.From(held.Saved, pressedAt.X - mouseAt.X, pressedAt.Y - mouseAt.Y); // it catches up with the mouse instead of jumping to it
        }

        Rectangle HeldRect()
        {
            return new Rectangle(mouseAt.X - grip.Width, mouseAt.Y - grip.Height, CardW, CardH);
        }

        Point mouseAt;            // where the last mouse message said it is

        void DragTo(Point mouse)
        {
            mouseAt = mouse;
            var r = HeldRect();
            var mid = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            int at = cards.IndexOf(held), to = at;
            for (int i = First; i < cards.Count; i++) if (CardRect(i).Contains(mid)) to = i;
            int step = Math.Sign(to - at);
            for (; at != to; at += step)
            {
                Rectangle a = CardRect(at), b = CardRect(at + step);
                slides.From(cards[at + step].Saved, b.X - a.X, b.Y - a.Y);
                cards[at] = cards[at + step];
                cards[at + step] = held;
            }
            Invalidate();
        }

        void ScrollAtEdge(float seconds)
        {
            if (held == null) return;
            int step = (int)Math.Round(Slides.EdgeSpeed(mouseAt.Y, ClientSize.Height) * seconds);
            if (step == 0 || !VerticalScroll.Visible) return;
            AutoScrollPosition = new Point(0, step - AutoScrollPosition.Y);
            DragTo(mouseAt);
        }

        void EndDrag(bool keep)
        {
            if (held == null) return;
            var h = held;
            var r = HeldRect();
            bool changed = keep && cards.IndexOf(h) != before.IndexOf(h);
            if (!keep)
            {
                for (int i = 0; i < before.Count; i++)
                {
                    if (before[i] == h || before[i].Saved == null) continue;
                    Rectangle a = CardRect(cards.IndexOf(before[i])), b = CardRect(i);
                    slides.From(before[i].Saved, a.X - b.X, a.Y - b.Y);
                }
                cards = before;
            }
            var to = CardRect(cards.IndexOf(h));
            slides.From(h.Saved, r.X - to.X, r.Y - to.Y);
            held = null;
            pressed = -1;
            slides.Drop();
            var late = waiting;
            waiting = null;
            if (changed && Reordered != null) Reordered(cards.FindAll(c => c.Saved != null).ConvertAll(c => c.Saved));
            else if (late != null) SetCards(late);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int i = pressed;
                pressed = -1;
                if (held != null) EndDrag(true);
                else if (i >= 0 && i <= cards.Count && HitTest(e.Location) == i) Choose(i);
                int s = sPressed;
                sPressed = -1;
                if (s >= 0 && s < SetupCount && SetupAt(e.Location) == s) ChooseSetup(s, s < setups.Count && PlayRect(SetupRect(s)).Contains(e.Location));
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) { EndDrag(false); pressed = sPressed = -1; } // taken away, by another window for example
            base.OnMouseCaptureChanged(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape && held != null) { EndDrag(false); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        public void SetCards(List<GameCard> list)
        {
            if (held != null) { waiting = list; return; }
            if (list.Count != cards.Count) cursor = hot = pressed = -1;
            var old = cards;
            var was = new List<Rectangle>();
            for (int i = 0; i < old.Count; i++) was.Add(CardRect(i));
            bool seen = Ui.Motion && IsHandleCreated && Visible;
            if (seen)
                for (int i = 0; i < old.Count; i++)
                    if (!list.Exists(c => Same(c, old[i]))) Ghost.Blend(this, 150, was[i]); // gone: its picture fades
            cards = list;
            Measure();
            if (seen)
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i].Saved == null) continue;
                    int k = old.FindIndex(c => Same(cards[i], c));
                    var r = CardRect(i);
                    if (k < 0) here.Arrive(cards[i].Saved);
                    else if (was[k].Location != r.Location) slides.From(cards[i].Saved, was[k].X - r.X, was[k].Y - r.Y);
                }
            Invalidate();
        }

        /// <summary>One card before and after a change. A game that has just been saved is still the same one.</summary>
        static bool Same(GameCard now, GameCard before)
        {
            return now.Saved == before.Saved ? now.Saved != null || now.PlaceId == before.PlaceId : before.Saved == null && now.On && now.PlaceId == before.PlaceId;
        }

        // ---------------------------------------------------------------- geometry

        static int Pad { get { return Ui.S(24); } }
        static int Gap { get { return Ui.S(14); } }
        static int HeadH { get { return Ui.S(52); } }     // a heading and the space under it
        int Top0 { get { return SetupsH + HeadH; } }
        int Cols { get { return ClientSize.Width < Ui.S(1120) ? 3 : Math.Min(6, ClientSize.Width / Ui.S(290)); } }
        int CardW { get { return Math.Max(Ui.S(60), (ClientSize.Width - Pad * 2 - Gap * (Cols - 1)) / Cols); } }
        int PicH { get { return CardW * 9 / 16; } }
        int CardH { get { return PicH + Ui.S(52); } }

        Rectangle CardRect(int i)
        {
            if (cards.Count == 0) // nothing saved yet: one large card in the middle
            {
                int w = Math.Min(Ui.S(420), ClientSize.Width - Pad * 2), h = Math.Min(Ui.S(230), Math.Max(Ui.S(150), ClientSize.Height - Pad * 2));
                return new Rectangle((ClientSize.Width - w) / 2, SetupsH + Math.Max(Pad, (ClientSize.Height - SetupsH - h) / 2 - Ui.S(20)) + AutoScrollPosition.Y, w, h);
            }
            int c = i % Cols, r = i / Cols;
            return new Rectangle(Pad + c * (CardW + Gap), Top0 + r * (CardH + Gap) + AutoScrollPosition.Y, CardW, CardH);
        }

        void Measure()
        {
            int rows = cards.Count / Cols + 1;
            var want = new Size(0, cards.Count == 0 ? SetupsH + Ui.S(150) + Pad * 2 : Top0 + rows * (CardH + Gap) + Ui.S(6));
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
            if (pressed >= First && pressed < cards.Count && held == null && Capture && cards.Count - First > 1 && Slides.FarEnough(e.Location, pressedAt)) { mouseAt = e.Location; StartDrag(); }
            if (held != null) { DragTo(e.Location); base.OnMouseMove(e); return; }
            int h = HitTest(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
            var shape = HoverSetup(e.Location) || h >= 0 ? Cursors.Hand : Cursors.Default;
            if (Cursor != shape) Cursor = shape;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hot = sHot = -1; overPlay = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int s = SetupAt(e.Location);
            if (s >= 0 && e.Button == MouseButtons.Left) { cursor = sCursor = -1; sPressed = s; }
            else if (s >= 0 && s < setups.Count && e.Button == MouseButtons.Right && SetupMenuRequested != null) SetupMenuRequested(setups[s], e.Location);
            int i = HitTest(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left) { cursor = sCursor = -1; pressed = i; pressedAt = e.Location; } // chosen when it comes up again: it may become a drag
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
            if (SetupKey(e.KeyCode)) return;
            int step = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -Cols : e.KeyCode == Keys.Down ? Cols : 0;
            if (step != 0)
            {
                int to = cursor < 0 ? 0 : cursor + step;
                if (to >= 0 && to <= cards.Count) cursor = to;
                if (cursor < 0) return;
                Reveal(CardRect(cursor));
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
            PaintSetups(g);
            if (cards.Count > 0) Ui.DrawText(g, "Your games", Ui.Title, Ui.Text, new Rectangle(Pad - Ui.S(3), SetupsH + Ui.S(12) + AutoScrollPosition.Y, Width - Pad * 2, Ui.S(28)), TextFormatFlags.VerticalCenter);
            int up = -1;
            for (int i = 0; i <= cards.Count; i++)
            {
                var r = CardRect(i);
                if (i < cards.Count && cards[i].Saved != null)
                {
                    if (cards[i].Saved == slides.Top) { up = i; continue; }
                    r.Offset(Point.Round(slides.Of(cards[i].Saved)));
                }
                float lit = heat.Of(i < cards.Count ? (object)cards[i].Saved ?? "chosen" : "add", i == hot || i == cursor);
                if (r.Bottom < 0 || r.Top > Height) continue;
                if (i == cards.Count) { DrawAdd(g, r, lit); continue; }
                float there = cards[i].Saved == null ? 1 : here.Of(cards[i].Saved, true);
                if (there < 1) r.Offset(0, (int)Math.Round(Ui.Sf(12) * (1 - there)));
                DrawCard(g, cards[i], r, lit);
                if (there < 1 && PaintVeil != null) PaintVeil(g, Rectangle.Inflate(r, 2, 2), 1 - there);
            }
            if (up < 0) return;
            // the one being dragged goes over the others, a touch larger
            float lift = slides.LiftOf(cards[up].Saved);
            var over = cards[up] == held ? HeldRect() : CardRect(up);
            over.Offset(Point.Round(slides.Of(cards[up].Saved)));
            over.Inflate((int)Math.Round(Ui.Sf(4) * lift), (int)Math.Round(Ui.Sf(3) * lift));
            Slides.DrawShadow(g, over, Ui.Sf(10), lift);
            DrawCard(g, cards[up], over, 1);
        }

        void DrawCard(Graphics g, GameCard c, Rectangle r, float lit)
        {
            float rad = Ui.Sf(10), on = marks.Of((object)c.Saved ?? "chosen", c.On);
            using (var path = Ui.Round(r, rad))
            using (var b = new SolidBrush(Brand.Mix(Ui.Surface, Ui.Raised, on))) g.FillPath(b, path);

            // the picture has the card's round corners at the top and square ones below
            var pic = new Rectangle(r.X, r.Y, r.Width, PicH);
            var old = g.Clip;
            g.SetClip(pic, CombineMode.Intersect);
            GameArt.Draw(g, c.PlaceId, new Rectangle(r.X, r.Y, r.Width, PicH + (int)rad), rad);
            g.Clip = old;

            using (var path = Ui.Round(RectangleF.Inflate(r, -Ui.Sf(0.8f), -Ui.Sf(0.8f)), rad))
            using (var p = new Pen(Brand.Mix(Brand.Mix(Ui.Line, Ui.PillLine, lit), Ui.Accent, on), Ui.Sf(1.4f + 0.6f * on))) g.DrawPath(p, path);

            int tx = r.X + Ui.S(10), tw = r.Width - Ui.S(20);
            Ui.DrawText(g, c.Name, Ui.BodyBold, Ui.Text, new Rectangle(tx, pic.Bottom + Ui.S(7), tw, Ui.S(20)), TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, c.Note, Ui.Small, Ui.Muted, new Rectangle(tx, pic.Bottom + Ui.S(26), tw, Ui.S(18)), TextFormatFlags.EndEllipsis);

            if (on == 0) return;
            int d = Ui.S(26);
            var tick = new Rectangle(r.Right - d - Ui.S(10), r.Y + Ui.S(10), d, d);
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * on), Ui.Accent))) g.FillEllipse(b, RectangleF.Inflate(tick, -d * 0.2f * (1 - on), -d * 0.2f * (1 - on)));
            if (on > 0.5f) Ui.DrawText(g, Ui.GCheck, Ui.Icon, Ui.OnAccent, tick, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        void DrawAdd(Graphics g, Rectangle r, float lit)
        {
            using (var path = Ui.Round(RectangleF.Inflate(r, -1, -1), Ui.Sf(10)))
            using (var p = new Pen(Brand.Mix(Ui.LineStrong, Ui.AccentHi, lit), Ui.Sf(1.6f)) { DashPattern = new[] { 4f, 3f } })
            {
                if (lit > 0) using (var b = new SolidBrush(Color.FromArgb((int)(70 * lit), Ui.Pill))) g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int mid = r.Y + r.Height / 2;
            if (cards.Count == 0)
            {
                mid += Ui.S(14); // the block is centered as a whole
                int d = Ui.S(56);
                var disc = new Rectangle(r.X + (r.Width - d) / 2, mid - Ui.S(74), d, d);
                using (var b = new SolidBrush(Brand.Mix(Ui.Pill, Ui.Accent, lit))) g.FillEllipse(b, disc);
                Ui.DrawText(g, Ui.GGame, Ui.IconBig, Brand.Mix(Ui.AccentHi, Ui.OnAccent, lit), disc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Ui.DrawText(g, "Add your first game", Ui.Title, Ui.Text, new Rectangle(r.X, mid - Ui.S(4), r.Width, Ui.S(28)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                Ui.DrawText(g, "Paste its Roblox link and it shows up here as a picture.", Ui.Body, Ui.Muted, new Rectangle(r.X + Ui.S(16), mid + Ui.S(28), r.Width - Ui.S(32), Ui.S(40)), TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
                return;
            }
            Ui.DrawText(g, Ui.GAdd, Ui.Icon, Ui.AccentHi, new Rectangle(r.X, mid - Ui.S(26), r.Width, Ui.S(26)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Ui.DrawText(g, "Add a game", Ui.Body, Brand.Mix(Ui.Muted, Ui.Text, lit), new Rectangle(r.X, mid, r.Width, Ui.S(24)), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>A borderless window for a menu that has text boxes in it. Clicking anywhere else, or Esc, closes it.</summary>
    internal class PopupForm : BaseForm
    {
        bool closing;

        public PopupForm()
        {
            Soft = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true; // running games are windows above the app: stay above those too
            Padding = new Padding(1);
            Deactivate += delegate { if (!closing && IsHandleCreated) BeginInvoke((Action)Close); };
            FormClosing += delegate { closing = true; };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Menus.Round(Handle);
            BackColor = Menus.Rounded ? Ui.Raised : Ui.LineStrong; // shows as a one pixel border where Windows doesn't draw one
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
        readonly Label linkCaption, serverCaption;
        const string LinkText = "Paste a game link or place ID", ServerText = "Server ID, to put everyone in the same server (optional)";

        public GamePicker(string link, string server, List<GameCard> saved, bool canSave, Action useIt, Action saveIt, Action<GameCard> pick, Action<GameCard, Point> menu)
        {
            BackColor = Ui.Raised;
            int pad = Ui.S(16), w = Ui.S(380), y = Ui.S(14), inner = w - pad * 2;
            linkCaption = Caption(LinkText, pad, ref y);
            Link.SetBounds(pad, y, inner, Ui.S(36)); y += Ui.S(48);
            serverCaption = Caption(ServerText, pad, ref y);
            Server.SetBounds(pad, y, inner, Ui.S(36)); y += Ui.S(50);
            use.Font = Ui.BodyBold;
            use.SetBounds(pad, y, inner - Ui.S(8) - Ui.S(104), Ui.S(36));
            save.SetBounds(w - pad - Ui.S(104), y, Ui.S(104), Ui.S(36));
            y += Ui.S(52);
            Link.Text = link;
            Server.Text = server;
            save.Enabled = canSave || link.Length == 0;
            Link.Box.TextChanged += delegate { save.Enabled = true; ShowError(null); };
            Server.Box.TextChanged += delegate { ShowError(null); };
            use.Click += delegate { useIt(); };
            save.Click += delegate { saveIt(); };
            foreach (var f in new[] { Link, Server })
                f.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; useIt(); } };
            Controls.AddRange(new Control[] { Link, Server, use, save });

            if (saved.Count > 0)
            {
                Controls.Add(new Panel { BackColor = Ui.Line, Bounds = new Rectangle(pad, y, inner, 1) });
                y += Ui.S(12);
                Caption("Saved games", pad, ref y);
                var rows = new SavedRows(saved, pick, menu);
                rows.SetBounds(Ui.S(8), y, w - Ui.S(16), Math.Min(6, saved.Count) * SavedRows.RowH);
                Controls.Add(rows);
                y = rows.Bottom + Ui.S(8);
            }
            Size = new Size(w, y);
        }

        Label Caption(string text, int x, ref int y)
        {
            var l = new Label { Text = text, Font = Ui.Small, ForeColor = Ui.Muted, AutoSize = true, UseMnemonic = false, Location = new Point(x - Ui.S(3), y) };
            Controls.Add(l);
            y += Ui.S(21);
            return l;
        }

        /// <summary>Says what is wrong in place of the caption above the box it is about. Null = all fine again.</summary>
        public void ShowError(string text)
        {
            bool server = text != null && text.Contains("server ID"), link = text != null && !server;
            linkCaption.Text = link ? text : LinkText;
            linkCaption.ForeColor = link ? Ui.Red : Ui.Muted;
            Link.Wrong = link;
            serverCaption.Text = server ? text : ServerText;
            serverCaption.ForeColor = server ? Ui.Red : Ui.Muted;
            Server.Wrong = server;
        }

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
                heat = new Levels(this);
            }

            readonly Levels heat;
            protected override void Dispose(bool disposing) { if (disposing) heat.Dispose(); base.Dispose(disposing); }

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
                    float lit = heat.Of(i, i == hot || i == cursor);
                    if (r.Bottom < 0 || r.Top > Height) continue;
                    if (lit > 0)
                        using (var path = Ui.Round(r, Ui.Sf(6)))
                        using (var b = new SolidBrush(Brand.Mix(BackColor, Ui.Hover, lit))) g.FillPath(b, path);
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
                    Ui.DrawText(g, Ui.GMore, Ui.IconSmall, Brand.Mix(Ui.Muted, Ui.Text, heat.Of("dots" + i, i == hot && dots)), new Rectangle(DotsLeft, r.Y, Ui.S(28), r.Height), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
            }
        }
    }
}
