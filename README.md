# WinDock

**A Mac-style dock for Windows 11.** Free, open source (MIT), no admin rights, no telemetry.

![The WinDock dock with magnification and a name label](docs/dock.png)

WinDock replaces the Windows taskbar with a translucent dock at the bottom of the screen. Quit it and the taskbar
comes back exactly as it was.

**[⬇ Download the latest version](../../releases/latest)** · [Website](https://rhytam23.github.io/WinDock/) · [What it does](#what-it-does-today) ·
[Install](#install) · [FAQ](#faq) · [Roadmap](#roadmap)

<p align="center"><img src="docs/demo.gif" width="300" alt="Animation: magnification, genie minimise, window previews, folder stacks and drag to remove"></p>
<p align="center"><sub>Animated illustration of WinDock's features (drawn from code, not a screen recording).</sub></p>

## What it does today

**The dock**
- Icons grow as the pointer glides past (magnification), with name labels and dots under running apps.
- Click an app to open it (it bounces while it starts). Click a running app to minimise it with a genie effect into
  its icon; click again to bring it back.
- Live window previews when you hover a running app, including apps with several windows.
- Folders open as stacks: **Fan**, **Grid** or **List**, with colour tags and "Open in Explorer".
- Drag icons to reorder them; drag one off the dock to remove it (with a "poof").
- Trash shows full / empty; right-click to empty it. Website pins show the site's icon.
- Auto-hide: the dock slides away and comes back when the pointer touches the bottom edge.
- Maximised windows stop above the dock. Light and dark appearance follow Windows.

**Settings**
- A Settings window in the style of macOS System Settings, with search.
- Dock size, magnification, appearance and hiding the Windows taskbar all change live.
- Settings are a plain text file you can edit by hand: `%APPDATA%\WinDock\windock.txt`.

**Unreleased features in this branch**

- Tap the Windows key for Launcher, press Win+Space for Search or Win+Tab for Overview. Search takes over
  the language-switch shortcut by default. Settings → Launcher can restore Start and language switching.
  Settings → Dock can restore Task View.
- Right-click the top menu bar to configure status items and the Pill. Select Panel to edit quick actions.
- Find Files in Launcher, or use the General page to choose it for the file manager pin.
- Alt+Tab switching, companion window buttons, clipboard previews and gesture shortcuts are opt-in.
- See the [roadmap](docs/ROADMAP.md) for current limits and features still in development.

## Requirements

- Windows 11 x64.
- .NET Framework 4.x, which is already part of Windows 10 and 11. Nothing else to install.
- The dock sits on the main screen.

## Install

1. Download **`WinDock-Setup-<version>.exe`** from the [Releases](../../releases) page.
2. Double-click it and choose **Install**. It installs for your account only; no admin rights are needed.
3. The dock appears at the bottom of the screen. WinDock is also in the Start menu.

WinDock is unsigned. Confirm the source of the download and compare its SHA-256 hash against
`SHA256SUMS.txt` for that exact build. If the hash differs or your device blocks the app, stop and
contact the distributor. A matching checksum alone does not establish who published a file.

```powershell
Get-FileHash .\WinDock-Setup-0.1.0.exe -Algorithm SHA256
```

**Portable build** — Extract the whole ZIP and open `bin\WinDock.exe` to run without installing.
`Install.bat` installs the application and enables startup at sign-in. The ZIP includes a
[quick-start guide](docs/PORTABLE.md) as its README.

## Use

- **Settings:** right-click empty space on the dock → Dock Settings…, or start WinDock again from the Start menu.
- **Quit:** right-click the dock → Quit WinDock. The Windows taskbar comes back.
- **If WinDock ever stops unexpectedly** and the taskbar is still hidden, run
  `"%LOCALAPPDATA%\WinDock\WinDock.exe" /restore`, or sign out and back in.

## Uninstall

**Settings → Apps → Installed apps → WinDock → Uninstall.** This stops WinDock, brings the taskbar back and removes
the program, its Start menu shortcut and start-at-sign-in entry. Your settings stay in `%APPDATA%\WinDock`; delete
that folder too if you want nothing left behind.

## FAQ

**Does WinDock change Windows settings?**
WinDock can temporarily hide the taskbar and reserve space for the dock and menu bar. It notes the
taskbar's original state first and puts it back when you quit or uninstall. Everything it stores is in your own
profile (`%LOCALAPPDATA%\WinDock` for the program, `%APPDATA%\WinDock` for settings).

**The taskbar is gone and WinDock isn't running. How do I get it back?**
Run `"%LOCALAPPDATA%\WinDock\WinDock.exe" /restore`, or sign out and back in. If WinDock is already uninstalled,
open Task Manager and restart **Windows Explorer**.

**Can I keep the Windows taskbar as well?**
Yes: Settings → turn off **Hide the Windows taskbar**.

**Why does Windows warn me when I open the installer?**
WinDock isn't code-signed yet, so SmartScreen doesn't know it. See [Install](#install) for how to check the download
and run it.

**Does it need the internet?**
No. See [Privacy](#privacy).

**Is it made by Apple or Microsoft?**
No. It's an independent open-source project and uses no Apple artwork.

## Roadmap

WinDock moves to V1 once its 10 planned parts are complete. The full plan is in [ROADMAP.md](docs/ROADMAP.md), and the
behaviour of every feature is written down in [SPEC.md](SPEC.md).

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for how to report a bug,
how to build and test, and what to check before sending a change.

## Build from source

No SDK needed: the C# compiler that ships with Windows (.NET Framework 4.x) is enough. All the batch files are in
the `scripts` folder.

- `scripts\build.bat` → `bin\WinDock.exe`
- `scripts\build-release.bat` → `dist\` with the installer, the portable zip and `SHA256SUMS.txt`. It only builds;
  nothing is installed or run.

Every push is built and tested on a clean Windows machine by GitHub Actions (`.github/workflows/build.yml`): the
installer is run silently, the install is checked, then it is uninstalled and checked again. Pushing a tag such as
`v0.1.0` also publishes a GitHub Release with the files from `dist\`.

Setup also has a silent mode for scripted installs: `WinDock-Setup-0.1.0.exe /S [/noautostart] [/nostart]`.

## Privacy

WinDock makes no network connections except fetching a website's icon once when you pin that website to the dock.
No telemetry, no accounts. Manual update checks ask before opening the release page in your browser.
Launcher groups and counts are local. Search indexes filenames in memory. Clipboard previews are off by
default. Turning them on keeps up to five short entries in memory, which may include sensitive text.
The blurred Launcher background and current media artwork are held in memory. The Pill only shows local
status events and does not read notifications from other apps.

## Licence

The source code is MIT-licensed, see [LICENSE](LICENSE). The WinDock name, logo, videos and images are not covered
by MIT and stay all rights reserved: forks are welcome under their own name and icon. [NOTICE.md](NOTICE.md) has the
details.

WinDock is an independent project. It is not affiliated with, endorsed by or connected to Apple Inc. or Microsoft
Corporation. macOS is a trademark of Apple Inc.; Windows is a trademark of Microsoft Corporation.
