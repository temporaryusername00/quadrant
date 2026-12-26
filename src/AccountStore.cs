using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace MultiRobloxGrid
{
    public class Account
    {
        public long UserId { get; set; }
        public string Username { get; set; }
        public string DisplayName { get; set; }
        public string Alias { get; set; }
        public string Cookie { get; set; }

        /// <summary>What the user calls this account: their nickname for it, else the display name.</summary>
        public string Label
        {
            get
            {
                if (!string.IsNullOrEmpty(Alias)) return Alias;
                if (!string.IsNullOrEmpty(DisplayName)) return DisplayName;
                return Username;
            }
        }
    }

    /// <summary>A game on the home screen. LinkCode is set for a private server link.</summary>
    public class SavedGame
    {
        public string Name { get; set; }
        public long PlaceId { get; set; }
        public string LinkCode { get; set; }
        /// <summary>Local time of the last launch, "2026-01-31 18:05" (sorts as text). Null = never.</summary>
        public string LastPlayed { get; set; }
    }

    /// <summary>A named set of accounts (user IDs) that can be ticked with one click.</summary>
    public class AccountGroup
    {
        public string Name { get; set; }
        public List<long> Accounts { get; set; }
    }

    public class Settings
    {
        public string LastPlace { get; set; }
        public string LastJob { get; set; }
        public string Layout { get; set; }
        public bool Embedded { get; set; }
        public int LaunchDelaySeconds { get; set; }
        public List<long> Selected { get; set; }
        /// <summary>Last window placement: "x,y,width,height,maximized".</summary>
        public string Window { get; set; }
        /// <summary>Theme name (Violet, Ocean, ... or Custom), its custom color (ARGB) and the matte finish.</summary>
        public string Theme { get; set; }
        public int ThemeColor { get; set; }
        public bool Matte { get; set; }
        /// <summary>The first-launch walkthrough was finished or skipped (null = settings from before it existed).</summary>
        public bool? TourSeen { get; set; }
        public List<SavedGame> SavedGames { get; set; }
        public List<AccountGroup> Groups { get; set; }
        public Settings()
        {
            Layout = "Auto"; LaunchDelaySeconds = 0; Theme = "Violet";
            SavedGames = new List<SavedGame>(); Groups = new List<AccountGroup>();
        }
    }

    /// <summary>
    /// Accounts are stored in %APPDATA%\MultiRobloxGrid\accounts.dat, encrypted with Windows DPAPI
    /// (CurrentUser scope): only this Windows user on this PC can decrypt the cookies.
    /// </summary>
    internal static class AccountStore
    {
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("MultiRobloxGrid.v1");
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static string Dir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("MRG_DATA_DIR"); // used for testing
                if (string.IsNullOrEmpty(d))
                    d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MultiRobloxGrid");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        static string AccountsPath { get { return Path.Combine(Dir, "accounts.dat"); } }
        static string SettingsPath { get { return Path.Combine(Dir, "settings.json"); } }

        public static List<Account> LoadAccounts()
        {
            try
            {
                if (!File.Exists(AccountsPath)) return new List<Account>();
                byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(AccountsPath), Entropy, DataProtectionScope.CurrentUser);
                return Json.Deserialize<List<Account>>(Encoding.UTF8.GetString(plain)) ?? new List<Account>();
            }
            catch
            {
                return new List<Account>();
            }
        }

        public static void SaveAccounts(List<Account> accounts)
        {
            byte[] plain = Encoding.UTF8.GetBytes(Json.Serialize(accounts));
            byte[] enc = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            string tmp = AccountsPath + ".tmp";
            File.WriteAllBytes(tmp, enc);
            if (File.Exists(AccountsPath)) File.Replace(tmp, AccountsPath, null);
            else File.Move(tmp, AccountsPath);
        }

        public static Settings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var s = Json.Deserialize<Settings>(File.ReadAllText(SettingsPath)) ?? new Settings();
                    if (s.LaunchDelaySeconds < Launcher.MinSignInGapSeconds) s.LaunchDelaySeconds = 0; // older, too short choices
                    if (s.TourSeen == null) s.TourSeen = true; // already used the app before the walkthrough was added
                    // tolerate a hand-edited file
                    s.SavedGames = (s.SavedGames ?? new List<SavedGame>()).FindAll(g => g != null && g.PlaceId > 0 && !string.IsNullOrEmpty(g.Name));
                    s.Groups = (s.Groups ?? new List<AccountGroup>()).FindAll(g => g != null && g.Accounts != null && !string.IsNullOrEmpty(g.Name));
                    return s;
                }
            }
            catch { }
            return new Settings { TourSeen = false };
        }

        public static void SaveSettings(Settings s)
        {
            try { File.WriteAllText(SettingsPath, Json.Serialize(s)); } catch { }
        }
    }
}
