using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace MultiRobloxGrid
{
    internal class JoinTarget
    {
        public long PlaceId;
        public string JobId;        // specific public server (gameInstanceId)
        public string LinkCode;     // private server link code

        public string Describe()
        {
            if (!string.IsNullOrEmpty(LinkCode)) return "place " + PlaceId + " (private server)";
            if (!string.IsNullOrEmpty(JobId)) return "place " + PlaceId + " server " + JobId;
            return "place " + PlaceId;
        }

        /// <summary>Accepts a place id, any roblox.com game URL (with privateServerLinkCode / gameInstanceId), or a start?placeId= URL.</summary>
        public static JoinTarget Parse(string place, string job)
        {
            const string NotAGame = "That doesn't look like a game link or place ID.";
            try
            {
                var t = Read(place, job, NotAGame);
                if (t.PlaceId <= 0) throw new Exception(NotAGame);
                return t;
            }
            catch (OverflowException) { throw new Exception(NotAGame); } // a number longer than any place ID
        }

        static JoinTarget Read(string place, string job, string notAGame)
        {
            place = (place ?? "").Trim();
            job = (job ?? "").Trim();
            var t = new JoinTarget();
            long id;
            Match m;
            if (long.TryParse(place, out id)) t.PlaceId = id;
            else if ((m = Regex.Match(place, @"/games/(\d+)", RegexOptions.IgnoreCase)).Success) t.PlaceId = long.Parse(m.Groups[1].Value);
            else if ((m = Regex.Match(place, @"[?&]placeId=(\d+)", RegexOptions.IgnoreCase)).Success) t.PlaceId = long.Parse(m.Groups[1].Value);
            else throw new Exception(notAGame);

            if ((m = Regex.Match(place, @"[?&]privateServerLinkCode=([^&#]+)", RegexOptions.IgnoreCase)).Success) t.LinkCode = Uri.UnescapeDataString(m.Groups[1].Value);
            if ((m = Regex.Match(place, @"[?&](?:gameInstanceId|jobId|gameId)=([0-9a-fA-F-]{36})", RegexOptions.IgnoreCase)).Success) t.JobId = m.Groups[1].Value;
            if (job.Length > 0)
            {
                if (!Regex.IsMatch(job, @"^[0-9a-fA-F-]{36}$")) throw new Exception("The server ID should look like 1a2b3c4d-5e6f-... (36 characters).");
                t.JobId = job;
            }
            return t;
        }
    }

    internal static class Launcher
    {
        static readonly Random Rng = new Random();

        /// <summary>Roblox turned the client away with "429 Too Many Requests" (clients signing in too quickly).</summary>
        public class TooManySignInsException : Exception
        {
            public TooManySignInsException() : base("Roblox is limiting sign-ins right now. Wait a minute, then try again.") { }
        }

        // Every client signs in with a one-time ticket, and Roblox only accepts about one of those per
        // minute from the same connection. Measured: gaps up to 16 s are refused, 63 s and up work.
        public const int MinSignInGapSeconds = 65;
        static DateTime lastSignIn = DateTime.MinValue;

        // test aid: a stand-in player exe (no real login, no real Roblox) and a shorter gap
        static readonly string TestPlayer = Environment.GetEnvironmentVariable("MRG_TEST_PLAYER");
        public static readonly string ProcessName = string.IsNullOrEmpty(TestPlayer) ? "RobloxPlayerBeta" : Path.GetFileNameWithoutExtension(TestPlayer);

        /// <summary>Seconds until Roblox should accept another client sign-in (0 = now).</summary>
        public static int SecondsUntilNextSignIn(int wantedGap)
        {
            int gap = Math.Max(MinSignInGapSeconds, wantedGap);
            string test = Environment.GetEnvironmentVariable("MRG_TEST_GAP");
            if (!string.IsNullOrEmpty(TestPlayer) && !string.IsNullOrEmpty(test)) gap = int.Parse(test);

            // clients started before this app was opened count too
            DateTime last = lastSignIn;
            foreach (var p in Process.GetProcessesByName(ProcessName))
            {
                try { var s = p.StartTime.ToUniversalTime(); if (s > last) last = s; } catch { }
                p.Dispose();
            }
            if (last == DateTime.MinValue) return 0;
            return Math.Max(0, (int)Math.Ceiling(gap - (DateTime.UtcNow - last).TotalSeconds));
        }

        /// <summary>Finds the newest installed RobloxPlayerBeta.exe (official installer, Bloxstrap, Fishstrap...).</summary>
        public static string FindPlayerExe(out string versionFolder)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string[] roots =
            {
                Path.Combine(local, "Roblox", "Versions"),
                Path.Combine(local, "Bloxstrap", "Versions"),
                Path.Combine(local, "Fishstrap", "Versions"),
                Path.Combine(local, "Voidstrap", "Versions"),
                Path.Combine(pf86, "Roblox", "Versions"),
            };
            var found = new List<FileInfo>();
            foreach (string r in roots)
            {
                try
                {
                    if (!Directory.Exists(r)) continue;
                    foreach (string d in Directory.GetDirectories(r, "version-*"))
                    {
                        string exe = Path.Combine(d, "RobloxPlayerBeta.exe");
                        if (File.Exists(exe)) found.Add(new FileInfo(exe));
                    }
                }
                catch { }
            }
            versionFolder = null;
            if (found.Count == 0) return null;

            string latest = RobloxApi.GetLatestClientVersion();
            if (latest != null)
            {
                var match = found.FirstOrDefault(f => string.Equals(f.Directory.Name, latest, StringComparison.OrdinalIgnoreCase));
                if (match != null) { versionFolder = match.Directory.Name; return match.FullName; }
                return null; // installed client is outdated -> let the bootstrapper update it via the protocol
            }
            var newest = found.OrderByDescending(f => f.LastWriteTimeUtc).First();
            versionFolder = newest.Directory.Name;
            return newest.FullName;
        }

        public static string BuildProtocolUri(string ticket, JoinTarget t)
        {
            string tracker = ((long)(Rng.NextDouble() * 9e11) + 100000000000L).ToString();
            string attempt = Guid.NewGuid().ToString();
            string pl = "https://www.roblox.com/Game/PlaceLauncher.ashx?";
            if (!string.IsNullOrEmpty(t.LinkCode))
                pl += "request=RequestPrivateGame&placeId=" + t.PlaceId + "&linkCode=" + Uri.EscapeDataString(t.LinkCode) +
                      "&browserTrackerId=" + tracker + "&joinAttemptId=" + attempt + "&joinAttemptOrigin=privateServerListJoin";
            else if (!string.IsNullOrEmpty(t.JobId))
                pl += "request=RequestGameJob&browserTrackerId=" + tracker + "&placeId=" + t.PlaceId + "&gameId=" + t.JobId +
                      "&isPlayTogetherGame=false&joinAttemptId=" + attempt + "&joinAttemptOrigin=publicServerListJoin";
            else
                pl += "request=RequestGame&browserTrackerId=" + tracker + "&placeId=" + t.PlaceId +
                      "&isPlayTogetherGame=false&joinAttemptId=" + attempt + "&joinAttemptOrigin=PlayButton";

            long launchTime = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            return "roblox-player:1+launchmode:play+gameinfo:" + ticket +
                   "+launchtime:" + launchTime +
                   "+placelauncherurl:" + Uri.EscapeDataString(pl) +
                   "+browsertrackerid:" + tracker +
                   "+robloxLocale:en_us+gameLocale:en_us+channel:+LaunchExp:InApp";
        }

        public static HashSet<uint> RobloxPids()
        {
            var set = new HashSet<uint>();
            foreach (var p in Process.GetProcessesByName(ProcessName)) { set.Add((uint)p.Id); p.Dispose(); }
            return set;
        }

        /// <summary>
        /// Launches one client and waits for its game window. `claimed` = windows already owned by
        /// other tiles. Returns the new window handle, or IntPtr.Zero on timeout.
        /// </summary>
        public static IntPtr LaunchAndWait(Account acc, JoinTarget target, Func<IntPtr, bool> isClaimed,
                                           Action<string> status, CancellationToken ct, out int pid)
        {
            pid = 0;
            status("Signing in");
            bool test = !string.IsNullOrEmpty(TestPlayer);
            string ticket = test ? "test" : RobloxApi.GetAuthTicket(acc.Cookie);
            if (ct.IsCancellationRequested) return IntPtr.Zero;
            string uri = BuildProtocolUri(ticket, target);

            string ver;
            string exe = test ? TestPlayer : FindPlayerExe(out ver);
            Process proc = null;
            var before = RobloxPids(); // games that were already open are never mistaken for the new one
            lastSignIn = DateTime.UtcNow;
            if (exe != null)
            {
                status("Opening Roblox");
                var psi = new ProcessStartInfo(exe, "\"" + uri + "\"")
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(exe)
                };
                proc = Process.Start(psi);
                pid = proc != null ? proc.Id : 0;
            }
            else
            {
                status("Updating Roblox first");
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            }

            status("Joining the game");
            DateTime deadline = DateTime.UtcNow.AddSeconds(120);
            DateTime exitedAt = DateTime.MinValue;
            while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
            {
                WindowCatcher.Shown.WaitOne(500); // sooner if the window is already there
                if (proc != null && !proc.HasExited)
                {
                    string error = ErrorDialogText(pid);
                    if (error != null)
                    {
                        lastSignIn = DateTime.UtcNow; // the refused attempt counts toward the limit as well
                        try { proc.Kill(); } catch { }
                        if (Regex.IsMatch(error, @"\b429\b")) throw new TooManySignInsException();
                        throw new Exception("Roblox said: " + error);
                    }
                }
                else if (proc != null)
                {
                    // gone without ever showing a game (allow time in case it handed over to another process)
                    if (exitedAt == DateTime.MinValue) exitedAt = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - exitedAt).TotalSeconds > 20) throw new Exception("Roblox closed before the game opened.");
                }
                var pids = RobloxPids();
                pids.ExceptWith(before);
                if (pids.Count == 0) continue;
                var wins = Native.TopLevelWindowsOf(pids, "WINDOWSCLIENT");
                IntPtr pick = IntPtr.Zero;
                foreach (var w in wins)
                {
                    if (isClaimed(w)) continue;
                    uint wp;
                    Native.GetWindowThreadProcessId(w, out wp);
                    if (pid != 0 && wp == pid) { pick = w; break; }
                    if (pick == IntPtr.Zero && (pid == 0 || proc == null || proc.HasExited)) pick = w;
                }
                if (pick != IntPtr.Zero)
                {
                    uint wp;
                    Native.GetWindowThreadProcessId(pick, out wp);
                    pid = (int)wp;
                    return pick;
                }
            }
            return IntPtr.Zero;
        }

        /// <summary>Text of the "Authentication Failed" style message box a client is showing, or null.</summary>
        static string ErrorDialogText(int pid)
        {
            foreach (var h in Native.TopLevelWindowsOf(new HashSet<uint> { (uint)pid }, "#32770"))
            {
                string text = Regex.Replace(Native.DialogText(h), @"\s+", " ").Trim();
                if (text.Length > 0) return text;
            }
            return null;
        }
    }
}
