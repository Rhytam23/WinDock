@echo off
rem Runs WinDock's unit tests (tests\). Uses the C# compiler that ships with Windows, no packages.
rem Exit code 0 = every check passed.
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
call "%~dp0framework.bat" || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /main:WinDock.Tests.Program /out:obj\tests.exe %REFS% tests\*.cs /recurse:src\*.cs || exit /b 1
obj\tests.exe || exit /b 1
