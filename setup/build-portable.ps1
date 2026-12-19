# Builds dist\ส่งเพื่อน\POE2Triage.exe: one file, click = the program opens (19 Dec). Rebuild dist\POE2Triage.zip first.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$zip = '..\dist\POE2Triage.zip'
(Get-FileHash $zip -Algorithm SHA256).Hash | Set-Content stamp.txt -Encoding ASCII   # a new zip = friends' copies unpack again
$out = Join-Path (Resolve-Path '..\dist') 'ส่งเพื่อน'; New-Item -ItemType Directory -Force $out | Out-Null
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$out\POE2Triage.exe" /win32icon:..\vaal.ico /win32manifest:..\app.manifest `
    "/resource:$zip,payload.zip" /resource:stamp.txt,stamp.txt /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.Core.dll Portable.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
"Built $out\POE2Triage.exe"
