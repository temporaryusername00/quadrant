<p align="center"><img src="docs/banner.png" alt="Quadrant"></p>

# Quadrant

Run several Roblox accounts at once and play them side by side in one window.

**[Download the latest release](../../releases/latest)**

Quadrant lets you start as many Roblox games as you have accounts, then shows each game in its own tile of a grid. Click a tile and you're playing that game, with normal mouse and keyboard. Resize the window and every game moves and resizes with it.

> [!NOTE]
> Running more than one Roblox game at a time is your own choice to make. Follow Roblox's Terms of Use, and don't use alt accounts for anything that breaks them.

## Features
- **Many games, one window.** Multi Instance is built in. Games are laid out in a grid that rearranges itself to fit the window: side by side when it's wide, stacked when it's tall.
- **Real Roblox sign-in.** Add an account on Roblox's own login page, trimmed down to just the login. Captcha, 2-step codes and Quick Sign-in all work. Quadrant never sees your password.
- **One click to focus.** Make any game fill the window, then jump back to the grid. Hotkeys switch between games.
- **True fullscreen.** Fill the whole monitor with the grid or with a single game, and switch games from a small bar at the top.
- **Same server for everyone.** Paste a game link and a server ID, and every account joins the same server. Private server links work too.
- **Saved games.** Your games are on the home screen as picture cards, last played first, or drag them into your own order. Click one and press Launch.
- **See who's next.** Accounts that are waiting show a countdown and their place in line. **Force launch** skips the wait.
- **Auto-rejoin.** If a game loses its connection, its server shuts down, or Roblox crashes, the account goes back in by itself. It never rejoins after a kick, a ban, the idle limit, or when you leave on purpose. The taskbar icon flashes when an account drops out and when it is back, until you look.
- **Play time.** Each tile shows how long that account has been playing.
- **Setups.** Save the ticked accounts, the game, the server and the grid layout together, then start it all with one click.
- **Account groups.** Save a set of accounts as a group and tick them all with one click.
- **Logins checked for you.** Saved logins are checked when the app opens. Expired ones are marked, and double-clicking one signs it in again.
- **Your colors.** Click the palette button in the top bar and pick one of eight color blends (Aurora, Ocean, Sunset, Northern lights, Grape, Cherry blossom, Ember, Moonlight). Accounts that are playing get a soft outline that slowly moves through the same colors; **Playing glow** turns it off. Turn on **Matte finish** for flat colors with no gradients or glow.
- **Never leaves games stuck.** If Quadrant crashes or is force-closed, the games keep running and go back into the grid the next time you open it.

| Your games | Waiting for their turn | Signing in |
|---|---|---|
| ![Your games](docs/home.png) | ![Waiting for their turn](docs/waiting.png) | ![Signing in](docs/sign-in.png) |

## Getting started
1. Download **Quadrant.zip** from the latest release and unzip it anywhere (right-click it, then **Extract All**).
2. Open the folder and double-click **Quadrant.exe**. Keep the `lib` folder next to it.
3. The first time, a short walkthrough shows you around. Press **Next**, or **Skip** to close it.
4. Click **Add** and sign in to a Roblox account. Do this once for each account.
5. Click **Choose a game** at the top and paste a game link or place ID. **Save it** keeps it on the home screen.
6. Tick the accounts you want and press **Launch**. Games open one at a time, about a minute apart (Roblox limits how fast accounts can sign in), and each gets its own tile.
7. Click a tile to play that game.

Quadrant needs the Microsoft Edge WebView2 Runtime for signing in. It's built into Windows 11. On Windows 10 you may need to [install it](https://developer.microsoft.com/microsoft-edge/webview2/).

## Using the app

