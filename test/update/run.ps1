# Auto-update test: two pretend releases, a pretend GitHub on 127.0.0.1, everything in a temp folder. No window comes up, the real
# program and %LOCALAPPDATA% are not touched (LOCALTEST builds: other mutex, other folder, they log "OPEN <version>" instead of opening).
param([string]$T = "$env:TEMP\poe2t-update")
$ErrorActionPreference = 'Stop'; $root = Split-Path (Split-Path $PSScriptRoot)
if (Test-Path $T) { Remove-Item $T -Recurse -Force }
$v1 = '2026.1.1'; $v2 = '2026.1.2'
foreach ($v in $v1, $v2) { New-Item -ItemType Directory "$T\$v" | Out-Null; Copy-Item "$root\dist\POE2Triage" "$T\$v\POE2Triage" -Recurse; & "$root\setup\build-portable.ps1" -Version $v -Dist "$T\$v" -Define LOCALTEST | Out-Null }
$www = "$T\www"; New-Item -ItemType Directory "$www\latest\download", "$www\download\v$v2" | Out-Null
$env:POE2T_BASE = 'http://127.0.0.1:47399/'; $one = @{}; foreach ($v in $v1, $v2) { $one[$v] = (Get-ChildItem "$T\$v" -Recurse -Filter POE2Triage.exe | Where-Object { $_.Length -gt 5MB }).FullName }
$srv = Start-Process python -ArgumentList '-m', 'http.server', '47399', '--bind', '127.0.0.1', '--directory', "`"$www`"" -WindowStyle Hidden -PassThru
$slow = $null; $bad = 0
function Publish($zip, $txt) { Copy-Item $zip "$www\download\v$v2\POE2Triage.zip" -Force; [IO.File]::WriteAllText("$www\latest\download\update.txt", $txt) }
function Unpublish { Remove-Item "$www\latest\download\update.txt" -ErrorAction SilentlyContinue }
function Fresh($n) { $script:D = "$T\pc-$n"; $env:POE2T_DIR = $D; if (Test-Path $D) { Remove-Item $D -Recurse -Force } }
function Run($exe, $a) { $w = [Diagnostics.Stopwatch]::StartNew(); $h = @{ FilePath = $exe; PassThru = $true }; if ($a) { $h.ArgumentList = $a }; $p = Start-Process @h; [void]$p.WaitForExit(60000); Start-Sleep -Milliseconds 1200; $script:ms = $w.ElapsedMilliseconds - 1200 }
function Ver { $i = (Get-Item "$D\POE2Triage.exe").VersionInfo; "$($i.FileMajorPart).$($i.FileMinorPart).$($i.FileBuildPart)" }
function Opens { @(Get-Content "$D\log.txt" -Encoding UTF8 -ErrorAction SilentlyContinue | Where-Object { $_ -match ' OPEN ' }) }
function Print($dir) { (Get-ChildItem $dir -Recurse -File | Where-Object { $_.Name -ne 'log.txt' } | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($dir.Length) + ' ' + (Get-FileHash $_.FullName).Hash }) -join "`n" }
function Check($what, $ok) { if (!$ok) { $script:bad++ }; "{0} {1}  ({2} ms)" -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $what, $script:ms }
try {
    Start-Sleep 1
    $good = [IO.File]::ReadAllText("$T\$v2\update.txt"); $zip2 = "$T\$v2\POE2Triage.zip"; $zip1 = "$T\$v1\POE2Triage.zip"
    Fresh a; Run $one[$v1]; Check 'first click, nothing published: installs and opens' ((Ver) -eq $v1 -and @(Opens).Count -eq 1 -and !(Test-Path "$D\update"))
    '{"Hotkey":"F9"}' | Set-Content "$D\config.json"; 'mine' | Set-Content "$D\slots-custom.json"; 'mine' | Set-Content "$D\price.json"
    Publish $zip2 $good; Run $one[$v1]
    Check 'old launcher file, new release: updated, own settings kept, opened once' ((Ver) -eq $v2 -and @(Opens).Count -eq 2 -and @(Opens)[-1] -match '2026\.1\.2' -and (Get-Content "$D\config.json") -match 'F9' -and (Get-Content "$D\slots-custom.json") -eq 'mine' -and (Get-Content "$D\price.json") -eq 'mine' -and !(Test-Path "$D\update"))
    Run $one[$v1]; Check 'again: the older launcher does not put the old version back' ((Ver) -eq $v2 -and @(Opens).Count -eq 3)
    Fresh b; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; Run "$D\POE2Triage.exe" '--with-game'
    Check 'started by the game watch / from the zip: updated, restarted with the same arguments' ((Ver) -eq $v2 -and @(Opens).Count -eq 1 -and @(Opens)[0] -match '2026\.1\.2.*--with-game --fresh')
    Fresh c; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; $hold = Start-Process "$D\POE2Triage.exe" '--hold' -PassThru; Start-Sleep -Milliseconds 700; Run $one[$v1]
    Check 'the watcher keeps the exe in use: updated all the same' ((Ver) -eq $v2 -and !$hold.HasExited -and @(Opens).Count -eq 1); $hold.WaitForExit(); Run $one[$v1]; Check '  leftovers gone at the next start' (!(Test-Path "$D\update"))
    Fresh d; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; $before = Print $D
    $b = [IO.File]::ReadAllBytes($zip2); $b[5000000] = $b[5000000] -bxor 255; [IO.File]::WriteAllBytes("$T\damaged.zip", $b); Publish "$T\damaged.zip" $good; Run $one[$v1]
    Check 'damaged download: old one opens, no file changed' ((Print $D) -eq $before -and @(Opens)[-1] -match '2026\.1\.1')
    [IO.File]::WriteAllBytes("$T\cut.zip", $b[0..3000000]); Publish "$T\cut.zip" $good; Run $one[$v1]; Check 'download cut off half way: same' ((Print $D) -eq $before -and @(Opens).Count -eq 2)
    Publish $zip1 "$v2`n$((Get-FileHash $zip1).Hash)`n$((Get-Item $zip1).Length)`n"; Run $one[$v1]; Check 'release named wrong (another version inside): refused' ((Print $D) -eq $before -and @(Opens).Count -eq 3)
    Publish $zip2 $good; $lock = [IO.File]::Open("$D\tesseract\zlib1.dll", 'Open', 'Read', 'Read'); Run $one[$v1]; $lock.Close()
    Check 'one file cannot be replaced: everything goes back' ((Print $D) -eq $before -and @(Opens).Count -eq 4)
    [IO.File]::WriteAllText("$www\latest\download\update.txt", '<html>login</html>'); Run $one[$v1]; Check 'a web login page instead of the answer: ignored' ((Print $D) -eq $before -and @(Opens).Count -eq 5)
    [IO.File]::WriteAllText("$www\latest\download\update.txt", $good.Replace($v2, '2025.1.1')); Run $one[$v1]; Check 'the release is older: nothing happens' ((Print $D) -eq $before -and @(Opens).Count -eq 6)
    Publish $zip2 $good; $m = New-Object Threading.Mutex($true, 'Local\POE2Triage_Mutex_LT'); Run $one[$v1]; $m.ReleaseMutex(); $m.Dispose(); Check 'program already open: left alone' ((Print $D) -eq $before -and @(Opens).Count -eq 6)
    Fresh h; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; $m = New-Object Threading.Mutex($true, 'Local\POE2Triage_Mutex_LT'); $r = Start-Process "$D\POE2Triage.exe" '--restart', '--with-game' -PassThru; Start-Sleep -Milliseconds 1500; $waits = @(Opens).Count -eq 0 -and !$r.HasExited; $m.ReleaseMutex(); $m.Dispose(); [void]$r.WaitForExit(60000); Start-Sleep -Milliseconds 1500
    Check 'the restart button: waits for the old one to close, then updates and opens once' ($waits -and (Ver) -eq $v2 -and @(Opens).Count -eq 1 -and @(Opens)[0] -match '2026\.1\.2.*--with-game --fresh')
    Fresh e; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; & "$root\build.ps1" -Out "$D\POE2Triage.exe" -Define LOCALTEST | Out-Null; $before = Print $D; Run "$D\POE2Triage.exe"; Check "the owner's own build (no version): never touched" ((Print $D) -eq $before -and @(Opens).Count -eq 1)
    Fresh f; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; Copy-Item "$root\backup-before-auto-update-20261224\POE2Triage-20261223.exe" "$D\POE2Triage.exe"; 'ABC' | Set-Content "$D\.version"; Unpublish; Run $one[$v2]; Check "a friend's present copy (23 Dec) + the new file: replaced" ((Ver) -eq $v2 -and @(Opens).Count -eq 1)
    Stop-Process -Id $srv.Id; Fresh g; Copy-Item "$T\$v1\POE2Triage" $D -Recurse; Run $one[$v1]; Check 'no internet: old one opens' ((Ver) -eq $v1 -and @(Opens).Count -eq 1)
    $slow = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 47399); $slow.Start(); Run $one[$v1]; Check 'server never answers: old one opens within 8 s' ((Ver) -eq $v1 -and @(Opens).Count -eq 2 -and $ms -lt 8000)
}
finally { if ($slow) { $slow.Stop() }; if (!$srv.HasExited) { Stop-Process -Id $srv.Id }; $env:POE2T_BASE = $null; $env:POE2T_DIR = $null }
if ($bad) { "$bad FAILED" } else { 'all ok' }
