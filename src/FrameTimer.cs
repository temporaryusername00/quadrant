using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Ticks in step with the screen a control is on, up to 120 times a second. Every animation runs on this,
    /// and works out where it should be from the time, so it looks the same speed on every screen.
    /// Use it from the window's own thread; Tick comes back on that thread.
    /// </summary>
    internal class FrameTimer : IDisposable
    {
        const int MaxFps = 120;

        readonly Control on;
        volatile object run;            // the current run; null = stopped
        double gap;                     // milliseconds between frames
        readonly Stopwatch sinceLook = new Stopwatch();

        public event Action Tick;

        public FrameTimer(Control on) { this.on = on; }

        public bool Enabled { get { return run != null; } }
        public void Stop() { run = null; }
        public void Dispose() { run = null; }

        public void Start()
        {
            if (run != null) return;
            var me = run = new object();
            LookAtScreen();
            int busy = 0;
            Action frame = () =>
            {
                try
                {
                    if (run != me || on.IsDisposed) return;
                    if (sinceLook.ElapsedMilliseconds > 2000) LookAtScreen(); // it may have moved to another screen
                    if (Tick != null) Tick();
                }
                finally { Interlocked.Exchange(ref busy, 0); }
            };
            new Thread(() =>
            {
                var clock = Stopwatch.StartNew();
                double last = -1000;
                while (run == me && !on.IsDisposed)
                {
                    double before = clock.Elapsed.TotalMilliseconds;
                    if (Native.DwmFlush() != 0 || clock.Elapsed.TotalMilliseconds - before < 0.5) Thread.Sleep(4); // no screen to wait for
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (now - last < Volatile.Read(ref gap) * 0.75 || !on.IsHandleCreated) continue;
                    if (Interlocked.Exchange(ref busy, 1) != 0) continue; // still drawing the last one
                    last = now;
                    try { on.BeginInvoke(frame); } catch (InvalidOperationException) { return; } // closing
                }
            }) { IsBackground = true, Name = "frames" }.Start();
        }

        void LookAtScreen()
        {
            sinceLook.Restart();
            int hz = Native.RefreshRate((on.IsHandleCreated ? Screen.FromControl(on) : Screen.PrimaryScreen).DeviceName);
            int every = (hz + MaxFps - 2) / MaxFps;     // 240 Hz: every 2nd frame, so the steps stay even
            Volatile.Write(ref gap, 1000.0 * Math.Max(1, every) / hz);
        }
    }
}