| To do this | Do this |
|---|---|
| Make one game bigger | Click the expand icon on its tile, double-click the tile's top bar, or press **Ctrl+Alt+1–9** |
| Switch between games | **Ctrl+Alt+→ / ←** |
| Go back to the grid | **Ctrl+Alt+G** |
| Go fullscreen, or leave it | **Ctrl+Alt+F**, or the screen icon at the top right. Move the mouse to the top middle of the screen for a bar with your games and Exit |
| Change the game or the server | Click the game at the top |
| Pick a saved game | Click its card on the home screen, or click the game at the top and pick it from the list |
| Rename or remove a saved game | Right-click its card, or click **⋯** next to it in the list |
| Save a setup | Tick the accounts, choose the game and grid layout, then click **Save as a setup** on the home screen |
| Start a setup | Click its play button. While games are running, use the layers icon at the top right |
| Choose a setup without starting it | Click its card |
| Change, rename or delete a setup | Right-click its card |
| Make a group of accounts | Tick them, then click **New** next to **Groups**, under the account list. It shows up when you have two or more accounts |
| Tick a group's accounts | Click the group. Click it again to untick them |
| Launch, change, rename or delete a group | Right-click it, or click its **⋯** |
| Change the order of your accounts or saved games | Drag them. Press **Esc** while dragging to put it back |
| Launch a single account | Double-click it |
| Sign in again, rename, or remove an account | Right-click it |
| Close a game | Click **×** on its tile |
| Rejoin, copy the game link, or pop out a game | Click **⋯** on its tile |
| Start a game now | Click **Force launch** on its tile. It skips the wait. If Roblox refuses, the normal wait and retry take over |
| Restart a game that's stuck | Click **⋯** on its tile, then **Force launch** |
| See the walkthrough again | The gear icon, **Help**, then **Walkthrough** (with no games open) |
| Retry a game that failed to start | Click **Try again** on its tile |
| Turn auto-rejoin off or on | The gear icon, **Launching**, then **Rejoin after a disconnect**. It tries up to 3 times in 30 minutes |
| Stop the taskbar icon from flashing | The gear icon, **Launching**, then **Flash the taskbar icon** |
| Turn off the fades and slides | The gear icon, **Look**, then **Animations** |
| Change the grid shape | The grid icon at the top right |
| Theme, glow, animations, wait between launches, window mode, and other tools | The gear icon at the top right |

**Window mode.** **Overlay** (the default) keeps each game as its own real window, placed exactly over its tile, so keyboard and mouse lock work normally. **Embedded** puts the game windows inside the app instead.

**Adding accounts another way.** In the sign-in window, **Use a cookie** lets you paste a `.ROBLOSECURITY` cookie instead.

## What happens to your login
- You sign in on Roblox's own website, in a browser built into the app. Your password goes only to Roblox.
- Quadrant keeps only the account's login cookie, encrypted with your Windows login (DPAPI), in `%APPDATA%\MultiRobloxGrid\accounts.dat`. Only your Windows user on this PC can read it. Don't share that file.
- The sign-in browser keeps only its file cache, so it opens fast. Its cookies, site data, history and autofill are wiped before every sign-in and again as soon as the login is captured.

## Folders

The download has just two things in it: `Quadrant.exe` and `lib`. The rest is only here on GitHub.

| Folder | What's in it |
|---|---|
| `Quadrant.exe` | The app. Double-click it to start (in the release download) |
| `lib/` | Microsoft's WebView2 files, which the app needs for the sign-in window |
| `src/` | The app's source code (C#, WinForms) |
| `docs/` | Screenshots for this page |
| `build.ps1` | Builds the app from source |
| `%APPDATA%\MultiRobloxGrid\` | Your accounts (encrypted) and settings. Never in the repo |

## How it works
- **Multi Instance.** Roblox allows one game at a time by claiming a named Windows object, `ROBLOX_singletonEvent`. Quadrant claims that name first, so every client can start. If a game was already open before Quadrant, close it first. Quadrant never reaches into another program.
- **Launching.** Quadrant trades the login cookie for a one-time ticket from Roblox and starts `RobloxPlayerBeta.exe` with it. It finds the client in the official Roblox, Bloxstrap, Fishstrap and Voidstrap folders. If the client is out of date, it launches through your bootstrapper so it updates first.
- **The grid.** In Overlay mode each game window loses its border and is pinned exactly over its tile. Quadrant keeps it there as you move, resize, snap or maximize the window.

## Notes
- Each game uses about 1–2 GB of RAM. Lower the graphics in-game if you run a lot of them.
- Roblox has a known issue where teleports can fail for older clients when several are open.

## Building from source

You need Windows. Nothing else: the build uses the C# compiler that comes with Windows (.NET Framework 4.x).

```powershell
git clone https://github.com/temporaryusername00/quadrant.git
cd quadrant
.\build.ps1
```

This creates `Quadrant.exe` in the same folder, ready to open. The app icon (`src\app.ico`) is drawn in code by `src\Brand.cs` and is regenerated when that file changes.

## Contact

Questions or bugs: @0lol on Discord (zero, then lowercase L, O, L).
