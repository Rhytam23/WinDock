# Deployment

WinDock is distributed through GitHub Releases. The website is published separately to GitHub Pages. Both happen
automatically from the workflows in `.github/workflows/`.

## Release files

`scripts\build-release.bat` builds three files into `dist\`:

- `WinDock-Setup-<version>.exe`: the installer for people (per user, no admin rights). An unversioned copy,
  `WinDock-Setup.exe`, is also made so that the link `releases/latest/download/WinDock-Setup.exe` always works.
- `WinDock-<version>-portable.zip`: `WinDock.exe`, `Install.bat`, `Uninstall.bat`, the README, licence and notice.
- `SHA256SUMS.txt`: checksums of the files above.

The version comes from the app's assembly version in `src/Program.cs`, so change it there.

## Release steps

1. Set the new version in `src/Program.cs` (`AssemblyVersion` and `AssemblyFileVersion`).
2. Move the `Unreleased` entries in `CHANGELOG.md` under the new version and date.
3. Make sure the `build` workflow passes on `main`.
4. Create and push a tag such as `v0.2.0`:

   ```powershell
   git tag v0.2.0
   git push origin v0.2.0
   ```

The `build` workflow then builds the files, tests the installer on a clean Windows machine (silent install, checks,
uninstall, checks) and publishes a GitHub Release with the files from `dist\`. The release notes point to
`CHANGELOG.md`.

## Website

The `pages` workflow publishes `site/` to GitHub Pages whenever it changes on `main`. It adds a version tag to the
stylesheet and script links so that browsers fetch new files after an update.

## Code scanning and updates

- `codeql` scans the C# code on every push and pull request to `main`, and once a week.
- Dependabot updates the GitHub Actions versions every week.

## Code signing

WinDock is not code-signed, so Windows SmartScreen may warn about the download. The README explains how users can
check the checksum against `SHA256SUMS.txt`.
