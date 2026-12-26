<p align="center"><img src="docs/banner.png" alt="Orbit Manager"></p>

# Orbit Manager

Run several Roblox accounts at once and play them side by side in one window.

**[Download the latest release](../../releases/latest)**

Orbit Manager lets you start as many Roblox games as you have accounts, then shows each game in its own tile of a grid. Click a tile and you're playing that game, with normal mouse and keyboard. Resize the window and every game moves and resizes with it.

> [!NOTE]
> Running more than one Roblox game at a time is your own choice to make. Follow Roblox's Terms of Use, and don't use alt accounts for anything that breaks them.

## Features
- **Many games, one window.** Multi Instance is built in. Games are laid out in a grid that rearranges itself to fit the window: side by side when it's wide, stacked when it's tall.
- **Real Roblox sign-in.** Add an account on Roblox's own login page, trimmed down to just the login. Captcha, 2-step codes and Quick Sign-in all work. Orbit Manager never sees your password.
- **One click to focus.** Make any game fill the window, then jump back to the grid. Hotkeys switch between games.
- **True fullscreen.** Fill the whole monitor with the grid or with a single game, and switch games from a small bar at the top.
- **Same server for everyone.** Paste a game link and a server ID, and every account joins the same server. Private server links work too.
- **Logins checked for you.** Saved logins are checked when the app opens. Expired ones are marked, and double-clicking one signs it in again.
- **Your colors.** Click the palette button in the top bar and pick a color circle (violet, blue, mint, rose, orange, graphite), or the color wheel for any color you like. Turn on **Matte finish** for flat colors with no gradients or glow.
- **Never leaves games stuck.** If Orbit Manager crashes or is force-closed, the games keep running and go back into the grid the next time you open it.

| Main window | Signing in | Nothing running yet |
|---|---|---|
| ![Main window](docs/main.png) | ![Signing in](docs/sign-in.png) | ![Empty](docs/empty.png) |

## Getting started
1. Download **OrbitManager.zip** from the latest release and unzip it anywhere (right-click it, then **Extract All**).
2. Open the folder and double-click **OrbitManager.exe**. Keep the `lib` folder next to it.
3. The first time, a short walkthrough shows you around. Press **Next**, or **Skip** to close it.
4. Click **Add** and sign in to a Roblox account. Do this once for each account.
5. Paste a game link or place ID into the bar at the top.
6. Tick the accounts you want and press **Launch**. Games open one at a time, about a minute apart (Roblox limits how fast accounts can sign in), and each gets its own tile.
7. Click a tile to play that game.

Orbit Manager needs the Microsoft Edge WebView2 Runtime for signing in. It's built into Windows 11. On Windows 10 you may need to [install it](https://developer.microsoft.com/microsoft-edge/webview2/).

## Using the app

| To do this | Do this |
|---|---|
| Make one game bigger | Click the expand icon on its tile, double-click the tile's top bar, or press **Ctrl+Alt+1–9** |
| Switch between games | **Ctrl+Alt+→ / ←** |
| Go back to the grid | **Ctrl+Alt+G** |
| Go fullscreen, or leave it | **Ctrl+Alt+F**, or the screen icon at the top right. Move the mouse to the top middle of the screen for a bar with your games and Exit |
| Launch a single account | Double-click it |
| Sign in again, rename, or remove an account | Right-click it |
| Rejoin, copy the game link, pop out, or close a game | Click **⋯** on its tile |
| Start a game now, or restart one that's stuck | Click **⋯** on its tile, then **Force launch**. It skips the wait. If Roblox refuses, the normal wait and retry take over |
| See the walkthrough again | The gear icon, then **Show walkthrough** (with no games open) |
| Retry a game that failed to start | Click **Try again** on its tile |
| Change the grid shape | The grid icon at the top right |
| Window mode, wait between launches, and other tools | The gear icon at the top right |

**Window mode.** **Overlay** (the default) keeps each game as its own real window, placed exactly over its tile, so keyboard and mouse lock work normally. **Embedded** puts the game windows inside the app instead.

**Adding accounts another way.** In the sign-in window, **Use a cookie** lets you paste a `.ROBLOSECURITY` cookie instead.

## What happens to your login
- You sign in on Roblox's own website, in a browser built into the app. Your password goes only to Roblox.
- Orbit Manager keeps only the account's login cookie, encrypted with your Windows login (DPAPI), in `%APPDATA%\MultiRobloxGrid\accounts.dat`. Only your Windows user on this PC can read it. Don't share that file.
- The sign-in browser keeps only its file cache, so it opens fast. Its cookies, site data, history and autofill are wiped before every sign-in and again as soon as the login is captured.

## Folders

The download has just two things in it: `OrbitManager.exe` and `lib`. The rest is only here on GitHub.

| Folder | What's in it |
|---|---|
| `OrbitManager.exe` | The app. Double-click it to start (in the release download) |
| `lib/` | Microsoft's WebView2 files, which the app needs for the sign-in window |
| `src/` | The app's source code (C#, WinForms) |
| `docs/` | Screenshots for this page |
| `build.ps1` | Builds the app from source |
| `%APPDATA%\MultiRobloxGrid\` | Your accounts (encrypted) and settings. Never in the repo |

## How it works
- **Multi Instance.** Roblox allows one game at a time by claiming a named Windows object, `ROBLOX_singletonEvent`. Orbit Manager claims that name first, so every client can start. If a game was already open before Orbit Manager, close it first. Orbit Manager never reaches into another program.
- **Launching.** Orbit Manager trades the login cookie for a one-time ticket from Roblox and starts `RobloxPlayerBeta.exe` with it. It finds the client in the official Roblox, Bloxstrap, Fishstrap and Voidstrap folders. If the client is out of date, it launches through your bootstrapper so it updates first.
- **The grid.** In Overlay mode each game window loses its border and is pinned exactly over its tile. Orbit Manager keeps it there as you move, resize, snap or maximize the window.

## Notes
- Each game uses about 1–2 GB of RAM. Lower the graphics in-game if you run a lot of them.
- Roblox has a known issue where teleports can fail for older clients when several are open.

## Building from source

You need Windows. Nothing else: the build uses the C# compiler that comes with Windows (.NET Framework 4.x).

```powershell
git clone https://github.com/temporaryusername00/orbit-manager.git
cd orbit-manager
.\build.ps1
```

This creates `OrbitManager.exe` in the same folder, ready to open. The app icon (`src\app.ico`) is drawn in code by `src\Brand.cs` and is regenerated when that file changes.

## Contact

Questions or bugs: @0lol on Discord (zero, then lowercase L, O, L).
