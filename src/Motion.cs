using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// How far on each thing in a control is, 0 to 1: under the mouse, ticked, chosen. Painting asks Of(thing, on) and
    /// gets the value to draw with; when that isn't there yet, the control is repainted until it is.
    /// </summary>
    internal class Levels : IDisposable
    {
        class Level { public float V; public bool On; }

        readonly Dictionary<object, Level> all = new Dictionary<object, Level>();
        readonly FrameTimer timer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Action moved;
        readonly int ms;
        double last;

        public Levels(Control on, int ms = 130, Action moved = null)
        {
            this.ms = ms;
            this.moved = moved ?? on.Invalidate;
            timer = new FrameTimer(on);
            timer.Tick += Step;
        }

        /// <summary>The first time a thing is asked for, it starts where it should be.</summary>
        public float Of(object thing, bool on)
        {
            Level l;
            if (!all.TryGetValue(thing, out l)) all[thing] = l = new Level { On = on, V = on ? 1 : 0 };
            else if (l.On != on)
            {
                l.On = on;
                if (Ui.Motion) Run(); else l.V = on ? 1 : 0;
            }
            return l.V * l.V * (3 - 2 * l.V);
        }

        /// <summary>Something new: comes up from 0.</summary>
        public void Arrive(object thing)
        {
            if (!Ui.Motion) return;
            all[thing] = new Level { On = true };
            Run();
        }

        void Run()
        {
            if (timer.Enabled) return;
            last = clock.Elapsed.TotalMilliseconds;
            timer.Start();
        }

        void Step()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            float step = (float)Math.Min(40, now - last) / ms;
            last = now;
            bool more = false;
            foreach (var l in all.Values)
            {
                l.V = Math.Max(0, Math.Min(1, l.V + (l.On ? step : -step)));
                if (l.V != (l.On ? 1 : 0)) more = true;
            }
            if (!more) timer.Stop();
            moved();
        }

        public void Dispose() { timer.Dispose(); }
    }

    /// <summary>Lets a window or menu of ours come up softly: fading in while it slides a few pixels into place.</summary>
    internal static class Appear
    {
        /// <summary>Before it is shown: can't be seen yet.</summary>
        public static void Prepare(Control w)
        {
            Native.NoTransitions(w.Handle); // instead of Windows' own opening effect, not on top of it
            if (Ui.Motion) Solid(w, 0);
        }

        static void Solid(Control w, float a)
        {
            var f = w as Form; // a form drops what it didn't set itself
            if (f != null) f.Opacity = a; else Native.SetAlpha(w.Handle, a);
        }

        /// <summary>Once it is showing. slide: how far below (or, negative, above) its place it starts.</summary>
        public static void Go(Control w, int slide)
        {
            IntPtr h = w.Handle;
            if (Native.AlphaOf(h) > 0) return; // was never hidden
            if (!Ui.Motion) { Solid(w, 1); return; }
            Native.PaintNow(h); // finished before anything of it shows
            int off = slide;
            Native.Nudge(h, off);
            Glide g = null;
            g = new Glide(w, 160, delegate
            {
                if (w.IsDisposed || !w.IsHandleCreated || w.Handle != h) { g.Dispose(); return; }
                int now = (int)Math.Round(slide * (1 - g.Value));
                if (now != off) { Native.Nudge(h, now - off); off = now; } // a step, so it can be dragged meanwhile
                Solid(w, g.Value);
                if (g.Value >= 1) g.Dispose();
            });
            g.Go(1);
        }
    }

    /// <summary>
    /// A picture of how something looked, laid over it and faded out. So a menu can fade after it has closed, and
    /// colors, pages and tiles blend into what comes after them. Clicks go through it. Running games stay above it.
    /// </summary>
    internal class Ghost : NativeWindow
    {
        static readonly List<Ghost> live = new List<Ghost>();
        static Control host;        // the timer needs one that outlives every window
        static FrameTimer timer;
        static readonly Stopwatch clock = Stopwatch.StartNew();
        static double last;

        Bitmap picture;
        IntPtr over;                // the window that changes underneath, or zero
        Control part;
        double born;
        float from, left = 1;
        int ms;
        bool started;

        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDCEx(IntPtr h, IntPtr region, uint flags);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint op);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool ValidateRect(IntPtr h, IntPtr r);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);

        /// <summary>A window or menu is about to close: its picture fades where it was.</summary>
        public static void Leave(IntPtr h)
        {
            Try(delegate
            {
                float a = Native.AlphaOf(h);
                if (a <= 0) return;
                Rectangle r;
                var pic = Whole(h, out r);
                if (pic != null) new Ghost(pic, r, IntPtr.Zero, null, a, 120, true);
            }, h);
        }

        /// <summary>Everything in this window is about to change, its title bar too.</summary>
        public static void Blend(IntPtr h, int ms)
        {
            Try(delegate
            {
                Rectangle r;
                var pic = Whole(h, out r);
                if (pic != null) new Ghost(pic, r, h, null, Native.AlphaOf(h), ms, !IsZoomed(h));
            }, h);
        }

        /// <summary>This control, or a part of it, is about to change.</summary>
        public static void Blend(Control c, int ms, Rectangle? area = null)
        {
            if (!Ui.Motion || c == null || !c.IsHandleCreated || !c.Visible) return;
            var form = c.FindForm();
            if (form == null || !form.Visible) return;
            // several changes in one go: the first picture covers them all
            if (area == null && live.Exists(g => g.part == c && clock.Elapsed.TotalMilliseconds - g.born < 60)) return;
            Try(delegate
            {
                var r = Rectangle.Intersect(area ?? c.ClientRectangle, c.ClientRectangle);
                if (r.Width <= 0 || r.Height <= 0) return;
                var pic = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
                using (var g = Graphics.FromImage(pic))
                {
                    IntPtr to = g.GetHdc(), dc = GetDCEx(c.Handle, IntPtr.Zero, 2); // CACHE: with the controls in it
                    try { BitBlt(to, 0, 0, r.Width, r.Height, dc, r.X, r.Y, 0x00CC0020); }
                    finally { ReleaseDC(c.Handle, dc); g.ReleaseHdc(to); }
                }
                new Ghost(pic, c.RectangleToScreen(r), form.Handle, area == null ? c : null, 1, ms, false);
            }, form.Handle);
        }

        /// <summary>This window moves or changes size: the pictures over it no longer fit.</summary>
        public static void Clear(IntPtr h) { foreach (var g in live.ToArray()) if (g.over == h) g.End(); }

        /// <summary>It is only for looks: if a picture can't be made, things just change at once.</summary>
        static void Try(Action make, IntPtr h)
        {
            if (!Ui.Motion || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return;
            try { make(); }
            catch (ExternalException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }

        static Bitmap Whole(IntPtr h, out Rectangle shown)
        {
            Native.RECT w;
            Native.GetWindowRect(h, out w);
            shown = Native.FrameOf(h); // without the unseen border Windows keeps around a window
            if (shown.Width <= 0 || shown.Height <= 0) return null;
            using (var all = new Bitmap(w.Right - w.Left, w.Bottom - w.Top, PixelFormat.Format32bppRgb))
            {
                bool ok;
                using (var g = Graphics.FromImage(all))
                {
                    IntPtr dc = g.GetHdc();
                    try { ok = PrintWindow(h, dc, 2); }
                    finally { g.ReleaseHdc(dc); }
                }
                return ok ? all.Clone(new Rectangle(shown.X - w.Left, shown.Y - w.Top, shown.Width, shown.Height), PixelFormat.Format32bppRgb) : null;
            }
        }

        Ghost(Bitmap picture, Rectangle r, IntPtr over, Control part, float solid, int ms, bool round)
        {
            this.picture = picture; this.over = over; this.part = part; this.ms = ms;
            from = solid;
            born = clock.Elapsed.TotalMilliseconds;
            CreateHandle(new CreateParams
            {
                X = r.X, Y = r.Y, Width = r.Width, Height = r.Height, Parent = over,
                Style = unchecked((int)0x80000000),                       // POPUP
                ExStyle = 0x80000 | 0x20 | 0x80 | 0x08000000 | (over == IntPtr.Zero ? 8 : 0) // LAYERED, TRANSPARENT, TOOLWINDOW, NOACTIVATE, TOPMOST
            });
            Native.NoTransitions(Handle);
            if (round) Menus.Round(Handle);
            Native.SetAlpha(Handle, 0);
            // right above the window it belongs to, so under its menus and games
            IntPtr after = over == IntPtr.Zero ? new IntPtr(-1) : GetWindow(over, 3);
            Native.SetWindowPos(Handle, after, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOOWNERZORDER |
                (after == Handle ? Native.SWP_NOZORDER : 0)); // it is there already
            Draw();
            Native.SetAlpha(Handle, from);
            live.Add(this);

            if (host == null)
            {
                host = new Control();
                IntPtr made = host.Handle;
                timer = new FrameTimer(host);
                timer.Tick += Step;
            }
            if (!timer.Enabled) { last = clock.Elapsed.TotalMilliseconds; timer.Start(); }
        }

        void Draw() { using (var g = Graphics.FromHwnd(Handle)) g.DrawImageUnscaled(picture, 0, 0); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0F && picture != null) { Draw(); ValidateRect(Handle, IntPtr.Zero); return; } // PAINT
            if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; } // ERASEBKGND
            base.WndProc(ref m);
        }

        static void Step()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            float dt = (float)Math.Min(40, now - last);
            foreach (var g in live.ToArray())
            {
                if (!g.started)
                {
                    // the new look has to be there, all of it, before the old one starts to go
                    g.started = true;
                    if (g.over != IntPtr.Zero && Native.IsWindow(g.over)) Native.PaintNow(g.over);
                    continue;
                }
                g.left -= dt / g.ms;
                if (g.left <= 0 || !Native.IsWindow(g.Handle)) g.End();
                else Native.SetAlpha(g.Handle, g.from * g.left * g.left * (3 - 2 * g.left));
            }
            last = clock.Elapsed.TotalMilliseconds;
            if (live.Count == 0) timer.Stop();
        }

        void End()
        {
            live.Remove(this);
            if (Handle != IntPtr.Zero) DestroyHandle();
            if (picture != null) { picture.Dispose(); picture = null; }
        }
    }
}
