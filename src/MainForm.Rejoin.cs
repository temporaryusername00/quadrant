using System;
using System.Linq;
using System.Threading.Tasks;

namespace MultiRobloxGrid
{
    // Auto-rejoin: puts an account back in its game after a lost connection, a server shutdown or a crash.
    internal partial class MainForm
    {
        const int MaxRejoins = 3;               // per account...
        static readonly TimeSpan RejoinWindow = TimeSpan.FromMinutes(30); // ...in this long

        readonly System.Windows.Forms.Timer watchTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        bool watchBusy, checkOnline;

        void SetUpRejoin()
        {
            watchTimer.Tick += delegate { WatchGames(); UpdatePlayTimes(); if (flashing && Looking()) StopFlash(); };
            Activated += delegate { StopFlash(); };
            watchTimer.Start();
            FormClosed += delegate { watchTimer.Dispose(); };
        }

        bool flashing;

        /// <summary>The user has the app or one of its games in front.</summary>
        bool Looking()
        {
            IntPtr fg = Native.GetForegroundWindow();
            return fg == Handle || grid.Tiles.Any(t => t.Hwnd != IntPtr.Zero && t.Hwnd == fg);
        }

        /// <summary>Asks for attention with the taskbar icon, unless the user is looking at the app already.</summary>
        void Flash()
        {
            if (!settings.FlashTaskbar || Looking()) return;
            flashing = true;
            Native.FlashTaskbar(Handle, true);
        }

        void StopFlash()
        {
            if (!flashing) return;
            flashing = false;
            Native.FlashTaskbar(Handle, false);
        }

        void UpdatePlayTimes() { foreach (var t in grid.Tiles) t.RefreshPlayTime(); }

        void WatchGames()
        {
            if (watchBusy) return;
            var watches = grid.Tiles.Where(t => t.Watch != null).Select(t => t.Watch).ToList();
            if (watches.Count == 0) return;
            watchBusy = true;
            bool ask = checkOnline;
            Task.Run(() =>
            {
                bool? online = null;
                try
                {
                    foreach (var w in watches) w.Read();
                    if (ask) online = RobloxApi.Online();
                }
                finally { UI(() => { watchBusy = false; CheckGames(online); }); }
            });
        }

        /// <summary>online: null = not asked yet.</summary>
        void CheckGames(bool? online)
        {
            checkOnline = false;
            DateTime now = DateTime.UtcNow;
            foreach (var t in grid.Tiles.ToArray())
            {
                var w = t.Watch;
                if (w == null) continue;
                string why;
                if (t.Alive)
                {
                    bool lost = w.Lost && !w.Left;
                    string status = lost ? "Disconnected" : w.NotIn ? "Not in game" : "Playing";
                    if (t.Status != status)
                    {
                        if (status == "Not in game") SetStatus(t.Caption + " hasn't got into the game. Its window may say why.", true);
                        else if (t.Status == "Not in game" && !lost) SetStatus(t.Caption + " is in the game.");
                        t.Status = status;
                        if (status == "Playing") t.StartClock(); else t.StopClock();
                        t.RefreshHeader();
                        list.Invalidate();
                    }
                    if (lost) FlashOnce(w);
                    // a moment for Roblox to reconnect or move the player by itself
                    if (!lost || (now - w.LostAt).TotalSeconds < 10) continue;
                    why = w.Reason;
                    if (!w.ShouldRejoin) { Tell(t, why + ". Not rejoining."); continue; }
                }
                else
                {
                    if (t.Hwnd != IntPtr.Zero) continue; // gone this very moment: the grid marks it closed next, then it is looked at
                    if (t.Status != "Closed") { t.Watch = null; continue; }
                    // the last lines may still be on their way to the log
                    if (w.ClosedAt == DateTime.MinValue) w.ClosedAt = now;
                    if ((now - w.ClosedAt).TotalSeconds < 4) continue;
                    if (!w.Joined || w.Left || (w.Lost && !w.ShouldRejoin)) { t.Watch = null; continue; }
                    why = w.Lost ? w.Reason : "Roblox closed unexpectedly";
                    FlashOnce(w);
                }

                if (!settings.AutoRejoin || t.Account == null || t.Target == null) { Tell(t, why + "."); continue; }
                t.Rejoins.RemoveAll(d => now - d > RejoinWindow);
                if (t.Rejoins.Count >= MaxRejoins) { Tell(t, why + ". It keeps happening, so it won't rejoin again by itself."); continue; }
                if (online != true)
                {
                    checkOnline = true;
                    if (online == false) Tell(t, why + ". Rejoining when the internet is back.");
                    continue;
                }
                Rejoin(t, why, w.ServerGone);
            }
        }

        /// <summary>Once for each time an account drops out.</summary>
        void FlashOnce(GameWatch w)
        {
            if (w.Flashed) return;
            w.Flashed = true;
            Flash();
        }

        void Tell(Tile t, string what)
        {
            if (t.Watch.Told) return;
            t.Watch.Told = true;
            SetStatus(t.Caption + ": " + what, true);
        }

        void Rejoin(Tile t, string why, bool serverGone)
        {
            StopGame(t);
            // that server doesn't exist any more: any other one of the same game
            if (serverGone && !string.IsNullOrEmpty(t.Target.JobId))
                t.Target = new JoinTarget { PlaceId = t.Target.PlaceId, LinkCode = t.Target.LinkCode };
            t.Rejoins.Add(DateTime.UtcNow);
            t.Note = why + ". Rejoining.";
            Enqueue(t, true);
            SetStatus(t.Caption + ": " + t.Note);
            statusBar.Invalidate();
        }
    }
}
