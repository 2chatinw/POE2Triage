# Builds POE2Triage.exe with the C# compiler that ships with Windows (C# 5). Close the running app first.
param([string]$Out = 'POE2Triage.exe')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $wpf = "$fw\WPF"; $wm = "$env:WINDIR\System32\WinMetadata"   # WinMetadata: Windows' English text reader (Runes.cs)
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 "/out:$Out" /win32manifest:app.manifest /win32icon:vaal.ico `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    "/r:$fw\System.Runtime.dll" "/r:$wm\Windows.Foundation.winmd" "/r:$wm\Windows.Graphics.winmd" "/r:$wm\Windows.Media.winmd" "/r:$wm\Windows.Globalization.winmd" "/r:$wm\Windows.Storage.winmd" "/r:$wm\Windows.Security.winmd" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Core.dll `
    Triage.cs Engine.cs Detect.cs Overlay.cs Order.cs Price.cs Runes.cs RuneIcons.cs Settings.cs Picture.cs Market.cs
if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
"Built $Out"
