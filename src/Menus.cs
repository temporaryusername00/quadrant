using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>One line of a menu: an icon (or a small picture of a grid), the text, and a value or a switch at the right end.</summary>
    internal class MenuRow : ToolStripMenuItem
    {
        public string Glyph;
        /// <summary>Columns and rows of the grid picture. Empty = none.</summary>
        public Size Cells;

        /// <summary>Closes or removes something: drawn in red.</summary>
        public bool Danger;

        public MenuRow(string text) : base(text) { }

        /// <summary>Muted text at the right end.</summary>
        public string Value { get { return ShortcutKeyDisplayString; } set { ShortcutKeyDisplayString = value; } }

    }

    /// <summary>Builds the app's menus, and rounds the corners of its popups.</summary>
    internal static class Menus
    {
        public const string Trash = "\uE74D", Rename = "\uE8AC", Copy = "\uE8C8", Link = "\uE71B", Folder = "\uE8B7", Open = "\uE8A7",
            BringIn = "\uE896", Clock = "\uE916", Tip = "\uE82F", People = "\uE716", Bolt = "\uE945", Stack = "\uE81E";

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Windows 11 rounds the corners and draws the border itself. Elsewhere popups draw a square border.</summary>
        public static bool Rounded { get; private set; }

        public static void Round(IntPtr h)
        {
            int round = 2, line = Ui.LineStrong.R | (Ui.LineStrong.G << 8) | (Ui.LineStrong.B << 16);
            Rounded = DwmSetWindowAttribute(h, 33, ref round, 4) == 0;
            DwmSetWindowAttribute(h, 34, ref line, 4);
        }

        public static void Style(ToolStripDropDown m)
        {
            m.Renderer = new DarkMenuRenderer();
            m.BackColor = Ui.Raised;
            m.HandleCreated += delegate { Round(m.Handle); };
            int slide = 0;
            m.Opening += delegate { Appear.Prepare(m); };
            m.Opened += delegate
            {
                slide = m.Bottom <= Cursor.Position.Y + Ui.S(4) ? Ui.S(8) : -Ui.S(8); // out of what was clicked, also when it opens upwards
                Appear.Go(m, slide);
            };
            m.Closing += (s, e) => { if (!e.Cancel && m.Visible) Ghost.Leave(m.Handle); };
        }

        /// <summary>Room above the first line and below the last (the framework ignores a menu's own padding).</summary>
        static void Room(ToolStripDropDown m)
        {
            for (int i = 0; i < m.Items.Count; i++)
                m.Items[i].Margin = new Padding(0, i == 0 ? Ui.S(5) : 0, 0, i == m.Items.Count - 1 ? Ui.S(5) : 0);
        }

        public static ContextMenuStrip New()
        {
            var m = new ContextMenuStrip { Font = Ui.Body, ForeColor = Ui.Text };
            Fit(m);
            m.LayoutStyle = ToolStripLayoutStyle.Table;
            m.Opening += delegate { Room(m); };

            return m;
        }

        static void Fit(ToolStripDropDownMenu m)
        {
            Style(m);
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;

        }

        public static MenuRow Add(ToolStripItemCollection items, string glyph, string text, Action onClick, bool isChecked = false, bool enabled = true)
        {
            var it = new MenuRow(text)
            {
                Glyph = glyph,
                Checked = isChecked,
                Enabled = enabled,
                ForeColor = enabled ? Ui.Text : Ui.Faint,
                Padding = new Padding(0, Ui.S(7), Ui.S(8), Ui.S(7))
            };
            if (onClick != null) it.Click += delegate { onClick(); };
            items.Add(it);
            return it;
        }

        /// <summary>A line that closes or removes something.</summary>
        public static MenuRow AddDanger(ToolStripItemCollection items, string glyph, string text, Action onClick, bool enabled = true)
        {
            var it = Add(items, glyph, text, onClick, false, enabled);
            it.Danger = true;
            return it;
        }

        public static void Line(ToolStripItemCollection items) { items.Add(new ToolStripSeparator()); }

        /// <summary>Call once the submenu has its lines.</summary>
        public static void StyleSubmenu(ToolStripMenuItem item)
        {
            Fit((ToolStripDropDownMenu)item.DropDown);
            Room(item.DropDown);
        }

        /// <summary>Shows the menu below a button, right edges lined up.</summary>
        public static void Below(ToolStripDropDown m, Control b, int gap)
        {
            if (m is ToolStripDropDownMenu) Room(m); // before measuring
            m.Show(b, new Point(b.Width - m.PreferredSize.Width, b.Height + Ui.S(gap)));
        }

        /// <summary>An on/off switch, right-aligned and centered in the space given. on: 0 = off, 1 = on, between = on its way.</summary>
        public static void DrawSwitch(Graphics g, RectangleF at, float on)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Ui.Sf(32), h = Ui.Sf(18), k = Ui.Sf(10), edge = (h - k) / 2;
            var track = new RectangleF(at.Right - w, at.Y + (at.Height - h) / 2f, w, h);
            using (var path = Ui.Round(track, h / 2f))
            {
                if (on < 1) using (var p = new Pen(Ui.LineStrong, Ui.Sf(1.4f))) g.DrawPath(p, path);
                if (on > 0) using (var b = new SolidBrush(Color.FromArgb((int)(255 * on), Ui.Accent))) g.FillPath(b, path);
            }
            using (var b = new SolidBrush(Brand.Mix(Ui.Muted, Ui.OnAccent, on)))
                g.FillEllipse(b, track.X + edge + (track.Width - edge * 2 - k) * on, track.Y + edge, k, k);
            g.SmoothingMode = old;
        }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        Levels lit; // the highlight, line by line

        public DarkMenuRenderer() { RoundedEdges = false; }

        float LitOf(ToolStripItem i)
        {
            if (lit == null) lit = new Levels(i.Owner, 110);
            return lit.Of(i, i.Enabled && (i.Selected || i.Pressed));
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Ui.Raised); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (Menus.Rounded) return;
            using (var p = new Pen(Ui.LineStrong)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        /// <summary>How wide a line really shows: the framework makes it a little wider than its menu.</summary>
        static int Shown(ToolStripItem i) { return i.Owner == null ? i.Width : Math.Min(i.Width, i.Owner.Width - i.Bounds.X); }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var row = e.Item as MenuRow;
            bool picked = row != null && row.Checked && !row.Cells.IsEmpty;
            float on = LitOf(e.Item);
            if (on == 0 && !picked) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = Brand.Mix(picked ? Ui.Pill : Ui.Raised, row != null && row.Danger ? Brand.Mix(Ui.Raised, Ui.Red, 0.2f) : Ui.Hover, on);
            using (var path = Ui.Round(new RectangleF(Ui.S(5), 0, Shown(e.Item) - Ui.S(10), e.Item.Height - 1), Ui.Sf(6)))
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
            g.SmoothingMode = SmoothingMode.None;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var row = e.Item as MenuRow;
            bool on = e.Item.Enabled;
            var t = e.TextRectangle;
            if (row != null && e.Text != row.Text) // the right end
            {
                var end = new Rectangle(0, 0, Shown(row) - Ui.S(10), row.Height);
                Ui.DrawText(e.Graphics, row.Value, row.Font, on ? Ui.Muted : Ui.Faint, end, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                return;
            }
            e.TextRectangle = t = new Rectangle(t.X, 0, t.Width, e.Item.Height); // centered like the icon
            e.TextColor = !on ? Ui.Faint : row != null && row.Danger ? Ui.Red : Ui.Text;
            base.OnRenderItemText(e);
            if (row == null) return;

            // the framework leaves the value out on lines that open a submenu
            if (row.HasDropDownItems && !string.IsNullOrEmpty(row.Value))
                Ui.DrawText(e.Graphics, row.Value, row.Font, Ui.Muted, t, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            var left = new Rectangle(Ui.S(9), 0, e.TextRectangle.X - Ui.S(9), row.Height);
            if (!row.Cells.IsEmpty) DrawCells(e.Graphics, left, row.Cells, row.Checked ? Ui.AccentHi : Ui.Muted);
            else if (row.Glyph != null && !row.Checked)
                Ui.DrawText(e.Graphics, row.Glyph, Ui.Icon, !on ? Ui.Faint : row.Danger ? Ui.Red : Brand.Mix(Ui.Muted, Ui.Text, LitOf(row)), left,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>A small picture of the grid: as many blocks across and down as the layout has.</summary>
        static void DrawCells(Graphics g, Rectangle r, Size n, Color c)
        {
            int w = Ui.S(20), h = Ui.S(15), gap = Math.Max(1, Ui.S(1));
            float cw = (w - gap * (n.Width - 1)) / (float)n.Width, ch = (h - gap * (n.Height - 1)) / (float)n.Height;
            float x0 = r.X + (r.Width - w) / 2f - Ui.S(1), y0 = r.Y + (r.Height - h) / 2f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(c))
                for (int y = 0; y < n.Height; y++)
                    for (int x = 0; x < n.Width; x++)
                        using (var path = Ui.Round(new RectangleF(x0 + x * (cw + gap), y0 + y * (ch + gap), cw, ch), Ui.Sf(1)))
                            g.FillPath(b, path);
            g.SmoothingMode = SmoothingMode.None;
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            var g = e.Graphics;
            float x = e.ArrowRectangle.X + e.ArrowRectangle.Width / 2f, y = e.Item.Height / 2f, a = Ui.Sf(3.5f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(e.Item.Enabled ? Ui.Muted : Ui.Faint, Ui.Sf(1.4f))) g.DrawLines(p, new[] { new PointF(x - a / 2, y - a), new PointF(x + a / 2, y), new PointF(x - a / 2, y + a) });
            g.SmoothingMode = SmoothingMode.None;
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var row = e.Item as MenuRow;
            if (row != null && !row.Cells.IsEmpty) return;
            var r = e.ImageRectangle;
            Ui.DrawText(e.Graphics, Ui.GCheck, Ui.IconSmall, Ui.AccentHi, new Rectangle(r.X - 2, 0, r.Width + 4, e.Item.Height),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var p = new Pen(Ui.Line)) e.Graphics.DrawLine(p, Ui.S(14), y, Shown(e.Item) - Ui.S(14), y);
        }
    }

    /// <summary>Tooltips in the app's colors.</summary>
    internal class DarkTip : ToolTip
    {
        /// <summary>Notices when the tip's window comes up and goes away: Windows doesn't tell.</summary>
        class Watch : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x46 /* WINDOWPOSCHANGING */ && Native.IsWindowVisible(Handle) &&
                    (System.Runtime.InteropServices.Marshal.ReadInt32(m.LParam, IntPtr.Size * 2 + 16) & 0x80 /* HIDEWINDOW */) != 0) Ghost.Leave(Handle);
                base.WndProc(ref m);
            }
        }

        readonly Watch watch = new Watch();
        Glide glide;

        /// <summary>It is about to show.</summary>
        void Soften(Control on)
        {
            var p = typeof(ToolTip).GetProperty("Handle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (p == null || on == null) return;
            var h = (IntPtr)p.GetValue(this, null);
            if (watch.Handle != h) { watch.ReleaseHandle(); watch.AssignHandle(h); }
            if (glide != null) glide.Dispose();
            glide = null;
            if (!Ui.Motion || Native.IsWindowVisible(h)) { Native.SetAlpha(h, 1); return; }
            Native.SetAlpha(h, 0);
            glide = new Glide(on, 130, delegate { if (watch.Handle == h) Native.SetAlpha(h, glide.Value); });
            glide.Go(1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { watch.ReleaseHandle(); if (glide != null) glide.Dispose(); }
            base.Dispose(disposing);
        }

        public DarkTip()
        {
            OwnerDraw = true;
            UseAnimation = UseFading = false;
            Popup += (s, e) =>
            {
                Soften(e.AssociatedControl);
                var t = TextRenderer.MeasureText(GetToolTip(e.AssociatedControl), Ui.Small);
                // text given to Show() isn't kept by GetToolTip: the system's own size fits it
                e.ToolTipSize = t.Width == 0 ? new Size(e.ToolTipSize.Width + Ui.S(12), e.ToolTipSize.Height + Ui.S(8)) : new Size(t.Width + Ui.S(14), t.Height + Ui.S(10));
            };
            Draw += (s, e) =>
            {
                e.Graphics.Clear(Ui.Raised);
                using (var p = new Pen(Ui.LineStrong)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                Ui.DrawText(e.Graphics, e.ToolTipText, Ui.Small, Ui.Text, e.Bounds, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }
    }
}
