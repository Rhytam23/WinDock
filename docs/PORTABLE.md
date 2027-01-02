# WinDock for Windows 11 x64

Extract the entire ZIP before using it. Keep the bin folder next to the two batch files. No administrator
account is needed. Standard builds are unsigned. For signed builds, check the publisher in the executable's
Digital Signatures tab under Properties. Check the ZIP against the SHA256SUMS.txt supplied with this
exact build. If the digest differs or your device blocks the app, stop and contact the distributor.

## Try it without installing

Open `bin\WinDock.exe`. The dock replaces the taskbar while it runs and the menu bar reserves space at
the top of the screen. Right-click the dock to open Settings or choose Quit WinDock. Opening the app again
brings Settings forward. Close any separate Files windows when you finish.

- Tap the Windows key for Launcher. Settings → Launcher can restore Start and language switching.
- Win+Space opens Search. Win+Tab opens Overview. Disable Overview in Settings → Dock to restore Task View.
- Right-click the menu bar to change readouts. Choose Panel for quick actions.
- Alt+Tab replacement, companion window buttons, clipboard previews and gesture shortcuts start off.
  Companion buttons leave native controls available. Tray actions and device sliders depend on system support.
- To keep the taskbar visible, turn off taskbar hiding in Settings → Dock.

## Restore the taskbar

If WinDock stops unexpectedly, open a command prompt in the extracted folder and run
`bin\WinDock.exe /restore`. For an installed copy use `"%LOCALAPPDATA%\WinDock\WinDock.exe" /restore`.
Recovery asks a running dock to quit first. If the desktop shell is unavailable, restart it and retry.
If the recovery file is damaged, quit WinDock and check your preferred taskbar auto-hide setting manually.
Keep a copy of `%APPDATA%\WinDock\taskbar-hidden.txt` by renaming it to `taskbar-hidden.old` before retrying.

## Install and remove

Run `Install.bat` to install for this account and start at sign-in. Use `Install.bat noautostart`
from a command prompt to skip automatic startup. Remove an installed copy from Settings → Apps or run
`Uninstall.bat`. If you only ran the portable executable, quit it and remove the extracted files.
Your configuration remains in `%APPDATA%\WinDock`. Back it up from General before upgrading.

## Privacy and support

WinDock has no account or telemetry. Website pins can request icons from the pinned site. Disable this in
Settings → Icons. Local search reads filenames and shell previews. Optional clipboard previews keep five
short text entries in memory and can display private information. Manual release checks open the browser
only after confirmation.

Report problems at [WinDock issues](https://github.com/Rhytam23/WinDock/issues). Include the build checksum,
display scaling and steps to reproduce. Review `%APPDATA%\WinDock\windock.log` for private paths before sharing.
See LICENSE.txt and NOTICE.md for licensing and artwork terms.
