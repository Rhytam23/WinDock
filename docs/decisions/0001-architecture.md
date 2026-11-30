# 0001: Native C# program on .NET Framework, with no third-party libraries

- **Status:** Accepted
- **Date:** 2026-11-30

## Context

WinDock has to draw a dock over the desktop, hide and restore the Windows taskbar, reserve screen space, read window
and shell information, and draw per-pixel-transparent windows. These need direct access to Win32, DWM and the Windows
shell. The program must install per user, without administrator rights, and must be easy for a contributor to build
without installing a large toolchain.

## Decision

- WinDock is written in C# and uses Windows Forms, with Win32, DWM and shell calls declared in `src/Native.cs`.
- It targets .NET Framework 4.x, which ships with Windows 10 and 11.
- It is built with the `csc.exe` compiler that ships with Windows, through the batch scripts in `scripts/`.
- It has no third-party libraries and no NuGet packages. Every icon is drawn in code.

## Consequences

- Contributors need only Windows to build and test. There is no SDK to install and no package to update.
- Dependabot has no packages to watch, so it only updates the GitHub Actions versions.
- The language level is limited to what the .NET Framework 4.x compiler accepts. Newer language features cannot be
  used without a change to this decision.
- The program cannot be built for other platforms as it is. Porting would be a new decision.
- Code signing and the installer are handled separately (see [DEPLOYMENT.md](../DEPLOYMENT.md)).
