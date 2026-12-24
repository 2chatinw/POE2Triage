# Makes everything for a release (24 Dec): powershell -File setup\build-portable.ps1 -Version 2026.12.24   (same day again: 2026.12.24.2)
# program with its version -> dist\POE2Triage\ -> dist\POE2Triage.zip -> dist\ส่งเพื่อน\POE2Triage.exe (one file) + dist\update.txt
# The GitHub release must be named v<Version> and carry all three files: friends' copies read update.txt from the latest release.
param([Parameter(Mandatory = $true)][string]$Version, [string]$Dist = '', [string]$Define = '')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d{4}\.\d{1,2}\.\d{1,2}(\.\d{1,3})?$') { throw 'Version = year.month.day or year.month.day.round' }
$root = Split-Path $PSScriptRoot; if (!$Dist) { $Dist = Join-Path $root 'dist' }
$pack = Join-Path $Dist 'POE2Triage'; $zip = Join-Path $Dist 'POE2Triage.zip'; $one = Join-Path $Dist 'ส่งเพื่อน'
New-Item -ItemType Directory -Force $one | Out-Null
& "$root\build.ps1" -Out "$pack\POE2Triage.exe" -Version $Version -Define $Define
Copy-Item "$root\vaal.ico", "$root\logo.ico" $pack
Copy-Item "$root\data\*" "$pack\data" -Recurse -Force
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (Test-Path $zip) { Remove-Item $zip }
$z = [IO.Compression.ZipFile]::Open($zip, 'Create', [Text.Encoding]::UTF8)
try {
    foreach ($f in Get-ChildItem $pack -Recurse -File) {
        $name = 'POE2Triage/' + $f.FullName.Substring($pack.Length + 1).Replace('\', '/')
        if ($name -match '/(cache|debug|runes-new|update)/|/(log\.txt|price\.json|slots-custom\.json|price-test\.json)$') { throw "Not for friends: $name" }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $name, 'Optimal')
    }
} finally { $z.Dispose() }
[IO.File]::WriteAllText("$Dist\update.txt", "$Version`n$((Get-FileHash $zip -Algorithm SHA256).Hash)`n$((Get-Item $zip).Length)`n")
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $vf = Join-Path $env:TEMP 'poe2triage-version.cs'   # written by build.ps1
$def = @(); if ($Define) { $def += "/define:$Define" }
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$one\POE2Triage.exe" "/win32icon:$root\logo.ico" "/win32manifest:$root\app.manifest" `
    "/resource:$zip,payload.zip" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.Core.dll "$PSScriptRoot\Portable.cs" "$root\Update.cs" $vf @def
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
"Release files for v$Version in $Dist"
