# Contributing to WinDock

Thanks for wanting to help. WinDock is a small project, so the most useful contributions are clear bug reports,
focused fixes, and changes that follow the [behaviour specification](SPEC.md).

## Reporting a bug

Open an [issue](../../issues) with:

- your Windows version and display scaling (for example 11, 125 %),
- what you did, what you expected and what happened,
- the file `%APPDATA%\WinDock\windock.log`, if it exists.

## Suggesting a feature

Open an issue first and describe the problem you want solved. We agree on the idea before anyone writes code, so
no one's time is wasted. The planned features are listed in the [roadmap](docs/ROADMAP.md).

## Setting up

You need Windows 11 and nothing else. The C# compiler that ships with Windows is enough: there is no SDK and no
package to install.

- `scripts\build.bat` builds `bin\WinDock.exe`.
- `scripts\build-release.bat` builds the installer, the portable zip and checksums into `dist\`. It does not install
  or run anything.
- `scripts\Install.bat` installs your build for your account. WinDock hides the taskbar while it runs, so quit it
  from the dock's right-click menu when you are done, and run `scripts\Uninstall.bat` to remove it.

## Testing your change

1. Run `scripts\build.bat`. It must finish without errors.
2. Go through the checks in [TESTING.md](TESTING.md) that cover what you changed.
3. Describe what you tested in the pull request.

Every pull request is built and installed on a clean Windows machine by GitHub Actions (see
`.github/workflows/build.yml`). That check must pass.

## Code guidelines

- Write C# for .NET Framework 4.x, the version that ships with Windows. Do not add NuGet packages or other
  dependencies.
- Follow the style of the code around your change, and keep each class in its own file under `src/`.
- Do not add telemetry, accounts, or network access. The only network access allowed is the one described in the
  [README privacy section](README.md#privacy).
- Do not add Apple, Microsoft or other third-party names, logos, icons or artwork. See [NOTICE.md](NOTICE.md).
- Write the code yourself. If you adapt code from another project, say where it came from in the pull request and
  make sure its licence is compatible with MIT.

## Pull requests

- Keep one topic per pull request.
- If the behaviour changes, update [SPEC.md](SPEC.md) in the same pull request.
- For a change users will notice, add a line under an `Unreleased` heading in [CHANGELOG.md](CHANGELOG.md).
- Describe what changed, why, and what you tested.

## Other project documents

- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md): how we expect people to behave.
- [SECURITY.md](SECURITY.md): how to report a security problem privately.
- [SUPPORT.md](SUPPORT.md): where to ask for help.
- [DEVELOPMENT.md](DEVELOPMENT.md): the developer guide, and [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for releases.

## Licence

By contributing you agree that your code is released under the [MIT licence](LICENSE), like the rest of the source
code. Contributions do not transfer the WinDock name, logo or media, which stay with the author as described in
[NOTICE.md](NOTICE.md).
