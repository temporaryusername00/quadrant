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
        public readonly Panel Body = new Panel();
        public readonly FlatButton BtnFocus = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GExpand };
        public readonly FlatButton BtnMenu = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GMore };
        public readonly FlatButton BtnRetry = new FlatButton("Try again", ButtonKind.Secondary) { Glyph = Ui.GRefresh };
        static readonly ToolTip tips = new ToolTip();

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

            foreach (var b in new[] { BtnMenu, BtnFocus })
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

            Body.Dock = DockStyle.Fill;
            Body.BackColor = Ui.Deep;
            Body.Paint += PaintBody;
            Body.Resize += delegate { Body.Invalidate(); PlaceRetry(); };
            BtnRetry.Size = new Size(Ui.S(120), Ui.S(32));
            BtnRetry.Visible = false;
            Body.Controls.Add(BtnRetry);

            Controls.Add(Body);
            Controls.Add(Header);
            RefreshHeader();
        }

        void PlaceRetry()
        {
            BtnRetry.Location = new Point((Body.Width - BtnRetry.Width) / 2, Body.Height / 2 + Ui.S(50));
        }

        public void RefreshHeader()
        {
            // in fullscreen only tiles without a running game keep a header (for its status and menu)
            Header.Visible = !Immersive || !Alive;
            BtnRetry.Visible = Failed && Account != null && Target != null;
            PlaceRetry();
            BackColor = Active ? Ui.Accent : Ui.Line;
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
                if (Alive) return Ui.Green;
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
            int right = Header.Width - Ui.S(70);
            Size ns = TextRenderer.MeasureText(Caption, Ui.BodyBold);
            int nameW = Math.Min(ns.Width, Math.Max(0, right - x));
            Ui.DrawText(g, Caption, Ui.BodyBold, Ui.Text, new Rectangle(x, 0, nameW, h), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            x += nameW + Ui.S(8);
            if (right - x > Ui.S(30))
                Ui.DrawText(g, Failed ? "Couldn't start" : Status, Ui.Small, Failed ? Ui.Red : Ui.Muted, new Rectangle(x, 0, right - x, h), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        void PaintBody(object sender, PaintEventArgs e)
        {
            if (Hwnd != IntPtr.Zero && Attached) return;
            var r = Body.ClientRectangle;
            int mid = r.Height / 2;
            int ps = Math.Min(Ui.S(64), r.Height / 3);
            if (ps > Ui.S(24))
            {
                Ui.Smooth(e.Graphics);
                Brand.DrawPlanet(e.Graphics, new RectangleF((r.Width - ps) / 2f, mid - Ui.S(30) - ps, ps, ps), !Failed, false, Failed ? 70 : 200);
            }
            Ui.DrawText(e.Graphics, Caption, Ui.BodyBold, Ui.Text, new Rectangle(r.X, mid - Ui.S(22), r.Width, Ui.S(22)), TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(e.Graphics, Status, Ui.Small, Failed ? Ui.Red : Ui.Muted, new Rectangle(r.X + Ui.S(16), mid + Ui.S(2), r.Width - Ui.S(32), Ui.S(60)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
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
        public event Action<Tile> RetryRequested;

        readonly Timer timer = new Timer();

        public GridHost()
        {
            BackColor = Ui.Bg;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Padding = normalPadding;

            timer.Interval = 250;
            timer.Tick += delegate { Sync(); };
            timer.Start();
            Theme.Changed += delegate
            {
                if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
                Invalidate(true);
            };
        }

        // the space backdrop is drawn once per size and reused
        Bitmap backdrop;

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            if (backdrop == null || backdrop.Size != r.Size)
            {
                if (backdrop != null) backdrop.Dispose();
                backdrop = new Bitmap(r.Width, r.Height);
                using (var g = Graphics.FromImage(backdrop))
                {
                    g.Clear(Ui.Bg);
                    Brand.DrawGlow(g, new PointF(r.Width * 0.08f, r.Height * 0.05f), Math.Max(r.Width, r.Height) * 0.45f, Color.FromArgb(34, Ui.Accent));
                    Brand.DrawGlow(g, new PointF(r.Width * 0.95f, r.Height * 1.0f), Math.Max(r.Width, r.Height) * 0.40f, Color.FromArgb(22, Ui.AccentHi));
                    Brand.DrawStars(g, r, 1337, 1f, Ui.Sf(1));
                }
            }
            e.Graphics.DrawImageUnscaled(backdrop, 0, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Tiles.Count > 0) return;
            var g = e.Graphics;
            Ui.Smooth(g);
            var r = ClientRectangle;
            int ps = Math.Max(Ui.S(80), Math.Min(Ui.S(150), r.Height / 4));
            int top = r.Height / 2 - (ps + Ui.S(96)) / 2;
            Brand.DrawPlanet(g, new RectangleF((r.Width - ps) / 2f, top, ps, ps), true);
            int ty = top + ps + Ui.S(18);
            Ui.DrawText(g, "Nothing running", Ui.Title, Ui.Text, new Rectangle(0, ty, r.Width, Ui.S(28)), TextFormatFlags.HorizontalCenter);
            Ui.DrawText(g, "Tick some accounts, paste a game link above, and hit Launch.\nEach game shows up here. Click one to play it.",
                Ui.Body, Ui.Muted, new Rectangle(0, ty + Ui.S(34), r.Width, Ui.S(48)), TextFormatFlags.HorizontalCenter);
        }

        public Tile AddTile(string caption, Account acc, JoinTarget target)
        {
            var t = new Tile(caption) { Account = acc, Target = target };
            t.BtnFocus.Click += delegate { ToggleFocus(t); };
            t.BtnMenu.Click += delegate { if (TileMenuRequested != null) TileMenuRequested(t); };
            t.BtnRetry.Click += delegate { if (RetryRequested != null) RetryRequested(t); };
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
            Detach(t, false);
            if (FocusedTile == t) FocusedTile = null;
            Tiles.Remove(t);
            Controls.Remove(t);
            t.Dispose();
            Relayout();
        }

        public void ToggleFocus(Tile t)
        {
            FocusedTile = (FocusedTile == t) ? null : t;
            Relayout();
            if (FocusedTile != null) Activate(t);
        }

        public void Unfocus()
        {
            if (FocusedTile == null) return;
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

        public void Attach(Tile t, IntPtr hwnd, int pid)
        {
            t.Hwnd = hwnd;
            t.Pid = pid;
            t.OrigStyle = Native.GetLong(hwnd, Native.GWL_STYLE);
            t.OrigExStyle = Native.GetLong(hwnd, Native.GWL_EXSTYLE);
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
            t.RefreshHeader();
            Sync();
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
                Native.SetLong(h, Native.GWL_EXSTYLE, t.OrigExStyle & ~Native.WS_EX_APPWINDOW);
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
