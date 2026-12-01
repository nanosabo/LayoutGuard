# Layout Guard

[![Windows](https://img.shields.io/badge/Windows-10%20%26%2011-0078D6?style=for-the-badge&logo=windows&logoColor=white&labelColor=gray)](https://learn.microsoft.com/windows/)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=gray)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white&labelColor=gray)](https://learn.microsoft.com/dotnet/csharp/)
[![WinForms](https://img.shields.io/badge/WinForms-6C5CE6?style=for-the-badge&labelColor=gray)](https://learn.microsoft.com/dotnet/desktop/winforms/)
[![MIT license](https://img.shields.io/badge/license-MIT-blue?style=for-the-badge)](LICENSE)
[![Release](https://img.shields.io/github/v/release/nanosabo/LayoutGuard?style=for-the-badge&label=release&labelColor=gray&color=6C5CE6)](https://github.com/nanosabo/LayoutGuard/releases)

Layout Guard is a Windows tray utility that keeps the English keyboard layout inside games.

Source and releases: [github.com/nanosabo/LayoutGuard](https://github.com/nanosabo/LayoutGuard).

It forces English whenever a game is in front, from any other layout. When you leave the game, it puts back the layout that window had before.

![Layout Guard games](docs/screenshot.png)

Layout Guard is built with:

[![C#](https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white&labelColor=gray)](https://learn.microsoft.com/dotnet/csharp/)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=gray)](https://dotnet.microsoft.com/)
[![WinForms](https://img.shields.io/badge/WinForms-6C5CE6?style=for-the-badge&labelColor=gray)](https://learn.microsoft.com/dotnet/desktop/winforms/)

## Index

- [Layout Guard](#layout-guard)
  - [Index](#index)
  - [Features available right now](#features-available-right-now)
  - [Supported Operating Systems](#supported-operating-systems)
  - [Language Support](#language-support)
  - [Installation](#installation)
    - [Windows](#windows)
  - [Using Layout Guard](#using-layout-guard)
    - [Games](#games)
    - [Settings](#settings)
    - [Updates](#updates)
  - [Where settings are stored](#where-settings-are-stored)
  - [Why this still works after Alt+Tab](#why-this-still-works-after-alttab)
    - [Restoring the layout in normal windows](#restoring-the-layout-in-normal-windows)
  - [Diagnostics](#diagnostics)
  - [Limitations](#limitations)
  - [Development environment](#development-environment)
  - [Building Layout Guard](#building-layout-guard)

## Features available right now

- Force English in a game no matter which layout you switched from
- Remember the layout of every normal window and restore it when you come back
- Retry the switch 80, 250 and 600 ms after the game takes focus, in case Windows or the game changes it late
- Show the live layout on the tray icon (`EN`, `RU`, `UK`)
- Pick up installed games from Steam, Epic, GOG, Ubisoft Connect, EA App, Battle.net, Riot, Rockstar and Xbox
- Download Steam library posters and keep them in `%APPDATA%\LayoutGuard\covers`
- Fall back to the executable's own icon when a title has no cover
- Add a game from a running window, from an `.exe`, or by typing the process name
- Rename a game by clicking its title. A new name searches for a cover again
- Launch a game from its card, and stop it while it is running
- A violet shimmer on the card of a game that is currently running
- Per-game English toggle, in the window and in the tray menu
- Interface in Russian, English or Ukrainian
- Save every change immediately
- Notice a new GitHub release inside the app, then download it, install it now, or keep it for the next launch

## Supported Operating Systems

- Windows 10 & 11

Layout Guard talks to the Windows keyboard layout of the foreground window. It does not run on other systems.

## Language Support

<details>
<summary>Expand</summary>

The interface is available in:

- English
- Russian
- Ukrainian

The language follows Windows the first time you start, and you can change it in Settings. It applies at once.

</details>

## Installation

### Windows

Download `LayoutGuard-Setup.exe` from the [latest release](https://github.com/nanosabo/LayoutGuard/releases/latest) and run it. The installer puts Layout Guard in the Start menu and in `%LOCALAPPDATA%\Programs\Layout Guard`. No administrator rights and no separate .NET install are required: the program carries its own runtime.

`LayoutGuard-Portable.exe` on the same release is the portable build. It runs from any folder and does not install itself.

Removing it is the usual Windows uninstall. Settings and covers in `%APPDATA%\LayoutGuard` stay where they are.

You can also build that same file yourself:

```powershell
.\build.ps1
.\dist\LayoutGuard.exe
```

A violet **EN** icon is the program file. The tray icon is the same violet tile, with the layout you are using right now.

Turn on **Start with Windows** in Settings if you want it after you sign in.

## Using Layout Guard

1. Start Layout Guard. The window opens, and the tray icon shows the current layout.
2. Installed games show up on their own, with a name and a poster. Add anything the scan missed.
3. **Open the window on start** is in Settings, under Startup. Turn it off to leave the program in the tray. A click on the tray icon still opens the window.

The window has two pages: **Games** and **Settings**. Changes are written immediately.

### Games

Each card has the poster, the name, the store, an **English** toggle, **Launch** / **Stop**, and a remove button that appears when you hover the poster.

- Click the name to rename it. Enter saves, Escape cancels.
- **Launch** starts that game's executable. If the file is already gone and the game is from Steam, it opens through Steam.
- While the game is running, the card shimmers and the button becomes **Stop**.
- Turn **English** off for a game that should keep whatever layout you choose. It is then treated as a normal window, and the scanner will not add it again.
- Search matches the name, the process, the window title and the store.
- **+ Add game** can take a running window, an `.exe`, or a process name you type.
- The tray menu **Add the current window as a game…** adds the window you were in. If Layout Guard is already open, the card shows up immediately.
- The same **English** toggle is in the tray, under the games submenu.

A game you remove stays removed. The scanner will not put it back until you add it yourself.

### Settings

- Turn layout protection on or off
- Turn fullscreen auto-detect on or off
- Use `Alt+Shift` when a window ignores the layout change
- Make English the default layout once, when Windows starts
- Start Layout Guard with Windows
- Choose Russian, English or Ukrainian
- Set how often the foreground window is checked, from 50 to 2000 ms

The **Updates** row shows the version you are running. **Check** looks at GitHub. When a newer release exists, the row turns violet and **Open** brings up the update window.

### Updates

Layout Guard asks GitHub for the latest release a moment after it starts. If a newer one is there, a window in the same style as Settings opens on its own. The same window is in the tray menu, under **Check for updates** or **Update …**.

The release notes sit in the middle. Under them:

- **Update and restart** downloads the installer, closes this copy, installs the new version, and starts it again
- **Download now** saves the installer and waits. The other two actions stay available
- **Update on next launch** saves the installer and runs it the next time Layout Guard starts
- **Not now** closes the window until the next time you open Layout Guard

A release is installed only when its checksum matches `SHA256SUMS` from the same GitHub release. The new program starts only after this one has exited, because Windows will not replace a running file.

## Where settings are stored

```
%APPDATA%\LayoutGuard\settings.json
```

The file is created on first launch. Restart Layout Guard after you edit it by hand. Covers live next to it, in `%APPDATA%\LayoutGuard\covers`.

<details>
<summary>Example game entry</summary>

```json
{
  "Games": [
    {
      "Name": "Elden Ring",
      "ProcessName": "eldenring",
      "WindowTitleContains": "",
      "Enabled": true,
      "AutoDetected": false,
      "ProcessPath": "D:\\SteamLibrary\\steamapps\\common\\ELDEN RING\\Game\\eldenring.exe",
      "Store": "Steam",
      "StoreId": "1245620",
      "SteamAppId": "1245620",
      "PosterPath": "",
      "LastSeenUtcTicks": 0
    }
  ]
}
```

`ProcessName` has no `.exe`. `WindowTitleContains` is an optional piece of the window title. `Enabled: false` leaves that game alone. `SteamAppId` of `"0"` means a cover search already ran and found nothing.

</details>

## Why this still works after Alt+Tab

Windows keeps a keyboard layout per thread. Switching once when a game starts is not enough: coming back from another window brings that window's layout with you.

Layout Guard looks at the foreground window on a timer (150 ms unless you change it). When a game is in front and the layout is not English, it:

1. Attaches to the game thread with `AttachThreadInput`
2. Activates English with `ActivateKeyboardLayout`
3. Sends the window `WM_INPUTLANGCHANGEREQUEST`
4. Tries again after 80, 250 and 600 ms
5. Sends `Alt+Shift` if that fallback is on, at most once a second

### Restoring the layout in normal windows

Leaving a game can drag English onto the next window. Layout Guard remembers the layout of each non-game window while you use it, and puts that layout back when the window is in front again.

1. It looks up the layout saved for that window, or for its process
2. It compares that with the layout that is active now
3. If they differ, it restores the saved one with the same Win32 calls
4. It checks again after 100 and 300 ms, because Windows sometimes changes the layout after focus has already returned
5. If the window still did not take it, it can send `Alt+Shift`

A layout you pick by hand in a normal window is remembered too. The saved value is not overwritten while those follow-up checks are still running.

The remembered layouts live in memory and are cleared when Layout Guard exits.

## Diagnostics

Logging is off unless you ask for it. Nothing is sent anywhere.

```powershell
$env:LAYOUTGUARD_LOG = "1"
.\dist\LayoutGuard.exe
```

The log is `%TEMP%\LayoutGuard.log`. It records the foreground window, the layout, forced switches, restores, and `Alt+Shift`.

If settings cannot be read or written, a separate note is appended to `%TEMP%\LayoutGuard-crash.log`.

## Limitations

- If a game is running **as administrator**, start Layout Guard as administrator too. Otherwise Windows will not let it attach to that thread.
- Anti-cheat and exclusive fullscreen can ignore a synthetic layout change. Adding the game to the list still gives you the normal force-English path.
- Layout Guard does not install a driver and does not inject code into games. It uses ordinary Win32 calls.
- A game with its own input language, or a launcher that is not the game itself, may need its own entry.
- Fullscreen auto-detect can mistake an unusual app for a game. Add the process to `ExcludedProcesses` in `settings.json`, or turn auto-detect off.
- A maximized browser or Paint, and a window that still has a normal title bar, is not treated as a game.
- The tray icon is shown on the primary taskbar.

## Development environment

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download)
2. Open the project folder
3. Build and run the debug app:

   ```powershell
   dotnet build
   .\bin\Debug\net10.0-windows\LayoutGuard.exe
   ```

Only one instance runs at a time. A second start tells you Layout Guard is already open.

### Building Layout Guard

`build.ps1` publishes one self-contained 64-bit executable to `dist`. Close Layout Guard first, or the running file cannot be replaced.

```powershell
.\build.ps1
.\dist\LayoutGuard.exe
```

Pass `--settings` to open the window on startup:

```powershell
.\dist\LayoutGuard.exe --settings
```

Pushing a tag `v1.2.3` runs the release workflow. It publishes `LayoutGuard-Setup.exe`, `LayoutGuard-Portable.exe`, and `SHA256SUMS`. An installed copy notices the new version on its next start and runs the installer. The same workflow can be started by hand with a tag of that shape.

[![Back to top](https://img.shields.io/badge/Back%20to%20top-%20?style=flat&color=grey&logo=data:image/svg%2bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIGhlaWdodD0iMjRweCIgdmlld0JveD0iMCAwIDI0IDI0IiB3aWR0aD0iMjRweCIgZmlsbD0iI0ZGRkZGRiI+PHBhdGggZD0iTTAgMGgyNHYyNEgwVjB6IiBmaWxsPSJub25lIi8+PHBhdGggZD0iTTQgMTJsMS40MSAxLjQxTDExIDcuODNWMjBoMlY3LjgzbDUuNTggNS41OUwyMCAxMmwtOC04LTggOHoiLz48L3N2Zz4=)](#layout-guard)
