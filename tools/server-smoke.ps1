# server-smoke.ps1 [-Wait SEC] : headless dedicated-server smoke for VikingOS on WINDOWS.
# Adapted from AwayFromHome's tools/server-smoke.ps1 (DvergrAllies' / BlightedHeart's) on 2026-12-07.
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G vikingos-server <this file>
#
# Boots a private copy of the dedicated server (%USERPROFILE%\valheim-testbed\autotest-vikingos\server-game) with BepInEx
# 5.4.2360 + VikingOS (bin/) + Newtonsoft.Json (its one dependency), a fresh world, waits for it, lets zones settle 30 s, and
# stops it (a hidden Windows server cannot be sent Ctrl+C: it is killed; the shutdown save is not checked).
# VikingOS is a client mod that also runs on the server (version handshake, config sync, chat relay, emote sharing): the smoke
# proves it loads there in server mode, patches cleanly without its UI half, and throws nothing while a world comes up.
# The registry (HKCU\Software\IronGate) is exported before and put back after.
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([int]$Wait = 300)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\stop-game.ps1"
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path (@("$Mod\..\libs-Tools", "$Mod\..\..\..\..\libs-Tools") | Where-Object { Test-Path "$_\ServerSync.cs" } | Select-Object -First 1)).Path   # beside the repo; from a git worktree, four folders further up
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-vikingos"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\bin\Release\net48\VikingOS.dll"
$Json = "$LT\Newtonsoft.Json.dll"
$Out = "$Base\server-" + (Get-Date -Format 'yyyyMMdd-HHmmss')
$Version = (Select-String "$Mod\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value

foreach ($f in @($Dll, $Json, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|HexiumDist|compat-against|HELPER)\\' -and $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })
if ($newer.Count) { Write-Output "smoke: $($newer[0].Name) is newer than the DLL - rebuild first"; exit 2 }
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
robocopy $Steam $Game /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Output "smoke: copying the server failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force

$Prof = "$Out\profile"
foreach ($d in 'BepInEx\plugins\Wubarrk-VikingOS', 'BepInEx\plugins\ValheimModding-JsonDotNET', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll "$Prof\BepInEx\plugins\Wubarrk-VikingOS\"
Copy-Item $Json "$Prof\BepInEx\plugins\ValheimModding-JsonDotNET\"
# 9L: a player's override folder that adds a language (one real key, one unknown), and a broken file that must only warn
$tr = "$Prof\BepInEx\config\VikingOS\Translations"
New-Item -ItemType Directory -Force "$tr\Swedish", "$tr\French" | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText("$tr\Swedish\test.json", "{ `"vos_ui_close`": `"Stang`", `"vos_not_a_key`": `"x`" }`n", $utf8)
[IO.File]::WriteAllText("$tr\French\broken.json", "{ `"vos_ui_close`": `"oops", $utf8)
$Tokens = 0; Get-ChildItem "$Mod\Localization\English" -Filter 'English.*.cs' | ForEach-Object { $Tokens += [regex]::Matches((Get-Content $_.FullName -Raw -Encoding utf8), '\{\s*"vos_\w+",\s*"').Count }

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2584, 2586, 2588, 2590) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'smoke: ports 2584-2591 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); VikingOS $Version sha256 $((Get-FileHash $Dll).Hash.ToLower()); port $Port" | Tee-Object "$Out\run-info.txt"

$env:SteamAppId = '892970'
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'VOSSmoke', '-port', "$Port", '-world', 'VOSDedi', '-password', 'vossmoke1234',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "smoke: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$ready = $false; $t0 = Get-Date; $exitedEarly = $false; $leftRunning = -1
try {
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 5
  if (Select-String -Path "$Out\console.log" -Pattern 'Game server connected|Done generating locations|Opened Steam server' -Quiet -ErrorAction SilentlyContinue) {
    $ready = $true; Write-Output "smoke: server up after ~$([int]((Get-Date) - $t0).TotalSeconds) s; letting zones settle 30 s"; Start-Sleep -Seconds 30; break
  }
}
$exitedEarly = $p.HasExited
}
finally {
  # Never return while the server is alive: stopped, waited out, and anything left from this rig's own server-game folder too (stop-game.ps1).
  $leftRunning = Stop-RigGame $p $Game
}
Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
$regKeys = @($regDiff | Where-Object { $_ -match '^"' } | ForEach-Object { ($_ -split '=')[0].Trim('"') } | Sort-Object -Unique)
$regForeign = @($regKeys | Where-Object { $_ -notmatch '^(unity\.player_session|unity_connect\.)' })
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

$log = "$Prof\BepInEx\LogOutput.log"
$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
Write-Output '==== VikingOS lines (BepInEx log)'
$L | Where-Object { $_ -match 'VikingOS|Hall of Arms' } | Select-Object -First 30
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })
$errs = @($allErrs | Where-Object { $_ -match 'VikingOS|BarrkUI|Hall of Arms' })
Write-Output "==== $($allErrs.Count) error / exception line(s), $($errs.Count) naming VikingOS"
$allErrs | Group-Object | ForEach-Object { "  $($_.Count)x $($_.Name)" } | Select-Object -First 30

