using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace MultiRobloxGrid
{
    /// <summary>What is in the settings window, and what each line does.</summary>
    internal partial class MainForm
    {
        static FlatButton SmallButton(string text, ButtonKind kind = ButtonKind.Secondary)
        {
            return new FlatButton(text, kind) { Size = new Size(Ui.S(96), Ui.S(34)) };
        }

        void ShowSettings()
        {
            Action after = null; // something that needs this window gone first
            using (var w = new SettingsWindow())
            {
                BuildLookPage(w.AddPage(Ui.GTheme, "Look"));
                BuildLaunchPage(w.AddPage(Ui.GPlay, "Launching"));
                var refresh = BuildGamesPage(w, w.AddPage(Ui.GGame, "Game windows"));
                refresh += BuildHelpPage(w, w.AddPage(Menus.Tip, "Help"), a => { after = a; w.Close(); });
                refresh();
                w.Open(0);
                grid.TilesChanged += refresh; // games can open and close while this is up
                settingsBtn.On = true;
                try { w.ShowDialog(this); }
                finally { grid.TilesChanged -= refresh; settingsBtn.On = false; settingsBtn.Invalidate(); }
            }
            if (after != null) after();
        }

        void BuildLookPage(SettingsPage p)
        {
            var dots = p.Add("Theme", Theme.Current, new ThemeDots());
            dots.Picked = name => { SetTheme(name, Theme.Matte); p.Note(dots, name); };
            dots.Hovered = name => p.Note(dots, name ?? Theme.Current);
            p.Add("Matte finish", "Flat colors, without gradients or shine.", new SwitchBox(Theme.Matte)).Flipped = on => SetTheme(Theme.Current, on);
            p.Add("Playing glow", "A colored outline around accounts that are in a game.", new SwitchBox(settings.PlayingGlow)).Flipped =
                on => { settings.PlayingGlow = list.Glow = on; SaveSettings(); };
            p.Add("Animations", "Fades, slides and the moving glow. Turn off for less movement or a slower PC.", new SwitchBox(Ui.Motion)).Flipped =
                on => { settings.Animations = Ui.Motion = on; SaveSettings(); list.Invalidate(); };
        }

        void BuildLaunchPage(SettingsPage p)
        {
            p.Add("Rejoin after a disconnect", "Goes back into the game after a lost connection or a crash. Up to 3 times in 30 minutes.", new SwitchBox(settings.AutoRejoin)).Flipped =
                on => { settings.AutoRejoin = on; SaveSettings(); };
            p.Add("Flash the taskbar icon", "When an account disconnects or gets back in, until you look.", new SwitchBox(settings.FlashTaskbar)).Flipped =
                on => { settings.FlashTaskbar = on; if (!on) StopFlash(); SaveSettings(); };
            p.Add("Time between launches", "Automatic is about a minute, as fast as Roblox reliably allows.",
                new ChoiceBar(Array.IndexOf(Delays, settings.LaunchDelaySeconds), Delays.Select(d => d == 0 ? "Automatic" : d + " sec").ToArray())).Picked =
                i => { settings.LaunchDelaySeconds = Delays[i]; SaveSettings(); };

            const string works = "On. You can play several accounts at once.";
            var enable = p.Add("Multi Instance", SingletonBypass.Active ? works : "Off. Close the open Roblox game, then turn it on.", SmallButton("Turn on"));
            enable.Visible = !SingletonBypass.Active;
            enable.Click += delegate
            {
                ArmSingleton(true);
                enable.Visible = !SingletonBypass.Active;
                p.Note(enable, SingletonBypass.Active ? works : "Still off. Close the open Roblox game first.", !SingletonBypass.Active);
            };
        }

        Action BuildGamesPage(Form w, SettingsPage p)
        {
            p.Add("Window mode", "Overlay is recommended. Try Embedded if games don't line up with their tiles.",
                new ChoiceBar(grid.Embedded ? 1 : 0, "Overlay", "Embedded")).Picked = i => SetMode(i == 1);

            var bring = p.Add("Bring in open Roblox windows", "Adds games you started outside " + Brand.Name + " to the grid.", SmallButton("Bring in"));
            bring.Click += delegate
            {
                int n = AdoptRunning("RobloxPlayerBeta", "WINDOWSCLIENT");
                p.Note(bring, n == 0 ? "No other Roblox windows are open." : n == 1 ? "Brought in 1 window." : "Brought in " + n + " windows.");
            };
            var pop = p.Add("Pop out all games", "Gives every game its own window again.", SmallButton("Pop out"));
            pop.Click += delegate { ReleaseAll(); };
            var close = p.Add("Close all games", "Ends every game in the grid.", SmallButton("Close all"));
            close.Click += delegate
            {
                if (Dialog.Show(w, "Close all games", "Close every game in the grid?", "Close all", "Cancel", null, true) == DialogResult.OK) CloseAll();
            };
            return () => pop.Enabled = close.Enabled = grid.Tiles.Count > 0;
        }

        /// <param name="leave">Closes the settings window, then does this.</param>
        Action BuildHelpPage(Form w, SettingsPage p, Action<Action> leave)
        {
            p.Add("Keyboard shortcuts", "Switch between games without the mouse.", SmallButton("Show")).Click += delegate { ShowShortcuts(w); };
            var walk = p.Add("Walkthrough", "", SmallButton("Start"));
            walk.Click += delegate { leave(ShowTour); };
            p.Add("Data folder", "Your saved accounts (encrypted) and settings.", SmallButton("Open")).Click += delegate { OpenUrl(AccountStore.Dir); };
            var v = new Version(Application.ProductVersion);
            p.Add<Control>("About " + Brand.Name, "Version " + v.Major + "." + v.Minor, null);
            return () =>
            {
                walk.Enabled = grid.Tiles.Count == 0; // games would cover it
                p.Note(walk, walk.Enabled ? "A quick look around the app." : "Close your games first, they would cover it.");
            };
        }
    }
}
