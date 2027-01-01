# Architecture

WinDock is one Windows desktop program written in C#, with no third-party libraries. It uses the Windows Forms
and Win32 APIs that ship with .NET Framework 4.x. The behaviour it must have is defined in [SPEC.md](SPEC.md).

## Process model

The dock process has one UI thread. Files has an independent process and message loop. The first run creates a named mutex
(`Local\WinDock.SingleInstance`). A second start does not create another dock; it asks the running copy to show its
Settings window instead.

The entry point is `src/Program.cs`. It handles the command-line switches before the dock starts:

| Switch | What it does |
|---|---|
| --files [folder] | Starts the file browser without launching the dock. Additional launches forward the folder to an existing Files window. |
| `/install` | Copies WinDock to `%LOCALAPPDATA%\WinDock`, adds the Start Menu shortcut and the start-at-sign-in entry, and starts it. |
| `/uninstall` | Stops WinDock, restores the taskbar, removes the shortcut and autostart, and removes the install folder if empty. |
| `/restore` | Quits an active dock and restores the taskbar and both reserved screen edges. |
| `/quit` | Asks the running copy to quit safely. |

## Source layout

| Path | Responsibility |
|---|---|
| `src/Program.cs` | Entry point, single instance, command-line switches, safe quit, crash handling. |
| `src/Config.cs` | Reads the plain-text settings file (`windock.txt`) and the pins; keeps dock state and the log. |
| `src/Taskbar.cs` | Hides the Windows taskbar while WinDock runs and restores it on quit. The original state is saved to a file first. |
| `src/Installer.cs` | Per-user install and uninstall, and the entry in Settings → Apps. |
| `src/Apps.cs` | Finds running apps and their windows, groups them the way the dock shows them, and focuses windows. |
| `src/ShellIcons.cs` | Gets icons, names and shortcut targets from the Windows shell, and fetches a website's icon when one is pinned. |
| `src/Dock/` | The dock itself: layout, magnification, drawing, mouse handling, menus, folder stacks, previews, and the minimise effect. |
| `src/Settings/` | The Settings window: sidebar with search, pages, rows and a small input dialog. |
| `src/Launcher/` | Application catalog, shortcut hook, Launcher grid, search ranking and local file scanning. |
| `src/Desktop/` | Menu bar, tray actions, status Pill, media integration, Quick Panel, DWM Overview, window controls and tool shortcuts. |
| `src/Files/` | Separate Files process, folder browsing and shell file operations. |
| `src/Layered.cs` | Per-pixel-alpha windows used by the dock, stacks, labels and effects. |
| `src/Native.cs` | Win32, DWM and Shell interop declarations. |
| `src/Theme.cs`, `src/Menus.cs`, `src/Glyphs.cs` | Colours and fonts, WinDock's own context menus, and the icons WinDock draws in code. |
| `installer/Setup.cs` | `WinDock-Setup.exe`: the per-user installer. It embeds `WinDock.exe` and runs its `/install` logic. |
| `tools/` | Build helper: `MakeIcon.cs` draws the app icon during the build. |
| `promo/` | Python scripts that render the promo video and the website's media. |
| `site/` | The GitHub Pages website. It is separate from the app. |

## Data and files

Everything WinDock stores is in the user's profile, under `%APPDATA%\WinDock` (settings) or
`%LOCALAPPDATA%\WinDock` (program files):

- `windock.txt`: settings and dock items. It is reloaded when edited by hand.
- `dockstate.txt`: small state the dock keeps between runs.
- `taskbar-hidden.txt`: the taskbar state saved before WinDock hides it, so it can be restored after a crash.
- `appbar-hwnd.txt` and `appbar-top.txt` record the bottom and top appbar handles for recovery.
- `cache\`: downloaded website icons.
- `windock.log`: error messages, for bug reports.

## Network

WinDock makes no network connections except one: when you pin a website, it fetches that site's icon once. There is
no telemetry and no account.

## Design rules

- Own assets only: every icon WinDock shows is drawn in code (`src/Glyphs.cs`) or made by the project.
- Put back what you change: anything WinDock hides in Windows (the taskbar, reserved screen space) is restored on
  quit, and `/restore` restores it after a crash.
- No admin rights: everything is per user.
