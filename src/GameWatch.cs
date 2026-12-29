using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Follows the log file one Roblox client writes, to tell a dropped connection or a crash from someone
    /// leaving on purpose. Only reads the file; the client itself is never touched.
    /// Read() is called from one background thread at a time.
    /// </summary>
    internal class GameWatch
    {
        static readonly string LogDir = Environment.GetEnvironmentVariable("MRG_TEST_LOGS") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

        readonly long userId;
        readonly DateTime started = DateTime.MinValue; // UTC
        readonly HashSet<string> notMine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string path;
        long pos;
        readonly List<byte> rest = new List<byte>(); // a last line that isn't finished yet
        double joinedAt;

        public bool Joined;       // has been in a game
        public bool Left;         // left the game or closed Roblox from inside it: from then on the user is in charge
        public bool Lost;         // the connection to the current game ended
        public int Code;          // Roblox's error code for that, 0 = none given
        public DateTime LostAt;   // UTC, when this app noticed

        // used by MainForm
        public DateTime ClosedAt;
        public bool Told, Flashed;

        public GameWatch(int pid, long userId)
        {
            this.userId = userId;
            try { using (var p = Process.GetProcessById(pid)) started = p.StartTime.ToUniversalTime(); } catch (Exception) { }
        }

        /// <summary>
        /// Only endings nobody chose: connection problems and servers shutting down. Kicks, bans, the idle limit
        /// and signing in somewhere else are left alone.
        /// </summary>
        public bool ShouldRejoin
        {
            get { return Code == 0 || Code == 266 || Code == 277 || Code == 279 || Code == 290 || ServerGone; }
        }

        /// <summary>
        /// Roblox is open but never got into the game: a restricted or full game, a message only its window shows.
        /// Without a log to go by, this stays false.
        /// </summary>
        public bool NotIn
        {
            get { return path != null && !Joined && !Left && (DateTime.UtcNow - started).TotalSeconds > 30; }
        }

        public bool ServerGone { get { return Code == 288 || Code == 301; } }

        public string Reason
        {
            get
            {
                if (ServerGone) return "The server shut down";
                if (ShouldRejoin) return "Lost connection";
                switch (Code)
                {
                    case 267: return "Kicked by the game";
                    case 264:
                    case 273:
                    case 276: return "Signed in somewhere else";
                    case 278: return "Idle for too long";
                }
                return Code < 0 ? "Disconnected by Roblox" : "Disconnected by Roblox (error " + Code + ")";
            }
        }

        // "2026-01-31T16:32:07.888Z,3778.888672,7754,7 [FLog::Network] Disconnect reason received: 301"
        static readonly Regex Line = new Regex(@"^\S+Z,([\d.]+),\S*\s\[(\w+(?:::\w+)?)\]\s(.*)$");
        static readonly Regex Reason1 = new Regex(@"^(?:Disconnect reason received:|Disconnection Notification\. Reason:|Sending disconnect with reason:)\s*(\d+)");
        // newer clients say it in words: "Client has been disconnected with reason: Disconnected due to timeout, please reconnect"
        static readonly Regex Reason2 = new Regex(@"^(?:Client has been disconnected|Lost connection) with reason\s*:\s*(.*)$");

        /// <summary>
        /// Error code for Roblox's own sentences. 0 = the connection ended with nothing more said, -1 = words this
        /// app doesn't know: maybe a message from the game that kicked the player, so not a reason to rejoin.
        /// </summary>
        static int CodeFor(string words)
        {
            int n;
            string s = words.Trim().ToLowerInvariant();
            if (int.TryParse(s, out n)) return n;
            if (Has(s, "another device", "different device", "same account", "already playing")) return 273;
            if (Has(s, "kicked", "moderator", "banned")) return 267;
            if (Has(s, "being idle", "idle for")) return 278;
            if (Has(s, "has shut down", "was shut down", "was shutdown", "shutting down", "temporarily shut down")) return 288;
            if (Has(s, "due to timeout", "timed out", "internet connection", "while sending data", "while receiving data",
                "while streaming data", "problem sending data", "problem receiving data", "problem streaming data",
                "lost connection to the game server")) return 277;
            if (s == "" || Has(s, "disconnected from game, please", "disconnected from experience, please", "due to an unknown error")) return 0;
            return -1;
        }

        static bool Has(string s, params string[] any) { return any.Any(a => s.Contains(a)); }

        static readonly Regex JoinUser = new Regex(@"game_join_loadtime:.*\buserid:(\d+)");
        static readonly Regex Stamp = new Regex(@"_(\d{8}T\d{6})Z_Player_\w+?\.log$", RegexOptions.IgnoreCase);

        public void Read()
        {
            try
            {
                if (path == null || !File.Exists(path)) Find();
                if (path == null) return;
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (f.Length < pos) { pos = 0; rest.Clear(); }
                    f.Position = pos;
                    var buf = new byte[65536];
                    int n;
                    while ((n = f.Read(buf, 0, buf.Length)) > 0)
                    {
                        pos += n;
                        for (int i = 0; i < n; i++)
                        {
                            if (buf[i] != '\n') { rest.Add(buf[i]); continue; }
                            string line = Encoding.UTF8.GetString(rest.ToArray()).TrimEnd('\r');
                            rest.Clear();
                            if (!Take(line)) { Forget(); return; } // another account's log; look again next time
                        }
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>The log's name holds the time its client started.</summary>
        void Find()
        {
            path = null;
            if (started == DateTime.MinValue || !Directory.Exists(LogDir)) return;
            double best = 20;
            foreach (string f in Directory.GetFiles(LogDir, "*_Player_*.log"))
            {
                var m = Stamp.Match(f);
                DateTime t;
                if (!m.Success || f.IndexOf("CrashHandler", StringComparison.OrdinalIgnoreCase) >= 0 || notMine.Contains(f)) continue;
                if (!DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t)) continue;
                double after = (t - started).TotalSeconds;
                if (after < -2) continue; // older than this client: the same account's previous game
                if (after < best) { best = after; path = f; }
            }
        }

        void Forget()
        {
            notMine.Add(path);
            path = null; pos = 0; rest.Clear();
            Joined = Left = Lost = false; Code = 0; joinedAt = 0;
        }

        /// <summary>False = this log belongs to a different account.</summary>
        bool Take(string line)
        {
            var m = Line.Match(line);
            if (!m.Success) return true;
            string kind = m.Groups[2].Value, text = m.Groups[3].Value;
            double at;
            double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out at);

            if (kind == "FLog::GameJoinLoadTime")
            {
                var u = JoinUser.Match(text);
                return !u.Success || userId == 0 || u.Groups[1].Value == userId.ToString();
            }
            if (kind == "FLog::Output" && text.StartsWith("! Joining game '"))
            {
                Joined = true; joinedAt = at;
                Lost = false; Code = 0; Told = Flashed = false;
            }
            else if (kind == "FLog::SingleSurfaceApp" && (text.StartsWith("leaveUGCGameInternal") || text.StartsWith("shutDown:"))) Left = true;
            else if (kind == "FLog::Network" && Joined && at - joinedAt > 3) // moving to another place: the old connection ends just after
            {
                var r = Reason1.Match(text);
                if (r.Success) { MarkLost(); if (Code <= 0) int.TryParse(r.Groups[1].Value, out Code); }
                else if (text.StartsWith("Connection lost")) MarkLost();
                else if ((r = Reason2.Match(text)).Success) { MarkLost(); if (Code == 0) Code = CodeFor(r.Groups[1].Value); }
            }
            return true;
        }

        void MarkLost()
        {
            if (Lost) return;
            Lost = true;
            LostAt = DateTime.UtcNow;
        }
    }
}
