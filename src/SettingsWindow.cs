using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The settings window: sections on the left, the chosen section's lines on the right.
    /// It only shows and lays out things; MainForm.Settings.cs fills it and does the work. Every change applies right away.
    /// </summary>
    internal class SettingsWindow : BaseForm
    {
        readonly SideList side = new SideList { AccessibleName = "Sections" };
        readonly List<SettingsPage> pages = new List<SettingsPage>();

        public SettingsWindow()
        {
            Text = "Settings";
            QuietTitle = Soft = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true; // clicking a running game would bury it, with the app behind waiting for it to close
            ClientSize = new Size(Ui.S(780), Ui.S(400));
            side.SetBounds(0, 0, Ui.S(196), ClientSize.Height);
            side.Picked += Open;
            Controls.Add(side);
        }

        public SettingsPage AddPage(string glyph, string title)
        {
            var p = new SettingsPage(title) { Visible = false };
            p.SetBounds(side.Right, 0, ClientSize.Width - side.Width, ClientSize.Height);
            pages.Add(p);
            Controls.Add(p);
            side.Add(glyph, title);
            return p;
        }

        public void Open(int i)
        {
            if (side.Chosen != i) Ghost.Blend(pages[side.Chosen], 160);
            side.Chosen = i;
            pages[i].Visible = true;
            for (int k = 0; k < pages.Count; k++) if (k != i) pages[k].Visible = false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }
    }

    /// <summary>One section: a headline over a card, each line with a title, a short note, and its control at the right end.</summary>
    internal class SettingsPage : Panel
    {
        class Line { public string Title, Note; public Control End; public bool Warn; }
        readonly List<Line> lines = new List<Line>();

        static int Pad { get { return Ui.S(24); } }
        static int Inset { get { return Ui.S(18); } }
        static int HeadH { get { return Ui.S(64); } }
        static int LineH { get { return Ui.S(74); } }

        public SettingsPage(string title)
        {
            Text = title;
            BackColor = Ui.Bg;
            DoubleBuffered = true;
        }

        /// <param name="end">The switch, choice or button at the right end. Its name for screen readers is the title.</param>
        public T Add<T>(string title, string note, T end) where T : Control
        {
            if (end != null)
            {
                if (!(end is FlatButton)) end.AccessibleName = title;
                end.AccessibleDescription = note;
                Controls.Add(end);
            }
            lines.Add(new Line { Title = title, Note = note, End = end });
            PerformLayout();
            return end;
        }

        /// <summary>Changes the small text on the line this control belongs to.</summary>
        public void Note(Control end, string note, bool warn = false)
        {
            var l = lines.First(x => x.End == end);
            if (l.Note == note && l.Warn == warn) return;
            l.Note = note;
            l.Warn = warn;
            end.AccessibleDescription = note;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].End != null)
                    lines[i].End.Location = new Point(Width - Pad - Inset - lines[i].End.Width, HeadH + i * LineH + (LineH - lines[i].End.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            int nudge = Ui.S(3); // text starts a little inside its rectangle
            Ui.DrawText(g, Text, Ui.Title, Ui.Text, new Rectangle(Pad - nudge, Ui.S(6), Width - Pad * 2, HeadH - Ui.S(12)), TextFormatFlags.VerticalCenter);

            var card = new RectangleF(Pad + 0.5f, HeadH + 0.5f, Width - Pad * 2 - 1, lines.Count * LineH - 1);
            using (var path = Ui.Round(card, Ui.Sf(10)))
            using (var b = new SolidBrush(Ui.Surface))
            using (var p = new Pen(Ui.Line)) { g.FillPath(b, path); g.DrawPath(p, path); }

            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                int top = HeadH + i * LineH, x = Pad + Inset;
                int w = Width - Pad - Inset - x - (l.End != null ? l.End.Width + Ui.S(16) : 0);
                if (i > 0) using (var p = new Pen(Ui.Line)) g.DrawLine(p, x, top, Width - Pad - Inset, top);

                // title and note (one or two lines) sit in the middle together
                var wrap = TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                int th = TextRenderer.MeasureText(l.Title, Ui.BodyBold).Height, one = TextRenderer.MeasureText("X", Ui.Small).Height;
                int nh = Math.Min(one * 2, TextRenderer.MeasureText(l.Note, Ui.Small, new Size(w, 0), wrap).Height);
                int y = top + (LineH - th - Ui.S(2) - nh) / 2;
                Ui.DrawText(g, l.Title, Ui.BodyBold, Ui.Text, new Rectangle(x - nudge, y, w, th), TextFormatFlags.EndEllipsis);
                Ui.DrawText(g, l.Note, Ui.Small, l.Warn ? Ui.Red : Ui.Muted, new Rectangle(x - nudge, y + th + Ui.S(2), w, nh), wrap);
            }
        }
    }

    /// <summary>A number on its way from one value to another, for small movements. Jumps when animations are off.</summary>
    internal class Glide : IDisposable
    {
        readonly FrameTimer timer;
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        readonly Action moved;
        readonly int ms;
        float from, to;

        public float Value { get; private set; }

        public Glide(Control on, int ms, Action moved)
        {
            timer = new FrameTimer(on);
            this.ms = ms;
            this.moved = moved;
            timer.Tick += delegate
            {
                float t = Math.Min(1f, (float)clock.Elapsed.TotalMilliseconds / this.ms);
                Value = from + (to - from) * (1 - (1 - t) * (1 - t) * (1 - t));
                if (t >= 1) timer.Stop();
                this.moved();
            };
        }

        public void Go(float target, bool jump = false)
        {
            from = Value;
            to = target;
            if (jump || !Ui.Motion) { timer.Stop(); Value = target; moved(); return; }
            clock.Restart();
            timer.Start();
        }

        public void Dispose() { timer.Dispose(); }
    }

    /// <summary>Base of the small painted controls below: can be tabbed to, transparent, repaints with the focus.</summary>
    internal abstract class PaintedControl : Control
    {
        protected PaintedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Ui.Body;
            Cursor = Cursors.Hand;
            TabStop = true;
            Heat = new Levels(this);
        }

        /// <summary>What is under the mouse, for the soft highlights.</summary>
        protected readonly Levels Heat;
        protected override void Dispose(bool disposing) { if (disposing) Heat.Dispose(); base.Dispose(disposing); }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        /// <summary>-1 or 1 for an arrow key, otherwise 0.</summary>
        protected static int Arrow(Keys k) { return k == Keys.Left || k == Keys.Up ? -1 : k == Keys.Right || k == Keys.Down ? 1 : 0; }

        protected void FocusRing(Graphics g, RectangleF r, float radius)
        {
            if (!Focused || !ShowFocusCues) return;
            using (var path = Ui.Round(r, radius))
            using (var p = new Pen(Ui.AccentHi, 1.5f)) g.DrawPath(p, path);
        }
    }

    /// <summary>An on/off switch whose knob slides across.</summary>
    internal class SwitchBox : PaintedControl
    {
        readonly Glide knob;
        bool on;

        /// <summary>The person flipped it (not raised when set from code).</summary>
        public Action<bool> Flipped;

        public SwitchBox(bool on)
        {
            Size = new Size(Ui.S(40), Ui.S(26));
            knob = new Glide(this, 150, Invalidate);
            this.on = on;
            knob.Go(on ? 1 : 0, true);
        }

        public bool On { get { return on; } }

        void Flip()
        {
            on = !on;
            if (Flipped != null) Flipped(on); // first: this may be the switch that turns movement off
            knob.Go(on ? 1 : 0);
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }

        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Flip(); base.OnMouseClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Flip(); e.Handled = true; } base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Smooth(e.Graphics);
            var r = new RectangleF(0, 0, Width - Ui.Sf(4), Height);
            Menus.DrawSwitch(e.Graphics, r, knob.Value);
            FocusRing(e.Graphics, new RectangleF(1, 1, Width - 2.5f, Height - 2.5f), Height / 2f - 1.5f);
        }

        protected override void Dispose(bool disposing) { if (disposing) knob.Dispose(); base.Dispose(disposing); }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }

        class Spoken : ControlAccessibleObject
        {
            readonly SwitchBox box;
            public Spoken(SwitchBox b) : base(b) { box = b; }
            public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
            public override AccessibleStates State { get { return base.State | (box.on ? AccessibleStates.Checked : 0); } }
            public override void DoDefaultAction() { box.Flip(); }
        }
    }

    /// <summary>A few options side by side, one of them chosen. The highlight slides to the new one.</summary>
    internal class ChoiceBar : PaintedControl
    {
        readonly string[] options;
        readonly Glide thumb;
        int chosen, hot = -1;

        public Action<int> Picked;

        public ChoiceBar(int chosen, params string[] options)
        {
            this.options = options;
            this.chosen = Math.Max(0, chosen);
            int cell = options.Max(o => TextRenderer.MeasureText(o, Ui.Body).Width) + Ui.S(16);
            Size = new Size(cell * options.Length + Ui.S(6), Ui.S(34));
            thumb = new Glide(this, 180, Invalidate);
            thumb.Go(this.chosen, true);
        }

        float CellW { get { return (Width - Ui.Sf(6)) / options.Length; } }
        int At(Point p) { return Math.Max(0, Math.Min(options.Length - 1, (int)((p.X - Ui.Sf(3)) / CellW))); }

        void Pick(int i)
        {
            if (i == chosen || i < 0 || i >= options.Length) return;
            chosen = i;
            thumb.Go(i);
            if (Picked != null) Picked(i);
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        }

        protected override bool IsInputKey(Keys k) { return Arrow(k) != 0 || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { Pick(chosen + Arrow(e.KeyCode)); base.OnKeyDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Pick(At(e.Location)); base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            var all = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Ui.Round(all, Ui.Sf(8)))
            using (var b = new SolidBrush(Ui.Bg))
            using (var p = new Pen(Ui.Line)) { g.FillPath(b, path); g.DrawPath(p, path); }
            float pad = Ui.Sf(3);
            using (var path = Ui.Round(new RectangleF(pad + thumb.Value * CellW, pad, CellW - 1, Height - pad * 2 - 1), Ui.Sf(6)))
            using (var b = new SolidBrush(Ui.Pill))
            using (var p = new Pen(Ui.PillLine)) { g.FillPath(b, path); g.DrawPath(p, path); }
            for (int i = 0; i < options.Length; i++)
                Ui.DrawText(g, options[i], Ui.Body, Brand.Mix(Ui.Muted, Ui.Text, Heat.Of(i, i == chosen || i == hot)), new Rectangle((int)(pad + i * CellW), 0, (int)CellW, Height - 1),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            FocusRing(g, all, Ui.Sf(8));
        }

        protected override void Dispose(bool disposing) { if (disposing) thumb.Dispose(); base.Dispose(disposing); }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }

        class Spoken : ControlAccessibleObject
        {
            readonly ChoiceBar bar;
            public Spoken(ChoiceBar b) : base(b) { bar = b; }
            public override AccessibleRole Role { get { return AccessibleRole.ComboBox; } }
            public override string Value { get { return bar.options[bar.chosen]; } set { } }
        }
    }

    /// <summary>The row of theme circles.</summary>
    internal class ThemeDots : PaintedControl
    {
        int hot = -1;

        public Action<string> Picked;
        /// <summary>The theme under the mouse, or null.</summary>
        public Action<string> Hovered;

        static int D { get { return Ui.S(26); } }
        static int Gap { get { return Ui.S(12); } }
        static int Edge { get { return Ui.S(6); } }     // room for the ring

        public ThemeDots() { Size = new Size(Theme.Presets.Length * (D + Gap) - Gap + Edge * 2, D + Edge * 2); }

        int At(Point p)
        {
            int i = (p.X - Edge + Gap / 2) / (D + Gap);
            return p.X < 0 || i >= Theme.Presets.Length ? -1 : i;
        }

        void Hover(int i)
        {
            if (i == hot) return;
            hot = i;
            Invalidate();
            if (Hovered != null) Hovered(i < 0 ? null : Theme.Presets[i]);
        }

        protected override bool IsInputKey(Keys k) { return Arrow(k) != 0 || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int i = Array.IndexOf(Theme.Presets, Theme.Current) + Arrow(e.KeyCode);
            if (Arrow(e.KeyCode) != 0 && i >= 0 && i < Theme.Presets.Length) Picked(Theme.Presets[i]);
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e) { Hover(At(e.Location)); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover(-1); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0) Picked(Theme.Presets[i]);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Smooth(e.Graphics);
            for (int i = 0; i < Theme.Presets.Length; i++)
                ThemePicker.DrawCircle(e.Graphics, new Rectangle(Edge + i * (D + Gap), Edge, D, D), Theme.Presets[i], Heat.Of(i, i == hot), Heat.Of(Theme.Presets[i], Theme.Presets[i] == Theme.Current));
            FocusRing(e.Graphics, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.Sf(8));
        }
    }

    /// <summary>The sections down the left side. The highlight slides to the one that is picked.</summary>
    internal class SideList : PaintedControl
    {
        readonly List<string[]> items = new List<string[]>(); // icon, name
        readonly Glide mark;
        int chosen, hot = -1;

        public event Action<int> Picked;

        public SideList() { BackColor = Ui.Bg; mark = new Glide(this, 180, Invalidate); }

        public void Add(string glyph, string text) { items.Add(new[] { glyph, text }); Invalidate(); }

        public int Chosen
        {
            get { return chosen; }
            set { bool first = !IsHandleCreated; chosen = value; AccessibleDescription = items[value][1]; mark.Go(value, first); }
        }

        static int Top0 { get { return Ui.S(64); } }
        static int RowH { get { return Ui.S(40); } }
        int At(Point p) { int i = p.Y < Top0 ? -1 : (p.Y - Top0) / RowH; return i < items.Count ? i : -1; }
        void Pick(int i) { if (i >= 0 && i < items.Count && i != chosen) Picked(i); }

        protected override bool IsInputKey(Keys k) { return Arrow(k) != 0 || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (Arrow(e.KeyCode) != 0) Pick(chosen + Arrow(e.KeyCode)); base.OnKeyDown(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Pick(At(e.Location)); base.OnMouseClick(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = At(e.Location);
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Smooth(g);
            Ui.DrawText(g, "Settings", Ui.Title, Ui.Text, new Rectangle(Ui.S(21), Ui.S(6), Width, Top0 - Ui.S(12)), TextFormatFlags.VerticalCenter);
            using (var p = new Pen(Ui.Line)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);

            Func<float, RectangleF> pill = i => new RectangleF(Ui.S(12) + 0.5f, Top0 + i * RowH + 0.5f, Width - Ui.S(24) - 1, RowH - Ui.S(4) - 1);
            for (int i = 0; i < items.Count; i++)
            {
                float lit = Heat.Of(i, i == hot);
                if (lit == 0) continue;
                using (var path = Ui.Round(pill(i), Ui.Sf(7)))
                using (var b = new SolidBrush(Brand.Mix(BackColor, Ui.Surface, lit))) g.FillPath(b, path);
            }
            using (var path = Ui.Round(pill(mark.Value), Ui.Sf(7)))
            using (var b = new SolidBrush(Ui.Pill)) g.FillPath(b, path);
            for (int i = 0; i < items.Count; i++)
            {
                var r = Rectangle.Round(pill(i));
                float on = Heat.Of("on" + i, i == chosen);
                Ui.DrawText(g, items[i][0], Ui.Icon, Brand.Mix(Ui.Muted, Ui.AccentHi, on), new Rectangle(r.X + Ui.S(8), r.Y, Ui.S(24), r.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                Ui.DrawText(g, items[i][1], Ui.Body, Brand.Mix(Ui.Muted, Ui.Text, Math.Max(on, Heat.Of(i, i == hot))), new Rectangle(r.X + Ui.S(36), r.Y, r.Width - Ui.S(40), r.Height), TextFormatFlags.VerticalCenter);
            }
            FocusRing(g, pill(chosen), Ui.Sf(7));
        }

        protected override void Dispose(bool disposing) { if (disposing) mark.Dispose(); base.Dispose(disposing); }
    }
}
