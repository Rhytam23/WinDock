# Development

This page is for people who want to change WinDock's code. For what to send and how to open a pull request, read
[CONTRIBUTING.md](CONTRIBUTING.md).

## What you need

- Windows 11 (Windows 10 may work but is not tested).
- The C# compiler that ships with .NET Framework 4.x, which is part of Windows. The build scripts find it
  automatically. You do not need Visual Studio or the .NET SDK.
- Nothing else: there are no NuGet packages.

## Build and run

From the repository root:

```powershell
scripts\build.bat
```

This writes `bin\WinDock.exe`. Run it directly to try the dock; it will hide the taskbar while it runs. Quit it from
the dock's right-click menu, or run `bin\WinDock.exe /restore` if it stopped unexpectedly.

To build the installer, the portable zip and checksums, run:

```powershell
scripts\build-release.bat
```

The output goes to `dist\`. This only builds. Nothing is installed or run.
Use `python tools\check_release.py` to verify the checksums, installer alias, embedded program and exact
portable contents. This performs a static comparison against the local build. Rebuilding the application
alone invalidates the comparison. Package again after rebuilding or changing an included file.
Only distribute the files listed in the current SHA256SUMS.txt alongside that checksum file.

## Install a development build

```powershell
scripts\Install.bat
```

`Install.bat` copies the build into your profile and sets it to start at sign-in. Remove it with
`scripts\Uninstall.bat`, or from Settings → Apps.

## Debugging

- Errors are logged to `%APPDATA%\WinDock\windock.log`.
- If a bug leaves the taskbar hidden, run `WinDock.exe /restore`.
- A second `WinDock.exe` does not start a second dock. It shows the running Settings window instead, so quit the
  running copy before you test a new build.

## Repository layout

| Path | Contents |
|---|---|
| `src/` | The application. See [ARCHITECTURE.md](ARCHITECTURE.md). |
| `installer/` | The installer, `WinDock-Setup.exe`. |
| `scripts/` | All batch files: build, release build, install and uninstall. |
| `tools/` | The app icon generator used by the build. |
| `promo/` | The promo-video and website-media renderer (Python). |
| `site/` | The website on GitHub Pages. |
| `docs/` | Supporting documents: deployment, environment, roadmap, API and decision records, plus images. |
| `.github/` | Workflows (build, CodeQL, Pages), Dependabot settings, and issue and pull-request templates. |

## Tests

- `scripts\test.bat` compiles the app sources under the test entry point. It checks settings, ranking, file traversal,
  warning thresholds, bar layout, tool pins, hidden controls and the configuration example in [SPEC.md, section 13](SPEC.md#13-configuration-file). No packages are needed.
- `python tools\check_repo.py` checks every link and heading in the Markdown files, the local files the website uses,
  and that the version in `src\Program.cs` has a heading in `CHANGELOG.md`. Python 3 is needed.

The two scripts use `scripts/framework.bat` for the Framework, UI Automation and system WinRT metadata
references. These ship with Windows 11. Run the scripts from a 64-bit command shell.

The GitHub Actions `build` and `docs` workflows run both checks on every pull request.

## Before you open a pull request

1. `scripts\build.bat` finishes without errors.
2. `scripts\test.bat` and `python tools\check_repo.py` pass.
3. The checks in [TESTING.md](TESTING.md) that cover your change pass.
4. If behaviour changes, `SPEC.md` is updated in the same pull request.
