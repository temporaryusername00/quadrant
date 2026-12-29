using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>One cell of the grid: a slim header plus a body area that the Roblox window covers.</summary>
    internal class Tile : Panel
    {
        public Account Account;          // null for adopted windows
        public JoinTarget Target;
        public IntPtr Hwnd = IntPtr.Zero;
        public int Pid;
        public string Caption;
        public string Status = "Waiting";
        public bool Failed;
        public bool Force;              // start right away, without the wait (guarded by MainForm.qLock)
        public int WaitLeft, WaitTotal; // seconds until it may start, while it is counting down
        public bool Queued;             // waiting behind others; QueueBig and QueueSub say where in line
        public string QueueBig = "", QueueSub = "";
        public string Note;             // why it is waiting again, after a disconnect
        public GameWatch Watch;         // follows the running game's log (null = nothing to follow)
        public readonly List<DateTime> Rejoins = new List<DateTime>(); // UTC, the ones the app did by itself
        public TimeSpan Played;         // in earlier stretches; a rejoin adds to it, a new launch starts over
        DateTime since;                 // UTC, when the current stretch began (MinValue = not playing)
        string shownTime;
        public bool Active;
        public bool Expanded;
        public bool Immersive;          // fullscreen: the game covers the whole tile, no header
        public int Index;

        // original window state, restored on detach
        public long OrigStyle, OrigExStyle;
        public string OrigTitle;
        public bool Attached;
        public bool AttachedEmbedded;

        public readonly Panel Header = new Panel();
        public readonly Panel Body = new Canvas();
        public readonly FlatButton BtnFocus = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GExpand, AccessibleName = "Make bigger" };
        public readonly FlatButton BtnMenu = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GMore, AccessibleName = "More" };
        public readonly FlatButton BtnClose = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GClose, AccessibleName = "Close" };
        /// <summary>The button next to the picture: Force launch while waiting, Try again after a failure.</summary>
        public readonly FlatButton BtnAction = new FlatButton("Force launch", ButtonKind.Secondary) { Visible = false };

        class Canvas : Panel { public Canvas() { DoubleBuffered = true; } }
        static readonly ToolTip tips = new DarkTip();

        public Tile(string caption)
        {
            Caption = caption;
            BackColor = Ui.Line;
            Padding = new Padding(1);
            DoubleBuffered = true;

            Header.Dock = DockStyle.Top;
            Header.Height = Ui.S(32);
            Header.BackColor = Ui.Surface;
            Header.Paint += PaintHeader;
            Header.Cursor = Cursors.Hand;

            foreach (var b in new[] { BtnMenu, BtnFocus, BtnClose }) // docked right, so the last one is the outermost
            {
                b.Size = new Size(Ui.S(30), Ui.S(26));
                b.Radius = 5;
                b.Dock = DockStyle.Right;
                b.TabStop = false;
                Header.Controls.Add(b);
            }
            BtnMenu.Margin = new Padding(0);
            Header.Padding = new Padding(0, Ui.S(3), Ui.S(4), Ui.S(3));
            tips.SetToolTip(BtnMenu, "More");
            tips.SetToolTip(BtnFocus, "Make bigger (Ctrl+Alt+" + Math.Max(1, Index) + ")");
            tips.SetToolTip(BtnClose, "Close");
            Header.Resize += delegate // tiny tile: room for the name first, the menu has these too
            {
                BtnClose.Visible = Header.Width >= Ui.S(230);
                BtnFocus.Visible = Header.Width >= Ui.S(180);
            };

            Body.Dock = DockStyle.Fill;
            Body.BackColor = Ui.Deep;
            Body.Paint += PaintBody;
            Body.Resize += delegate { Arrange(); Body.Invalidate(); };
            Body.Controls.Add(BtnAction);

            Controls.Add(Body);
            Controls.Add(Header);
            edge = new Glide(this, 180, delegate { BackColor = Brand.Mix(edgeFrom, edgeTo, edge.Value); });
            edgeTo = Ui.Line;
            RefreshHeader();
        }

        // the thin line around it, on its way from one color to the next
        readonly Glide edge;
        Color edgeFrom, edgeTo;
        string look; // what the space for the game last said

        void SetEdge(Color c)
        {
            if (c == edgeTo) { if (edge.Value == 0 || edge.Value >= 1) BackColor = c; return; }
            edgeFrom = BackColor;
            edgeTo = c;
            edge.Go(0, true);
            edge.Go(1, !IsHandleCreated);
        }


        public void StartClock() { if (since == DateTime.MinValue) since = DateTime.UtcNow; }
        public void StopClock()
        {
            if (since != DateTime.MinValue) Played += DateTime.UtcNow - since;
            since = DateTime.MinValue;
        }

        /// <summary>How long it has been playing: "3m", "1h 05m", or null in the first minute.</summary>
        string PlayTime
        {
            get
            {
                var t = since == DateTime.MinValue ? Played : Played + (DateTime.UtcNow - since);
                int m = (int)t.TotalMinutes;
                return m < 1 ? null : m < 60 ? m + "m" : m / 60 + "h " + (m % 60).ToString("00") + "m";
            }
        }

        /// <summary>Repaints the header if the time in it is out of date.</summary>
        public void RefreshPlayTime() { if (Alive && PlayTime != shownTime) Header.Invalidate(); }

        public void RefreshHeader()
        {
            if (seenLeft != WaitLeft) { seenLeft = WaitLeft; seenAt = clock.ElapsedMilliseconds; }
            // "Waiting", "Opening", "Closed" and so on fade from one to the next
            string now = Hwnd != IntPtr.Zero ? "" : BigText.Split(' ')[0];
            if (look != null && now != look && now != "") Ghost.Blend(Body, 180);
            look = now;
            // in fullscreen only tiles without a running game keep a header (for its status and menu)
            Header.Visible = !Immersive || !Alive;
            Arrange();
            SetEdge(Active ? Ui.Accent : Failed ? Brand.Mix(Ui.Line, Ui.Red, 0.6f) : Ui.Line);
            BtnFocus.Glyph = Expanded ? Ui.GCollapse : Ui.GExpand;
            tips.SetToolTip(BtnFocus, Expanded ? "Back to grid (Ctrl+Alt+G)" : Index > 0 && Index < 10 ? "Make bigger (Ctrl+Alt+" + Index + ")" : "Make bigger");
            BtnFocus.Invalidate();
            Header.Invalidate();
            Body.Invalidate();
        }

        Color StatusColor
        {
            get
            {
                if (Failed) return Ui.Red;
                if (Alive) return Status == "Disconnected" || Status == "Not in game" ? Ui.Amber : Ui.Green;
                if (Status == "Closed") return Ui.Faint;
                return Ui.Amber;
            }
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            int h = Header.Height, x = Ui.S(10);
            if (Index > 0)
            {
                string n = Index.ToString();
                Ui.DrawText(g, n, Ui.Small, Ui.Faint, new Rectangle(x, 0, Ui.S(18), h), TextFormatFlags.VerticalCenter);
                x += Ui.S(18);
            }
            int dot = Ui.S(7);
            using (var b = new SolidBrush(StatusColor)) g.FillEllipse(b, x, (h - dot) / 2, dot, dot);
            x += dot + Ui.S(8);
            int right = Header.Width - Ui.S(BtnClose.Visible ? 100 : BtnFocus.Visible ? 70 : 40);
            Size ns = TextRenderer.MeasureText(Caption, Ui.BodyBold);
            int nameW = Math.Min(ns.Width, Math.Max(0, right - x));
            Ui.DrawText(g, Caption, Ui.BodyBold, Ui.Text, new Rectangle(x, 0, nameW, h), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            x += nameW + Ui.S(8);
            string say = Failed ? "Failed" : Queued ? "Waiting" : WaitLeft > 0 ? "Up next" : Status;
            shownTime = PlayTime;
            if (Alive && shownTime != null && Status != "Not in game")
            {
                // in a narrow tile only the time: the green dot says it is playing
                string both = say + " \u00B7 " + shownTime;
                bool fits = TextRenderer.MeasureText(both, Ui.Small).Width <= right - x;
                say = fits ? both : Status == "Playing" ? shownTime : say;
            }
            if (right - x > Ui.S(30))
                Ui.DrawText(g, say, Ui.Small, Failed ? Ui.Red : Ui.Muted, new Rectangle(x, 0, right - x, h), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        // ---------------------------------------------------------------- while there is no game to show

        bool Closed { get { return Status == "Closed"; } }
        /// <summary>Roblox is being started right now: the ring turns.</summary>
        public bool Opening { get { return Hwnd == IntPtr.Zero && !Failed && !Closed && !Queued && WaitLeft <= 0; } }

        string BigText { get { return Failed ? "Didn't open" : Closed ? "Closed" : Queued ? QueueBig : WaitLeft > 0 ? "Starts in " + WaitLeft + "s" : "Opening"; } }
        string SubText { get { return Closed ? (PlayTime == null ? "This game was closed" : "Played for " + PlayTime) : Note != null && (Queued || WaitLeft > 0) ? Note : Queued ? QueueSub : Status; } }
        string ActionText
        {
            get
            {
                if (Account == null || Target == null || Hwnd != IntPtr.Zero) return null;
                return Failed ? "Try again" : Closed ? "Play again" : Queued || WaitLeft > 0 ? "Force launch" : null;
            }
        }

        Rectangle ring, bigRect, subRect; // ring is empty when the tile is too small for the picture
        TextFormatFlags align;

        /// <summary>
        /// Places the picture, the texts and the button: side by side, or stacked in a narrow tile. In a very
        /// small tile the picture goes first, then the button (the menu has the same things).
        /// </summary>
        void Arrange()
        {
            int w = Body.Width, h = Body.Height, pad = Ui.S(12), gap = Ui.S(22);
            const TextFormatFlags measure = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
            string action = ActionText;
            int bw = action == null ? 0 : TextRenderer.MeasureText(action, BtnAction.Font).Width + Ui.S(28), bh = Ui.S(32);
            int bigH = Ui.S(26), minText = Ui.S(150);

            int d = h >= Ui.S(230) ? Ui.S(104) : Ui.S(78);
            bool side = w >= d + gap + minText + pad * 2 && h >= d + pad;
            int textW = Math.Max(1, Math.Min(Ui.S(260), side ? w - d - gap - pad * 2 : w - pad * 2));
            int subH = Math.Min(Ui.S(52), TextRenderer.MeasureText(SubText, Ui.Small, new Size(textW, 0), measure).Height);
            int text = bigH + subH + (action == null ? 0 : Ui.S(10) + bh);
            bool stacked = !side && h >= d + Ui.S(12) + text + pad;
            if (!side && !stacked) d = 0;
            bool button = action != null;
            if (button && d == 0 && h < text + Ui.S(4)) { button = false; text = bigH + subH; }

            if (side)
            {
                int used = Math.Max(bw, Math.Max(TextRenderer.MeasureText(BigText, Ui.Title).Width, TextRenderer.MeasureText(SubText, Ui.Small, new Size(textW, 0), measure).Width));
                used = Math.Min(textW, Math.Max(minText, used));
                int x = (w - d - gap - used) / 2, y = (h - text) / 2;
                ring = new Rectangle(x, (h - d) / 2, d, d);
                bigRect = new Rectangle(ring.Right + gap, y, textW, bigH);
                align = TextFormatFlags.Left;
            }
            else
            {
                int y = Math.Max(0, (h - text - (d == 0 ? 0 : d + Ui.S(12))) / 2);
                ring = d == 0 ? Rectangle.Empty : new Rectangle((w - d) / 2, y, d, d);
                bigRect = new Rectangle((w - textW) / 2, d == 0 ? y : ring.Bottom + Ui.S(12), textW, bigH);
                align = TextFormatFlags.HorizontalCenter;
            }
            subRect = new Rectangle(bigRect.X, bigRect.Bottom, textW, subH + Ui.S(2));
            if (button)
            {
                BtnAction.Text = action;
                BtnAction.SetBounds(side ? bigRect.X + Ui.S(3) : (w - bw) / 2, subRect.Bottom + Ui.S(8), bw, bh);
            }
            BtnAction.Visible = button;
        }

        static readonly Stopwatch clock = Stopwatch.StartNew();
        int seenLeft;
        long seenAt, drawnAt;

        /// <summary>The ring is turning (opening) or filling up (counting down).</summary>
        public bool Moving { get { return Visible && !ring.IsEmpty && (Opening || CountingDown); } }
        bool CountingDown { get { return Hwnd == IntPtr.Zero && !Failed && !Closed && !Queued && WaitLeft > 0; } }

        /// <summary>Repaints just the ring, right now.</summary>
        public void Spin()
        {
            if (!Moving) return;
            // filling up takes a minute: 30 frames a second is plenty for that
            if (!Opening && clock.ElapsedMilliseconds - drawnAt < 30) return;
            drawnAt = clock.ElapsedMilliseconds;
            Body.Invalidate(Rectangle.Inflate(ring, Ui.S(12), Ui.S(12))); // with the glow and the sparks
            Body.Update();
        }

        /// <summary>Where the comet's head is, in degrees: always moving on, a bit faster and slower each lap.</summary>
        static double HeadAt(double ms) { return ms * 0.3 + 28 * Math.Sin(ms / 1200 * 2 * Math.PI) - 90; }

        static PointF OnCircle(RectangleF c, double degrees, float further)
        {
            double a = degrees * Math.PI / 180, r = c.Width / 2 + further;
            return new PointF((float)(c.X + c.Width / 2 + Math.Cos(a) * r), (float)(c.Y + c.Height / 2 + Math.Sin(a) * r));
        }

        static void Dot(Graphics g, PointF at, float size, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, at.X - size / 2, at.Y - size / 2, size, size);
        }

        /// <summary>A bright head with a soft glow, a tail that thins out and fades, and a few sparks.</summary>
        static void PaintComet(Graphics g, RectangleF line, float t, double ms)
        {
            const int Steps = 44;
            const float Tail = 235;
            double head = HeadAt(ms);
            Color tip = Brand.Mix(Ui.AccentHi, Color.White, 0.75f);
            // from the end of the tail to the head, each piece covering the start of the next
            for (int i = 0; i < Steps; i++)
            {
                float f = (i + 1) / (float)Steps;
                Color c = f < 0.8f ? Brand.Mix(Ui.Line, Ui.AccentHi, (f / 0.8f) * (f / 0.8f)) : Brand.Mix(Ui.AccentHi, tip, (f - 0.8f) / 0.2f);
                using (var p = new Pen(c, t * (0.3f + 0.7f * f)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    g.DrawArc(p, line, (float)((head - Tail * (1 - i / (double)Steps)) % 360), Tail / Steps + 0.5f);
            }
            // sparks leave the head and drift outwards
            for (int k = 0; k < 6; k++)
            {
                double age = (ms / 900 + k / 6.0) % 1;
                Color c = Color.FromArgb((int)(230 * (1 - age) * (1 - age)), tip);
                Dot(g, OnCircle(line, HeadAt(ms - age * 900), t * 0.4f + (float)age * Ui.Sf(k % 2 == 0 ? 7 : 4)), Ui.Sf(2.6f) * (1 - (float)age * 0.6f), c);
            }
            var at = OnCircle(line, head, 0);
            if (!Theme.Matte) Brand.DrawGlow(g, at, Ui.Sf(11), Color.FromArgb(150, Ui.AccentHi));
            Dot(g, at, t * 1.25f, Color.White);
        }

        // the round picture, drawn once and reused for every frame
        Bitmap disc;
        string discKey;

        Bitmap Disc(int size)
        {
            Image img = Account == null ? null : Avatars.Get(Account.UserId);
            bool dim = Failed || Closed || Queued;
            string key = size + "|" + (img == null ? "-" + Caption : img.GetHashCode().ToString()) + "|" + dim + "|" + Ui.Raised.ToArgb() + "|" + Ui.Deep.ToArgb() + "|" + Ui.Muted.ToArgb();
            if (disc != null && discKey == key) return disc;
            if (disc != null) disc.Dispose();
            disc = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            discKey = key;
            var pic = new Rectangle(0, 0, size - 1, size - 1);
            using (var g = Graphics.FromImage(disc))
            using (var circle = new System.Drawing.Drawing2D.GraphicsPath())
            using (var back = new SolidBrush(Ui.Raised))
            {
                g.Clear(Ui.Deep); // the tile's own color, so text on it stays sharp
                Ui.Smooth(g);
                circle.AddEllipse(pic);
                g.FillPath(back, circle);
                if (img != null)
                {
                    using (var b = new TextureBrush(img, System.Drawing.Drawing2D.WrapMode.Clamp))
                    {
                        b.ScaleTransform(size / (float)img.Width, size / (float)img.Height);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.FillPath(b, circle);
                    }
                    if (dim) using (var d = new SolidBrush(Color.FromArgb(110, Ui.Deep))) g.FillPath(d, circle);
                }
                else Ui.DrawText(g, string.IsNullOrEmpty(Caption) ? "?" : Caption.Substring(0, 1).ToUpperInvariant(), Ui.Title, Ui.Muted, pic, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            return disc;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) edge.Dispose();
            if (disposing && disc != null) { disc.Dispose(); disc = null; }
            base.Dispose(disposing);
        }

        void PaintBody(object sender, PaintEventArgs e)
        {
            if (Hwnd != IntPtr.Zero && Attached) return;
            var g = e.Graphics;
            Ui.Smooth(g);
            if (!ring.IsEmpty) PaintRing(g);
            Ui.DrawText(g, BigText, Ui.Title, Ui.Text, bigRect, align | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, SubText, Ui.Small, Failed ? Ui.Red : Ui.Muted, subRect, align | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        /// <summary>The account's picture inside a ring that fills up while it waits.</summary>
        void PaintRing(Graphics g)
        {
            float t = Ui.Sf(5);
            var line = RectangleF.Inflate(ring, -t / 2, -t / 2);
            int inset = Ui.S(11);
            g.DrawImageUnscaled(Disc(ring.Width - inset * 2), ring.X + inset, ring.Y + inset);
            using (var p = new Pen(Failed ? Ui.Red : Ui.Line, t)) g.DrawEllipse(p, line);
            using (var p = new Pen(Ui.AccentHi, t) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            {
                double ms = clock.Elapsed.TotalMilliseconds;
                if (Opening)
                {
                    PaintComet(g, line, t, ms);
                }
                else if (CountingDown && WaitTotal > 0)
                {
                    // the countdown changes once a second; glide between those
                    double left = Math.Max(0, WaitLeft - Math.Min(1, (ms - seenAt) / 1000));
                    float done = 360f * (float)Math.Min(1, (WaitTotal - left) / WaitTotal);
                    if (done > 0.5f) g.DrawArc(p, line, -90, done);
                    var at = OnCircle(line, done - 90, 0);
                    if (!Theme.Matte) Brand.DrawGlow(g, at, Ui.Sf(8), Color.FromArgb(90, Ui.AccentHi));
                    Dot(g, at, t * 1.1f, Brand.Mix(Ui.AccentHi, Color.White, 0.75f));
                }
            }
        }

        public bool Alive
        {
            get { return Hwnd != IntPtr.Zero && Native.IsWindow(Hwnd); }
        }
    }

    /// <summary>
    /// Lays the tiles out in a grid and keeps every Roblox window glued to its tile.
    ///
    /// Overlay mode (default): the Roblox window stays a real top-level window, made borderless and
    /// "owned" by our form so it always sits on top of it, and is positioned exactly over its tile.
    /// Clicking it makes it the real foreground window, so mouse, keyboard and mouse-lock all work.
    ///
    /// Embedded mode: the Roblox window is re-parented (SetParent) into the tile as a child window.
    /// Truly inside the app, but some games handle keyboard focus worse this way.
    /// </summary>
    internal class GridHost : Panel
    {
        public readonly List<Tile> Tiles = new List<Tile>();
        public Tile FocusedTile;
        public string LayoutMode = "Auto";
        public bool Embedded;

        bool immersive, frozen;
        readonly Padding normalPadding = new Padding(Ui.S(12), Ui.S(4), Ui.S(12), Ui.S(12));

        /// <summary>
        /// Switches between the normal grid and fullscreen (no margins, no headers, hairline gaps). `change`
        /// moves the form in several steps (border, size, hidden panels); the games aren't dragged along for
        /// each one, they move once, straight to their final place.
        /// </summary>
        public void ChangeFrame(bool fullscreen, Action change)
        {
            frozen = true;
            var window = FindForm();
            if (window != null) Ghost.Clear(window.Handle);
            try
            {
                immersive = fullscreen;
                Padding = fullscreen ? Padding.Empty : normalPadding;
                change();
            }
            finally { frozen = false; }
            Relayout();
        }
        public event Action<Tile> TileMenuRequested;
        public event Action TilesChanged;
        public event Action<Tile> RetryRequested, ForceRequested, CloseRequested;

        Control home;
        /// <summary>Fills the grid while nothing is running.</summary>
        public void SetHome(Control c) { home = c; Controls.Add(c); Relayout(); }

        readonly Timer timer = new Timer();

        FrameTimer rings; // runs only while one is moving

        protected override void Dispose(bool disposing)
        {
            if (disposing) rings.Dispose();
            base.Dispose(disposing);
        }

        public GridHost()
        {
            BackColor = Ui.Bg;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Padding = normalPadding;

            rings = new FrameTimer(this);
            rings.Tick += delegate { foreach (var t in Tiles.ToArray()) t.Spin(); };

            timer.Interval = 250;
            timer.Tick += delegate
            {
                Sync();
                var form = FindForm();
                bool spin = form != null && form.WindowState != FormWindowState.Minimized && Tiles.Any(t => t.Moving);
                if (spin) rings.Start(); else rings.Stop();
            };
            timer.Start();

            Theme.Changed += delegate
            {
                if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
                Invalidate(true);
            };
        }

        // the space backdrop is drawn once per size and reused
        Bitmap backdrop;

        protected override void OnPaintBackground(PaintEventArgs e) { PaintBackdrop(e.Graphics); }

        public void PaintBackdrop(Graphics target)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            if (backdrop == null || backdrop.Size != r.Size)
            {
                if (backdrop != null) backdrop.Dispose();
                backdrop = new Bitmap(r.Width, r.Height);
                float big = Math.Max(r.Width, r.Height);
                Brand.FillBackdrop(backdrop, Ui.Bg,
                    new Brand.Light(r.Width * 0.08f, r.Height * 0.05f, big * 0.45f, Color.FromArgb(34, Ui.Accent)),
                    new Brand.Light(r.Width * 0.95f, r.Height, big * 0.40f, Color.FromArgb(22, Ui.AccentHi)));
                using (var g = Graphics.FromImage(backdrop)) Brand.DrawStars(g, r, 1337, 1f, Ui.Sf(1));
            }
            target.DrawImageUnscaled(backdrop, 0, 0);
        }

        /// <summary>The see-through backdrop over a part of the home screen that is only partly there yet.</summary>
        public void PaintVeil(Graphics g, Rectangle r, float solid)
        {
            r.Intersect(ClientRectangle);
            if (backdrop == null || r.Width <= 0 || r.Height <= 0) return;
            using (var a = new System.Drawing.Imaging.ImageAttributes())
            {
                a.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = solid });
                var was = g.PixelOffsetMode;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(backdrop, r, r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel, a);
                g.PixelOffsetMode = was;
            }
        }

        /// <summary>Tiles are about to come, go or change places: what is there now fades into it. (The games themselves are windows above this.)</summary>
        public void Soften()
        {
            if (!frozen && !(Embedded && Tiles.Any(t => t.Alive))) Ghost.Blend(this, 200);
        }

        public Tile AddTile(string caption, Account acc, JoinTarget target)
        {
            Soften();
            var t = new Tile(caption) { Account = acc, Target = target };
            t.BtnFocus.Click += delegate { ToggleFocus(t); };
            t.BtnMenu.Click += delegate { if (TileMenuRequested != null) TileMenuRequested(t); };
            t.BtnClose.Click += delegate { if (CloseRequested != null) CloseRequested(t); };
            t.BtnAction.Click += delegate
            {
                var ask = t.Failed || t.Status == "Closed" ? RetryRequested : ForceRequested;
                if (ask != null) ask(t);
            };
            t.Header.DoubleClick += delegate { ToggleFocus(t); };
            t.Header.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && e.Clicks == 1) Activate(t); };
            t.Body.MouseDown += delegate { Activate(t); };
            Tiles.Add(t);
            Controls.Add(t);
            Relayout();
            return t;
        }

        public void RemoveTile(Tile t)
        {
            Soften();
            Detach(t, false);
            if (FocusedTile == t) FocusedTile = null;
            Tiles.Remove(t);
            Controls.Remove(t);
            t.Dispose();
            Relayout();
        }

        public void ToggleFocus(Tile t)
        {
            Soften();
            FocusedTile = (FocusedTile == t) ? null : t;
            Relayout();
            if (FocusedTile != null) Activate(t);
        }

        public void Unfocus()
        {
            if (FocusedTile == null) return;
            Soften();
            FocusedTile = null;
            Relayout();
        }

        public void Activate(Tile t)
        {
            if (t == null || !t.Alive) return;
            if (t.AttachedEmbedded)
            {
                Native.ForceForeground(FindForm().Handle);
                Native.SetFocus(t.Hwnd);
            }
            else Native.ForceForeground(t.Hwnd);
            SetActive(t);
        }

        void SetActive(Tile t)
        {
            foreach (var x in Tiles)
            {
                bool a = x == t;
                if (x.Active != a) { x.Active = a; x.RefreshHeader(); }
            }
        }

        // ---------------------------------------------------------------- layout

        /// <summary>
        /// Auto layout: try every column count and keep the one where each game gets the biggest
        /// 16:9 picture inside its tile. So a wide window puts games side by side and a tall one stacks them.
        /// </summary>
        Size AutoShape(int n, Rectangle area, int gap)
        {
            if (n <= 1) return new Size(1, 1);
            int header = immersive ? 2 : Ui.S(32) + 2;
            Size best = new Size(n, 1);
            double bestArea = -1;
            for (int cols = 1; cols <= n; cols++)
            {
                int rows = (int)Math.Ceiling(n / (double)cols);
                if ((cols - 1) * rows >= n) continue; // a whole empty column: never better
                double w = (area.Width - gap * (cols - 1)) / (double)cols;
                double h = (area.Height - gap * (rows - 1)) / (double)rows - header;
                if (w <= 0 || h <= 0) continue;
                double pw = Math.Min(w, h * 16 / 9.0);
                double a = pw * pw * 9 / 16.0;
                // prefer fewer empty cells when the picture size is practically the same
                a -= (cols * rows - n) * 0.5;
                if (a > bestArea) { bestArea = a; best = new Size(cols, rows); }
            }
            return best;
        }

        static Size GridShape(int n, string mode)
        {
            switch (mode)
            {
                case "1 x 1": return new Size(1, 1);
                case "2 x 1": return new Size(2, 1);
                case "2 x 2": return new Size(2, 2);
                case "3 x 2": return new Size(3, 2);
                case "3 x 3": return new Size(3, 3);
                case "4 x 3": return new Size(4, 3);
                case "4 x 4": return new Size(4, 4);
            }
            if (n <= 1) return new Size(1, 1);
            int cols = (int)Math.Ceiling(Math.Sqrt(n));
            int rows = (int)Math.Ceiling(n / (double)cols);
            return new Size(cols, rows);
        }

        public void Relayout()
        {
            if (frozen) return;
            if (FocusedTile != null && !Tiles.Contains(FocusedTile)) FocusedTile = null;
            bool single = immersive && (FocusedTile != null || Tiles.Count == 1);
            for (int i = 0; i < Tiles.Count; i++)
            {
                Tiles[i].Index = i + 1;
                Tiles[i].Expanded = Tiles[i] == FocusedTile;
                Tiles[i].Immersive = immersive;
                Tiles[i].Padding = new Padding(single ? 0 : 1); // one game alone: not even a border
                Tiles[i].RefreshHeader();
            }
            Invalidate();
            if (home != null)
            {
                home.Bounds = ClientRectangle;
                home.Visible = Tiles.Count == 0;
            }
            Rectangle area = new Rectangle(Padding.Left, Padding.Top,
                ClientSize.Width - Padding.Horizontal, ClientSize.Height - Padding.Vertical);
            if (area.Width < 50 || area.Height < 50) return;

            SuspendLayout();
            if (FocusedTile != null && Tiles.Contains(FocusedTile))
            {
                foreach (var t in Tiles) t.Visible = t == FocusedTile;
                FocusedTile.Bounds = area;
            }
            else
            {
                FocusedTile = null;
                int gap = immersive ? Ui.S(2) : Ui.S(10);
                Size g = LayoutMode == "Auto" ? AutoShape(Tiles.Count, area, gap) : GridShape(Tiles.Count, LayoutMode);
                int perPage = g.Width * g.Height;
                for (int i = 0; i < Tiles.Count; i++)
                {
                    var t = Tiles[i];
                    if (i >= perPage) { t.Visible = false; continue; } // more clients than cells: use Focus / hotkeys
                    int c = i % g.Width, r = i / g.Width;
                    // edges are rounded per cell so the grid fills the area exactly, with no leftover pixels
                    int x0 = area.X + (int)Math.Round(c * (area.Width + gap) / (double)g.Width);
                    int x1 = area.X + (int)Math.Round((c + 1) * (area.Width + gap) / (double)g.Width) - gap;
                    int y0 = area.Y + (int)Math.Round(r * (area.Height + gap) / (double)g.Height);
                    int y1 = area.Y + (int)Math.Round((r + 1) * (area.Height + gap) / (double)g.Height) - gap;
                    t.Bounds = Rectangle.FromLTRB(x0, y0, x1, y1);
                    t.Visible = true;
                }
            }
            ResumeLayout(true);
            Sync();
            if (TilesChanged != null) TilesChanged();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Relayout();
        }

        // ---------------------------------------------------------------- window management

        const long StripStyles = Native.WS_CAPTION | Native.WS_THICKFRAME | Native.WS_SYSMENU |
                                 Native.WS_MINIMIZEBOX | Native.WS_MAXIMIZEBOX;

        /// <summary>
        /// Lines up a window that is only just opening, often before it can be seen: no frame, and exactly over its tile.
        /// Attach does the rest once the game has started.
        /// </summary>
        public void Place(Tile t, IntPtr h)
        {
            var form = FindForm();
            if (t.Attached) { if (t.Hwnd == h) Sync(); return; } // it moved itself once more
            if (t.IsDisposed || form == null || form.WindowState == FormWindowState.Minimized) return;
            if (!t.Visible || t.Body.Width <= 20 || t.Body.Height <= 20) return;

            uint flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_ASYNCWINDOWPOS;
            long st = Native.GetLong(h, Native.GWL_STYLE);
            // its frame only goes once it is showing: it could be shown between reading the style and writing it back,
            // and that would hide it again for good
            bool framed = (st & StripStyles) != 0 && (st & Native.WS_VISIBLE) != 0;
            if (framed) Native.SetLong(h, Native.GWL_STYLE, (st & ~StripStyles) | Native.WS_POPUP);
            var to = t.Body.RectangleToScreen(t.Body.ClientRectangle);
            if (framed) Native.SetWindowPos(h, IntPtr.Zero, to.X, to.Y, to.Width, to.Height, flags | Native.SWP_FRAMECHANGED);
            else Native.MoveWindowIfNeeded(h, to, to);
        }


        /// <summary>Lets the game appear over its tile's colors, once it has had time to draw at its new size.</summary>
        void FadeIn(Tile t, IntPtr h)
        {
            var hold = new System.Windows.Forms.Timer { Interval = 1150 }; // Roblox shows blank white, then half a black picture, for most of this
            hold.Tick += delegate { hold.Dispose(); FadeNow(t, h); };
            hold.Start();
        }

        void FadeNow(Tile t, IntPtr h)
        {
            if (IsDisposed) return;
            Glide fade = null;
            fade = new Glide(this, 260, delegate
            {
                bool ours = t.Attached && t.Hwnd == h && !t.IsDisposed;
                if (Native.IsWindow(h)) Native.SetSolid(h, ours ? fade.Value : 1);
                if (!ours || fade.Value >= 1) fade.Dispose();
            });
            fade.Go(1);
        }

        public void Attach(Tile t, IntPtr hwnd, int pid)
        {
            bool unseen = (Native.GetLong(hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED) != 0; // kept so by WindowCatcher
            t.Hwnd = hwnd;
            t.Pid = pid;
            t.OrigStyle = Native.GetLong(hwnd, Native.GWL_STYLE);
            t.OrigExStyle = Native.GetLong(hwnd, Native.GWL_EXSTYLE) & ~Native.WS_EX_LAYERED;
            t.OrigTitle = Native.TitleOf(hwnd);
            if ((t.OrigStyle & Native.WS_CAPTION) == 0)
            {
                // window was left stripped by an earlier session: remember a normal frame to restore later
                t.OrigStyle = (t.OrigStyle & ~Native.WS_POPUP & ~Native.WS_CHILD) | StripStyles;
                t.OrigExStyle |= Native.WS_EX_APPWINDOW;
            }
            if (t.OrigTitle.StartsWith("Roblox - ")) t.OrigTitle = "Roblox";
            Native.SetWindowText(hwnd, "Roblox - " + t.Caption);
            ApplyMode(t);
            t.Status = "Playing";
            t.StartClock();
            t.RefreshHeader();
            Sync();
            if (unseen && Embedded) Native.SetSolid(hwnd, 1); // only windows of their own can fade
            else if (unseen) FadeIn(t, hwnd);
        }

        void ApplyMode(Tile t)
        {
            IntPtr h = t.Hwnd;
            if (Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_RESTORE);
            if (Embedded)
            {
                long st = (t.OrigStyle & ~StripStyles & ~Native.WS_POPUP) | Native.WS_CHILD | Native.WS_VISIBLE | Native.WS_CLIPSIBLINGS;
                Native.SetLong(h, Native.GWL_STYLE, st);
                Native.SetParent(h, t.Body.Handle);
                t.AttachedEmbedded = true;
            }
            else
            {
                long st = (t.OrigStyle & ~StripStyles & ~Native.WS_CHILD) | Native.WS_POPUP | Native.WS_VISIBLE;
                Native.SetLong(h, Native.GWL_STYLE, st);
                Native.SetLong(h, Native.GWL_EXSTYLE, (t.OrigExStyle & ~Native.WS_EX_APPWINDOW) | (Native.GetLong(h, Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED));
                Native.SetLong(h, Native.GWLP_HWNDPARENT, FindForm().Handle.ToInt64()); // owned => stays above our form
                t.AttachedEmbedded = false;
            }
            t.Attached = true;
            Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
        }

        /// <summary>Gives the window back to the desktop with its original frame.</summary>
        public void Detach(Tile t, bool reposition)
        {
            if (!t.Attached || !t.Alive) { t.Attached = false; return; }
            IntPtr h = t.Hwnd;
            if (t.AttachedEmbedded) Native.SetParent(h, IntPtr.Zero);
            Native.SetLong(h, Native.GWLP_HWNDPARENT, 0);
            Native.SetLong(h, Native.GWL_STYLE, (t.OrigStyle & ~Native.WS_CHILD) | Native.WS_VISIBLE);
            Native.SetLong(h, Native.GWL_EXSTYLE, t.OrigExStyle);
            Native.SetWindowText(h, t.OrigTitle ?? "Roblox");
            Native.ShowWindow(h, Native.SW_SHOW);
            uint flags = Native.SWP_NOZORDER | Native.SWP_FRAMECHANGED | Native.SWP_SHOWWINDOW;
            if (reposition)
            {
                int k = (t.Index - 1 + 8) % 8;
                Native.SetWindowPos(h, IntPtr.Zero, 80 + k * 40, 80 + k * 40, 1024, 640, flags);
            }
            else Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, flags | Native.SWP_NOMOVE | Native.SWP_NOSIZE);
            t.Attached = false;
            t.AttachedEmbedded = false;
        }

        public void SetEmbedded(bool embedded)
        {
            if (Embedded == embedded) return;
            foreach (var t in Tiles) if (t.Attached) Detach(t, false);
            Embedded = embedded;
            foreach (var t in Tiles) if (t.Alive) ApplyMode(t);
            Sync();
        }

        public void ReattachAll()
        {
            foreach (var t in Tiles) if (t.Alive && !t.Attached) ApplyMode(t);
            Sync();
        }

        /// <summary>Test aid: where each tile is vs. where its window actually is (screen pixels).</summary>
        public string AlignmentReport()
        {
            var sb = new System.Text.StringBuilder();
            var shown = Tiles.Where(t => t.Visible).ToList();
            sb.AppendLine("grid " + shown.Select(t => t.Left).Distinct().Count() + " cols x " + shown.Select(t => t.Top).Distinct().Count() + " rows");
            foreach (var t in Tiles)
            {
                if (!t.Alive) continue;
                Rectangle want = t.Body.RectangleToScreen(t.Body.ClientRectangle);
                Native.RECT r;
                Native.GetWindowRect(t.Hwnd, out r);
                bool vis = Native.IsWindowVisible(t.Hwnd);
                bool tileShown = t.Visible && FindForm().WindowState != FormWindowState.Minimized;
                bool ok = tileShown
                    ? vis && r.Left == want.Left && r.Top == want.Top && r.Right == want.Right && r.Bottom == want.Bottom
                    : !vis || FindForm().WindowState == FormWindowState.Minimized;
                sb.AppendLine(string.Format("{0} {1} tile=({2},{3},{4}x{5}) win=({6},{7},{8}x{9}) visible={10}",
                    ok ? "OK  " : "BAD ", t.Index, want.X, want.Y, want.Width, want.Height,
                    r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, vis));
            }
            return sb.ToString();
        }

        /// <summary>Keeps every window glued to its tile; detects closed clients; tracks the active tile.</summary>
        public void Sync()
        {
            Form form = FindForm();
            if (frozen || form == null || !form.IsHandleCreated) return;
            bool minimized = form.WindowState == FormWindowState.Minimized;
            IntPtr fg = Native.GetForegroundWindow();
            Tile activeNow = null;

            foreach (var t in Tiles.ToArray())
            {
                if (t.Hwnd == IntPtr.Zero) continue;
                if (!Native.IsWindow(t.Hwnd))
                {
                    t.Hwnd = IntPtr.Zero;
                    t.Attached = false;
                    t.Status = "Closed";
                    t.StopClock();
                    t.RefreshHeader();
                    continue;
                }
                if (!t.Attached) continue;
                if (fg == t.Hwnd) activeNow = t;

                bool show = t.Visible && !minimized && t.Body.Width > 20 && t.Body.Height > 20;
                if (t.AttachedEmbedded)
                {
                    if (show) Native.MoveWindowIfNeeded(t.Hwnd, t.Body.ClientRectangle, t.Body.RectangleToScreen(t.Body.ClientRectangle));
                    continue;
                }

                // Roblox re-adds its frame when toggling fullscreen; strip it again.
                long st = Native.GetLong(t.Hwnd, Native.GWL_STYLE);
                if ((st & StripStyles) != 0)
                {
                    Native.SetLong(t.Hwnd, Native.GWL_STYLE, (st & ~StripStyles) | Native.WS_POPUP);
                    Native.SetWindowPos(t.Hwnd, IntPtr.Zero, 0, 0, 0, 0,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_FRAMECHANGED);
                }

                bool visibleNow = Native.IsWindowVisible(t.Hwnd);
                if (!show)
                {
                    if (visibleNow && !minimized) Native.ShowWindow(t.Hwnd, Native.SW_HIDE);
                    continue;
                }
                if (!visibleNow) Native.ShowWindow(t.Hwnd, 4 /* SW_SHOWNOACTIVATE */);
                Rectangle screen = t.Body.RectangleToScreen(t.Body.ClientRectangle);
                Native.MoveWindowIfNeeded(t.Hwnd, screen, screen);
            }

            if (activeNow != null) SetActive(activeNow);
            else if (fg == form.Handle) { /* keep last active highlighted */ }
        }
    }
}
