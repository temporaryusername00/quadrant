using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>Palette, fonts, sizing and drawing helpers shared by every window.</summary>
    internal static class Ui
    {
        // Deep, dark background (title bar included) with violet accents.
        public static Color Bg = Brand.Space;                          // #0B0916
        public static Color Surface = Color.FromArgb(20, 16, 37);
        public static Color Raised = Color.FromArgb(29, 24, 54);
        public static Color Hover = Color.FromArgb(40, 32, 76);
        public static Color Line = Color.FromArgb(36, 30, 64);
        public static Color LineStrong = Color.FromArgb(74, 62, 128);
        public static Color Text = Color.FromArgb(243, 241, 252);
        public static Color Muted = Color.FromArgb(166, 160, 196);
        public static Color Faint = Color.FromArgb(110, 103, 146);
        public static Color Accent = Brand.Violet;                     // #7C5CF6
        public static Color AccentHi = Brand.VioletHi;
        public static Color Pill = Color.FromArgb(48, 37, 96);         // active / hovered pill
        public static Color PillLine = Color.FromArgb(104, 84, 186);
        public static Color Deep = Color.FromArgb(7, 5, 15);                     // game tile body
        public static readonly Color Green = Color.FromArgb(88, 214, 141);
        public static readonly Color Amber = Color.FromArgb(240, 182, 82);
        public static readonly Color Red = Color.FromArgb(248, 106, 122);

        /// <summary>Text/icon color for things drawn on the accent: white, or near-black on light accents (Mint, Graphite...).</summary>
        public static Color OnAccent
        {
            get { return Accent.R * 0.299 + Accent.G * 0.587 + Accent.B * 0.114 > 150 ? Bg : Color.White; }
        }

        public static string Hex(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }

        static float scale = 1f;
        public static void Init()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        }
        public static int S(int px) { return (int)Math.Round(px * scale); }
        public static float Sf(float px) { return px * scale; }

        static readonly string Family = HasFont("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        static readonly string IconFamily = HasFont("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

        public static Font F(float size, FontStyle style = FontStyle.Regular) { return new Font(Family, size, style); }
        public static readonly Font Body = F(9.5f);
        public static readonly Font BodyBold = F(9.5f, FontStyle.Bold);
        public static readonly Font Small = F(8.5f);
        public static readonly Font Title = F(12f, FontStyle.Bold);
        public static readonly Font Icon = new Font(IconFamily, 10f);
        public static readonly Font IconSmall = new Font(IconFamily, 8.5f);
        public static readonly Font IconBig = new Font(IconFamily, 22f);

        // Segoe Fluent / MDL2 glyphs
        public const string GAdd = "\uE710", GMore = "\uE712", GSettings = "\uE713", GPlay = "\uE768",
            GExpand = "\uE740", GCollapse = "\uE73F", GClose = "\uE711", GGrid = "\uF0E2", GCheck = "\uE73E",
            GScreen = "\uE7F4", GRefresh = "\uE72C", GPerson = "\uE77B", GLock = "\uE72E", GBack = "\uE72B", GKeyboard = "\uE765", GTheme = "\uE790", GStar = "\uE734", GGame = "\uE7FC";

        static bool HasFont(string name)
        {
            using (var f = new Font(name, 10f)) return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void DrawText(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags | TextFormatFlags.NoPrefix);
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static System.Drawing.Icon appIcon;

        /// <summary>The app icon, every size, from the .ico embedded at build time.</summary>
        public static System.Drawing.Icon AppIcon()
        {
            if (appIcon != null) return appIcon;
            try
            {
                using (var s = typeof(Ui).Assembly.GetManifestResourceStream("Quadrant.app.ico"))
                    if (s != null) appIcon = new System.Drawing.Icon(s);
            }
            catch (Exception) { }
            if (appIcon == null)
                using (var bmp = Brand.RenderIcon(64))
                {
                    IntPtr h = bmp.GetHicon();
                    appIcon = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(h).Clone();
                    DestroyIcon(h);
                }
            return appIcon;
        }

        // ---------------------------------------------------------------- title bar

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        static int ColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        /// <summary>Dark title bar painted in the window's own background color (Windows 11; dark only on Windows 10).</summary>
        public static void StyleTitleBar(Form f)
        {
            int on = 1;
            DwmSetWindowAttribute(f.Handle, 20, ref on, 4);           // immersive dark mode
            int cap = ColorRef(Bg), txt = ColorRef(Text), border = ColorRef(Bg);
            DwmSetWindowAttribute(f.Handle, 35, ref cap, 4);          // caption color
            DwmSetWindowAttribute(f.Handle, 36, ref txt, 4);          // caption text color
            DwmSetWindowAttribute(f.Handle, 34, ref border, 4);       // border color
        }

        public static void DarkScrollbars(Control c)
        {
            if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            else c.HandleCreated += delegate { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); };
        }

        public static ContextMenuStrip Menu()
        {
            var m = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Font = Body,
                BackColor = Raised,
                ForeColor = Text,
                Padding = new Padding(0, S(4), 0, S(4))
            };
            return m;
        }

        public static ToolStripMenuItem Item(ToolStripItemCollection items, string text, Action onClick, bool isChecked = false, bool enabled = true)
        {
            var it = new ToolStripMenuItem(text) { Checked = isChecked, Enabled = enabled, ForeColor = enabled ? Text : Faint, Padding = new Padding(0, S(3), S(10), S(3)) };
            if (onClick != null) it.Click += delegate { onClick(); };
            items.Add(it);
            return it;
        }
    }

    /// <summary>Base form: one flat background color, matching title bar, no auto scaling surprises.</summary>
    internal class BaseForm : Form
    {
        public BaseForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg;
            ForeColor = Ui.Text;
            Font = Ui.Body;
            DoubleBuffered = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Ui.StyleTitleBar(this);
        }
    }

    internal enum ButtonKind { Primary, Secondary, Ghost, Icon }

    /// <summary>Flat, rounded, custom painted button.</summary>
    internal class FlatButton : Control, IButtonControl
    {
        public ButtonKind Kind = ButtonKind.Secondary;
        public string Glyph;
        public int Radius = 6;
        /// <summary>Lit up: this is the one in use.</summary>
        public bool On;
        protected bool hover, down;
        DialogResult dialogResult;

        public FlatButton(string text, ButtonKind kind)
        {
            Text = text;
            Kind = kind;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Ui.Body;
            Cursor = Cursors.Hand;
            Height = Ui.S(32);
            TabStop = true;
        }

        [DefaultValue(DialogResult.None)]
        public DialogResult DialogResult { get { return dialogResult; } set { dialogResult = value; } }
        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override void OnClick(EventArgs e)
        {
            Form f = FindForm();
            if (f != null && dialogResult != DialogResult.None) f.DialogResult = dialogResult;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        static Color Shift(Color c, int d)
        {
            Func<int, int> k = v => Math.Max(0, Math.Min(255, v + d));
            return Color.FromArgb(c.A, k(c.R), k(c.G), k(c.B));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            Color fill, fg, border = Color.Empty;
            bool gradient = false;
            switch (Kind)
            {
                case ButtonKind.Primary:
                    gradient = Enabled;
                    fill = Ui.Raised;
                    fg = Enabled ? Ui.OnAccent : Ui.Faint;
                    border = Enabled ? Color.FromArgb(hover ? 210 : 150, Brand.Mix(Ui.AccentHi, Color.White, 0.4f)) : Ui.Line;
                    if (Brand.Matte && Enabled) border = Color.Empty;
                    break;
                case ButtonKind.Secondary:
                    fill = down ? Ui.Raised : hover || On ? Ui.Pill : Ui.Surface;
                    fg = Enabled ? Ui.Text : Ui.Faint;
                    border = On ? Ui.Accent : hover ? Ui.PillLine : Ui.Line;
                    break;
                default:
                    fill = down ? Ui.Raised : hover ? Ui.Pill : Color.Transparent;
                    fg = !Enabled ? Ui.Faint : On ? Ui.AccentHi : hover || down ? Ui.Text : Ui.Muted;
                    if (hover) border = Ui.PillLine;
                    break;
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Ui.Round(r, Ui.Sf(Radius)))
            {
                if (gradient && Brand.Matte)
                {
                    // matte: one flat accent fill, a touch lighter on hover and darker when pressed
                    using (var b = new SolidBrush(Shift(Ui.Accent, down ? -18 : hover ? 14 : 0))) g.FillPath(b, path);
                }
                else if (gradient)
                {
                    // accent, brighter toward the right, a soft highlight on top
                    int lift = down ? -18 : hover ? 16 : 0;
                    Color a = Shift(Ui.Accent, lift), b2 = Shift(Brand.Mix(Ui.Accent, Ui.AccentHi, 0.55f), lift);
                    using (var lg = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), a, b2, LinearGradientMode.Horizontal))
                        g.FillPath(lg, path);
                    using (var sheen = new LinearGradientBrush(new RectangleF(0, 0, Width, Height / 2f + 1),
                               Color.FromArgb(48, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                    {
                        var clip = g.Clip;
                        g.SetClip(path);
                        g.FillRectangle(sheen, 0, 0, Width, Height / 2f + 1);
                        g.Clip = clip;
                    }
                }
                else if (fill.A > 0) using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != Color.Empty) using (var p = new Pen(border)) g.DrawPath(p, path);
                if (Focused && ShowFocusCues) using (var p = new Pen(Ui.AccentHi, 1.5f)) g.DrawPath(p, path);
            }

            var rect = ClientRectangle;
            if (!string.IsNullOrEmpty(Glyph) && string.IsNullOrEmpty(Text))
            {
                Ui.DrawText(g, Glyph, Ui.Icon, fg, rect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else if (!string.IsNullOrEmpty(Glyph))
            {
                Size ts = TextRenderer.MeasureText(Text, Font);
                int iw = Ui.S(16), gap = Ui.S(7);
                int x = (Width - (iw + gap + ts.Width)) / 2;
                Ui.DrawText(g, Glyph, Ui.IconSmall, fg, new Rectangle(x, 0, iw, Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                Ui.DrawText(g, Text, Font, fg, new Rectangle(x + iw + gap, 0, ts.Width + 4, Height), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            }
            else
            {
                Ui.DrawText(g, Text, Font, fg, rect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>Single-line input with a rounded border and placeholder text.</summary>
    internal class TextField : Control
    {
        public readonly TextBox Box = new TextBox();
        string placeholder = "";
        bool focused;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        public TextField(string placeholder)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Bg;
            Height = Ui.S(34);
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Ui.Surface;
            Box.ForeColor = Ui.Text;
            Box.Font = Ui.Body;
            Box.GotFocus += delegate { focused = true; Invalidate(); };
            Box.LostFocus += delegate { focused = false; Invalidate(); };
            Box.HandleCreated += delegate { SendMessage(Box.Handle, 0x1501, new IntPtr(1), this.placeholder); };
            Controls.Add(Box);
            Placeholder = placeholder;
            Cursor = Cursors.IBeam;
        }

        public string Placeholder
        {
            get { return placeholder; }
            set
            {
                placeholder = value ?? "";
                if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, new IntPtr(1), placeholder);
            }
        }

        Control trailing;
        /// <summary>A small button inside the right end of the box.</summary>
        public Control Trailing
        {
            get { return trailing; }
            set { trailing = value; Controls.Add(value); PerformLayout(); }
        }

        public override string Text { get { return Box.Text; } set { Box.Text = value; } }
        public bool Password { get { return Box.UseSystemPasswordChar; } set { Box.UseSystemPasswordChar = value; } }

        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Box.Focus(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = Ui.S(10);
            Box.Location = new Point(pad, (Height - Box.PreferredHeight) / 2 + 1);
            Box.Width = Width - pad * 2;
            if (trailing == null) return;
            trailing.Location = new Point(Width - trailing.Width - Ui.S(4), (Height - trailing.Height) / 2);
            Box.Width = Math.Max(0, trailing.Left - Ui.S(4) - pad);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            using (var bg = new SolidBrush(Parent != null ? Parent.BackColor : Ui.Bg)) g.FillRectangle(bg, ClientRectangle);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Ui.Round(r, Ui.Sf(6)))
            using (var b = new SolidBrush(Ui.Surface))
            using (var p = new Pen(focused ? Ui.Accent : Ui.Line))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
        }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ui.Text : Ui.Faint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Ui.Muted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            Ui.DrawText(e.Graphics, Ui.GCheck, Ui.IconSmall, Ui.AccentHi, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var p = new Pen(Ui.Line)) e.Graphics.DrawLine(p, Ui.S(8), y, e.Item.Width - Ui.S(8), y);
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Ui.Raised; } }
            public override Color MenuBorder { get { return Ui.LineStrong; } }
            public override Color MenuItemBorder { get { return Ui.PillLine; } }
            public override Color MenuItemSelected { get { return Ui.Hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Ui.Hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Ui.Hover; } }
            public override Color MenuItemPressedGradientBegin { get { return Ui.Hover; } }
            public override Color MenuItemPressedGradientEnd { get { return Ui.Hover; } }
            public override Color ImageMarginGradientBegin { get { return Ui.Raised; } }
            public override Color ImageMarginGradientMiddle { get { return Ui.Raised; } }
            public override Color ImageMarginGradientEnd { get { return Ui.Raised; } }
            public override Color CheckBackground { get { return Ui.Raised; } }
            public override Color CheckSelectedBackground { get { return Ui.Hover; } }
            public override Color CheckPressedBackground { get { return Ui.Hover; } }
            public override Color SeparatorDark { get { return Ui.Line; } }
            public override Color SeparatorLight { get { return Ui.Line; } }
        }
    }

    /// <summary>Small dark message box that matches the rest of the app.</summary>
    internal static class Dialog
    {
        public static DialogResult Show(IWin32Window owner, string title, string message, string okText = "OK", string cancelText = null, string thirdText = null)
        {
            using (var f = new BaseForm())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                int w = Ui.S(420);
                var msg = new Label { Text = message, UseMnemonic = false, ForeColor = Ui.Text, Font = Ui.Body, Location = new Point(Ui.S(20), Ui.S(18)), MaximumSize = new Size(w - Ui.S(40), 0), AutoSize = true };
                f.Controls.Add(msg);
                int y = msg.PreferredHeight + Ui.S(40);
                f.ClientSize = new Size(w, y + Ui.S(52));

                int x = w - Ui.S(20);
                FlatButton ok = Add(f, okText, ButtonKind.Primary, DialogResult.OK, ref x, y);
                f.AcceptButton = ok;
                if (cancelText != null) f.CancelButton = Add(f, cancelText, ButtonKind.Secondary, DialogResult.Cancel, ref x, y);
                if (thirdText != null) Add(f, thirdText, ButtonKind.Secondary, DialogResult.No, ref x, y);
                if (cancelText == null) f.CancelButton = ok;
                return f.ShowDialog(owner);
            }
        }

        static FlatButton Add(Form f, string text, ButtonKind kind, DialogResult r, ref int right, int y)
        {
            var b = new FlatButton(text, kind) { DialogResult = r };
            b.Width = Math.Max(Ui.S(84), TextRenderer.MeasureText(text, Ui.Body).Width + Ui.S(28));
            b.Location = new Point(right - b.Width, y);
            right -= b.Width + Ui.S(8);
            f.Controls.Add(b);
            return b;
        }

        /// <summary>Two-column list: key combos drawn as keycaps on the left, what they do on the right.</summary>
        public static void Shortcuts(IWin32Window owner, string[][] rows, string footer)
        {
            using (var f = new BaseForm())
            {
                f.Text = "Keyboard shortcuts";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                int rowH = Ui.S(38), top = Ui.S(16), w = Ui.S(460);
                int footH = footer == null ? 0 : TextRenderer.MeasureText(footer, Ui.Small, new Size(w - Ui.S(40), 0), TextFormatFlags.WordBreak).Height + Ui.S(16);
                f.ClientSize = new Size(w, top + rows.Length * rowH + footH + Ui.S(64));
                f.Paint += (s, e) =>
                {
                    var g = e.Graphics;
                    Ui.Smooth(g);
                    for (int i = 0; i < rows.Length; i++)
                    {
                        int y = top + i * rowH, x = Ui.S(20);
                        foreach (string key in rows[i][0].Split('+'))
                        {
                            string k = key.Trim();
                            int kw = Math.Max(Ui.S(28), TextRenderer.MeasureText(k, Ui.Small).Width + Ui.S(14));
                            var r = new RectangleF(x, y + Ui.S(6), kw, Ui.S(24));
                            using (var path = Ui.Round(r, Ui.Sf(5)))
                            using (var b = new SolidBrush(Ui.Surface))
                            using (var p = new Pen(Ui.LineStrong))
                            {
                                g.FillPath(b, path);
                                g.DrawPath(p, path);
                            }
                            Ui.DrawText(g, k, Ui.Small, Ui.Text, Rectangle.Round(r), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                            x += kw + Ui.S(5);
                        }
                        Ui.DrawText(g, rows[i][1], Ui.Body, Ui.Muted, new Rectangle(Ui.S(232), y, w - Ui.S(250), rowH), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                    if (footer != null)
                    {
                        int fy = top + rows.Length * rowH + Ui.S(10);
                        using (var p = new Pen(Ui.Line)) g.DrawLine(p, Ui.S(20), fy - Ui.S(4), w - Ui.S(20), fy - Ui.S(4));
                        Ui.DrawText(g, footer, Ui.Small, Ui.Muted, new Rectangle(Ui.S(20), fy + Ui.S(6), w - Ui.S(40), footH), TextFormatFlags.WordBreak);
                    }
                };
                int x0 = w - Ui.S(20);
                var ok = Add(f, "Got it", ButtonKind.Primary, DialogResult.OK, ref x0, f.ClientSize.Height - Ui.S(48));
                f.AcceptButton = ok;
                f.CancelButton = ok;
                f.ShowDialog(owner);
            }
        }

        /// <param name="better">Looked up in the background; its answer replaces the starting text unless the user has typed.</param>
        public static string Ask(IWin32Window owner, string title, string label, string value, Func<string> better = null)
        {
            using (var f = new BaseForm())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(Ui.S(380), Ui.S(150));
                var l = new Label { Text = label, UseMnemonic = false, AutoSize = true, ForeColor = Ui.Muted, Location = new Point(Ui.S(20), Ui.S(18)) };
                var tb = new TextField("") { Location = new Point(Ui.S(20), Ui.S(42)), Width = Ui.S(340) };
                tb.Text = value;
                int x = Ui.S(360);
                f.Controls.AddRange(new Control[] { l, tb });
                f.AcceptButton = Add(f, "Save", ButtonKind.Primary, DialogResult.OK, ref x, Ui.S(100));
                f.CancelButton = Add(f, "Cancel", ButtonKind.Secondary, DialogResult.Cancel, ref x, Ui.S(100));
                f.Shown += delegate
                {
                    tb.Box.Focus(); tb.Box.SelectAll();
                    if (better == null) return;
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        string found = better();
                        if (string.IsNullOrEmpty(found)) return;
                        try { f.BeginInvoke((Action)(() => { if (!f.IsDisposed && tb.Text == value) { tb.Text = found; tb.Box.SelectAll(); } })); }
                        catch (InvalidOperationException) { } // already closed
                    });
                };
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
