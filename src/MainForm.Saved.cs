using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>The game to play (top bar button, its menu, the home screen) and account groups (the buttons above the account list).</summary>
    internal partial class MainForm
    {
        // ================================================================== the game

        readonly GameButton gameBtn = new GameButton { AccessibleName = "Game" };
        readonly HomeView home = new HomeView();
        string gameLink = "", serverId = "";    // what Launch uses
        PopupForm gameMenu;
        DateTime gameMenuClosed;

        void SetUpGames()
        {
            gameLink = (settings.LastPlace ?? "").Trim();
            serverId = (settings.LastJob ?? "").Trim();
            // the click that closes the open menu (by leaving it) must not open it again
            gameBtn.Click += delegate { if ((DateTime.UtcNow - gameMenuClosed).TotalMilliseconds > 250) ShowGameMenu(); };
            tips.SetToolTip(gameBtn, "Change the game");
            home.PaintBack = grid.PaintBackdrop;
            home.Picked = PickCard;
            home.MenuRequested = (c, at) => ShowCardMenu(c, home.PointToScreen(at));
            home.AddRequested = () => UI(() => ShowGameMenu(true));
            grid.SetHome(home);
            RefreshGames();
        }

        /// <summary>The chosen game, without the server ID. Null if there is none yet.</summary>
        JoinTarget ChosenGame()
        {
            if (gameLink.Length == 0) return null;
            try { return JoinTarget.Parse(gameLink, ""); }
            catch (Exception) { return null; }
        }

        SavedGame SavedFor(JoinTarget t)
        {
            if (t == null) return null;
            return settings.SavedGames.FirstOrDefault(g => g.PlaceId == t.PlaceId && (g.LinkCode ?? "") == (t.LinkCode ?? ""));
        }

        /// <summary>The name in a link like /games/1818/Classic-Crossroads, or "".</summary>
        static string NameInLink(string link)
        {
            var m = Regex.Match(link, @"/games/\d+/([^/?#]+)", RegexOptions.IgnoreCase);
            return m.Success ? Uri.UnescapeDataString(m.Groups[1].Value).Replace('-', ' ').Trim() : "";
        }

        string NameOf(JoinTarget t)
        {
            var saved = SavedFor(t);
            if (saved != null) return saved.Name;
            string n = GameArt.NameOf(t.PlaceId) ?? NameInLink(gameLink);
            return n.Length > 0 ? n : "Place " + t.PlaceId;
        }

        static string PlayedNote(string when)
        {
            DateTime d;
            if (!DateTime.TryParseExact(when ?? "", PlayedFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return "Not played yet";
            int days = (DateTime.Today - d.Date).Days;
            return days <= 0 ? "Played today" : days == 1 ? "Played yesterday" : days < 7 ? "Played " + d.ToString("dddd") : "Played " + d.ToString("d MMM");
        }

        const string PlayedFormat = "yyyy-MM-dd HH:mm";

        void MarkPlayed(JoinTarget t)
        {
            var g = SavedFor(t);
            if (g == null) return;
            g.LastPlayed = DateTime.Now.ToString(PlayedFormat, CultureInfo.InvariantCulture);
            SaveSettings();
            RefreshGames();
        }

        /// <summary>The cards to show: the chosen game first if it isn't saved, then the saved ones, last played first.</summary>
        List<GameCard> Cards()
        {
            var chosen = ChosenGame();
            var current = SavedFor(chosen);
            var r = new List<GameCard>();
            if (chosen != null && current == null) r.Add(new GameCard { PlaceId = chosen.PlaceId, Name = NameOf(chosen), Note = "Not saved", On = true });
            foreach (var g in settings.SavedGames.OrderByDescending(g => g.LastPlayed ?? "", StringComparer.Ordinal).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
                r.Add(new GameCard { Saved = g, PlaceId = g.PlaceId, Name = g.Name, On = g == current, Note = (string.IsNullOrEmpty(g.LinkCode) ? "" : "Private server \u00B7 ") + PlayedNote(g.LastPlayed) });
            return r;
        }

        /// <summary>Shows the current choice, names and pictures everywhere.</summary>
        void RefreshGames()
        {
            var t = ChosenGame();
            gameBtn.PlaceId = t == null ? 0 : t.PlaceId;
            gameBtn.Text = t == null ? "Choose a game" : NameOf(t);
            gameBtn.Sub = t == null ? "Paste a link or pick a saved one" : !string.IsNullOrEmpty(t.LinkCode) ? "Private server"
                : serverId.Length > 0 || !string.IsNullOrEmpty(t.JobId) ? "Same server for everyone" : "Any server";
            gameBtn.Invalidate();
            var cards = Cards();
            home.SetCards(cards);
            if (gameMenu != null) gameMenu.Invalidate(true);
            GameArt.Request(cards.Select(c => c.PlaceId).Distinct().ToList());
        }

        void SetGame(string link, string server)
        {
            gameLink = link;
            serverId = server;
            SaveSettings();
            RefreshGames();
        }

        void PickCard(GameCard c)
        {
            if (gameMenu != null) gameMenu.Close();
            if (c.Saved == null) return; // the unsaved card is the chosen game already
            var g = c.Saved;
            // a server ID only works for the game it came from
            SetGame(GameLink(new JoinTarget { PlaceId = g.PlaceId, LinkCode = g.LinkCode }), c.On ? serverId : "");
            SetStatus("Game set to " + g.Name + ".");
        }

        void ShowCardMenu(GameCard c, Point screen)
        {
            var m = Ui.Menu();
            // the game menu stays open behind this one until something is picked
            Action<Action> then = a => { if (gameMenu != null) gameMenu.Close(); UI(a); };
            if (c.Saved == null) Ui.Item(m.Items, "Save this game", () => then(() => SaveGame(ChosenGame())));
            else
            {
                Ui.Item(m.Items, "Rename", () => then(() => RenameGame(c.Saved)));
                Ui.Item(m.Items, "Remove", () => then(() => RemoveGame(c.Saved)));
            }
            Form over = (Form)gameMenu ?? this;
            m.Show(over, over.PointToClient(screen));
        }

        /// <summary>The menu under the game button. With another: starts with an empty box, to add a game.</summary>
        void ShowGameMenu(bool another = false)
        {
            if (gameMenu != null) { gameMenu.Activate(); return; }
            var f = new PopupForm();
            GamePicker picker = null;
            Func<bool> use = () =>
            {
                string link = picker.Link.Text.Trim(), server = picker.Server.Text.Trim();
                try { JoinTarget.Parse(link, server); }
                catch (Exception ex) { picker.ShowError(link.Length == 0 ? "Paste a game link first." : ex.Message); return false; }
                f.Close();
                SetGame(link, server);
                return true;
            };
            picker = new GamePicker(another ? "" : gameLink, another ? "" : serverId, Cards().Where(c => c.Saved != null).ToList(), SavedFor(ChosenGame()) == null,
                () => { if (use()) SetStatus("Game set."); },
                () => { if (use()) UI(() => SaveGame(ChosenGame())); },
                PickCard, ShowCardMenu);
            f.Fill(picker);
            f.FormClosed += delegate
            {
                gameMenu = null;
                gameMenuClosed = DateTime.UtcNow;
                gameBtn.On = false;
                gameBtn.Invalidate();
            };
            gameMenu = f;
            gameBtn.On = true;
            gameBtn.Invalidate();
            var at = gameBtn.PointToScreen(new Point(0, gameBtn.Height + Ui.S(6)));
            var area = Screen.FromControl(this).WorkingArea;
            f.Location = new Point(Math.Max(area.Left, Math.Min(at.X, area.Right - f.Width)), Math.Max(area.Top, Math.Min(at.Y, area.Bottom - f.Height)));
            f.Show(this);
            picker.Link.Box.Focus();
            picker.Link.Box.SelectAll();
        }

        void SaveGame(JoinTarget t)
        {
            if (t == null) return;
            var have = SavedFor(t);
            if (have != null) { SetStatus(have.Name + " is already saved."); return; }
            // a name to start with; if it's only from the link, the real one follows as soon as Roblox answers
            string known = GameArt.NameOf(t.PlaceId);
            string name = Dialog.Ask(this, "Save game", "Name for this game", known ?? NameInLink(gameLink), known != null ? (Func<string>)null : () => RobloxApi.GetPlaceName(t.PlaceId));
            if (name == null) return;
            name = name.Trim();
            if (name.Length == 0) name = "Place " + t.PlaceId;
            settings.SavedGames.Add(new SavedGame { Name = name, PlaceId = t.PlaceId, LinkCode = t.LinkCode });
            SaveSettings();
            RefreshGames();
            SetStatus("Saved " + name + ".");
        }

        void RenameGame(SavedGame g)
        {
            string name = Dialog.Ask(this, "Rename game", "Name for this game", g.Name);
            if (name == null || name.Trim().Length == 0) return;
            g.Name = name.Trim();
            SaveSettings();
            RefreshGames();
        }

        void RemoveGame(SavedGame g)
        {
            if (Dialog.Show(this, "Remove saved game", "Remove " + g.Name + " from your saved games?", "Remove", "Cancel") != DialogResult.OK) return;
            settings.SavedGames.Remove(g);
            SaveSettings();
            RefreshGames();
        }

        /// <summary>Text for a menu item: not too long, and an "&amp;" in a name shows as one.</summary>
        static string MenuText(string s)
        {
            if (s.Length > 42) s = s.Substring(0, 40).TrimEnd() + "\u2026";
            return s.Replace("&", "&&");
        }

        // ================================================================== account groups

        const int GroupRows = 3; // more groups than fit in this many rows go into a "More" menu

        readonly Panel groupBar = new Panel { Dock = DockStyle.Top, BackColor = Ui.Bg };
        readonly Dictionary<FlatButton, AccountGroup> groupBtns = new Dictionary<FlatButton, AccountGroup>();

        /// <summary>Members that are still in the account list.</summary>
        List<long> MembersOf(AccountGroup g)
        {
            return accounts.Select(a => a.UserId).Where(id => g.Accounts.Contains(id)).ToList();
        }

        bool IsTicked(AccountGroup g)
        {
            var ids = MembersOf(g);
            return ids.Count > 0 && list.Checked.SetEquals(ids);
        }

        /// <summary>Builds the row of buttons again after groups or accounts changed.</summary>
        void RebuildGroups()
        {
            groupBar.SuspendLayout();
            foreach (var c in groupBar.Controls.Cast<Control>().ToArray()) { tips.SetToolTip(c, null); c.Dispose(); }
            groupBtns.Clear();

            var groups = settings.Groups;
            groupBar.Visible = accounts.Count > 1 || groups.Count > 0; // nothing to group with a single account
            int left = Ui.S(14), right = Ui.S(290) - Ui.S(14), gap = Ui.S(6), h = Ui.S(28);

            var add = new FlatButton(groups.Count == 0 ? "New group" : "", groups.Count == 0 ? ButtonKind.Secondary : ButtonKind.Icon) { Glyph = Ui.GAdd, AccessibleName = "New group" };
            add.Size = new Size(groups.Count == 0 ? Ui.S(108) : h, h);
            add.Click += delegate { UI(NewGroup); }; // later: making the group replaces this button
            tips.SetToolTip(add, "Save the ticked accounts as a group");

            int x = left, row = 0, shown = 0;
            foreach (var g in groups)
            {
                var b = GroupButton(g);
                if (row < GroupRows - 1 && x > left && x + b.Width > right) { x = left; row++; }
                if (row == GroupRows - 1)
                {
                    // the last row keeps room for "More" and the plus
                    int reserve = gap + add.Width + (shown < groups.Count - 1 ? gap + h : 0);
                    if (x + b.Width + reserve > right) { tips.SetToolTip(b, null); b.Dispose(); groupBtns.Remove(b); break; }
                }
                b.Location = new Point(x, row * (h + gap));
                groupBar.Controls.Add(b);
                x += b.Width + gap;
                shown++;
            }
            if (shown < groups.Count)
            {
                var rest = groups.Skip(shown).ToList();
                var moreBtn = new FlatButton("", ButtonKind.Icon) { Glyph = Ui.GMore, Size = new Size(h, h), AccessibleName = "More groups", Location = new Point(x, row * (h + gap)) };
                moreBtn.Click += delegate { ShowMoreGroups(moreBtn, rest); };
                tips.SetToolTip(moreBtn, "More groups");
                groupBar.Controls.Add(moreBtn);
                x += h + gap;
            }
            if (x > left && x + add.Width > right) { x = left; row++; }
            add.Location = new Point(x, row * (h + gap));
            groupBar.Controls.Add(add);
            groupBar.Height = (row + 1) * (h + gap) + Ui.S(6);
            groupBar.ResumeLayout();
            RefreshGroups();
        }

        /// <summary>Lights up the group that matches the ticked accounts.</summary>
        void RefreshGroups()
        {
            foreach (var kv in groupBtns)
            {
                bool on = IsTicked(kv.Value);
                if (kv.Key.On != on) { kv.Key.On = on; kv.Key.Invalidate(); }
            }
        }

        FlatButton GroupButton(AccountGroup g)
        {
            var b = new FlatButton(g.Name, ButtonKind.Secondary);
            b.Size = new Size(Math.Min(Ui.S(150), Math.Max(Ui.S(44), TextRenderer.MeasureText(g.Name, b.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + Ui.S(20))), Ui.S(28));
            b.Click += (s, e) =>
            {
                var me = e as MouseEventArgs;
                if (me != null && me.Button == MouseButtons.Right) ShowGroupMenu(g, b, me.Location);
                else if (me == null || me.Button == MouseButtons.Left) TickGroup(g, true);
            };
            var names = accounts.Where(a => g.Accounts.Contains(a.UserId)).Select(a => a.Label).ToList();
            tips.SetToolTip(b, g.Name + ": " + (names.Count > 6 ? string.Join(", ", names.Take(5)) + " and " + (names.Count - 5) + " more" : string.Join(", ", names)) + "\nRight-click to launch, rename or change it");
            groupBtns[b] = g;
            return b;
        }

        /// <summary>Ticks exactly this group's accounts. With toggle, a second click unticks them.</summary>
        void TickGroup(AccountGroup g, bool toggle)
        {
            list.SetChecked(toggle && IsTicked(g) ? new List<long>() : MembersOf(g));
        }

        void ShowGroupMenu(AccountGroup g, Control from, Point at)
        {
            var m = Ui.Menu();
            GroupActions(m.Items, g);
            m.Show(from, at);
        }

        void GroupActions(ToolStripItemCollection items, AccountGroup g)
        {
            int n = list.Checked.Count;
            Ui.Item(items, "Launch this group", () => { TickGroup(g, false); LaunchAccounts(list.CheckedAccounts()); });
            items.Add(new ToolStripSeparator());
            Ui.Item(items, n == 0 ? "Change to the ticked accounts" : n == 1 ? "Change to the ticked account" : "Change to the " + n + " ticked accounts",
                () => { g.Accounts = CheckedIds(); GroupsChanged(); SetStatus("Updated " + g.Name + "."); }, false, n > 0 && !IsTicked(g));
            Ui.Item(items, "Rename", () => RenameGroup(g));
            Ui.Item(items, "Delete group", () =>
            {
                if (Dialog.Show(this, "Delete group", "Delete the group " + g.Name + "? The accounts in it stay.", "Delete", "Cancel") != DialogResult.OK) return;
                settings.Groups.Remove(g);
                GroupsChanged();
            });
        }

        void ShowMoreGroups(Control from, List<AccountGroup> rest)
        {
            var m = Ui.Menu();
            foreach (var g in rest)
            {
                var group = g;
                var it = Ui.Item(m.Items, MenuText(g.Name), null, IsTicked(g));
                Ui.Item(it.DropDownItems, "Tick these accounts", () => TickGroup(group, false));
                GroupActions(it.DropDownItems, g);
                StyleDropDown(it);
            }
            m.Show(from, new Point(0, from.Height + Ui.S(4)));
        }

        List<long> CheckedIds() { return list.CheckedAccounts().Select(a => a.UserId).ToList(); }

        void NewGroup()
        {
            if (list.Checked.Count == 0) { SetStatus("Tick the accounts you want in the group first.", true); return; }
            string name = AskGroupName("New group", "Name for the " + (list.Checked.Count == 1 ? "ticked account" : list.Checked.Count + " ticked accounts"), "", null);
            if (name == null) return;
            settings.Groups.Add(new AccountGroup { Name = name, Accounts = CheckedIds() });
            GroupsChanged();
            SetStatus("Made the group " + name + ". Click it to tick its accounts.");
        }

        void RenameGroup(AccountGroup g)
        {
            string name = AskGroupName("Rename group", "Name for this group", g.Name, g);
            if (name == null) return;
            g.Name = name;
            GroupsChanged();
        }

        /// <summary>Asks until the name is one no other group has. Null = canceled or left empty.</summary>
        string AskGroupName(string title, string label, string value, AccountGroup self)
        {
            while (true)
            {
                value = Dialog.Ask(this, title, label, value);
                if (value == null || (value = value.Trim()).Length == 0) return null;
                string wanted = value;
                if (!settings.Groups.Any(x => x != self && string.Equals(x.Name, wanted, StringComparison.CurrentCultureIgnoreCase))) return value;
                label = "You already have a group with that name. Pick another:";
            }
        }

        /// <summary>An account was removed from the app: take it out of its groups too.</summary>
        void ForgetInGroups(long userId)
        {
            foreach (var g in settings.Groups) g.Accounts.Remove(userId);
            settings.Groups.RemoveAll(g => g.Accounts.Count == 0);
            GroupsChanged();
        }

        void GroupsChanged()
        {
            SaveSettings();
            RebuildGroups();
        }
    }
}
