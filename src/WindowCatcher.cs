using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Hears from Windows the moment a starting game creates, shows or moves its window, and keeps that window unseen
    /// until it is lined up with its tile, instead of letting it appear somewhere else first. It only listens; nothing
    /// runs inside Roblox. It has a thread of its own, so it is just as quick while the app is busy.
    /// </summary>
    internal class WindowCatcher : IDisposable
    {
        delegate void Heard(IntPtr hook, uint what, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint from, uint to, IntPtr module, Heard cb, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        const uint Create = 0x8000, Show = 0x8002, Hidden = 0x8003, Moved = 0x800B, Quit = 0x0012;
        const uint OutsideSkipOwn = 2;

        /// <summary>Set when a game's window shows up, for whoever is waiting for it.</summary>
        public static readonly AutoResetEvent Shown = new AutoResetEvent(false);

        readonly HashSet<uint> before = Launcher.RobloxPids();
        readonly HashSet<uint> others = new HashSet<uint>();
        readonly Action<IntPtr> place;
        readonly object gate = new object();
        Heard heard;                        // kept, or it would be collected while Windows still calls it
        IntPtr game, moves;
        uint threadId;
        bool settled, over, wasHidden;
        long blinkEnds;                     // while the window is being hidden and shown again (0 = not)
        int tries = 60;                     // if Roblox insists on another place, the normal alignment takes over

        /// <summary>Listens from the moment this returns. Create it before the game is started.</summary>
        /// <param name="place">Puts the game's window where it belongs. Called on the listening thread.</param>
        public WindowCatcher(Action<IntPtr> place)
        {
            this.place = place;
            var ready = new ManualResetEvent(false);
            var thread = new Thread(delegate ()
            {
                threadId = Native.GetCurrentThreadId();
                using (var self = Process.GetCurrentProcess()) IsGame((uint)self.Id); // the first look is slow: get it over with
                heard = Hear;
                IntPtr all = SetWinEventHook(Create, Hidden, IntPtr.Zero, heard, 0, 0, OutsideSkipOwn);
                ready.Set();
                Application.Run();
                UnhookWinEvent(all);
                if (moves != IntPtr.Zero) UnhookWinEvent(moves);
            });
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest; // it does next to nothing, but on time
            thread.Start();
            ready.WaitOne();
        }

        void Hear(IntPtr source, uint what, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || child != 0 || h == IntPtr.Zero || (what != Create && what != Show && what != Hidden && what != Moved)) return;
            lock (gate)
            {
                if (over) return;
                if (h != game && !settled && (game == IntPtr.Zero || !Native.IsWindow(game)))
                {
                    uint pid;
                    Native.GetWindowThreadProcessId(h, out pid);
                    if (before.Contains(pid) || others.Contains(pid) || Native.ClassOf(h) != "WINDOWSCLIENT" || !IsGame(pid)) return;
                    game = h;
                    wasHidden = false;
                    blinkEnds = HideUnseen(h) ? Stopwatch.GetTimestamp() + Stopwatch.Frequency : 0;
                    if (moves != IntPtr.Zero) UnhookWinEvent(moves);
                    moves = SetWinEventHook(Moved, Moved, IntPtr.Zero, heard, pid, thread, OutsideSkipOwn);
                }
                if (h != game) return;
                if (what == Hidden) { wasHidden = true; return; }
                if (blinkEnds != 0)
                {
                    // nobody may touch its style until it shows again: writing back what was read a moment
                    // earlier would leave it hidden for good
                    if (!(what == Show && wasHidden) && Stopwatch.GetTimestamp() < blinkEnds) return;
                    blinkEnds = 0;
                }
            }
            if (tries-- > 0) place(h);
            if (what == Show) Shown.Set();
        }

        /// <summary>
        /// Makes the window invisible, and stops Windows from playing its opening animation: that one draws the window
        /// even while it is invisible. An animation that is already running only ends when the window is hidden.
        /// </summary>
        /// <returns>True if it is being hidden and shown again right now.</returns>
        static bool HideUnseen(IntPtr h)
        {
            int on = 1;
            DwmSetWindowAttribute(h, 3, ref on, 4); // no transitions
            bool late = Native.IsWindowVisible(h);
            const uint quiet = 0x4017; // async, no activate, keep size, place and order
            if (late) Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, quiet | 0x80);
            Native.SetSolid(h, 0);
            if (late) Native.SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, quiet | 0x40);
            return late;
        }

        /// <summary>This window is about to be hidden and shown again: leave it alone for now.</summary>
        public bool Blinking(IntPtr h) { lock (gate) return h == game && blinkEnds != 0 && Stopwatch.GetTimestamp() < blinkEnds; }

        bool IsGame(uint pid)
        {
            // asked for every window that opens anywhere, and an answer that is late shows: so not through Process, which is slow
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return false; // not readable right now: ask again at its next sign of life
            var file = new StringBuilder(1024);
            int n = file.Capacity;
            bool ok = QueryFullProcessImageName(p, 0, file, ref n);
            CloseHandle(p);
            if (!ok) return false;
            if (string.Equals(Path.GetFileNameWithoutExtension(file.ToString()), Launcher.ProcessName, StringComparison.OrdinalIgnoreCase)) return true;
            others.Add(pid);
            return false;
        }

        /// <summary>The game is in its tile: from here only its own moves matter, until the next launch.</summary>
        public void Settle() { lock (gate) settled = true; }

        /// <summary>Stops listening. A game that never made it into a tile is shown again.</summary>
        public void Dispose()
        {
            lock (gate)
            {
                if (over) return;
                over = true;
                if (!settled && game != IntPtr.Zero && Native.IsWindow(game)) Native.SetSolid(game, 1);
            }
            PostThreadMessage(threadId, Quit, IntPtr.Zero, IntPtr.Zero);
        }
    }
}
