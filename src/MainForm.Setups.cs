using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>Setups: a set of accounts, the game and server they play and the grid layout, saved together and started with one click.</summary>
    internal partial class MainForm
    {
        readonly FlatButton setupsBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Menus.Stack, AccessibleName = "Setups" };

        void SetUpSetups()
        {
            home.SetupPicked = c => { LoadSetup(c.Saved); SetStatus(c.Name + " is ready. Press Launch to start it."); };
            home.SetupLaunched = c => UI(() => LaunchSetup(c.Saved));
            home.SetupMenuRequested = (c, at) => ShowSetupMenu(c.Saved, at);
            home.SaveSetupRequested = () => UI(NewSetup);
            setupsBtn.Click += delegate { ShowSetupsMenu(); };
            tips.SetToolTip(setupsBtn, "Setups");
        }

        static JoinTarget TargetOf(SavedSetup s)
        {
            try { return JoinTarget.Parse(s.Game, s.Server); }
            catch (Exception) { return null; }
        }

        static bool SameServer(JoinTarget a, JoinTarget b)
        {
            return a != null && b != null && a.PlaceId == b.PlaceId && (a.LinkCode ?? "") == (b.LinkCode ?? "")
                && string.Equals(a.JobId ?? "", b.JobId ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Its accounts that are still in the account list.</summary>
        List<Account> PlayersOf(SavedSetup s) { return accounts.Where(a => s.Accounts.Contains(a.UserId)).ToList(); }

        bool IsLoaded(SavedSetup s)
        {
            if (grid.LayoutMode != s.Layout || !list.Checked.SetEquals(s.Accounts)) return false;
            try { return SameServer(TargetOf(s), JoinTarget.Parse(gameLink, serverId)); }
            catch (Exception) { return false; }
        }

        static string CountOf(int n) { return n == 1 ? "1 account" : n + " accounts"; }

        /// <summary>Shows the setups, and which one is chosen now, on the home screen.</summary>
        void RefreshSetups()
        {
            var cards = settings.Setups.Select(s =>
            {
                var t = TargetOf(s);
                return new SetupCard { Saved = s, PlaceId = t.PlaceId, Name = s.Name, Note = CountOf(PlayersOf(s).Count) + " \u00B7 " + NameOf(t, s.Game), On = IsLoaded(s) };
            }).ToList();
            home.SetSetups(cards, cards.Count > 0 || (accounts.Count > 0 && ChosenGame() != null));
            GameArt.Request(cards.Select(c => c.PlaceId).Distinct().ToList());
        }

        /// <summary>Ticks its accounts and chooses its game, server and layout.</summary>
        void LoadSetup(SavedSetup s)
        {
            list.SetChecked(PlayersOf(s).Select(a => a.UserId).ToList());
            SetLayout(s.Layout);
            SetGame(s.Game, s.Server ?? "");
        }

        void LaunchSetup(SavedSetup s)
        {
            var target = TargetOf(s);
            var players = PlayersOf(s);
            // an account can only be in one game: those that are somewhere else have to leave it first
            var away = grid.Tiles.Where(t => players.Contains(t.Account) && !t.Failed && t.Status != "Closed" && !Fits(t.Target, target)).ToList();
            var playing = away.Where(t => t.Alive).ToList();
            if (playing.Count > 0)
            {
                bool one = playing.Count == 1;
                var r = Dialog.Show(this, "Launch " + s.Name,
                    (one ? playing[0].Caption + " is" : playing.Count + " of these accounts are") + " in another game. Close " + (one ? "it" : "those games") + " and move " + (one ? "that account" : "them") + " over?",
                    "Move " + (one ? "it" : "them"), "Cancel", "Leave " + (one ? "it" : "them"));
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.No) away.Clear();
            }
            LoadSetup(s);
            foreach (var t in away) if (!t.IsDisposed) CloseClient(t);
            LaunchAccounts(players);
        }

        /// <summary>A game that is already where the setup wants it. Without a set server, any server of that game will do.</summary>
        static bool Fits(JoinTarget now, JoinTarget wanted)
        {
            if (now == null) return false;
            return SameServer(string.IsNullOrEmpty(wanted.JobId) ? new JoinTarget { PlaceId = now.PlaceId, LinkCode = now.LinkCode } : now, wanted);
        }

        /// <summary>True if there is something to save. If not, says what is missing.</summary>
        bool CanSaveSetup()
        {
            if (list.Checked.Count == 0) { SetStatus("Tick the accounts you want in the setup first.", true); return false; }
            if (ChosenGame() == null) { SetStatus("Choose a game for the setup first.", true); return false; }
            return true;
        }

        void Fill(SavedSetup s)
        {
            s.Accounts = CheckedIds();
            s.Game = gameLink;
            s.Server = serverId;
            s.Layout = grid.LayoutMode;
        }

        void NewSetup()
        {
            if (!CanSaveSetup()) return;
            string name = AskSetupName("Save as a setup", "Saves the " + (list.Checked.Count == 1 ? "ticked account" : list.Checked.Count + " ticked accounts") + ", the game and the grid layout under this name:", FreeName(NameOf(ChosenGame(), gameLink)), null);
            if (name == null) return;
            var s = new SavedSetup { Name = name };
            Fill(s);
            settings.Setups.Add(s);
            SetupsChanged();
            SetStatus("Saved the setup " + name + ". Its play button starts everything.");
        }

        string FreeName(string name)
        {
            string free = name;
            for (int i = 2; settings.Setups.Any(x => string.Equals(x.Name, free, StringComparison.CurrentCultureIgnoreCase)); i++) free = name + " " + i;
            return free;
        }

        string AskSetupName(string title, string label, string value, SavedSetup self)
        {
            return AskName(title, label, value, "setup", settings.Setups.Where(x => x != self).Select(x => x.Name).ToList());
        }

        void ShowSetupMenu(SavedSetup s, Point at)
        {
            var m = Menus.New();
            Menus.Add(m.Items, Ui.GPlay, "Launch this setup", () => LaunchSetup(s));
            Menus.Line(m.Items);
            Menus.Add(m.Items, Ui.GRefresh, "Change to what's chosen now", () =>
            {
                if (!CanSaveSetup()) return;
                Fill(s);
                SetupsChanged();
                SetStatus("Updated " + s.Name + ".");
            }, false, !IsLoaded(s));
            Menus.Add(m.Items, Menus.Rename, "Rename", () =>
            {
                string name = AskSetupName("Rename setup", "Name for this setup", s.Name, s);
                if (name == null) return;
                s.Name = name;
                SetupsChanged();
            });
            Menus.AddDanger(m.Items, Menus.Trash, "Delete setup", () =>
            {
                if (Dialog.Show(this, "Delete setup", "Delete the setup " + s.Name + "? Its accounts and game stay.", "Delete", "Cancel", null, true) != DialogResult.OK) return;
                settings.Setups.Remove(s);
                SetupsChanged();
            });
            m.Show(home, at);
        }

        /// <summary>The menu in the top bar, which is also there while games are running.</summary>
        void ShowSetupsMenu()
        {
            var m = Menus.New();
            foreach (var s in settings.Setups)
            {
                var setup = s;
                Menus.Add(m.Items, Ui.GPlay, MenuText("Launch " + s.Name), () => LaunchSetup(setup)).Value = CountOf(PlayersOf(s).Count);
            }
            if (settings.Setups.Count > 0) Menus.Line(m.Items);
            Menus.Add(m.Items, Ui.GAdd, "Save as a setup", NewSetup);
            Menus.Below(m, setupsBtn, MenuGap);
        }

        /// <summary>An account was removed from the app: take it out of its setups too.</summary>
        void ForgetInSetups(long userId)
        {
            foreach (var s in settings.Setups) s.Accounts.Remove(userId);
            settings.Setups.RemoveAll(s => s.Accounts.Count == 0);
            SetupsChanged();
        }

        void SetupsChanged()
        {
            SaveSettings();
            RefreshSetups();
        }
    }
}
