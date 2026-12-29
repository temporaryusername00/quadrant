using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// For lists whose items can be dragged into another order: things that changed place slide there instead of jumping.
    /// The list asks Of(item) how far from its real place to draw it. Also calls Dragging every frame while one is held.
    /// </summary>
    internal class Slides : IDisposable
    {
        readonly Control on;
        readonly FrameTimer timer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Dictionary<object, PointF> away = new Dictionary<object, PointF>();
        double last;
        bool held;
        object top;                     // held, or still on its way down after being let go
        float lift;

        /// <summary>Called every frame while an item is held, for scrolling at the edges. The number is the seconds since the last one.</summary>
        public Action<float> Dragging;

        public Slides(Control on)
        {
            this.on = on;
            timer = new FrameTimer(on);
            timer.Tick += Step;
        }

        /// <summary>The item being dragged is picked up: it rises over the others.</summary>
        public void PickUp(object item)
        {
            if (top != item) lift = 0;
            top = item;
            held = true;
            if (!Ui.Motion) lift = 1;
            Run();
        }

        /// <summary>It was let go: it comes down again while it slides into its place.</summary>
        public void Drop()
        {
            held = false;
            if (!Ui.Motion) { lift = 0; top = null; }
        }

        /// <summary>The item to draw over the others, or null.</summary>
        public object Top { get { return top; } }

        /// <summary>How far an item has been picked up, 0 to 1.</summary>
        public float LiftOf(object item) { return item == top && top != null ? lift : 0; }

        /// <summary>Something is moving, so the whole list is redrawn every frame.</summary>
        public bool Busy { get { return held || top != null || away.Count > 0; } }

        /// <summary>The soft shadow under an item that is picked up.</summary>
        public static void DrawShadow(Graphics g, Rectangle r, float radius, float lift)
        {
            const int rings = 6;
            for (int i = rings; i > 0; i--)
            {
                var s = RectangleF.Inflate(r, Ui.Sf(i * 1.5f) * lift, Ui.Sf(i * 1.2f) * lift);
                s.Offset(0, Ui.Sf(3) * lift);
                using (var path = Ui.Round(s, radius + Ui.Sf(i)))
                using (var b = new SolidBrush(Color.FromArgb((int)(20 * lift), Color.Black))) g.FillPath(b, path);
            }
        }

        public PointF Of(object item)
        {
            PointF p;
            return away.TryGetValue(item, out p) ? p : PointF.Empty;
        }

        /// <summary>The item's place changed: it is now drawn this far from it, and slides the rest.</summary>
        public void From(object item, float x, float y)
        {
            if (!Ui.Motion) return;
            var p = Of(item);
            away[item] = new PointF(p.X + x, p.Y + y);
            Run();
        }

        public void Clear() { away.Clear(); held = false; top = null; lift = 0; }

        void Run()
        {
            if (timer.Enabled) return;
            last = clock.Elapsed.TotalSeconds;
            timer.Start();
        }

        void Step()
        {
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.05, now - last), keep = (float)Math.Exp(-dt / 0.055);
            last = now;
            foreach (var k in new List<object>(away.Keys))
            {
                var p = new PointF(away[k].X * keep, away[k].Y * keep);
                if (Math.Abs(p.X) < 0.5f && Math.Abs(p.Y) < 0.5f) away.Remove(k); else away[k] = p;
            }
            if (top != null)
            {
                float to = held ? 1 : 0, rest = (float)Math.Exp(-dt / 0.06);
                lift = to + (lift - to) * rest;
                if (!held && lift < 0.02f && Of(top).IsEmpty) { top = null; lift = 0; }
            }
            if (held && Dragging != null) Dragging(dt);
            on.Invalidate();
            if (!Busy) timer.Stop();
        }

        /// <summary>How fast to scroll for a mouse at y in a list this high: only near the edges, and faster further out.</summary>
        public static float EdgeSpeed(int y, int height)
        {
            int zone = Ui.S(28);
            float over = y < zone ? y - zone : y > height - zone ? y - (height - zone) : 0;
            return Math.Max(-2, Math.Min(2, over / zone)) * Ui.S(420);
        }

        public static bool FarEnough(Point a, Point b)
        {
            return Math.Abs(a.X - b.X) > Ui.S(5) || Math.Abs(a.Y - b.Y) > Ui.S(5);
        }

        public void Dispose() { timer.Dispose(); }
    }
}
