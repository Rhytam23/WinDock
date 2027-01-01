# Environment

This page lists what WinDock needs to run, what it changes on the computer, and what the build needs. For the
architecture see [ARCHITECTURE.md](../ARCHITECTURE.md).

## Runtime

| Requirement | Value |
|---|---|
| Operating system | Windows 11 x64. Live acceptance testing is required for each release. |
| Framework | .NET Framework 4.x, which is part of Windows. Nothing else to install. |
| Account | A standard user account. No administrator rights are needed or used. |
| Display | WinDock docks to the main display. Per-monitor DPI scaling is supported. |
| Network | None, except fetching the icon of a website that is pinned to the dock. |

## Where WinDock keeps its files

WinDock uses only the user's own profile. The paths come from the Windows known-folder API, so they follow the
user's profile even when it has been moved.

| Location | Contents |
|---|---|
| `%LOCALAPPDATA%\WinDock\` | The installed program, `WinDock.exe`, and its files after `/install`. |
| `%APPDATA%\WinDock\windock.txt` | Settings and dock items. Kept when WinDock is uninstalled. |
| `%APPDATA%\WinDock\dockstate.txt` | Small state the dock keeps between runs. |
| `%APPDATA%\WinDock\taskbar-hidden.txt` | The taskbar's state before WinDock hid it. Used to restore it after a crash. |
| `%APPDATA%\WinDock\cache\` | Website icons. |
| `%APPDATA%\WinDock\windock.log` | Error log. |
| Start Menu → Programs → `WinDock.lnk` | The Start Menu shortcut. |

## What WinDock changes on the computer

While running, WinDock can hide the taskbar and reserve space for the dock and top menu bar. When
it quits, or after `WinDock.exe /restore`, it puts both back. Its autostart entry is in
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, and its Installed-apps entry is in
`HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\WinDock`. Both are removed on uninstall.

## Build environment

- The build scripts run from the repository root or from `scripts\` and need only the command prompt and PowerShell
  that ship with Windows.
- `scripts\build.bat` finds the C# compiler (`csc.exe`) under `%WINDIR%\Microsoft.NET\Framework64` or
  `Framework`. If neither exists, it stops with a message.
- `scripts\build-release.bat` reads the version from the built `WinDock.exe` and uses PowerShell to make the checksums
  and the zip file. The portable README comes from [PORTABLE.md](PORTABLE.md).
- No environment variables need to be set. No secrets are needed to build or test.

## Continuous integration

The GitHub Actions runners use `windows-latest` for the build and CodeQL jobs, and `ubuntu-latest` for the website
deployment. See [DEPLOYMENT.md](DEPLOYMENT.md).
