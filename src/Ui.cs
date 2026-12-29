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

        /// <summary>Whether things may fade and slide (the Animations setting).</summary>
        public static bool Motion = true;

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
            var b = f as BaseForm;
            int cap = ColorRef(Bg), txt = ColorRef(b != null && b.QuietTitle ? Bg : Text), border = ColorRef(f.MaximizeBox ? Bg : LineStrong);
            DwmSetWindowAttribute(f.Handle, 35, ref cap, 4);          // caption color
            DwmSetWindowAttribute(f.Handle, 36, ref txt, 4);          // caption text color
            DwmSetWindowAttribute(f.Handle, 34, ref border, 4);       // border color
        }

        public static void DarkScrollbars(Control c)
        {
            if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            else c.HandleCreated += delegate { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); };
        }
    }

    /// <summary>Base form: one flat background color, matching title bar, no auto scaling surprises.</summary>
    internal class BaseForm : Form
    {
        /// <summary>Leaves the text out of the title bar (it is still the window's name).</summary>
        public bool QuietTitle;

        /// <summary>Fades in when it opens and out when it closes.</summary>
        public bool Soft;
        bool up; // has been shown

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
            if (Soft && !up) Appear.Prepare(this);
        }

        protected override void OnShown(EventArgs e)
        {
            up = true;
            if (Soft) Appear.Go(this, Ui.S(8));
            base.OnShown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (Soft && Visible && Owner != null) Ghost.Leave(Handle);
            base.OnFormClosed(e);
        }
    }

    internal enum ButtonKind { Primary, Secondary, Ghost, Icon, Danger }

    /// <summary>Flat, rounded, custom painted button.</summary>
    internal class FlatButton : Control, IButtonControl
    {
        public ButtonKind Kind = ButtonKind.Secondary;
        public string Glyph;
        public int Radius = 6;
        /// <summary>Lit up: this is the one in use.</summary>
        public bool On;
        /// <summary>A main button without the shine, for inside another control.</summary>
        public bool Calm;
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
            levels = new Levels(this);
        }

        readonly Levels levels;
        protected override void Dispose(bool disposing) { if (disposing) levels.Dispose(); base.Dispose(disposing); }

        /// <summary>0 to 1: how far the mouse-over look is in.</summary>
        protected float Heat { get { return levels.Of("hover", hover); } }
        /// <summary>0 to 1: how far it is lit up.</summary>
        protected float Lit { get { return levels.Of("on", On); } }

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
            float heat = Heat, lit = Lit;
            switch (Kind)
            {
                case ButtonKind.Primary:
                    gradient = Enabled;
                    fill = Ui.Raised;
                    fg = Enabled ? Ui.OnAccent : Ui.Faint;
                    border = Enabled ? Color.FromArgb(150 + (int)(60 * heat), Brand.Mix(Ui.AccentHi, Color.White, 0.4f)) : Ui.Line;
                    if ((Brand.Matte || Calm) && Enabled) border = Color.Empty;
                    break;
                case ButtonKind.Danger:
                    fill = Shift(Color.FromArgb(200, 48, 70), down ? -18 : (int)(16 * heat));
                    fg = Color.White;
                    break;
                case ButtonKind.Secondary:
                    fill = down ? Ui.Raised : Brand.Mix(Ui.Surface, Ui.Pill, Math.Max(heat, lit));
                    fg = Enabled ? Ui.Text : Ui.Faint;
                    border = Brand.Mix(Brand.Mix(Ui.Line, Ui.PillLine, heat), Ui.Accent, lit);
                    break;
                default:
                    fill = down ? Ui.Raised : Color.FromArgb((int)(255 * heat), Ui.Pill);
                    fg = !Enabled ? Ui.Faint : Brand.Mix(Brand.Mix(Ui.Muted, Ui.Text, down ? 1 : heat), Ui.AccentHi, lit);
                    if (heat > 0) border = Color.FromArgb((int)(255 * heat), Ui.PillLine);
                    break;
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Ui.Round(r, Ui.Sf(Radius)))
            {
                if (gradient && (Brand.Matte || Calm))
                {
                    // matte: one flat accent fill, a touch lighter on hover and darker when pressed
                    using (var b = new SolidBrush(Shift(Ui.Accent, down ? -18 : (int)(14 * heat)))) g.FillPath(b, path);
                }
                else if (gradient)
                {
                    // accent, brighter toward the right, a soft highlight on top
                    int lift = down ? -18 : (int)(16 * heat);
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
            levels = new Levels(this);
        }

        readonly Levels levels;
        protected override void Dispose(bool disposing) { if (disposing) levels.Dispose(); base.Dispose(disposing); }

        public string Placeholder
        {
            get { return placeholder; }
            set
            {
                placeholder = value ?? "";
                if (Box.IsHandleCreated) SendMessage(Box.Handle, 0x1501, new IntPtr(1), placeholder);
            }
        }

        bool wrong;
        /// <summary>Red border: what was typed can't be used.</summary>
        public bool Wrong { get { return wrong; } set { wrong = value; Invalidate(); } }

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
            using (var p = new Pen(Brand.Mix(Brand.Mix(Ui.Line, Ui.Accent, levels.Of("focus", focused)), Ui.Red, levels.Of("wrong", wrong))))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
        }
    }
}
