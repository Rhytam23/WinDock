# Notes for AI coding agents

This file tells coding agents (and the people who use them) how to work in this repository. The human-facing guide
is [CONTRIBUTING.md](CONTRIBUTING.md); the developer guide is [DEVELOPMENT.md](DEVELOPMENT.md).

## What this project is

WinDock is a Mac-style dock and desktop shell for Windows 11. It is written in C# for .NET Framework 4.x and has no
third-party libraries. The required behaviour is in [SPEC.md](SPEC.md); the architecture is in
[ARCHITECTURE.md](ARCHITECTURE.md).

## Build and check

- Build: `scripts\build.bat`. It must finish without errors. Use the batch file rather than calling `csc` directly,
  because it finds the compiler and the icon helper.
- Release build (only when asked): `scripts\build-release.bat`. It builds into `dist\` and installs nothing.
- Do not run `scripts\Install.bat` or `WinDock.exe` on the user's machine unless the user asks. WinDock hides the
  taskbar while it runs.

## Rules for changes

- Keep to the C# language level of the .NET Framework 4.x compiler, and add no NuGet packages or other dependencies.
- Follow the behaviour in `SPEC.md`. If a change alters behaviour, update the spec in the same change.
- Own assets only: draw icons in code (`src/Glyphs.cs`). Do not add Apple or Microsoft names, logos or artwork to the
  product, its UI or the website.
- No telemetry, accounts or network calls beyond the pinned-website icon. See the README privacy section.
- Do not copy code from other dock or launcher projects. Write what you need.
- User-visible changes get a line under `Unreleased` in `CHANGELOG.md`.
- Keep the root directory tidy. Project documents go in the root, supporting documents in `docs/`, batch files in
  `scripts/`, the promo-video renderer in `promo/` and developer tools in `tools/`.

## Things to leave alone unless asked

- Version numbers, tags and release steps (see `docs/DEPLOYMENT.md`).
- The decision records in `docs/decisions/`, unless a decision changes.
- The workflows in `.github/workflows/`.
- The branding files: the logo, icons, videos and images listed in `NOTICE.md`.
- Commits and pushes: only make them when the user asks.
