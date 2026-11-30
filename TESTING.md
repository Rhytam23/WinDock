# Manual checks

Some parts of WinDock can only be checked by looking at the screen: how the dock moves, how windows behave
and how the Settings window looks. Run through the list below on Windows 11 before a release, and after a change
to the area it covers. Note your Windows version and display scaling in your pull request.

The build itself is checked automatically (see `.github/workflows/build.yml`).

## Install, start, quit

- [ ] Double-click `Install.bat`: the dock appears in about 2 seconds and the Windows taskbar is hidden.
- [ ] A Start Menu shortcut "WinDock" and the start-at-sign-in entry are created.
- [ ] Starting WinDock again shows its Settings window in front and does not start a second dock.
- [ ] Dock right-click → Quit WinDock: the taskbar comes back with the auto-hide setting it had before, and the
      work area returns to full height.
- [ ] End WinDock.exe in Task Manager, then run `WinDock.exe /restore`: the taskbar is shown and the crash-state
      files are removed.
- [ ] `Uninstall.bat` (or Settings → Apps → Installed apps): WinDock stops, the install folder, shortcut and
      autostart are removed, and settings are kept.

## Dock

- [ ] Click a pinned app: it starts. Click it while it is in front: it minimises with the genie effect. Click it
      again: it is restored with the reverse genie.
- [ ] Drag an icon to a new place: the new order is saved in `windock.txt`.
- [ ] Magnification follows the pointer, the name label shows on hover, and running dots show.
- [ ] Right-click menus on empty space, on Trash, and on a folder (View Content As, Sort By, Colour Tag).
- [ ] Add Website: the site's icon is fetched once and shown on a white tile.
- [ ] Folder stacks in Fan, Grid and List. The fan fits the screen height.
- [ ] Window previews appear when hovering a running app, including apps with several windows.
- [ ] Drag an icon off the dock: the "Remove" label shows, a poof plays, and the icon is removed.
- [ ] Auto-hide: the dock hides, comes back at the bottom edge and hides again. Turning it off from the menu works.
- [ ] Maximised windows stop above the dock.
- [ ] Trash shows full or empty.
- [ ] Editing `windock.txt` by hand applies straight away.
- [ ] Dropping a .txt file on Notepad opens it; dropping a file on Trash moves it to the Recycle Bin.
- [ ] Emptying Trash shows Windows' own confirmation.
- [ ] A web app installed with "Install as app" shows as its own dock item.
- [ ] A full-screen video or a browser in F11 full screen hides the dock.

## Settings window

- [ ] The window is rounded and has no Windows title bar. The red button and Esc close it.
- [ ] Searching in the sidebar for "Hide the Windows taskbar" finds the setting and jumps to it with a highlight.
- [ ] The Size slider resizes the dock live.
- [ ] Appearance → Light / Match Windows switches both Settings and the dock live.
- [ ] The "Hide the Windows taskbar" switch shows and hides the taskbar live.
