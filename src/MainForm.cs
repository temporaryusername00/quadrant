using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    internal partial class MainForm : BaseForm
    {
        List<Account> accounts;
        readonly Settings settings;
        readonly GridHost grid = new GridHost();
        readonly AccountList list = new AccountList();

        readonly FlatButton launchBtn = new FlatButton("Launch", ButtonKind.Primary) { Glyph = Ui.GPlay };
        readonly FlatButton layoutBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GGrid };
        readonly FlatButton settingsBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GSettings };
        readonly FlatButton fullBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GScreen };
        readonly FlatButton themeBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GTheme };
        readonly Label countLabel = new Label();
        Panel railFoot;
        readonly Panel statusBar = new Panel();
        readonly ToolTip tips = new DarkTip();
        Glide statusIn; // a new message fades in
        string statusText = "";
        bool statusError;

        // launch queue (one client at a time so each new window maps to the right account)
        readonly List<Tile> queue = new List<Tile>();
        readonly object qLock = new object();
        Tile current;                       // the tile being launched right now (guarded by qLock, like the next two)
        bool countingDown;                  // ...and it is still waiting for its turn, nothing has been started
        CancellationTokenSource attemptCts; // stops the current countdown or attempt
        readonly AutoResetEvent qSignal = new AutoResetEvent(false);
        readonly CancellationTokenSource cts = new CancellationTokenSource();

        const int HK_GRID = 100, HK_NEXT = 101, HK_PREV = 102, HK_FULL = 103, HK_TILE = 110;

        static readonly string[] Layouts = { "Auto", "1 x 1", "2 x 1", "2 x 2", "3 x 2", "3 x 3", "4 x 3", "4 x 4" };
        static readonly int[] Delays = { 0, 90, 120 }; // 0 = as soon as Roblox allows it

        public MainForm()
        {
            accounts = AccountStore.LoadAccounts();
            settings = AccountStore.LoadSettings();

            Text = Brand.Name;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(Ui.S(1440), wa.Width - 40), Math.Min(Ui.S(880), wa.Height - 40));
            MinimumSize = new Size(Ui.S(960), Ui.S(600));
            RestorePlacement();
            KeyPreview = true;
            Icon = Ui.AppIcon();

            grid.Dock = DockStyle.Fill;
            grid.LayoutMode = Layouts.Contains(settings.Layout) ? settings.Layout : "Auto";
            grid.Embedded = settings.Embedded;
            grid.TileMenuRequested += ShowTileMenu;
            grid.RetryRequested += t => Enqueue(t);
            grid.ForceRequested += t => ForceLaunch(t);
            grid.CloseRequested += AskToClose;
            grid.TilesChanged += delegate
            {
                list.Invalidate();
                if (fullBar == null) return;
                if (grid.Tiles.Count == 0) UI(() => { if (grid.Tiles.Count == 0) SetFullscreen(false); }); // last game closed
                else fullBar.Rebuild();
            };

            var main = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            main.Controls.Add(grid);
            var top = BuildTopBar();
            main.Controls.Add(BuildStatusBar());
            main.Controls.Add(top);

            var railLine = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Ui.Line };
            var rail = BuildRail();
            Controls.Add(main);
            Controls.Add(railLine);
            Controls.Add(rail);
            chrome = new Control[] { statusBar, top, railLine, rail };

            new Thread(WorkerLoop) { IsBackground = true, Name = "launcher" }.Start();
            SetUpRejoin();

            Move += delegate { grid.Sync(); };
            ResizeEnd += delegate { grid.Relayout(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            FormClosed += delegate { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged; };
            Avatars.Loaded += delegate { UI(() => { list.Invalidate(); groupBar.Invalidate(true); grid.Invalidate(true); }); };
            GameArt.Loaded += delegate { UI(RefreshGames); };

            list.SetItems(accounts);
            if (settings.Selected != null) foreach (long id in settings.Selected) list.Checked.Add(id);
            list.SetItems(accounts);
            RebuildGroups();
            UpdateCounts();
            Avatars.Request(accounts.Select(a => a.UserId));
        }

        // ================================================================== layout

        Control BuildRail()
        {
            var rail = new Panel { Dock = DockStyle.Left, Width = Ui.S(290), BackColor = Ui.Bg };

            // as high as the top bar next to it, with everything on the same middle line
            var head = new Panel { Dock = DockStyle.Top, Height = Ui.S(TopBarHeight), BackColor = Ui.Bg };
            var title = new Label { Text = "Accounts", Font = Ui.Title, ForeColor = Ui.Text, AutoSize = true, BackColor = Ui.Bg };
            var add = new FlatButton("Add", ButtonKind.Secondary) { Glyph = Ui.GAdd, Size = new Size(Ui.S(74), Ui.S(32)) };
            head.Resize += delegate
            {
                title.Location = new Point(Ui.S(14), (head.Height - title.PreferredHeight) / 2);
                add.Location = new Point(head.Width - add.Width - Ui.S(14), (head.Height - add.Height) / 2);
            };
            add.Click += delegate { AddAccount(); };
            addBtn = add;
            tips.SetToolTip(add, "Sign in with another Roblox account");
            head.Controls.AddRange(new Control[] { title, add });

            var foot = new Panel { Height = Ui.S(48), BackColor = Ui.Bg };
            var all = new FlatButton("Select all", ButtonKind.Ghost) { Bounds = new Rectangle(Ui.S(10), Ui.S(8), Ui.S(84), Ui.S(30)) };
            all.Click += delegate { list.SetAllChecked(true); };
            var none = new FlatButton("Clear", ButtonKind.Ghost) { Bounds = new Rectangle(Ui.S(96), Ui.S(8), Ui.S(60), Ui.S(30)) };
            none.Click += delegate { list.SetAllChecked(false); };
            countLabel.SetBounds(Ui.S(160), Ui.S(8), Ui.S(116), Ui.S(30));
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            countLabel.ForeColor = Ui.Muted;
            countLabel.Font = Ui.Small;
            foot.Controls.AddRange(new Control[] { all, none, countLabel });
            railFoot = foot;

            list.CheckedChanged += UpdateCounts;
            list.Activated += a =>
            {
                if (expired.Contains(a.UserId) && !grid.Tiles.Any(t => t.Account == a)) SignIn(a);
                else LaunchAccounts(new List<Account> { a });
            };
            list.MenuRequested += ShowAccountMenu;
            list.AddRequested += AddAccount;
            list.Reordered += delegate { AccountStore.SaveAccounts(accounts); };
            list.StatusOf = AccountStatus;
            list.StatusColorOf = AccountStatusColor;
            list.Glow = settings.PlayingGlow;

            groupBar.New.Click += delegate { NewGroup(); };
            tips.SetToolTip(groupBar.New, "Save the ticked accounts as a group");

            railBody = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            railBody.Controls.AddRange(new Control[] { list, foot, groupBar });
            railBody.Resize += delegate { LayoutRail(); };
            rail.Controls.Add(railBody);
            rail.Controls.Add(head);
            return rail;
        }

        Panel railBody;

        /// <summary>The accounts, then the groups right below them. Both scroll when there are many.</summary>
        void LayoutRail()
        {
            if (railBody == null) return;
            int w = railBody.Width, h = railBody.Height, foot = accounts.Count > 0 ? railFoot.Height : 0;
            bool groups = accounts.Count > 1 || settings.Groups.Count > 0; // nothing to group with a single account
            int people = list.AutoScrollMinSize.Height, room = h - foot, below = groups ? Math.Min(groupBar.Wanted, room / 2) : 0;
            if (groups || accounts.Count == 1) people = Math.Min(people, room - below);
            if (accounts.Count == 0) people = room - below;
            list.SetBounds(0, 0, w, people);
            railFoot.SetBounds(0, people, w, railFoot.Height);
            groupBar.Visible = groups;
            groupBar.SetBounds(0, people + foot, w, below);
        }

        const int TopBarHeight = 72;

        Control BuildTopBar()
        {
            var bar = new Panel { Dock = DockStyle.Top, Height = Ui.S(TopBarHeight), BackColor = Ui.Bg };
            SetUpSetups();
            SetUpGames();
            gameBtn.Reserve = Ui.S(120);
            gameBtn.Controls.Add(launchBtn);
            launchBtn.Font = Ui.BodyBold;
            launchBtn.Radius = 6;
            launchBtn.Calm = true;
            launchBtn.Click += delegate { LaunchAccounts(list.CheckedAccounts()); };

            layoutBtn.AccessibleName = "Grid layout";
            settingsBtn.AccessibleName = "Settings";
            themeBtn.AccessibleName = "Theme";
            fullBtn.AccessibleName = "Fullscreen";
            tips.SetToolTip(layoutBtn, "Grid layout");
            tips.SetToolTip(settingsBtn, "Settings");
            tips.SetToolTip(themeBtn, "Theme");
            tips.SetToolTip(fullBtn, "Fullscreen (Ctrl+Alt+F)");
            fullBtn.Click += delegate { SetFullscreen(true); };
            layoutBtn.Click += delegate { ShowLayoutMenu(); };
            settingsBtn.Click += delegate { ShowSettings(); };
            themeBtn.Click += delegate { ShowThemeMenu(); };
            foreach (var b in new[] { setupsBtn, themeBtn, layoutBtn, fullBtn, settingsBtn }) b.Size = new Size(Ui.S(36), Ui.S(36));
            bar.Controls.AddRange(new Control[] { gameBtn, setupsBtn, themeBtn, layoutBtn, fullBtn, settingsBtn });
            bar.Resize += delegate
            {
                int pad = Ui.S(12), y = (bar.Height - Ui.S(36)) / 2, h = Ui.S(52), right = bar.Width - pad;
                settingsBtn.Location = new Point(right - settingsBtn.Width, y);
                fullBtn.Location = new Point(settingsBtn.Left - Ui.S(4) - fullBtn.Width, y);
                layoutBtn.Location = new Point(fullBtn.Left - Ui.S(4) - layoutBtn.Width, y);
                themeBtn.Location = new Point(layoutBtn.Left - Ui.S(4) - themeBtn.Width, y);
                setupsBtn.Location = new Point(themeBtn.Left - Ui.S(4) - setupsBtn.Width, y);
                // Launch sits inside the game it starts; in a narrow window the game's name gets shorter
                int room = setupsBtn.Left - Ui.S(14) - pad;
                gameBtn.SetBounds(pad, (bar.Height - h) / 2, Math.Max(0, Math.Min(Ui.S(560), room)), h);
                launchBtn.SetBounds(gameBtn.Width - gameBtn.Reserve, (h - Ui.S(36)) / 2, gameBtn.Reserve - Ui.S(8), Ui.S(36));
            };
            return bar;
        }

        Control BuildStatusBar()
        {
            statusBar.Dock = DockStyle.Bottom;
            statusBar.Height = Ui.S(30);
            statusBar.BackColor = Ui.Bg;
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(statusBar, true, null);
            statusBar.Paint += (s, e) =>
            {
                var g = e.Graphics;
                Ui.Smooth(g);
                using (var p = new Pen(Ui.Line)) g.DrawLine(p, 0, 0, statusBar.Width, 0);
                int x = Ui.S(14), h = statusBar.Height, dot = Ui.S(7);
                bool on = SingletonBypass.Active;
                using (var b = new SolidBrush(on ? Ui.Green : Ui.Red)) g.FillEllipse(b, x, (h - dot) / 2, dot, dot);
                x += dot + Ui.S(8);
                string lockText = on ? "Multi Instance Enabled" : "Multi Instance Disabled: close the open Roblox game";
                Ui.DrawText(g, lockText, Ui.Small, Ui.Muted, new Rectangle(x, 0, Ui.S(420), h), TextFormatFlags.VerticalCenter);
                int running = grid.Tiles.Count(t => t.Alive);
                string right = running == 0 ? "" : running == 1 ? "1 game running" : running + " games running";
                Size rs = TextRenderer.MeasureText(right, Ui.Small);
                Ui.DrawText(g, right, Ui.Small, Ui.Muted, new Rectangle(statusBar.Width - rs.Width - Ui.S(14), 0, rs.Width + 2, h), TextFormatFlags.VerticalCenter);
                int sx = x + TextRenderer.MeasureText(lockText, Ui.Small).Width + Ui.S(24);
                if (statusText.Length > 0)
                    Ui.DrawText(g, statusText, Ui.Small, Brand.Mix(Ui.Bg, statusError ? Ui.Red : Ui.Text, statusIn == null ? 1 : statusIn.Value),
                        new Rectangle(sx, 0, Math.Max(0, statusBar.Width - rs.Width - Ui.S(40) - sx), h), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            return statusBar;
        }

        void SetStatus(string s, bool error = false)
        {
            if (InvokeRequired) { UI(() => SetStatus(s, error)); return; }
            if (statusText == (s ?? "") && statusError == error) return;
            statusText = s ?? "";
            statusError = error;
            if (statusIn == null) statusIn = new Glide(statusBar, 220, statusBar.Invalidate);
            statusIn.Go(0, true);
            statusIn.Go(1);
        }

        void UpdateCounts()
        {
            int n = list.Checked.Count;
            countLabel.Text = accounts.Count == 0 ? "" : n + " of " + accounts.Count + " selected";
            if (railFoot != null) railFoot.Visible = accounts.Count > 0;
            launchBtn.Text = n > 1 ? "Launch " + n : "Launch";
            RefreshGroups();
            RefreshSetups();
            settings.Selected = list.Checked.ToList();
            AccountStore.SaveSettings(settings);
        }

        void RestorePlacement()
        {
            try
            {
                if (string.IsNullOrEmpty(settings.Window)) return;
                string[] p = settings.Window.Split(',');
                var r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                // only if it is still mostly on a connected screen (monitors change)
                bool visible = Screen.AllScreens.Any(s =>
                {
                    var i = Rectangle.Intersect(s.WorkingArea, r);
                    return i.Width >= Math.Min(r.Width, Ui.S(300)) && i.Height >= Math.Min(r.Height, Ui.S(200));
                });
                if (!visible || r.Width < MinimumSize.Width || r.Height < MinimumSize.Height) return;
                StartPosition = FormStartPosition.Manual;
                Bounds = r;
                if (p.Length > 4 && p[4] == "1") WindowState = FormWindowState.Maximized;
            }
            catch (Exception) { }
        }

        void SaveSettings()
        {
            // in fullscreen, remember the window as it was before
            var b = fullBar != null ? beforeFull : WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            var state = fullBar != null ? stateBeforeFull : WindowState;
            if (b.Width > 0 && b.Height > 0)
                settings.Window = b.X + "," + b.Y + "," + b.Width + "," + b.Height + "," + (state ==FormWindowState.Maximized ? "1" : "0");
            settings.LastPlace = gameLink;
            settings.LastJob = serverId;
            settings.Selected = list.Checked.ToList();
            AccountStore.SaveSettings(settings);
        }

        // ================================================================== fullscreen

        Control[] chrome;               // everything around the grid
        FullscreenBar fullBar;          // not null = fullscreen is on
        Rectangle beforeFull;
        FormWindowState stateBeforeFull;

        Rectangle FullscreenArea()
        {
            string test = Environment.GetEnvironmentVariable("MRG_TEST_SCREEN"); // test aid: a pretend monitor "x,y,w,h"
            if (!string.IsNullOrEmpty(test))
            {
                int[] v = test.Split(',').Select(int.Parse).ToArray();
                return new Rectangle(v[0], v[1], v[2], v[3]);
            }
            return Screen.FromHandle(Handle).Bounds;
        }

        /// <summary>
        /// True fullscreen on the monitor the window is on. Shows the grid, or just one game if one is
        /// expanded; the normal switching (Ctrl+Alt+1-9, arrows, G) keeps working.
        /// </summary>
        void SetFullscreen(bool on)
        {
            if (on == (fullBar != null)) return;
            if (on && grid.Tiles.Count == 0) { SetStatus("Launch a game first, then go fullscreen."); return; }
            IntPtr fg = Native.GetForegroundWindow();
            var playing = grid.Tiles.FirstOrDefault(t => t.Alive && t.Hwnd == fg);

            if (on)
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                beforeFull = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                stateBeforeFull = WindowState;
                Rectangle area = FullscreenArea();
                fullBar = new FullscreenBar(grid, () => SetFullscreen(false), InFront);
                grid.ChangeFrame(true, () =>
                {
                    foreach (var c in chrome) c.Visible = false;
                    WindowState = FormWindowState.Normal;
                    FormBorderStyle = FormBorderStyle.None;
                    Bounds = area;
                });
                Native.MarkFullscreen(Handle, true);
                fullBar.Open(this, area);
            }
            else
            {
                var bar = fullBar;
                fullBar = null;
                bar.Close();
                Native.MarkFullscreen(Handle, false);
                grid.ChangeFrame(false, () =>
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    Bounds = beforeFull;
                    WindowState = stateBeforeFull;
                    foreach (var c in chrome) c.Visible = true;
                });
                Ui.StyleTitleBar(this);
            }
            if (playing != null) grid.Activate(playing); // keep the keyboard in the game
        }

        /// <summary>True while this app or one of its games is the window being used.</summary>
        bool InFront()
        {
            IntPtr fg = Native.GetForegroundWindow();
            return fg == Handle || grid.Tiles.Any(t => t.Hwnd != IntPtr.Zero && t.Hwnd == fg);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11) { SetFullscreen(fullBar == null); return true; }
            if (keyData == Keys.Escape && fullBar != null) { SetFullscreen(false); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // accounts whose saved login Roblox rejected at the startup check
        readonly HashSet<long> expired = new HashSet<long>();

        string AccountStatus(Account a)
        {
            var t = grid.Tiles.LastOrDefault(x => x.Account == a);
            if (t == null) return expired.Contains(a.UserId) ? "Sign in again" : "";
            if (t.Alive) return t.Status == "Disconnected" || t.Status == "Not in game" ? t.Status : "Playing";
            if (t.Failed) return "Failed";
            if (t.Status == "Closed") return "";
            return t.Queued ? "Waiting" : "Starting";
        }

        Color AccountStatusColor(Account a)
        {
            string s = AccountStatus(a);
            return s == "Playing" ? Ui.Green : s == "Failed" || s == "Sign in again" ? Ui.Red : Ui.Amber;
        }

        // ================================================================== lifecycle

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            uint m = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
            Native.RegisterHotKey(Handle, HK_GRID, m, (uint)Keys.G);
            Native.RegisterHotKey(Handle, HK_NEXT, m, (uint)Keys.Right);
            Native.RegisterHotKey(Handle, HK_PREV, m, (uint)Keys.Left);
            Native.RegisterHotKey(Handle, HK_FULL, m, (uint)Keys.F);
            for (int i = 1; i <= 9; i++) Native.RegisterHotKey(Handle, HK_TILE + i, m, (uint)(Keys.D0 + i));
        }

        protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); if (IsHandleCreated) Ghost.Clear(Handle); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (IsHandleCreated) Ghost.Clear(Handle); }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ArmSingleton(false);
            ActiveControl = list;
            RefreshGames(); // pictures that arrived before the window existed
            if (Environment.GetEnvironmentVariable("MRG_TEST_COLD") != "1") WarmUpSignIn(1500);
            if (Environment.GetEnvironmentVariable("MRG_TEST_NOCHECK") != "1") CheckLogins();
            if (accounts.Count == 0) SetStatus("Start by adding an account on the left.");

            // If the app was killed last time, its Roblox windows are still borderless. Take them back.
            string[] stranded = (Environment.GetEnvironmentVariable("MRG_TEST_STRANDED") ?? "RobloxPlayerBeta|WINDOWSCLIENT").Split('|');
            int back = AdoptRunning(stranded[0], stranded[1], true);
            if (back > 0) SetStatus("Picked up " + back + (back == 1 ? " game" : " games") + " that were still open from last time.");

            if (settings.TourSeen == false) BeginInvoke((Action)ShowTour); // brand new user (or not finished yet)

            // test hooks
            string adopt = Environment.GetEnvironmentVariable("MRG_TEST_ADOPT");
            if (!string.IsNullOrEmpty(adopt))
            {
                string[] p = adopt.Split('|');
                AdoptRunning(p[0], p.Length > 1 && p[1].Length > 0 ? p[1] : null);
            }
            string open = Environment.GetEnvironmentVariable("MRG_TEST_OPEN");
            if (open == "signin") BeginInvoke((Action)AddAccount);
            if (open == "signin-late") // test aid: click Add after the background pre-load had time to finish
            {
                var lt = new System.Windows.Forms.Timer { Interval = 8000 };
                lt.Tick += delegate { lt.Dispose(); AddAccount(); };
                lt.Start();
            }
            if (open == "shortcuts") BeginInvoke((Action)(() => ShowShortcuts(this)));
            if (open == "settings") BeginInvoke((Action)ShowSettings);
            if (open == "theme") BeginInvoke((Action)ShowThemeMenu);
            string liveTheme = Environment.GetEnvironmentVariable("MRG_TEST_THEME"); // test aid: "Name" or "Name|matte", applied live
            if (!string.IsNullOrEmpty(liveTheme))
            {
                var t = new System.Windows.Forms.Timer { Interval = 1200 };
                t.Tick += delegate
                {
                    t.Dispose();
                    string[] p = liveTheme.Split('|');
                    SetTheme(p[0], p.Length > 1 && p[1] == "matte");
                    if (open == "theme-after") ShowThemeMenu();
                };
                t.Start();
            }
            if (open == "launch") BeginInvoke((Action)(() => LaunchAccounts(list.CheckedAccounts())));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x8007) // test aid: write an alignment report
            {
                string path = Environment.GetEnvironmentVariable("MRG_TEST_REPORT");
                if (!string.IsNullOrEmpty(path))
                    System.IO.File.WriteAllText(path, WindowState + " " + ClientSize.Width + "x" + ClientSize.Height + "\r\n" + grid.AlignmentReport());
                return;
            }
            if (m.Msg == 0x8008 && Environment.GetEnvironmentVariable("MRG_TEST_PLAYER") != null) // test aid: force launch tile n
            {
                int n = m.WParam.ToInt32();
                int how = m.LParam.ToInt32(); // 0 = right away, 1 = ask first, 2 = just open its menu
                if (n < grid.Tiles.Count) UI(() => { if (how == 2) ShowTileMenu(grid.Tiles[n]); else ForceLaunch(grid.Tiles[n], how == 1); });
                return;
            }
            if (m.Msg == 0x0047/* WM_WINDOWPOSCHANGED: moved, resized, snapped, maximized, restored */ ||
                m.Msg == 0x02E0 /* WM_DPICHANGED: dragged to a monitor with different scaling */)
            {
                base.WndProc(ref m);
                if (IsHandleCreated && grid.IsHandleCreated) grid.Sync();
                return;
            }
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HK_GRID) { grid.Unfocus(); Native.ForceForeground(Handle); }
                else if (id == HK_FULL) SetFullscreen(fullBar == null);
                else if (id == HK_NEXT || id == HK_PREV) Cycle(id == HK_NEXT ? 1 : -1);
                else if (id > HK_TILE && id <= HK_TILE + 9)
                {
                    int n = id - HK_TILE - 1;
                    if (n < grid.Tiles.Count) { grid.FocusedTile = null; grid.ToggleFocus(grid.Tiles[n]); }
                }
            }
            base.WndProc(ref m);
        }

        // resolution / scaling / monitor layout changed
        void OnDisplayChanged(object sender, EventArgs e)
        {
            UI(() =>
            {
                if (fullBar != null) { var area = FullscreenArea(); Bounds = area; fullBar.MoveTo(area); }
                grid.Relayout();
            });
        }

        void Cycle(int dir)
        {
            var live = grid.Tiles.Where(t => t.Alive).ToList();
            if (live.Count == 0) return;
            int cur = live.FindIndex(t => t.Active);
            var next = live[((cur < 0 ? 0 : cur + dir) % live.Count + live.Count) % live.Count];
            if (grid.FocusedTile != null) { grid.FocusedTile = next; grid.Relayout(); }
            grid.Activate(next);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            int live = grid.Tiles.Count(t => t.Alive);
            if (live > 0 && e.CloseReason == CloseReason.UserClosing)
            {
                var r = Dialog.Show(this, "Quit",
                    (live == 1 ? "1 game is" : live + " games are") + " still running. Close " + (live == 1 ? "it" : "them") + " too?",
                    "Close games", "Cancel", "Keep them open", true);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.OK) CloseAll();
                else ReleaseWindowsNow();
            }
            else ReleaseWindowsNow(); // closed by Windows / task manager: never leave games stuck borderless
            if (warmSignIn != null) { warmSignIn.Dispose(); warmSignIn = null; } // also deletes its browser profile
            Catch(null);
            cts.Cancel();
            qSignal.Set();
            SaveSettings();
            base.OnFormClosing(e);
        }

        void ArmSingleton(bool tellUser)
        {
            string msg = SingletonBypass.Acquire();
            statusBar.Invalidate();
            if (tellUser || !SingletonBypass.Active) SetStatus(msg, !SingletonBypass.Active);
        }

        // ================================================================== accounts

        void AddAccount() { SignIn(null); }

        /// <summary>
        /// Asks Roblox, in the background, whether each saved login still works. Expired ones are
        /// marked "Sign in again" in the list. Renamed accounts get their new names.
        /// Network problems are ignored: only a definite "not signed in" from Roblox counts.
        /// </summary>
        void CheckLogins()
        {
            var snapshot = accounts.ToList();
            System.Threading.Tasks.Task.Run(() =>
            {
                foreach (var a in snapshot)
                {
                    try
                    {
                        var u = RobloxApi.GetAuthenticatedUser(a.Cookie);
                        UI(() =>
                        {
                            expired.Remove(a.UserId);
                            if (u.Id == a.UserId && (u.Name != a.Username || u.DisplayName != a.DisplayName))
                            {
                                a.Username = u.Name;
                                a.DisplayName = u.DisplayName;
                                AccountStore.SaveAccounts(accounts);
                            }
                            list.Invalidate();
                        });
                    }
                    catch (RobloxApi.LoginExpiredException) { UI(() => { expired.Add(a.UserId); list.Invalidate(); }); }
                    catch (Exception) { }
                }
                UI(() =>
                {
                    int n = accounts.Count(a => expired.Contains(a.UserId));
                    if (n > 0) SetStatus(n == 1 ? "1 account needs to sign in again. Double-click it." : n + " accounts need to sign in again. Double-click one to start.");
                });
            });
        }

        // A sign-in window loaded in the background, so Add shows Roblox's page instantly.
        SignInDialog warmSignIn;

        void WarmUpSignIn(int delayMs)
        {
            var t = new System.Windows.Forms.Timer { Interval = delayMs };
            t.Tick += delegate
            {
                t.Dispose();
                if (IsDisposed || Disposing || warmSignIn != null) return;
                try { warmSignIn = new SignInDialog(null); warmSignIn.Prepare(); }
                catch (Exception) { warmSignIn = null; }
            };
            t.Start();
        }

        void SignIn(Account existingAcc)
        {
            var d = warmSignIn ?? new SignInDialog(null);
            warmSignIn = null;
            d.ExpectedUser = existingAcc == null ? null : existingAcc.Username;
            d.StartPosition = FormStartPosition.Manual;
            d.Location = new Point(Left + (Width - d.Width) / 2, Top + Math.Max(0, (Height - d.Height) / 2));
            using (d)
            {
                try { d.ShowDialog(this); } finally { WarmUpSignIn(1500); }
                if (d.DialogResult != DialogResult.OK || d.Result == null) return;
                var r = d.Result;
                expired.Remove(r.UserId);
                var existing = accounts.FirstOrDefault(a => a.UserId == r.UserId);
                if (existing != null)
                {
                    existing.Cookie = r.Cookie;
                    existing.Username = r.Username;
                    existing.DisplayName = r.DisplayName;
                    SetStatus("Signed in again as " + r.Username + ".");
                }
                else
                {
                    accounts.Add(r);
                    list.Checked.Add(r.UserId);
                    SetStatus("Added " + r.Username + ".");
                }
                AccountStore.SaveAccounts(accounts);
                list.SetItems(accounts);
                RebuildGroups();
                UpdateCounts();
                Avatars.Request(new[] { r.UserId }, true);
            }
        }

        void ShowAccountMenu(Account a, Point at)
        {
            var m = Menus.New();
            Menus.Add(m.Items, Ui.GPlay, "Launch", () => LaunchAccounts(new List<Account> { a }));
            Menus.Line(m.Items);
            Menus.Add(m.Items, Ui.GPerson, "Sign in again", () => SignIn(a));
            Menus.Add(m.Items, Menus.Rename, "Rename", () => RenameAccount(a));
            Menus.Add(m.Items, Menus.Copy, "Copy username", () => Clipboard.SetText(a.Username));
            Menus.Add(m.Items, Menus.Open, "Open profile", () => OpenUrl("https://www.roblox.com/users/" + a.UserId + "/profile"));
            Menus.Line(m.Items);
            Menus.AddDanger(m.Items, Menus.Trash, "Remove", () => RemoveAccount(a));
            m.Show(list, at);
        }

        void RemoveAccount(Account a)
        {
            if (Dialog.Show(this, "Remove account", "Remove " + a.Username + " from this app? You can add it again any time.", "Remove", "Cancel", null, true) != DialogResult.OK) return;
            accounts.Remove(a);
            list.Checked.Remove(a.UserId);
            AccountStore.SaveAccounts(accounts);
            list.SetItems(accounts);
            ForgetInGroups(a.UserId);
            ForgetInSetups(a.UserId);
            UpdateCounts();
        }

        void RenameAccount(Account a)
        {
            string s = Dialog.Ask(this, "Rename", "The name shown for @" + a.Username + ". Leave it empty to use their display name.", a.Alias ?? "");
            if (s == null) return;
            a.Alias = s.Trim();
            AccountStore.SaveAccounts(accounts);
            RebuildGroups(); // names in the tooltips
            list.Invalidate();
            foreach (var t in grid.Tiles.Where(t => t.Account == a)) { t.Caption = a.Label; t.RefreshHeader(); }
        }

        static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        // ================================================================== launching

        void LaunchAccounts(List<Account> accs)
        {
            if (accounts.Count == 0) { SetStatus("Add an account first.", true); AddAccount(); return; }
            if (accs.Count == 0) { SetStatus("Tick the accounts you want to play on the left.", true); return; }
            if (gameLink.Length == 0) { SetStatus("Choose a game first.", true); ShowGameMenu(); return; }
            JoinTarget target;
            try { target = JoinTarget.Parse(gameLink, serverId); }
            catch (Exception ex) { SetStatus(ex.Message, true); ShowGameMenu(); return; }
            SaveSettings();
            if (!SingletonBypass.Active) ArmSingleton(false);
            if (!SingletonBypass.Active) return; // an outside game is open; the status bar says to close it

            int queued = 0, skipped = 0;
            foreach (var a in accs)
            {
                var busy = grid.Tiles.FirstOrDefault(t => t.Account == a && (t.Alive || (!t.Failed && t.Status != "Closed")));
                if (busy != null) { skipped++; continue; }
                foreach (var old in grid.Tiles.Where(t => t.Account == a).ToArray()) grid.RemoveTile(old);
                Enqueue(grid.AddTile(a.Label, a, target));
                queued++;
            }
            if (queued == 0) SetStatus(skipped == 1 ? "That account is already playing." : "Those accounts are already playing.");
            else
            {
                SetStatus("Starting " + queued + (queued == 1 ? " game" : " games") + (skipped > 0 ? " (" + skipped + " already playing)" : "")
                    + (queued > 1 ? ". Roblox lets one account sign in about every minute." : "."));
                MarkPlayed(target);
            }
            list.Invalidate();
            statusBar.Invalidate();
        }

        void Enqueue(Tile t, bool rejoin = false)
        {
            if (!rejoin) { t.Note = null; t.Rejoins.Clear(); t.Played = TimeSpan.Zero; }
            t.Status = "Waiting";
            t.Failed = false;
            t.WaitLeft = 0;
            lock (qLock) { queue.Remove(t); queue.Add(t); }
            qSignal.Set();
            RefreshLine();
            t.RefreshHeader();
        }

        /// <summary>Tells every waiting tile its place in line.</summary>
        void RefreshLine()
        {
            var line = new List<Tile>();
            Tile now;
            bool counting;
            lock (qLock) { now = current; counting = countingDown; line.AddRange(queue.Where(t => !t.IsDisposed && t != now)); }
            if (now != null && now.IsDisposed) now = null;
            int gap = Math.Max(Launcher.MinSignInGapSeconds, settings.LaunchDelaySeconds);
            foreach (var t in grid.Tiles)
            {
                int i = line.IndexOf(t);
                bool queued = i >= 0;
                string big = "", sub = "";
                if (queued)
                {
                    int place = i + (now != null && counting ? 2 : 1);
                    int seconds = (now == null ? 0 : counting ? now.WaitLeft : gap) + (now != null && counting ? i + 1 : i) * gap;
                    int min = (int)Math.Round(seconds / 60.0);
                    big = place == 1 ? "Up next" : place + (place % 100 / 10 == 1 ? "th" : place % 10 == 1 ? "st" : place % 10 == 2 ? "nd" : place % 10 == 3 ? "rd" : "th") + " in line";
                    sub = t.Force && now != null ? "As soon as " + now.Caption + " has opened" : min <= 1 ? "About a minute" : "About " + min + " minutes";
                }
                if (t.Queued == queued && t.QueueBig == big && t.QueueSub == sub) continue;
                t.Queued = queued; t.QueueBig = big; t.QueueSub = sub;
                t.RefreshHeader();
            }
            list.Invalidate();
        }

        /// <summary>
        /// Starts this game now: no countdown and ahead of the others. An attempt that is stuck is stopped
        /// and started over. If Roblox refuses (too many sign-ins), the normal wait and retry take over.
        /// </summary>
        void ForceLaunch(Tile t, bool ask = true)
        {
            if (ask && t.Alive && Dialog.Show(this, "Force launch",
                    t.Caption + " is open. Force launch closes it and starts it again right away.", "Force launch", "Cancel") != DialogResult.OK) return;
            if (t.IsDisposed) return;
            if (!SingletonBypass.Active) ArmSingleton(false);
            if (!SingletonBypass.Active) return; // an outside game is open; the status bar says to close it

            StopGame(t);
            t.Failed = false;
            t.WaitLeft = 0;
            lock (qLock)
            {
                t.Force = true;
                if (current == t) { t.Status = "Starting now"; attemptCts.Cancel(); }
                else
                {
                    queue.Remove(t);
                    queue.Insert(0, t);
                    // another game that is only counting down steps aside; one that is really opening gets to finish
                    if (current != null && countingDown) attemptCts.Cancel();
                    t.Status = "Starting now";
                }
            }
            qSignal.Set();
            RefreshLine();
            t.RefreshHeader();
            SetStatus("Force launching " + t.Caption + ".");
        }

        static void KillClient(int pid)
        {
            if (pid <= 0) return;
            try { using (var p = Process.GetProcessById(pid)) p.Kill(); } catch { }
        }

        /// <summary>Closes the tile's game but keeps the tile, ready for another launch.</summary>
        static void StopGame(Tile t)
        {
            if (t.Alive) KillClient(t.Pid);
            t.StopClock();
            t.Hwnd = IntPtr.Zero; t.Attached = false; t.Pid = 0; t.Watch = null;
        }

        void WorkerLoop()
        {
            while (!cts.IsCancellationRequested)
            {
                Tile t = null;
                lock (qLock) if (queue.Count > 0) { t = current = queue[0]; queue.RemoveAt(0); BeginAttempt(true); }
                if (t == null) { qSignal.WaitOne(); continue; }

                Action<string, int, int> show = (s, left, total) => UI(() =>
                {
                    if (!t.IsDisposed) { t.Status = s; t.WaitLeft = left; t.WaitTotal = total; t.RefreshHeader(); }
                    RefreshLine();
                });
                Action<string> status = s => show(s, 0, 0);
                Action<string> fail = s => UI(() =>
                {
                    if (t.IsDisposed) return;
                    t.Status = s; t.Failed = true; t.WaitLeft = 0; t.Queued = false; t.RefreshHeader(); list.Invalidate();
                    SetStatus(t.Caption + ": " + s, true);
                });
                UI(RefreshLine);
                try
                {
                    int pid = 0;
                    IntPtr hwnd = IntPtr.Zero;
                    bool steppedAside = false;
                    for (int attempt = 1; ; attempt++)
                    {
                        CancellationToken stop;
                        bool wait;
                        lock (qLock) { stop = BeginAttempt(true); wait = !t.Force && !(queue.Count > 0 && queue[0].Force); }
                        if (wait) WaitForSignInSlot(t, attempt > 1 ? "Roblox asked for a longer wait" : "Up next", show, stop);
                        if (t.IsDisposed || cts.IsCancellationRequested) break;
                        lock (qLock)
                        {
                            if (!t.Force && queue.Count > 0 && queue[0].Force)
                            {
                                // someone else is being force launched: go right behind them
                                int at = 0;
                                while (at < queue.Count && queue[at].Force) at++;
                                queue.Insert(at, t);
                                steppedAside = true;
                                break;
                            }
                            t.Force = false;
                            stop = BeginAttempt(false);
                        }
                        Catch(t);
                        try { hwnd = Launcher.LaunchAndWait(t.Account, t.Target, IsClaimed, status, stop, out pid); }
                        catch (Launcher.TooManySignInsException) { if (!Forced(t)) { if (attempt >= 3) throw; continue; } } // wait a full gap, then go again
                        catch (Exception) { if (!Forced(t)) throw; }
                        lock (qLock) if (!t.Force) { current = null; break; }
                        // force launched during its own attempt: drop that one and start over at once
                        KillClient(pid);
                        pid = 0; hwnd = IntPtr.Zero; attempt = 0;
                    }
                    if (steppedAside) { status("Waiting"); continue; }
                    if (t.IsDisposed && hwnd == IntPtr.Zero) continue; // its tile was closed while waiting
                    if (hwnd == IntPtr.Zero)
                    {
                        Catch(null);
                        if (!cts.IsCancellationRequested) fail("Roblox took too long to open.");
                        continue;
                    }
                    var caught = catcher; // by the time this runs, the next launch may have its own
                    UI(() =>
                    {
                        if (t.IsDisposed) { caught.Dispose(); return; }
                        grid.Attach(t, hwnd, pid);
                        caught.Settle();
                        if (t.Note != null) Flash(); // back in after a disconnect
                        t.Note = null;
                        t.Watch = new GameWatch(pid, t.Account.UserId);
                        list.Invalidate();
                        statusBar.Invalidate();
                        SetStatus(t.Caption + "'s game is open.");
                    });
                }
                catch (Exception ex)
                {
                    Catch(null);
                    fail(ex.Message);
                }
                finally { lock (qLock) current = null; UI(RefreshLine); }
            }
        }

        WindowCatcher catcher;

        /// <summary>From now until its game is attached, a new game window goes straight to this tile (null = stop).</summary>
        void Catch(Tile t)
        {
            var next = t == null ? null : new WindowCatcher(h => UI(() => grid.Place(t, h)));
            var last = Interlocked.Exchange(ref catcher, next);
            if (last != null) last.Dispose();
        }

        bool Forced(Tile t) { lock (qLock) return t.Force; }

        /// <summary>Call with qLock held: a fresh way to stop what the worker does next.</summary>
        CancellationToken BeginAttempt(bool waiting)
        {
            countingDown = waiting;
            attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
            return attemptCts.Token;
        }

        /// <summary>Counts down on the tile until Roblox will accept another client sign-in.</summary>
        void WaitForSignInSlot(Tile t, string why, Action<string, int, int> show, CancellationToken stop)
        {
            int left, total = 0;
            while (!t.IsDisposed && !stop.IsCancellationRequested && (left = Launcher.SecondsUntilNextSignIn(settings.LaunchDelaySeconds)) > 0)
            {
                total = Math.Max(total, left);
                show(why, left, total);
                stop.WaitHandle.WaitOne(1000);
            }
        }

        bool IsClaimed(IntPtr h)
        {
            var c = catcher;
            if (c != null && c.Blinking(h)) return true; // not just yet: it is picked up a moment later
            try { return (bool)Invoke((Func<bool>)(() => grid.Tiles.Any(t => t.Hwnd == h))); }
            catch (Exception) { return true; } // form is closing
        }

        void UI(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        int AdoptRunning(string processName, string cls, bool strandedOnly = false)
        {
            var pids = processName.StartsWith("pid:") // test aid: one specific process
                ? new HashSet<uint> { uint.Parse(processName.Substring(4)) }
                : new HashSet<uint>(Process.GetProcessesByName(processName).Select(p => (uint)p.Id));
            int n = 0;
            foreach (var h in Native.TopLevelWindowsOf(pids, cls))
            {
                if (grid.Tiles.Any(x => x.Hwnd == h) || h == Handle) continue;
                if (strandedOnly && (Native.GetLong(h, Native.GWL_STYLE) & Native.WS_CAPTION) != 0) continue;
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                var t = grid.AddTile("Roblox " + (grid.Tiles.Count + 1), null, null);
                grid.Attach(t, h, (int)pid);
                n++;
            }
            if (!strandedOnly)
                SetStatus(n == 0 ? "No other Roblox windows are open." : n == 1 ? "Brought in 1 window." : "Brought in " + n + " windows.");
            statusBar.Invalidate();
            return n;
        }

        /// <summary>Gives every window back its normal frame. Called on any exit, including crashes.</summary>
        public void ReleaseWindowsNow()
        {
            foreach (var t in grid.Tiles.ToArray())
            {
                try { grid.Detach(t, true); } catch { }
            }
        }

        void CloseAll()
        {
            foreach (var t in grid.Tiles.ToArray()) CloseClient(t);
        }

        void ReleaseAll()
        {
            foreach (var t in grid.Tiles) grid.Detach(t, true);
            foreach (var t in grid.Tiles.ToArray()) grid.RemoveTile(t);
            list.Invalidate();
            statusBar.Invalidate();
        }

        /// <summary>The X on a tile: a running game asks first, so one stray click can't end it.</summary>
        void AskToClose(Tile t)
        {
            if (t.Alive && Dialog.Show(this, "Close game", "Close the game " + t.Caption + " is playing?", "Close game", "Cancel", null, true) != DialogResult.OK) return;
            if (!t.IsDisposed) CloseClient(t);
        }

        void CloseClient(Tile t)
        {
            if (t.Pid > 0)
            {
                try { using (var p = Process.GetProcessById(t.Pid)) p.Kill(); } catch { }
            }
            else if (t.Alive) Native.PostMessage(t.Hwnd, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            grid.RemoveTile(t);
            RefreshLine();
            statusBar.Invalidate();
        }

        // ================================================================== menus

        void ShowTileMenu(Tile t)
        {
            var m = Menus.New();
            bool big = grid.FocusedTile == t;
            Menus.Add(m.Items, big ? Ui.GCollapse : Ui.GExpand, big ? "Back to grid" : "Make bigger", () => grid.ToggleFocus(t));
            if (fullBar != null) Menus.Add(m.Items, Ui.GScreen, "Exit fullscreen", () => SetFullscreen(false));
            else Menus.Add(m.Items, Ui.GScreen, "Play fullscreen", () => { grid.FocusedTile = t; SetFullscreen(true); grid.Activate(t); });
            if (t.Alive)
                Menus.Add(m.Items, Menus.Open, "Pop out to its own window", () => { grid.Detach(t, true); grid.RemoveTile(t); list.Invalidate(); });
            if (t.Target != null) Menus.Line(m.Items);
            if (t.Account != null && t.Target != null)
            {
                // not while it is already waiting or starting: that would open the same account twice
                if (t.Alive || t.Failed || t.Status == "Closed")
                    Menus.Add(m.Items, Ui.GRefresh, "Rejoin", () => { StopGame(t); Enqueue(t); });
                Menus.Add(m.Items, Menus.Bolt, "Force launch", () => ForceLaunch(t)).Value = "Skip the wait";
            }
            if (t.Target != null)
                Menus.Add(m.Items, Menus.Link, "Copy game link", () => Clipboard.SetText(GameLink(t.Target)));
            Menus.Line(m.Items);
            Menus.AddDanger(m.Items, Ui.GClose, t.Alive ? "Close game" : "Remove", () => CloseClient(t));
            Menus.Below(m, t.BtnMenu, 6);
        }

        static string GameLink(JoinTarget t)
        {
            string url = "https://www.roblox.com/games/" + t.PlaceId;
            if (!string.IsNullOrEmpty(t.LinkCode)) url += "?privateServerLinkCode=" + Uri.EscapeDataString(t.LinkCode);
            else if (!string.IsNullOrEmpty(t.JobId)) url = "https://www.roblox.com/games/start?placeId=" + t.PlaceId + "&gameInstanceId=" + t.JobId;
            return url;
        }

        void SetLayout(string key)
        {
            if (!Layouts.Contains(key)) key = "Auto";
            if (grid.LayoutMode != key) grid.Soften();
            grid.LayoutMode = key;
            settings.Layout = key;
            grid.Relayout();
            SaveSettings();
            RefreshSetups();
        }

        void ShowLayoutMenu()
        {
            var m = Menus.New();
            foreach (string l in Layouts)
            {
                string key = l;
                var it = Menus.Add(m.Items, Ui.GGrid, l == "Auto" ? "Automatic" : l.Replace(" x ", " \u00D7 "), () => SetLayout(key), grid.LayoutMode == l);
                if (l == "Auto") { it.Value = "Fits the window"; it.Cells = new Size(2, 2); Menus.Line(m.Items); continue; }
                it.Cells = new Size(l[0] - '0', l[4] - '0');
                int n = it.Cells.Width * it.Cells.Height;
                it.Value = n == 1 ? "1 game" : n + " games";
            }
            Menus.Below(m, layoutBtn, MenuGap);
        }

        const int MenuGap = 12; // clears the bottom of the top bar's buttons

        /// <summary>Theme popup: a row of color circles, the Matte finish switch and the Playing glow switch.</summary>
        void ShowThemeMenu()
        {
            var picker = new ThemePicker { Glow = settings.PlayingGlow };
            var host = new ToolStripControlHost(picker) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = picker.Size };
            var m = new ToolStripDropDown { Padding = new Padding(1) };
            Menus.Style(m);
            m.Items.Add(host);
            picker.Picked = (name, matte) => { SetTheme(name, matte); m.BackColor = Ui.Raised; Menus.Round(m.Handle); };
            picker.GlowPicked = on => { settings.PlayingGlow = list.Glow = on; SaveSettings(); };
            themeMenu = m;
            m.Closed += delegate { themeMenu = null; BeginInvoke((Action)(() => m.Dispose())); };
            Menus.Below(m, themeBtn, MenuGap);
        }

        ToolStripDropDown themeMenu; // while it is open

        void SetTheme(string name, bool matte)
        {
            // every window that shows keeps its old colors on top for a moment, and those fade
            foreach (Form f in Application.OpenForms) if (f.Visible && f is BaseForm) Ghost.Blend(f.Handle, 260);
            if (themeMenu != null) Ghost.Blend(themeMenu.Handle, 260);
            Theme.Apply(name, matte);
            settings.Theme = Theme.Current;
            settings.Matte = Theme.Matte;
            SaveSettings();
            // the pre-loaded sign-in page was trimmed with the old background color: load a fresh one
            if (warmSignIn != null) { warmSignIn.Dispose(); warmSignIn = null; WarmUpSignIn(800); }
        }

        void SetMode(bool embedded)
        {
            grid.SetEmbedded(embedded);
            settings.Embedded = embedded;
            SaveSettings();
        }

        Tour tour;
        Control addBtn;

        /// <summary>The walkthrough: shown once to new users, and any time from the settings menu.</summary>
        void ShowTour()
        {
            if (tour != null || grid.Tiles.Count > 0) return;
            tour = new Tour(new List<Tour.Step>
            {
                new Tour.Step("Welcome to " + Brand.Name, "Play several Roblox accounts at once, side by side in one window. Here's a quick look around."),
                new Tour.Step("Add your accounts", "Click Add and sign in on Roblox's own page. Do this once for each account. Your password only goes to Roblox.", addBtn),
                new Tour.Step("Pick who's playing", "Tick the accounts you want to use. Double-click one to launch just that account, or right-click it for more. With two or more accounts, New under Groups saves the ticked ones as a one-click set.", groupBar.Visible ? new Control[] { groupBar, list } : new Control[] { list }),
                new Tour.Step("Choose a game", "Click here to paste a Roblox game link. Save the games you like and they show up as pictures below. To put everyone in the same server, add a server ID too.", gameBtn),
                new Tour.Step("Launch", "Games open one at a time, about a minute apart. That's as fast as Roblox lets accounts sign in. To do it all in one click next time, save the accounts, game and layout as a setup.", launchBtn),
                new Tour.Step("Play", "Each game gets its own tile here. Click one to play it. While a game waits its turn, Force launch starts it right away. The three dots have more.", grid),
                new Tour.Step("Make it yours", "Change the colors, grid layout and settings, or go fullscreen with Ctrl+Alt+F. You can replay this from the gear icon, under Help.", themeBtn, layoutBtn, fullBtn, settingsBtn),
            },
            () =>
            {
                tour = null;
                settings.TourSeen = true;
                SaveSettings();
                ActiveControl = list;
            });
            tour.Open(this);
        }

        void ShowShortcuts(IWin32Window owner)
        {
            Dialog.Shortcuts(owner, new[]
            {
                new[] { "Ctrl + Alt + 1-9", "Make a game bigger" },
                new[] { "Ctrl + Alt + \u2192", "Next game" },
                new[] { "Ctrl + Alt + \u2190", "Previous game" },
                new[] { "Ctrl + Alt + G", "Back to the grid" },
                new[] { "Ctrl + Alt + F", "Fullscreen on or off" },
            },
            "These work even while you're in a game. Double-click an account to launch just that one, or right-click it for more.");
        }
    }
}
