using System;
using System.Collections.Generic;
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

        int hover = -1;
        readonly int rowH = Ui.S(54);
        readonly FlatButton emptyAdd = new FlatButton("Add account", ButtonKind.Secondary) { Glyph = Ui.GAdd };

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
        }

        public List<Account> Items { get { return items; } }

        public void SetItems(List<Account> list)
        {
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
            emptyAdd.Location = new Point((ClientSize.Width - emptyAdd.Width) / 2, Ui.S(90));
        }

        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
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
            if (e.Button == MouseButtons.Left && e.Clicks == 1)
            {
                if (!Checked.Remove(a.UserId)) Checked.Add(a.UserId);
                Invalidate();
                if (CheckedChanged != null) CheckedChanged();
            }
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
                if (!Checked.Remove(a.UserId)) Checked.Add(a.UserId);
                Invalidate();
                if (CheckedChanged != null) CheckedChanged();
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
                Ui.DrawText(g, "No accounts yet", Ui.BodyBold, Ui.Text, new Rectangle(0, Ui.S(30), Width, Ui.S(24)), TextFormatFlags.HorizontalCenter);
                Ui.DrawText(g, "Sign in with any Roblox account.", Ui.Small, Ui.Muted, new Rectangle(0, Ui.S(54), Width, Ui.S(24)), TextFormatFlags.HorizontalCenter);
                return;
            }
            Ui.Smooth(g);
            int w = ClientSize.Width;
            for (int i = 0; i < items.Count; i++)
            {
                int y = i * rowH + AutoScrollPosition.Y;
                if (y + rowH < e.ClipRectangle.Top || y > e.ClipRectangle.Bottom) continue;
                DrawRow(g, items[i], new Rectangle(Ui.S(6), y + Ui.S(2), w - Ui.S(12), rowH - Ui.S(4)), i == hover);
            }
        }

        void DrawRow(Graphics g, Account a, Rectangle r, bool hot)
        {
            bool on = Checked.Contains(a.UserId);
            if (hot || on)
                using (var path = Ui.Round(r, Ui.Sf(8)))
                {
                    using (var b = new SolidBrush(hot ? Ui.Raised : Ui.Surface)) g.FillPath(b, path);
                    if (on) using (var p = new Pen(Color.FromArgb(hot ? 120 : 80, Ui.Accent))) g.DrawPath(p, path);
                }

            // tick box
            int cb = Ui.S(16);
            var box = new RectangleF(r.X + Ui.S(10), r.Y + (r.Height - cb) / 2f, cb, cb);
            using (var path = Ui.Round(box, Ui.Sf(4)))
            {
                if (on)
                {
                    if (Brand.Matte) using (var b = new SolidBrush(Ui.Accent)) g.FillPath(b, path);
                    else using (var b = new LinearGradientBrush(box, Ui.Accent, Ui.AccentHi, LinearGradientMode.ForwardDiagonal)) g.FillPath(b, path);
                    Ui.DrawText(g, Ui.GCheck, Ui.IconSmall, Ui.OnAccent, Rectangle.Round(box), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else using (var p = new Pen(Ui.LineStrong, Ui.Sf(1.4f))) g.DrawPath(p, path);
            }

            // headshot
            int av = Ui.S(34);
            var ar = new Rectangle(r.X + Ui.S(36), r.Y + (r.Height - av) / 2, av, av);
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
                    Ui.DrawText(g, initial, Ui.BodyBold, Ui.Muted, ar, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }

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
