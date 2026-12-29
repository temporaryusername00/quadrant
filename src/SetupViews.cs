using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>One saved setup as shown on the home screen.</summary>
    internal class SetupCard
    {
        public SavedSetup Saved;
        public long PlaceId;
        public string Name, Note;
        public bool On;             // exactly what is chosen right now
    }

    /// <summary>The setups above the games: small tiles in the same columns. The last one saves what is chosen now.</summary>
    internal partial class HomeView
    {
        List<SetupCard> setups = new List<SetupCard>();
        bool canSave;                               // show the setups part at all
        int sHot = -1, sCursor = -1, sPressed = -1; // like hot, cursor and pressed. setups.Count = "Save as a setup"
        bool overPlay;
        /// <summary>Clicked: choose its accounts, game and layout.</summary>
        public Action<SetupCard> SetupPicked;
        /// <summary>Its play button: choose them and launch.</summary>
        public Action<SetupCard> SetupLaunched;
        public Action<SetupCard, Point> SetupMenuRequested;
        public Action SaveSetupRequested;

        static int SetupH { get { return Ui.S(60); } }
        int SetupCount { get { return canSave ? setups.Count + 1 : 0; } }

        /// <summary>How much room the setups take, above everything else.</summary>
        int SetupsH
        {
            get { return canSave ? HeadH + (setups.Count / Cols + 1) * (SetupH + Gap) + Ui.S(2) : 0; }
        }

        Rectangle SetupRect(int i)
        {
            return new Rectangle(Pad + i % Cols * (CardW + Gap), HeadH + i / Cols * (SetupH + Gap) + AutoScrollPosition.Y, CardW, SetupH);
        }

        static Rectangle PlayRect(Rectangle r)
        {
            int d = Ui.S(34);
            return new Rectangle(r.Right - d - Ui.S(12), r.Y + (r.Height - d) / 2, d, d);
        }

        int SetupAt(Point p)
        {
            for (int i = 0; i < SetupCount; i++) if (SetupRect(i).Contains(p)) return i;
            return -1;
        }

        public void SetSetups(List<SetupCard> list, bool show)
        {
            if (held != null) EndDrag(false);
            if (list.Count != setups.Count || show != canSave) sHot = sCursor = sPressed = -1;
            bool seen = Ui.Motion && IsHandleCreated && Visible;
            var old = setups;
            var was = new List<Rectangle>();
            for (int i = 0; i < old.Count; i++) was.Add(SetupRect(i));
            if (seen)
                for (int i = 0; i < old.Count; i++)
                    if (!list.Exists(c => c.Saved == old[i].Saved)) Ghost.Blend(this, 150, was[i]);
            int top = Top0;
            setups = list;
            canSave = show;
            Measure();
            if (seen)
            {
                for (int i = 0; i < setups.Count; i++)
                {
                    int k = old.FindIndex(c => c.Saved == setups[i].Saved);
                    var r = SetupRect(i);
                    if (k < 0) here.Arrive(setups[i].Saved);
                    else if (was[k].Location != r.Location) slides.From(setups[i].Saved, was[k].X - r.X, was[k].Y - r.Y);
                }
                // the games below make room
                if (top != Top0) foreach (var c in cards) if (c.Saved != null) slides.From(c.Saved, 0, top - Top0);
            }
            Invalidate();
        }

        void ChooseSetup(int i, bool launch)
        {
            if (i == setups.Count) { if (SaveSetupRequested != null) SaveSetupRequested(); }
            else if (launch) { if (SetupLaunched != null) SetupLaunched(setups[i]); }
            else if (SetupPicked != null) SetupPicked(setups[i]);
        }

        /// <summary>The mouse moved, and nothing is being dragged. True if it is over a setup.</summary>
        bool HoverSetup(Point p)
        {
            int h = SetupAt(p);
            bool play = h >= 0 && h < setups.Count && PlayRect(SetupRect(h)).Contains(p);
            if (h != sHot || play != overPlay) { sHot = h; overPlay = play; Invalidate(); }
            return h >= 0;
        }

        /// <summary>Arrow keys, Enter and Space while a setup is reached. False: the games handle the key.</summary>
        bool SetupKey(Keys k)
        {
            if (SetupCount == 0) return false;
            if (sCursor < 0)
            {
                // up from the first row of games, or left from the first one, goes to the setups
                if (k == Keys.Up && cursor >= 0 && cursor < Cols) sCursor = Math.Min(setups.Count, setups.Count / Cols * Cols + cursor);
                else if (k == Keys.Left && cursor == 0) sCursor = setups.Count;
                else return false;
                cursor = -1;
            }
            else if (k == Keys.Left) sCursor = Math.Max(0, sCursor - 1);
            else if (k == Keys.Up) sCursor = Math.Max(sCursor % Cols, sCursor - Cols);
            else if (k == Keys.Right && sCursor < setups.Count) sCursor++;
            else if (k == Keys.Right) { sCursor = -1; cursor = 0; }
            else if (k == Keys.Down && sCursor / Cols < setups.Count / Cols) sCursor = Math.Min(setups.Count, sCursor + Cols);
            else if (k == Keys.Down) { cursor = Math.Min(cards.Count, sCursor % Cols); sCursor = -1; }
            else if (k == Keys.Enter || k == Keys.Space) { ChooseSetup(sCursor, k == Keys.Enter); return true; }
            else if (k == Keys.Apps && sCursor < setups.Count)
            {
                var r = SetupRect(sCursor);
                if (SetupMenuRequested != null) SetupMenuRequested(setups[sCursor], new Point(r.X + Ui.S(20), r.Y + Ui.S(20)));
                return true;
            }
            else return false;
            Reveal(sCursor >= 0 ? SetupRect(sCursor) : CardRect(cursor));
            Invalidate();
            return true;
        }

        void Reveal(Rectangle r)
        {
            if (r.Top < 0 || r.Bottom > ClientSize.Height) AutoScrollPosition = new Point(0, r.Top - AutoScrollPosition.Y - Ui.S(12));
        }

        void PaintSetups(Graphics g)
        {
            if (!canSave) return;
            Ui.DrawText(g, "Setups", Ui.Title, Ui.Text, new Rectangle(Pad - Ui.S(3), Ui.S(12) + AutoScrollPosition.Y, Width - Pad * 2, Ui.S(28)), TextFormatFlags.VerticalCenter);
            for (int i = 0; i <= setups.Count; i++)
            {
                var r = SetupRect(i);
                object key = i < setups.Count ? (object)setups[i].Saved : "save";
                float lit = heat.Of(key, i == sHot || i == sCursor);
                if (i == setups.Count) { DrawSave(g, r, lit); continue; }
                r.Offset(Point.Round(slides.Of(key)));
                float there = here.Of(key, true);
                if (there < 1) r.Offset(0, (int)Math.Round(Ui.Sf(12) * (1 - there)));
                if (r.Bottom < 0 || r.Top > Height) continue;
                DrawSetup(g, setups[i], r, lit, heat.Of(Tuple.Create(key), i == sCursor || (i == sHot && overPlay)));
                if (there < 1 && PaintVeil != null) PaintVeil(g, Rectangle.Inflate(r, 2, 2), 1 - there);
            }
        }

        void DrawSetup(Graphics g, SetupCard c, Rectangle r, float lit, float play)
        {
            float on = marks.Of(c.Saved, c.On);
            using (var path = Ui.Round(RectangleF.Inflate(r, -Ui.Sf(0.8f), -Ui.Sf(0.8f)), Ui.Sf(10)))
            using (var b = new SolidBrush(Brand.Mix(Brand.Mix(Ui.Surface, Ui.Raised, on), Ui.Pill, lit * 0.35f)))
            using (var p = new Pen(Brand.Mix(Brand.Mix(Ui.Line, Ui.PillLine, lit), Ui.Accent, on), Ui.Sf(1.4f + 0.6f * on)))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int ph = r.Height - Ui.S(18), pw = r.Width < Ui.S(240) ? ph : ph * 16 / 9; // a small window: the name matters more
            GameArt.Draw(g, c.PlaceId, new Rectangle(r.X + Ui.S(9), r.Y + Ui.S(9), pw, ph), Ui.Sf(6));

            var disc = PlayRect(r);
            using (var b = new SolidBrush(Brand.Mix(Ui.Pill, Ui.Accent, play))) g.FillEllipse(b, disc);
            // a triangle looks centered when it sits a little to the right
            float cx = disc.X + disc.Width / 2f + Ui.Sf(1.2f), cy = disc.Y + disc.Height / 2f, a = Ui.Sf(6);
            using (var b = new SolidBrush(Brand.Mix(Ui.AccentHi, Ui.OnAccent, play)))
                g.FillPolygon(b, new[] { new PointF(cx - a * 0.7f, cy - a), new PointF(cx + a, cy), new PointF(cx - a * 0.7f, cy + a) });

            int tx = r.X + Ui.S(9) + pw + Ui.S(8), tw = disc.X - Ui.S(4) - tx, mid = r.Y + r.Height / 2;
            Ui.DrawText(g, c.Name, Ui.BodyBold, Ui.Text, new Rectangle(tx, mid - Ui.S(20), tw, Ui.S(20)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, c.Note, Ui.Small, Ui.Muted, new Rectangle(tx, mid, tw, Ui.S(18)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        void DrawSave(Graphics g, Rectangle r, float lit)
        {
            using (var path = Ui.Round(RectangleF.Inflate(r, -1, -1), Ui.Sf(10)))
            using (var p = new Pen(Brand.Mix(Ui.LineStrong, Ui.AccentHi, lit), Ui.Sf(1.6f)) { DashPattern = new[] { 4f, 3f } })
            {
                if (lit > 0) using (var b = new SolidBrush(Color.FromArgb((int)(70 * lit), Ui.Pill))) g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            int icon = Ui.S(44), tx = r.X + icon + Ui.S(4), tw = r.Right - tx - Ui.S(8), mid = r.Y + r.Height / 2;
            Ui.DrawText(g, Ui.GAdd, Ui.Icon, Ui.AccentHi, new Rectangle(r.X + Ui.S(4), r.Y, icon, r.Height), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Ui.DrawText(g, "Save as a setup", Ui.Body, Brand.Mix(Ui.Muted, Ui.Text, Math.Max(0.6f, lit)), new Rectangle(tx, mid - Ui.S(20), tw, Ui.S(20)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Ui.DrawText(g, "For one-click launch", Ui.Small, Ui.Muted, new Rectangle(tx, mid, tw, Ui.S(18)), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
