using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>Scrollable list of accounts: tick box, headshot, name, live status.</summary>
    internal class AccountList : ScrollableControl
    {
        List<Account> items = new List<Account>();
        public readonly HashSet<long> Checked = new HashSet<long>();
        public Func<Account, string> StatusOf = a => "";
        public Func<Account, Color> StatusColorOf = a => Ui.Muted;
        public event Action CheckedChanged;
        public event Action<Account> Activated;
        public event Action<Account, Point> MenuRequested;
        public event Action AddRequested;
        /// <summary>The user dragged the accounts into another order (the list given to SetItems is changed already).</summary>
        public event Action Reordered;

        int hover = -1;
        readonly int rowH = Ui.S(54);
        readonly FlatButton emptyAdd = new FlatButton("Add account", ButtonKind.Primary) { Glyph = Ui.GAdd };

        public AccountList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Ui.Bg;
            AutoScroll = true;
            emptyAdd.Size = new Size(Ui.S(140), Ui.S(34));
            emptyAdd.Click += delegate { if (AddRequested != null) AddRequested(); };
            Controls.Add(emptyAdd);
            Ui.DarkScrollbars(this);
            glowTimer = new FrameTimer(this);
            glowTimer.Tick += GlowTick;
            slides = new Slides(this) { Dragging = ScrollAtEdge };
            heat = new Levels(this);
            ticks = new Levels(this, 150);
            here = new Levels(this, 260);
        }

        readonly Levels heat, ticks, here;      // under the mouse / ticked / accounts that are new
        List<Account> shown = new List<Account>(); // the accounts as last set, to see what a new list changes

        // ---------------------------------------------------------------- dragging accounts into another order

        readonly Slides slides;
        int pressed = -1;           // the row the left button went down on
        Point pressedAt;
        int grab, mouse;            // where the row was taken hold of, in the scrolled content / the mouse's height now
        Account held;               // being dragged
        int heldTop;                // where its row is drawn, in the scrolled content
        List<Account> before;       // the order when the drag began

        void StartDrag()
        {
            held = items[pressed];
            before = new List<Account>(items);
            hover = -1;
            slides.PickUp(held);
            DragTo(mouse);
            slides.From(held, 0, before.IndexOf(held) * rowH - heldTop); // it catches up with the mouse instead of jumping to it
        }

        void DragTo(int mouseY)
        {
            mouse = mouseY;
            int at = items.IndexOf(held), startTop = before.IndexOf(held) * rowH;
            // keep hold of the same spot of the row
            heldTop = Math.Max(0, Math.Min((items.Count - 1) * rowH, startTop + mouseY - AutoScrollPosition.Y - grab));
            int to = (heldTop + rowH / 2) / rowH;
            for (; at < to; at++) Swap(at, at + 1);
            for (; at > to; at--) Swap(at, at - 1);
            Invalidate();
        }

        /// <summary>The dragged row moves from one place to the next, and the row there slides into the gap.</summary>
        void Swap(int from, int to)
        {
            slides.From(items[to], 0, (to - from) * rowH);
            items[from] = items[to];
            items[to] = held;
        }

        void ScrollAtEdge(float seconds)
        {
            if (held == null) return;
            int step = (int)Math.Round(Slides.EdgeSpeed(mouse, ClientSize.Height) * seconds);
            if (step == 0 || !VerticalScroll.Visible) return;
            AutoScrollPosition = new Point(0, step - AutoScrollPosition.Y);
            DragTo(mouse);
        }

        void EndDrag(bool keep)
        {
            if (held == null) return;
            var h = held;
            int now = keep ? items.IndexOf(h) : before.IndexOf(h);
            bool changed = keep && now != before.IndexOf(h);
            if (!keep)
            {
                for (int i = 0; i < before.Count; i++)
                    if (before[i] != h) slides.From(before[i], 0, (items.IndexOf(before[i]) - i) * rowH);
                items.Clear();
                items.AddRange(before);
            }
            slides.From(h, 0, heldTop - now * rowH);
            held = null;
            pressed = -1;
            slides.Drop();
            shown = new List<Account>(items);
            Invalidate();
            if (changed && Reordered != null) Reordered();
        }

        void Toggle(Account a)
        {
            if (!Checked.Remove(a.UserId)) Checked.Add(a.UserId);
            Invalidate();
            if (CheckedChanged != null) CheckedChanged();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (held != null) EndDrag(true);
                else if (pressed >= 0 && pressed < items.Count && IndexAt(e.Location) == pressed) Toggle(items[pressed]);
                pressed = -1;
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) { EndDrag(false); pressed = -1; } // taken away, by another window for example
            base.OnMouseCaptureChanged(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape && held != null) { EndDrag(false); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        // ---------------------------------------------------------------- the moving outline around playing accounts

        const float TurnSeconds = 12f, FadeSeconds = 0.7f;
        readonly FrameTimer glowTimer;
        readonly Stopwatch glowClock = Stopwatch.StartNew();
        readonly HashSet<long> playing = new HashSet<long>();                  // as of the last full paint
        readonly Dictionary<long, float> glow = new Dictionary<long, float>(); // how far each outline has faded in (0..1)
        double lastGlow;
        bool glowOnly;      // this paint only refreshes the outlines
        bool glowOn = true;

        /// <summary>Whether playing accounts get the moving outline.</summary>
        public bool Glow { get { return glowOn; } set { glowOn = value; Invalidate(); } }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glowTimer.Dispose(); slides.Dispose(); heat.Dispose(); ticks.Dispose(); here.Dispose(); if (outline != null) { outline.Dispose(); outline = null; } }
            base.Dispose(disposing);
        }

        Rectangle RowRect(int i)
        {
            int y = (items[i] == held ? heldTop : i * rowH) + (int)Math.Round(slides.Of(items[i]).Y - Ui.Sf(2) * slides.LiftOf(items[i]));
            return new Rectangle(Ui.S(6), y + AutoScrollPosition.Y + Ui.S(2), ClientSize.Width - Ui.S(12), rowH - Ui.S(4));
        }

        float GlowOf(Account a)
        {
            float v;
            return glow.TryGetValue(a.UserId, out v) ? v : 0;
        }

        /// <summary>Looks up who is playing; the timer runs only while there is an outline to move.</summary>
        void RefreshPlaying()
        {
            playing.Clear();
            if (glowOn) foreach (var a in items) if (StatusOf(a) == "Playing") playing.Add(a.UserId);
            if (!glowTimer.Enabled && (playing.Count > 0 || glow.Count > 0))
            {
                lastGlow = glowClock.Elapsed.TotalSeconds;
                glowTimer.Start();
            }
        }

        void GlowTick()
        {
            var form = FindForm();
            // hidden or minimized: stop. The repaint when the list shows again starts it back up.
            if (!Visible || form == null || form.WindowState == FormWindowState.Minimized) { glowTimer.Stop(); return; }

            double now = glowClock.Elapsed.TotalSeconds;
            float step = Ui.Motion ? (float)Math.Min(0.1, now - lastGlow) / FadeSeconds : 1;
            lastGlow = now;

            Update();   // anything already waiting to be painted goes first, in full
            using (var area = new Region())
            {
                area.MakeEmpty();
                int edge = Ui.S(6);
                for (int i = 0; i < items.Count; i++)
                {
                    long id = items[i].UserId;
                    float v = GlowOf(items[i]);
                    bool on = playing.Contains(id);
                    if (!on && v == 0) continue;
                    glow[id] = Math.Max(0, Math.Min(1, v + (on ? step : -step)));
                    var r = RowRect(i);
                    if (slides.Busy || r.Bottom < 0 || r.Top > ClientSize.Height) continue; // rows on the move are redrawn in full anyway
                    // only the band around the card, so its text and picture are not redrawn
                    area.Union(new Rectangle(r.X - Ui.S(3), r.Y - Ui.S(2), r.Width + Ui.S(6), r.Height + Ui.S(4)));
                    area.Exclude(Rectangle.Inflate(r, -edge, -edge));
                }
                glowOnly = true;
                try { Invalidate(area); Update(); }
                finally { glowOnly = false; }
            }
            foreach (long id in new List<long>(glow.Keys))
                if (!playing.Contains(id) && (glow[id] == 0 || !items.Exists(a => a.UserId == id))) glow.Remove(id);
            if (!Ui.Motion || (playing.Count == 0 && glow.Count == 0)) glowTimer.Stop(); // standing still: nothing more to draw
        }

        /// <summary>
        /// The outline of one card size, worked out once: every pixel it touches, how solid it is there, and how far
        /// around the card it lies. A frame only looks up each pixel's color, which is cheap enough for 120 a second.
        /// </summary>
        class Outline : IDisposable
        {
            readonly int[] where;       // index into the picture
            readonly byte[] solid, around;
            readonly int[] pixels;
            readonly Bitmap picture;
            readonly System.Runtime.InteropServices.GCHandle pin;
            public readonly Size Card;
            public readonly bool Matte;
            public readonly int Edge = Ui.S(4);

            public Outline(Size card, bool matte)
            {
                Card = card;
                Matte = matte;
                int w = card.Width + Edge * 2, h = card.Height + Edge * 2;
                pixels = new int[w * h];
                pin = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
                picture = new Bitmap(w, h, w * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
                using (var g = Graphics.FromImage(picture))
                using (var path = Ui.Round(new RectangleF(Edge, Edge, card.Width, card.Height), Ui.Sf(8)))
                {
                    // a thin line over a faint halo
                    Ui.Smooth(g);
                    if (!matte)
                    {
                        using (var p = new Pen(Color.FromArgb(20, Color.White), Ui.Sf(4f))) g.DrawPath(p, path);
                        using (var p = new Pen(Color.FromArgb(34, Color.White), Ui.Sf(2.5f))) g.DrawPath(p, path);
                    }
                    using (var p = new Pen(Color.FromArgb(165, Color.White), Ui.Sf(1.2f))) g.DrawPath(p, path);
                }
                var at = new List<int>(); var s = new List<byte>(); var d = new List<byte>();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int a = (int)((uint)pixels[y * w + x] >> 24);
                        if (a == 0) continue;
                        // along the nearest side, clockwise from the top left corner
                        int left = x, right = w - 1 - x, top = y, bottom = h - 1 - y, near = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
                        float way = near == top ? x : near == right ? w + y : near == bottom ? w + h + (w - x) : 2 * w + h + (h - y);
                        at.Add(y * w + x); s.Add((byte)a); d.Add((byte)(int)(way / (2f * (w + h)) * 256));
                    }
                where = at.ToArray(); solid = s.ToArray(); around = d.ToArray();
            }

            /// <param name="colors">256 colors, one full loop.</param>
            public void Draw(Graphics g, Point card, Color[] colors, float phase, float level)
            {
                double turn = phase * 256;
                int whole = (int)turn, part = (int)((turn - whole) * 256), lv = (int)(level * 256);
                for (int i = 0; i < where.Length; i++)
                {
                    int k = around[i] - whole;
                    Color a = colors[k & 255], b = colors[(k - 1) & 255];
                    int al = solid[i] * lv >> 8;
                    int cr = (a.R * (256 - part) + b.R * part) >> 8, cg = (a.G * (256 - part) + b.G * part) >> 8, cb = (a.B * (256 - part) + b.B * part) >> 8;
                    pixels[where[i]] = al << 24 | (cr * al / 255) << 16 | (cg * al / 255) << 8 | (cb * al / 255);
                }
                g.DrawImage(picture, new Rectangle(card.X - Edge, card.Y - Edge, picture.Width, picture.Height), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
            }

            public void Dispose() { picture.Dispose(); pin.Free(); }
        }

        Outline outline;
        Color[] loop;
        string loopOf;

        /// <summary>A thin line in the theme's blend, turning slowly around the card, over a faint halo.</summary>
        void DrawGlow(Graphics g, Rectangle r, float level)
        {
            if (outline == null || outline.Card != r.Size || outline.Matte != Brand.Matte)
            {
                if (outline != null) outline.Dispose();
                outline = new Outline(r.Size, Brand.Matte);
            }
            if (loopOf != Theme.Current)
            {
                loopOf = Theme.Current;
                var blend = Theme.Blend(loopOf);
                loop = new Color[256];
                for (int i = 0; i < 256; i++) loop[i] = Theme.BlendAt(blend, i / 256f, 255);
            }
            var pom = g.PixelOffsetMode;
            var im = g.InterpolationMode;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            outline.Draw(g, r.Location, loop, !Ui.Motion ? 0 : (float)(glowClock.Elapsed.TotalSeconds / TurnSeconds % 1), level);
            g.PixelOffsetMode = pom;
            g.InterpolationMode = im;
        }

        public List<Account> Items { get { return items; } }

        public void SetItems(List<Account> list)
        {
            held = null; // a list that changes ends a drag, with the order as it is by now
            slides.Clear();
            pressed = -1;
            if (Ui.Motion && IsHandleCreated && Visible)
            {
                for (int i = 0; i < shown.Count; i++)
                    if (!list.Contains(shown[i])) Ghost.Blend(this, 150, new Rectangle(0, i * rowH + AutoScrollPosition.Y, ClientSize.Width, rowH));
                for (int i = 0; i < list.Count; i++)
                {
                    int was = shown.IndexOf(list[i]);
                    if (was < 0) here.Arrive(list[i]);
                    else if (was != i) slides.From(list[i], 0, (was - i) * rowH);
                }
            }
            shown = new List<Account>(list);
            items = list;
            Checked.IntersectWith(new HashSet<long>(list.ConvertAll(a => a.UserId)));
            AutoScrollMinSize = new Size(0, items.Count * rowH + Ui.S(4));
            emptyAdd.Visible = items.Count == 0;
            PerformLayout();
            Invalidate();
        }

        public List<Account> CheckedAccounts()
        {
            return items.FindAll(a => Checked.Contains(a.UserId));
        }

        public void SetAllChecked(bool on)
        {
            Checked.Clear();
            if (on) foreach (var a in items) Checked.Add(a.UserId);
            Invalidate();
            if (CheckedChanged != null) CheckedChanged();
        }

        /// <summary>Ticks exactly these accounts and unticks the rest.</summary>
        public void SetChecked(List<long> ids)
        {
            Checked.Clear();
            Checked.UnionWith(ids);
            Invalidate();
            if (CheckedChanged != null) CheckedChanged();
        }

        int IndexAt(Point p)
        {
            int i = (p.Y - AutoScrollPosition.Y) / rowH;
            return p.Y >= 0 && i >= 0 && i < items.Count ? i : -1;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            emptyAdd.Location = new Point((ClientSize.Width - emptyAdd.Width) / 2, Math.Max(Ui.S(144), ClientSize.Height / 2 + Ui.S(20)));
        }

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (pressed >= 0 && held == null && Capture && items.Count > 1 && Slides.FarEnough(e.Location, pressedAt)) { mouse = e.Y; StartDrag(); }
            if (held != null) { DragTo(e.Y); base.OnMouseMove(e); return; }
            int i = IndexAt(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = IndexAt(e.Location);
            if (i < 0) { base.OnMouseDown(e); return; }
            var a = items[i];
            // ticked when the button comes up again: until then it may become a drag
            if (e.Button == MouseButtons.Left && e.Clicks == 1) { pressed = i; pressedAt = e.Location; grab = e.Y - AutoScrollPosition.Y; }
            else if (e.Button == MouseButtons.Right && MenuRequested != null)
                MenuRequested(a, e.Location);
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left)
            {
                // the first click of the double-click toggled it; put it back, then launch
                var a = items[i];
                Toggle(a);
                if (Activated != null) Activated(a);
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (items.Count == 0)
            {
                Ui.Smooth(g);
                int d = Ui.S(56);
                var disc = new Rectangle((ClientSize.Width - d) / 2, emptyAdd.Top - Ui.S(128), d, d);
                using (var b = new SolidBrush(Ui.Pill)) g.FillEllipse(b, disc);
                Ui.DrawText(g, Ui.GPerson, Ui.IconBig, Ui.AccentHi, disc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Ui.DrawText(g, "Add your first account", Ui.BodyBold, Ui.Text, new Rectangle(0, disc.Bottom + Ui.S(14), ClientSize.Width, Ui.S(22)), TextFormatFlags.HorizontalCenter);
                Ui.DrawText(g, "Sign in on Roblox's own page.", Ui.Small, Ui.Muted, new Rectangle(0, disc.Bottom + Ui.S(36), ClientSize.Width, Ui.S(20)), TextFormatFlags.HorizontalCenter);
                return;
            }
            Ui.Smooth(g);
            if (!glowOnly) RefreshPlaying();
            var top = slides.Top as Account;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == top) continue;
                var r = RowRect(i);
                if (r.Bottom + Ui.S(3) < e.ClipRectangle.Top || r.Top - Ui.S(3) > e.ClipRectangle.Bottom) continue;
                if (glowOnly && !glow.ContainsKey(items[i].UserId)) continue;
                DrawRow(g, items[i], r, heat.Of(items[i], i == hover));
                float there = here.Of(items[i], true);
                if (there < 1) using (var b = new SolidBrush(Color.FromArgb((int)(255 * (1 - there)), BackColor))) g.FillRectangle(b, Rectangle.Inflate(r, Ui.S(4), 1));
            }
            // the one being dragged goes over the others
            if (top == null || !items.Contains(top)) return;
            var up = RowRect(items.IndexOf(top));
            Slides.DrawShadow(g, up, Ui.Sf(8), slides.LiftOf(top));
            DrawRow(g, top, up, 1);
        }

        /// <summary>An account's round picture, or its first letter until that is loaded.</summary>
        public static void DrawHead(Graphics g, Account a, Rectangle ar, Font letter)
        {
            Image img = Avatars.Get(a.UserId);
            using (var circle = new GraphicsPath())
            {
                circle.AddEllipse(ar);
                using (var b = new SolidBrush(Ui.Hover)) g.FillPath(b, circle);
                using (var p = new Pen(Color.FromArgb(90, Ui.AccentHi), Ui.Sf(1.2f))) g.DrawEllipse(p, ar.X - 1, ar.Y - 1, ar.Width + 1, ar.Height + 1);
                if (img != null)
                {
                    var clip = g.Clip;
                    g.SetClip(circle);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, ar);
                    g.Clip = clip;
                }
                else
                {
                    string initial = string.IsNullOrEmpty(a.Label) ? "?" : a.Label.Substring(0, 1).ToUpperInvariant();
                    Ui.DrawText(g, initial, letter, Ui.Muted, ar, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }

        void DrawRow(Graphics g, Account a, Rectangle r, float hot)
        {
            float on = ticks.Of(a, Checked.Contains(a.UserId)), lit = GlowOf(a), back = Math.Max(hot, on);
            if (back > 0 || lit > 0)
                using (var path = Ui.Round(r, Ui.Sf(8)))
                {
                    if (back > 0) using (var b = new SolidBrush(Color.FromArgb((int)(255 * back), Brand.Mix(Ui.Surface, Ui.Raised, hot)))) g.FillPath(b, path);
                    if (on > 0 && lit < 1) using (var p = new Pen(Color.FromArgb((int)((80 + 40 * hot) * (1 - lit) * on), Ui.Accent))) g.DrawPath(p, path);
                    if (lit > 0) DrawGlow(g, r, lit);
                }
            if (glowOnly) return;

            // tick box
            int cb = Ui.S(16);
            var box = new RectangleF(r.X + Ui.S(10), r.Y + (r.Height - cb) / 2f, cb, cb);
            if (on < 1)
                using (var path = Ui.Round(box, Ui.Sf(4)))
                using (var p = new Pen(Ui.LineStrong, Ui.Sf(1.4f))) g.DrawPath(p, path);
            if (on > 0)
            {
                // fills up from the middle
                float less = cb * 0.3f * (1 - on);
                int solid = (int)(255 * on);
                using (var path = Ui.Round(RectangleF.Inflate(box, -less, -less), Ui.Sf(4)))
                    if (Brand.Matte) using (var b = new SolidBrush(Color.FromArgb(solid, Ui.Accent))) g.FillPath(b, path);
                    else using (var b = new LinearGradientBrush(box, Color.FromArgb(solid, Ui.Accent), Color.FromArgb(solid, Ui.AccentHi), LinearGradientMode.ForwardDiagonal)) g.FillPath(b, path);
                if (on > 0.4f) Ui.DrawText(g, Ui.GCheck, Ui.IconSmall, Brand.Mix(Ui.Accent, Ui.OnAccent, (on - 0.4f) / 0.6f), Rectangle.Round(box), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // headshot
            int av = Ui.S(34);
            var ar = new Rectangle(r.X + Ui.S(36), r.Y + (r.Height - av) / 2, av, av);
            DrawHead(g, a, ar, Ui.BodyBold);

            // status (right)
            string status = StatusOf(a) ?? "";
            int statusW = 0;
            if (status.Length > 0)
            {
                statusW = TextRenderer.MeasureText(status, Ui.Small).Width;
                int sx = r.Right - Ui.S(10) - statusW;
                var c = StatusColorOf(a);
                int dot = Ui.S(7);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, sx - dot - Ui.S(6), r.Y + (r.Height - dot) / 2, dot, dot);
                Ui.DrawText(g, status, Ui.Small, Ui.Muted, new Rectangle(sx, r.Y, statusW + 2, r.Height), TextFormatFlags.VerticalCenter);
                statusW += dot + Ui.S(10);
            }

            // name + @username
            int tx = ar.Right + Ui.S(10);
            int tw = r.Right - tx - statusW - Ui.S(12);
            Ui.DrawText(g, a.Label, Ui.BodyBold, Ui.Text, new Rectangle(tx, r.Y + Ui.S(8), tw, Ui.S(20)), TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, "@" + a.Username, Ui.Small, Ui.Muted, new Rectangle(tx, r.Y + Ui.S(27), tw, Ui.S(18)), TextFormatFlags.EndEllipsis);
        }
    }
}
