using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// The first-launch walkthrough: dims the window, lights up one part at a time and explains it on a
    /// small card with Next and Skip. It sits on top of everything in the window and paints a picture of
    /// what is underneath, so the highlight can glide smoothly from one part to the next.
    /// Keys: Enter / Space / Right = next, Left = back, Esc = skip.
    /// </summary>
    internal class Tour : Control
    {
        public class Step
        {
            public string Title, Text;
            public Control[] Targets; // none = a card in the middle of the window
            public Step(string title, string text, params Control[] targets) { Title = title; Text = text; Targets = targets; }
        }

        const int SlideMs = 340, FadeMs = 200;

        readonly List<Step> steps;
        readonly Action finished;
        readonly FrameTimer timer;
        readonly Levels heat;               // the button under the mouse
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        Bitmap under;                       // the window without the walkthrough
        int index;
        RectangleF hole, holeFrom, holeTo, card, cardFrom, cardTo;
        long slideStart, fadeStart;
        float fade;                         // 0 = invisible, 1 = fully dimmed
        bool closing, refreshQueued;
        int hot;                            // 1 = Next, 2 = Skip

        public Tour(List<Step> steps, Action finished)
        {
            this.steps = steps;
            this.finished = finished;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.Opaque | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleName = "Walkthrough";
            heat = new Levels(this);
            timer = new FrameTimer(this);
            timer.Tick += Animate;
        }

        public void Open(Form form)
        {
            Bounds = form.ClientRectangle;
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            TakePicture(form);
            form.Controls.Add(this);
            BringToFront();
            form.ActiveControl = this;
            hole = holeFrom = holeTo = HoleFor(steps[0]);
            card = cardFrom = cardTo = CardFor(steps[0], holeTo);
            slideStart = -SlideMs;
            fadeStart = FromNow(FadeMs);
            Describe();
            timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                if (under != null) { under.Dispose(); under = null; }
            }
            base.Dispose(disposing);
        }

        void TakePicture(Control parent)
        {
            if (parent.ClientSize.Width <= 0 || parent.ClientSize.Height <= 0) return;
            var bmp = new Bitmap(parent.ClientSize.Width, parent.ClientSize.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp)) g.Clear(Ui.Bg);
            foreach (Control c in parent.Controls)
                if (c != this && c.Visible && c.Width > 0 && c.Height > 0) c.DrawToBitmap(bmp, c.Bounds);
            if (under != null) under.Dispose();
            under = bmp;
        }

        // the window changed size: once its own layout is done, take a new picture and realign
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!IsHandleCreated || refreshQueued || Parent == null) return;
            refreshQueued = true;
            BeginInvoke((Action)(() =>
            {
                refreshQueued = false;
                if (IsDisposed || Parent == null) return;
                TakePicture(Parent);
                hole = holeFrom = holeTo = HoleFor(steps[index]);
                card = cardFrom = cardTo = CardFor(steps[index], holeTo);
                slideStart = -SlideMs;
                Invalidate();
            }));
        }

        // ---------------------------------------------------------------- moving between steps

        void Go(int to)
        {
            if (closing || to < 0) return;
            if (to >= steps.Count) { Finish(); return; }
            index = to;
            holeFrom = hole;
            cardFrom = card;
            holeTo = HoleFor(steps[to]);
            cardTo = CardFor(steps[to], holeTo);
            // to or from a step without a highlight: grow out of / shrink into the middle of the other one
            if (holeFrom.IsEmpty && !holeTo.IsEmpty) holeFrom = Middle(holeTo);
            if (holeTo.IsEmpty && !holeFrom.IsEmpty) holeTo = Middle(holeFrom);
            slideStart = FromNow(SlideMs);
            Describe();
            timer.Start();
        }

        void Finish()
        {
            if (closing) return;
            closing = true;
            fadeStart = FromNow(FadeMs);
            timer.Start();
        }

        /// <summary>When a movement of this length starts: now, or so long ago that it is already done if animations are off.</summary>
        long FromNow(int ms) { return clock.ElapsedMilliseconds - (Ui.Motion ? 0 : ms); }

        void Describe() { AccessibleDescription = steps[index].Title + ". " + steps[index].Text; }

        static RectangleF Middle(RectangleF r) { return new RectangleF(r.X + r.Width / 2, r.Y + r.Height / 2, 0.1f, 0.1f); }

        static float Ease(float t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (1 - t) * (1 - t) * (1 - t); }

        static RectangleF Between(RectangleF a, RectangleF b, float t)
        {
            return new RectangleF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Width + (b.Width - a.Width) * t, a.Height + (b.Height - a.Height) * t);
        }

        float SlideProgress { get { return Math.Min(1f, (float)(clock.Elapsed.TotalMilliseconds - slideStart) / SlideMs); } }

        void Animate()
        {
            float f = Math.Min(1f, (float)(clock.Elapsed.TotalMilliseconds - fadeStart) / FadeMs);
            fade = closing ? 1 - f : f;
            if (closing && f >= 1)
            {
                timer.Stop();
                if (Parent != null) Parent.Controls.Remove(this);
                if (finished != null) finished();
                Dispose();
                return;
            }
            float t = SlideProgress;
            hole = Between(holeFrom, holeTo, Ease(t));
            card = Between(cardFrom, cardTo, Ease(t));
            if (t >= 1 && f >= 1) timer.Stop();
            Invalidate();
        }

        // ---------------------------------------------------------------- geometry

        RectangleF HoleFor(Step s)
        {
            if (s.Targets == null || s.Targets.Length == 0) return RectangleF.Empty;
            Rectangle r = Rectangle.Empty;
            foreach (var c in s.Targets)
            {
                var b = Parent.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
                r = r.IsEmpty ? b : Rectangle.Union(r, b);
            }
            r.Inflate(Ui.S(6), Ui.S(6));
            var all = ClientRectangle;
            all.Inflate(-Ui.S(3), -Ui.S(3));
            return Rectangle.Intersect(r, all);
        }

        static int Pad { get { return Ui.S(20); } }
        static int CardWidth { get { return Ui.S(350); } }


        static int TextHeight(Step s)
        {
            return TextRenderer.MeasureText(s.Text, Ui.Body, new Size(CardWidth - Pad * 2, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        }

        /// <summary>Next to the highlight: below, right, left or above, whichever fits first. Otherwise inside it.</summary>
        RectangleF CardFor(Step s, RectangleF h)
        {
            int w = CardWidth, gap = Ui.S(14), edge = Ui.S(12);
            int height = Pad + Ui.S(28) + TextHeight(s) + Ui.S(18) + Ui.S(34) + Ui.S(16);
            if (h.IsEmpty)
                return new RectangleF((Width - w) / 2, (Height - height) / 2, w, height);
            float x = Math.Max(edge, Math.Min(Width - w - edge, h.X + h.Width / 2 - w / 2f));
            float y = Math.Max(edge, Math.Min(Height - height - edge, h.Y + h.Height / 2 - height / 2f));
            var spots = new[]
            {
                new RectangleF(x, h.Bottom + gap, w, height),
                new RectangleF(h.Right + gap, y, w, height),
                new RectangleF(h.X - gap - w, y, w, height),
                new RectangleF(x, h.Y - gap - height, w, height),
            };
            var room = RectangleF.Inflate(ClientRectangle, -edge + 1, -edge + 1);
            foreach (var r in spots) if (room.Contains(r)) return Rectangle.Round(r);
            // the highlight fills the window: inside it, near its bottom edge, clear of what's in the middle
            return Rectangle.Round(new RectangleF(x, Math.Max(edge, h.Bottom - height - gap * 2), w, height));
        }

        bool Last { get { return index == steps.Count - 1; } }
        string NextText { get { return Last ? "Get started" : "Next"; } }

        Rectangle NextRect
        {
            get
            {
                int w = Math.Max(Ui.S(84), TextRenderer.MeasureText(NextText, Ui.BodyBold).Width + Ui.S(28));
                return new Rectangle((int)card.Right - Pad + Ui.S(4) - w, (int)card.Bottom - Ui.S(16) - Ui.S(34), w, Ui.S(34));
            }
        }

        Rectangle SkipRect
        {
            get
            {
                if (Last) return Rectangle.Empty; // nothing left to skip
                var n = NextRect;
                return new Rectangle(n.X - Ui.S(6) - Ui.S(60), n.Y, Ui.S(60), n.Height);
            }
        }

        // ---------------------------------------------------------------- input

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = NextRect.Contains(e.Location) ? 1 : SkipRect.Contains(e.Location) ? 2 : 0;
            if (h != hot) { hot = h; Cursor = h == 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { if (hot != 0) { hot = 0; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button != MouseButtons.Left) return;
            if (NextRect.Contains(e.Location)) Go(index + 1);
            else if (SkipRect.Contains(e.Location)) Finish();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Enter || key == Keys.Space || key == Keys.Right) { Go(index + 1); return true; }
            if (key == Keys.Left) { Go(index - 1); return true; }
            if (key == Keys.Escape) { Finish(); return true; }
            if ((key & Keys.KeyCode) == Keys.Tab) return true; // don't wander into the controls underneath
            return base.ProcessCmdKey(ref msg, key);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.Bg);
            if (under == null) return;
            g.DrawImageUnscaled(under, 0, 0);
            Ui.Smooth(g);

            bool lit = hole.Width > 1 && hole.Height > 1;
            using (var dim = new SolidBrush(Color.FromArgb((int)(178 * fade), Brand.Mix(Ui.Deep, Color.Black, 0.4f))))
            {
                if (!lit) g.FillRectangle(dim, ClientRectangle);
                else
                    using (var path = Ui.Round(hole, Math.Min(Ui.Sf(9), Math.Min(hole.Width, hole.Height) / 2)))
                    // everything except the highlight, as one even-odd shape so its corners stay smooth
                    using (var all = new GraphicsPath(FillMode.Alternate))
                    using (var p = new Pen(Color.FromArgb((int)(255 * fade), Ui.AccentHi), Ui.Sf(1.6f)))
                    {
                        all.AddRectangle(new Rectangle(-1, -1, Width + 2, Height + 2));
                        all.AddPath(path, false);
                        g.FillPath(dim, all);
                        g.DrawPath(p, path);
                    }
            }
            if (fade > 0.45f) PaintCard(g, (fade - 0.45f) / 0.55f);
        }

        void PaintCard(Graphics g, float show)
        {
            var s = steps[index];
            int a = (int)(255 * show);
            using (var path = Ui.Round(card, Ui.Sf(10)))
            using (var b = new SolidBrush(Color.FromArgb(a, Ui.Raised)))
            using (var p = new Pen(Color.FromArgb(a, Ui.LineStrong)))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            // the words fade in while the card slides
            float words = show * Ease((SlideProgress - 0.25f) / 0.75f);
            Func<Color, Color> ink = c => Brand.Mix(Ui.Raised, c, words);

            var r = Rectangle.Round(card);
            int y = r.Y + Pad, w = r.Width - Pad * 2;
            bool centered = s.Targets == null || s.Targets.Length == 0;
            var align = centered ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;

            Ui.DrawText(g, s.Title, Ui.Title, ink(Ui.Text), new Rectangle(r.X + Pad, y, w, Ui.S(26)), align | TextFormatFlags.EndEllipsis);
            y += Ui.S(28);
            Ui.DrawText(g, s.Text, Ui.Body, ink(Ui.Muted), new Rectangle(r.X + Pad, y, w, Math.Max(0, r.Bottom - y)), align | TextFormatFlags.WordBreak);

            // progress dots; the current one is a longer pill
            var next = NextRect;
            float d = Ui.Sf(6), x = r.X + Pad;
            for (int i = 0; i < steps.Count; i++)
            {
                float dw = i == index ? d * 2.6f : d;
                using (var path = Ui.Round(new RectangleF(x, next.Y + (next.Height - d) / 2f, dw, d), d / 2))
                using (var b = new SolidBrush(Brand.Mix(Ui.Raised, i == index ? Ui.AccentHi : Ui.LineStrong, show))) g.FillPath(b, path);
                x += dw + Ui.Sf(5);
            }

            using (var path = Ui.Round(next, Ui.Sf(6)))
            using (var b = new SolidBrush(Brand.Mix(Ui.Raised, Brand.Mix(Ui.Accent, Color.White, 0.1f * heat.Of(1, hot == 1)), show))) g.FillPath(b, path);
            Ui.DrawText(g, NextText, Ui.BodyBold, Brand.Mix(Ui.Accent, Ui.OnAccent, show), next, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            var skip = SkipRect;
            if (skip.IsEmpty) return;
            float over = heat.Of(2, hot == 2);
            if (over > 0)
                using (var path = Ui.Round(skip, Ui.Sf(6)))
                using (var b = new SolidBrush(Brand.Mix(Ui.Raised, Ui.Hover, over))) g.FillPath(b, path);
            Ui.DrawText(g, "Skip", Ui.Body, Brand.Mix(Ui.Raised, Brand.Mix(Ui.Muted, Ui.Text, over), show), skip, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
