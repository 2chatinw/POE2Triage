# Builds POE2Triage.exe with the C# compiler that ships with Windows (C# 5). Close the running app first.
# -Version 2026.12.24 = a release build for friends (setup\build-portable.ps1 does it): only those update themselves (Update.cs).
param([string]$Out = 'POE2Triage.exe', [string]$Version = '', [string]$Define = '')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$extra = @()
if ($Version) { $vf = Join-Path $env:TEMP 'poe2triage-version.cs'; "[assembly: System.Reflection.AssemblyVersion(`"$Version`")]" | Set-Content $vf -Encoding ASCII; $extra += $vf }
if ($Define) { $extra += "/define:$Define" }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"; $wm = "$env:WINDIR\System32\WinMetadata"   # WinMetadata: Windows' English text reader (Runes.cs)
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 "/out:$Out" /win32manifest:app.manifest /win32icon:logo.ico `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    "/r:$fw\System.Runtime.dll" "/r:$wm\Windows.Foundation.winmd" "/r:$wm\Windows.Graphics.winmd" "/r:$wm\Windows.Media.winmd" "/r:$wm\Windows.Globalization.winmd" "/r:$wm\Windows.Storage.winmd" "/r:$wm\Windows.Security.winmd" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Core.dll /r:System.IO.Compression.dll `
    Triage.cs Engine.cs Detect.cs Overlay.cs Order.cs Price.cs OrbMenu.cs Runes.cs RuneIcons.cs Settings.cs Picture.cs Market.cs Update.cs Waystone.cs Mana.cs ItemMods.cs @extra
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
"Built $Out"
