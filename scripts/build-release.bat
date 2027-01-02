@echo off
rem Builds the public release files into dist\. Optional /signed requires SignTool and an installed certificate.
rem   WinDock-Setup-<version>.exe     installer for end users (per user, no admin)
rem   WinDock-<version>-portable.zip  WinDock.exe + Install.bat / Uninstall.bat
rem   SHA256SUMS.txt                  checksums of both
rem Nothing is installed or run here.
setlocal
rem This file lives in scripts\, so the project root is one folder up.
cd /d "%~dp0.."
set "SIGN="
if /i "%~1"=="/signed" set "SIGN=1"
if not "%~1"=="" if not defined SIGN exit /b 2
if not "%~2"=="" exit /b 2
if defined SIGN (
  call "%~dp0sign-release.bat" /check || exit /b 1
)
call "%~dp0build.bat" || exit /b 1
if defined SIGN (
  call "%~dp0sign-release.bat" bin\WinDock.exe || exit /b 1
)

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

set "VER="
for /f %%v in ('powershell -NoProfile -Command "$v=(Get-Item bin\WinDock.exe).VersionInfo.FileVersion.Split('.'); $v[0..2] -join '.'"') do set VER=%%v
if not defined VER ( echo Could not read the WinDock version. & exit /b 1 )
echo Version %VER%

rem Keep unrelated files and previous versions intact. Only package the named inputs below.
if not exist dist mkdir dist || exit /b 1

rem Setup's own version info = WinDock's version
> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyTitle("WinDock Setup")]
>> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyProduct("WinDock")]
>> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyDescription("WinDock Setup")]
>> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyCopyright("MIT licence")]
>> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyVersion("%VER%.0")]
>> obj\SetupVersion.cs echo [assembly: System.Reflection.AssemblyFileVersion("%VER%.0")]

set ICON=
if exist obj\windock.ico set ICON=/win32icon:obj\windock.ico
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:obj\WinDock-Setup-%VER%.exe /win32manifest:installer\setup.manifest %ICON% /resource:bin\WinDock.exe,WinDock.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll installer\Setup.cs obj\SetupVersion.cs || exit /b 1
if defined SIGN (
  call "%~dp0sign-release.bat" obj\WinDock-Setup-%VER%.exe || exit /b 1
)
copy /y obj\WinDock-Setup-%VER%.exe dist\WinDock-Setup-%VER%.exe >nul || exit /b 1
echo Built dist\WinDock-Setup-%VER%.exe
rem the same file without a version number, so ".../releases/latest/download/WinDock-Setup.exe" always works
copy /y dist\WinDock-Setup-%VER%.exe dist\WinDock-Setup.exe >nul || exit /b 1

rem Build the archive from an explicit allowlist. No staging folders or recursive deletes.
powershell -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem;" ^
  "$file='dist\WinDock-%VER%-portable.zip'; $tmp=$file+'.'+[guid]::NewGuid().ToString('N');" ^
  "$items=@{'bin/WinDock.exe'='bin\WinDock.exe'; 'Install.bat'='scripts\Install.bat'; 'Uninstall.bat'='scripts\Uninstall.bat'; 'README.md'='docs\PORTABLE.md'; 'LICENSE.txt'='LICENSE'; 'NOTICE.md'='NOTICE.md'};" ^
  "$zip=[IO.Compression.ZipFile]::Open($tmp,'Create'); try { foreach ($entry in $items.GetEnumerator()) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$entry.Value,('WinDock-%VER%/'+$entry.Key),'Optimal') } } finally { $zip.Dispose() };" ^
  "Move-Item -LiteralPath $tmp -Destination $file -Force;" ^
  "Get-Item -LiteralPath 'dist\WinDock-Setup-%VER%.exe','dist\WinDock-Setup.exe',$file | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower() + '  ' + $_.Name } | Set-Content -Encoding ascii -LiteralPath 'dist\SHA256SUMS.txt'" || exit /b 1
echo Built dist\WinDock-%VER%-portable.zip
type dist\SHA256SUMS.txt || exit /b 1
