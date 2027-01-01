@echo off
rem Shared platform references for the application and the headless test runner.
set REFS=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.VisualBasic.dll

rem These metadata files and UI Automation assemblies ship with the supported Windows and Framework.
set META=%WINDIR%\System32\WinMetadata
set REFS=%REFS% /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:"%META%\Windows.Foundation.winmd" /r:"%META%\Windows.Media.winmd" /r:"%META%\Windows.Storage.winmd"
for %%C in ("%CSC%") do set WPF=%%~dpCWPF
set REFS=%REFS% /r:"%WPF%\UIAutomationClient.dll" /r:"%WPF%\UIAutomationTypes.dll" /r:"%WPF%\WindowsBase.dll"
