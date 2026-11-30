# Interfaces

WinDock has no network API, no library to call and no plugin system. Its public surfaces are the command-line
switches, the installer's silent mode, the settings file and the Windows entries it creates. Changing any of these
is a user-visible change: note it in [CHANGELOG.md](../CHANGELOG.md).

## Command-line switches (`WinDock.exe`)

| Command | Meaning |
|---|---|
| `WinDock.exe` | Start the dock. If it is already running, show its Settings window. |
| `WinDock.exe /install [noautostart] [nostart]` | Install for the current user. `noautostart` leaves start-at-sign-in off; `nostart` does not start WinDock afterwards. |
| `WinDock.exe /uninstall [/ui]` | Remove WinDock and keep the settings. `/ui` asks first and shows a message when done. |
| `WinDock.exe /restore` | Put the Windows taskbar back after a crash, and remove the reserved screen space. |
| `WinDock.exe /quit` | Ask the running WinDock to quit. Exit code 0 means it quit. |

The switches are case-insensitive and accept `/` or `-`.

## Silent installer (`WinDock-Setup.exe`)

```powershell
WinDock-Setup.exe /S [/noautostart] [/nostart]
```

`/S` installs without any window. The exit code is 0 when the install succeeds. The installer needs no admin rights.

## Settings file (`%APPDATA%\WinDock\windock.txt`)

A plain-text file with one setting or dock item per line. WinDock reloads it when it changes, so you can edit it
while the dock runs. A `#` starts a comment when it is at the start of a line or follows a space. The full list of keys is in [SPEC.md, section 13](../SPEC.md#13-configuration-file).

## Windows entries

WinDock creates these for the current user, and removes them on uninstall:

- a Start Menu shortcut named `WinDock`,
- an autostart value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`,
- an entry in Settings → Apps → Installed apps (`HKCU\...\Uninstall\WinDock`).

## Logs

Errors are written to `%APPDATA%\WinDock\windock.log`. Attach this file when you report a bug.

## Version

The version is shown as the installed version in Settings → Apps → Installed apps, and it is in the file name of the
installer (`WinDock-Setup-<version>.exe`).
