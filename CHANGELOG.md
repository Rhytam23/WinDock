# Changelog

## 0.1.0 — first public release

WinDock is a Mac-style dock for Windows 11. It replaces the Windows taskbar with a translucent dock at the bottom of
the screen, and quitting it brings the taskbar back exactly as it was. It is free, open source (MIT), needs no admin
rights and sends no telemetry.

**Requirements**
- Windows 11 (tested on Windows 11; Windows 10 is not tested).
- .NET Framework 4.x, which is already part of Windows. Nothing else to install.
- Works on the main display.

**Known limits in 0.1.0**
- Windows may warn about the download (SmartScreen), because the app is not code-signed. Choose *More info → Run anyway*,
  or check the file against `SHA256SUMS.txt`.
- Smart App Control blocks unsigned apps, including WinDock.
- The menu bar, Launcher, search, window overview, window buttons and file browser are planned, not built yet. See the
  [roadmap](docs/ROADMAP.md).

**Dock**
- Magnification, name labels, running dots; click to open (bounce) and to minimise / restore with a genie effect.
- Live window previews, including apps with several windows.
- Folder stacks as Fan, Grid or List, with colour tags and "Open in Explorer".
- Drag to reorder, drag off to remove; Trash with full / empty state; website pins with the site's icon.
- Auto-hide; maximised windows stop above the dock; light and dark appearance.
- Hides the Windows taskbar while running and always restores it on quit (`/restore` after a crash).

**Settings**
- System Settings–style window with search; dock size, magnification, appearance and taskbar hiding apply live.
- Settings in a plain text file (`%APPDATA%\WinDock\windock.txt`), reloaded when edited by hand.

**Install**
- New `WinDock-Setup.exe`: per-user installer, no admin rights, silent mode (`/S`).
- WinDock now appears in Settings → Apps → Installed apps; Uninstall there removes the program completely
  (settings are kept).
- Portable zip with `Install.bat` / `Uninstall.bat` for people who prefer no installer.
