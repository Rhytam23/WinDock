# Roadmap

WinDock's goal is a Mac-style desktop for Windows 11. The project moves from **V0** to **V1** only when all 10
parts below and the built-in tools after them are complete.

The behaviour of each part is described in [SPEC.md](../SPEC.md).

## V0: done

- [x] Dock: magnification, folder stacks, window previews, Trash, auto-hide
- [x] Settings window (search, live dock size and appearance, taskbar hiding)
- [x] Installer, portable build and uninstall from Settings → Apps

## V1: the 10 parts

- [ ] 1. Menu bar, with a System menu and app menus
- [ ] 2. Launcher (all apps)
  - [x] Installed apps (Store and desktop), filter box, scrolling grid, Enter / Esc / click, `Win+Shift+A`, Windows-key tap, `winkey = start` toggle
  - [x] Sort chips (A-Z, Recent, Most used), blurred background
  - [ ] Categories, dragging apps to the dock, app folders, Store-app install dates
- [ ] 3. Search
  - [x] Apps, files in Desktop / Documents / Downloads, settings pages, `Win+Space`, arrow keys
  - [x] Files in subfolders (three levels down), search-result icons
  - [ ] File previews
- [ ] 4. Overview (all windows)
- [ ] 5. Pill (top-centre status pill)
- [ ] 6. Quick Panel
- [ ] 7. Window buttons on every window
  - [x] WinDock's own windows (Settings, Launcher, Search): buttons at the top-left, on their own row
  - [ ] Other apps' windows: under review, a drawn bar cannot move their own buttons cleanly
- [ ] 8. Files (file browser)
- [ ] 9. Window switcher (Alt+Tab style, drawn by WinDock, with live thumbnails)
- [ ] 10. Update check (manual, opt-in; no background network calls)

## V1: built-in tools

Each tool starts as a shortcut to the Windows tool that already does the job. WinDock builds its own version
only where it adds something the Windows tool does not.

- [ ] Activity monitor: a list of running apps with CPU and memory use
- [ ] Force quit: pick an app from the list and end it
- [ ] Settings: a shortcut in the Launcher to the WinDock Settings window and to the Windows Settings app
- [ ] Calculator, calendar, clock, contacts, reminders, notes and text editor: open from the Launcher
- [ ] Image and PDF viewer, photo viewer: open from Files and Search
- [ ] Music and video player: open from the Launcher
- [ ] Screenshot: opens the Windows snipping tool
- [ ] Terminal: opens the Windows terminal
- [ ] Backup: opens the Windows backup settings

## After V1

- Touchpad gestures. Not every Windows PC has a touchpad, so this is left until V1 is complete.
