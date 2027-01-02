@echo off
rem Internal helper for build-release.bat /signed. Only sign WinDock build outputs.
setlocal
cd /d "%~dp0.."
set "WINDOCK_FILE=%~1"
powershell -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $file=$env:WINDOCK_FILE; $id=([string]$env:WINDOCK_SIGN_CERT).Trim();" ^
  "if ($id -notmatch '^[0-9a-f]{40}$') { throw 'Set WINDOCK_SIGN_CERT to your installed code-signing certificate thumbprint.' };" ^
  "$cert=Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Thumbprint -eq $id };" ^
  "if (!$cert -or !$cert.HasPrivateKey -or $cert.NotBefore -gt (Get-Date) -or $cert.NotAfter -le (Get-Date)) { throw 'No matching valid code-signing certificate with private key in CurrentUser\My.' };" ^
  "if ($cert.Subject -eq $cert.Issuer -or !$cert.Verify()) { throw 'A trusted issuer-signed certificate is required.' };" ^
  "$stamp=[uri]$env:WINDOCK_TIMESTAMP_URL;" ^
  "if (!$stamp.IsAbsoluteUri -or $stamp.Scheme -notin @('https','http') -or $stamp.UserInfo) { throw 'Set WINDOCK_TIMESTAMP_URL to the RFC 3161 URL supplied by your issuer.' };" ^
  "$tool=(Get-Command signtool.exe -CommandType Application | Select-Object -First 1).Source;" ^
  "if ($file -eq '/check') { exit 0 };" ^
  "if ($file -notmatch '^(bin\\WinDock|obj\\WinDock-Setup-\d+\.\d+\.\d+)\.exe$' -or ((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected signing target.' };" ^
  "& $tool sign /s My /sha1 $id /fd SHA256 /tr $stamp.AbsoluteUri /td SHA256 $file;" ^
  "if ($LASTEXITCODE -ne 0) { throw 'Signing or timestamping failed.' };" ^
  "& $tool verify /pa /tw /v $file; if ($LASTEXITCODE -ne 0) { throw 'Signature verification failed.' };" ^
  "$result=Get-AuthenticodeSignature -LiteralPath $file;" ^
  "if ($result.Status -ne 'Valid' -or $result.SignerCertificate.Thumbprint -ne $id -or !$result.TimeStamperCertificate) { throw 'Invalid signature, unexpected publisher or missing timestamp.' }"
exit /b %ERRORLEVEL%