$nMod = @($L | Where-Object { $_ -match "VikingOS v$([regex]::Escape($Version)) loaded successfully" }).Count
$modeLine = @($L | Where-Object { $_ -match 'VikingOS\] Running as ' }) | Select-Object -First 1
$serverMode = [bool]($modeLine -match 'server') -and -not [bool]($modeLine -match 'client \(full UI\)')
$syncLine = @($L | Where-Object { $_ -match "wubarrk\.VikingOS ConfigSync" }).Count
$uiLines = @($L | Where-Object { $_ -match 'VikingOS' -and $_ -match 'Hall of Arms panel|chat box|Font Asset' }).Count
$locLine = @($L | Where-Object { $_ -match 'VikingOS\] Localization: \d+ languages' }) | Select-Object -First 1
$locOk = $locLine -match 'Localization: 11 languages' -and $locLine -match 'Swedish 1' -and $locLine -match "of $Tokens tokens"
$svOk = @($L | Where-Object { $_ -match 'Translation override loaded: Swedish/test\.json' }).Count -eq 1
$unkOk = @($L | Where-Object { $_ -match 'test\.json: 1 unknown key\(s\) ignored' -and $_ -match '\[Warning' }).Count -eq 1
$brokenWarn = @($L | Where-Object { $_ -match 'broken\.json skipped' -and $_ -match '\[Warning' }).Count -eq 1
$tmpl = Test-Path "$tr\TEMPLATE-English.json"

$why = ''
if (-not (Test-Path $log)) { $why = 'no BepInEx log: BepInEx never started' }
elseif ($exitedEarly) { $why = 'the server exited by itself before it was stopped' }
elseif (-not $ready) { $why = "the world never came up within ${Wait}s" }
elseif ($nMod -eq 0) { $why = "no 'VikingOS v$Version loaded successfully' line" }
$checks = @(
  @("VikingOS $Version loaded on a dedicated server", ($nMod -eq 1)),
  @("it knows it is a server, not a client: $modeLine", $serverMode),
  @("its config sync is registered for incoming players ($syncLine line(s))", ($syncLine -ge 1)),
  @("no UI was built on the server ($uiLines UI line(s))", ($uiLines -eq 0)),
  @("9L: 11 languages (English + 9 built in + the Swedish override) of $Tokens tokens: $locLine", [bool]$locOk),
  @('9L: Swedish override loaded', $svOk),
  @('9L: its unknown key ignored with a warning', $unkOk),
  @('9L: broken French file skipped with a warning', $brokenWarn),
  @('9L: TEMPLATE-English.json written beside the overrides', $tmpl),
  @("0 error / exception lines naming VikingOS ($($errs.Count); $($allErrs.Count - $errs.Count) other)", ($errs.Count -eq 0)),
  @("registry $RegKey exactly as before ($(if ($regKeys.Count) { "the run wrote $($regKeys -join ', '); put back" } else { 'untouched' }))", $regRestored),
  @("no Valheim process from this rig's own game folder is left running when the run ends ($leftRunning left)", ($leftRunning -eq 0)),
  @("registry: no player setting written ($(if ($regForeign.Count) { $regForeign -join ', ' } else { 'only Unity session bookkeeping' }))", ($regForeign.Count -eq 0))
)
$nf = 0
foreach ($c in $checks) { if (-not $c[1]) { $nf++ }; Write-Output ("{0}  {1}" -f $(if ($c[1]) { 'PASS' } else { 'FAIL' }), $c[0]) }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks; ready=$ready)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output '     note: the shutdown save is not checked on Windows (the hidden server is killed); no client joined'
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
