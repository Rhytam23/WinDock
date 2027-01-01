# Roadmap

WinDock's goal is a Mac-style desktop for Windows 11. The project moves from **V0** to **V1** only when all 10
parts below and the built-in tools after them are complete.

The behaviour of each part is described in [SPEC.md](../SPEC.md).

## V0: done

- [x] Dock: magnification, folder stacks, window previews, Trash, auto-hide
- [x] Settings window (search, live dock size and appearance, taskbar hiding)
- [x] Installer, portable build and uninstall from Settings → Apps

## V1: the 10 parts

A checked item has an implementation on this branch. Live desktop acceptance checks in
[TESTING.md](../TESTING.md) are still required before release.

- [ ] 1. Menu bar. System and application menus, status ordering, resource readouts and accessible tray actions are implemented.
  Full tray icon mirroring and arbitrary third-party context menus remain open.
- [x] 2. Launcher. Categories, three sort modes, drag-to-pin, folders and optional blur. Category and installation-date data are approximate.
- [x] 3. Search. Apps, local subfolders, settings, result icons, selection previews and scrolling.
- [x] 4. Overview. Live thumbnails with keyboard and pointer selection.
- [ ] 5. Pill. Battery alerts, power, current media, controls and opt-in clipboard previews are implemented.
  Cross-app notification delivery still needs package identity, notification listener capability and explicit user consent.
- [x] 6. Quick Panel. Editable tiles, device sliders where supported and links to system settings.
- [ ] 7. Window buttons. Window controls on WinDock and optional companion buttons for eligible app windows.
  Hiding native buttons and moving custom title bars remain under review.
- [x] 8. Files. Independent browser process with shell file operations.
- [x] 9. Window switcher. Optional Alt+Tab with live thumbnails.
- [x] 10. Manual update check. Opens the releases page after confirmation or compares a local release filename. No polling or automatic installation.

## V1: built-in tools

Each tool starts as a shortcut to the Windows tool that already does the job. WinDock builds its own version
only where it adds something the Windows tool does not. These entries use the installed application or system
handler. Task Manager supplies Activity Monitor and Force Quit. Optional apps such as reminders and contacts
need a compatible handler on the user's PC.

- [x] Activity monitor: a list of running apps with CPU and memory use
- [x] Force quit: pick an app from the list and end it
- [x] Settings: a shortcut in the Launcher to the WinDock Settings window and to the Windows Settings app
- [x] Calculator, calendar, clock, contacts, reminders, notes and text editor: open from the Launcher
- [x] Image and PDF viewer, photo viewer: open from Files and Search
- [x] Music and video player: open from the Launcher
- [x] Screenshot: opens the Windows snipping tool
- [x] Terminal: opens the Windows terminal
- [x] Backup: opens the Windows backup settings

## After V1

- Direct touchpad gestures depend on hardware. The current bridge lets users map system gestures to Overview
  shortcuts in Settings → Gestures. WinDock does not change the device mappings itself.
