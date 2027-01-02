# Changelog

## Unreleased

- Keep Settings within the usable screen area when it opens or moves between displays with different scaling.

- Fixed a shutdown issue that could leave a dock recovery file behind after a normal exit.

- Reject damaged ZIP entries before restoring settings and report damaged taskbar recovery files.
- Preserve pins with literal hashes or separators, keep duplicate pins independent and use the configured Downloads folder.
- Keep the selected search result during background scans, skip mapped network drives and recognise modifiers held before the Windows key.
- Protect unrelated Start Menu shortcuts when installing or removing WinDock.

- Protected settings backups from incomplete restores and preserved unrelated files during uninstall.
- Improved startup, restart and crash recovery for both reserved screen edges and the taskbar.
- Added a switch to keep Win+Space for language switching, controls for website icons and limits on icon downloads.
- Moved brightness queries off the desktop thread, reported failed file operations and added a portable quick-start guide.

- Added a top menu bar with system and app actions, configurable status items, accessible tray actions and a Quick Panel with editable tiles.
- Added a status Pill with local power alerts, media controls and optional in-memory clipboard previews.
- Added live window Overview on Win+Tab, optional Alt+Tab switching, touchpad shortcut mapping and opt-in companion window buttons.
- Added the separate Files browser, Launcher categories, sorting, folders, drag-to-pin, blur and tool shortcuts.
- Search now includes local subfolders and file previews and lets you move beyond eight results.
- Added browser-based release checks and local comparison of versioned release filenames.
- Improved taskbar recovery, live configuration updates, duplicate slider settings and screen reservation after shell restarts.

- Launcher: a full-screen grid of the installed apps (including Store apps) with a filter box. Tap the Windows key, press `Win+Shift+A`, or
  click the dock's Launcher icon. Enter opens the first app; Esc or a click outside closes it.
- Search: `Win+Space` opens a search box for apps, files in Desktop, Documents and Downloads, and settings pages.
  Arrow keys move, Enter opens, Esc closes. `Win+Space` takes over language switching by default.
- Setting `winkey = start` makes the Windows key open the Start menu instead of the Launcher.
- Settings, Launcher and Search have Mac-style close, minimise and zoom buttons at the top-left, on their own row.
  Other apps keep their native controls when companion buttons are enabled.

## 0.1.0 — first public release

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
