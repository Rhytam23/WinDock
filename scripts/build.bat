@echo off
rem Builds WinDock.exe with the C# compiler that ships with Windows (.NET Framework 4.x). No SDK needed.
setlocal
rem This file lives in scripts\, so the project root is one folder up.
cd /d "%~dp0.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Could not find csc.exe from the .NET Framework 4.x. It is part of Windows 10 and 11.
  exit /b 1
)
if not exist obj mkdir obj
if not exist bin mkdir bin
call "%~dp0framework.bat" || exit /b 1

rem 1) WinDock's own icon, drawn in code (optional: skipped if the helper is not allowed to run)
set ICON=
if not exist obj\windock.ico (
  "%CSC%" /nologo /codepage:65001 /target:exe /out:obj\MakeIcon.exe /r:System.Drawing.dll /r:System.Core.dll tools\MakeIcon.cs src\Glyphs.cs src\Theme.cs src\Config.cs src\Launcher\UserFiles.cs >nul && obj\MakeIcon.exe obj\windock.ico 2>nul
)
if exist obj\windock.ico set ICON=/win32icon:obj\windock.ico
if not defined ICON echo Note: building without an embedded file icon (the icon helper could not run).

rem 2) the app
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:bin\WinDock.exe /win32manifest:src\app.manifest %ICON% %REFS% /recurse:src\*.cs || exit /b 1
echo Built bin\WinDock.exe
