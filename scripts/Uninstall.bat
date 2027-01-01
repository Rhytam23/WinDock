@echo off
rem Only WinDock's uninstaller removes installed files. Keep settings and unrelated files.
setlocal
set "APP=%LOCALAPPDATA%\WinDock\WinDock.exe"
if not exist "%APP%" set "APP=%~dp0bin\WinDock.exe"
if not exist "%APP%" set "APP=%~dp0..\bin\WinDock.exe"
if not exist "%APP%" goto :fail
"%APP%" /uninstall || goto :fail
echo WinDock has been removed. Settings were kept in %APPDATA%\WinDock.
exit /b 0
:fail
echo WinDock could not be removed. Close WinDock and Files, then try again.
exit /b 1
