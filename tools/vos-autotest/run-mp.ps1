# run-mp.ps1 [-Keep] [-Dry] : VikingOS's TWO-PARTY test on WINDOWS (SSRG v1.3 step 11; Autotester Standard v2.2 section 5).
# Written 2026-12-11 from Njord's tools\njord-autotest\run-mp.ps1, trimmed to one client session (no server restart).
#
# A throwaway dedicated server (not public, its own port and save folder) running VikingOS + the driver in its SERVER role, and the
# real Valheim client (windowed 1920 x 1080) joining it. Two clients on one Steam account would show the server the same Steam id,
# so the SERVER plays the second party: it holds the copy of the client's Player ZDO that other players receive, and is asked what
# that copy says. The client wears a helmet and a tunic, hides the helmet with one click, and shows it again (src\Multiplayer.cs).
# What it cannot show, said by name: two real clients at once, a second human's eyes, the Wings slot (the server has no Wings mod),
# the chat Lock and the Preview layout (both client-only).
#
# 0.13.1: the client joins through the main menu's Start button, from a MOCK FastLink servers file, with FastLink NOT installed: a wrong
# password (refused, not sent twice), then the right one, into the world. -JoinOnly runs just that (phases A and J), then quits.
#
# ALWAYS through the gate, from the mod folder (a server AND a client: one heavy job, takes the screen: only on the owner's go):
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 12G vikingos-mp powershell -NoProfile -ExecutionPolicy Bypass -File tools\vos-autotest\run-mp.ps1
# Needs: Steam running, both Valheim installs, both builds (BarrkUI.csproj -> bin\Release\net48\VikingOS.dll, tools\vos-autotest\VOSAutoTest.csproj).
# Results: %USERPROFILE%\valheim-testbed\autotest-vikingos-mp\runs\<stamp>\ . Exit 0 PASS, 1 FAIL, 2 setup error, 3 not safe to start, 4 NOT ASSESSED.
param([switch]$Keep, [switch]$Dry, [switch]$JoinOnly)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\..\stop-game.ps1"

$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path (@("$Mod\..\libs-Tools", "$Mod\..\..\..\..\libs-Tools") | Where-Object { Test-Path "$_\ServerSync.cs" } | Select-Object -First 1)).Path   # beside the repo; from a git worktree, four folders further up
$BepZip = "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip"
$Json = "$LT\Newtonsoft.Json.dll"
$SteamRoot = "C:\Program Files (x86)\Steam"
$SteamClient = "$SteamRoot\steamapps\common\Valheim"
$SteamServer = "$SteamRoot\steamapps\common\Valheim dedicated server"
$TB = "$env:USERPROFILE\valheim-testbed"
$Base = "$TB\autotest-vikingos-mp"
$ClientGame = "$TB\autotest-vikingos\client-game"
$ServerGame = "$Base\server-game"
$Pack = "$Base\pack"
$ModDll = "$Mod\bin\Release\net48\VikingOS.dll"
$DriverDll = "$Here\bin\VOSAutoTest.dll"
$Password = "vosmp2640x"   # throwaway local test server only, not public
$Version = (Select-String "$Mod\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
$Ts = Get-Date -Format yyyyMMdd-HHmmss
$W = "$Base\runs\$Ts"

function Log($text) { $line = "[mp $(Get-Date -Format HH:mm:ss)] $text"; Write-Output $line; Add-Content "$W\rig.log" $line -Encoding utf8 }

# ---- preflight (nothing changes before these pass) ------------------------------------------------------------------------------------------------
foreach ($f in @($ModDll, $DriverDll, $BepZip, $Json, "$SteamServer\valheim_server.exe", "$SteamClient\valheim.exe")) { if (-not (Test-Path $f)) { Write-Output "missing $f"; exit 2 } }
$newer = @(Get-ChildItem $Mod -Include *.cs -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|HexiumDist|compat-against|HELPER)\\' } | Where-Object { $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
if ($newer.Count -gt 0) { Write-Output "the mod source is newer than $ModDll ($($newer[0].Name)): rebuild first"; exit 2 }
$newerDrv = @(Get-ChildItem "$Here\src" -Filter *.cs -File | Where-Object { $_.LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime })
if ($newerDrv.Count -gt 0) { Write-Output "the driver source is newer than $DriverDll ($($newerDrv[0].Name)): rebuild first"; exit 2 }
# The driver must have been built against THIS VikingOS.dll, by hash (as run-autotest.ps1).
$builtAgainst = "$Here\bin\VOSAutoTest.built-against.txt"
if (-not (Test-Path $builtAgainst)) { Write-Output "the driver does not record the VikingOS.dll it was built against ($builtAgainst): rebuild the driver first"; exit 2 }
$wantHash = (Get-Content $builtAgainst -TotalCount 1).Trim(); $haveHash = (Get-FileHash $ModDll -Algorithm SHA256).Hash
if ($wantHash -ne $haveHash) { Write-Output "VikingOS.dll ($($haveHash.Substring(0,12))) is not the one the driver was built against ($($wantHash.Substring(0, [Math]::Min(12, $wantHash.Length)))): rebuild the driver first"; exit 2 }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { Write-Output "REFUSING: Steam is not running"; exit 3 }
$foreign = @(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue)
if ($foreign.Count -gt 0) { Write-Output "REFUSING: a Valheim client or server is already running (pid $($foreign.Id -join ', ')): the owner may be playing, or another job is running"; exit 3 }
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2640, 2642, 2644, 2646) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output "REFUSING: UDP ports 2640 to 2647 are all in use"; exit 3 }
$freeMb = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024)
if ($freeMb -lt 9000) { Write-Output "REFUSING: only $freeMb MB of RAM free (a server and a client need about 6 GB, plus the desktop)"; exit 3 }
Write-Output "VikingOS $Version (sha256 $((Get-FileHash $ModDll).Hash.Substring(0,12))), driver $((Get-FileHash $DriverDll).Hash.Substring(0,12)), port $Port, $freeMb MB free"
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $W, "$W\saves", "$W\client-saves", "$W\server-out", "$W\client-1" | Out-Null
Log "run $Ts"

# ---- private game copies, BepInEx, the mod --------------------------------------------------------------------------------------------------------
if (-not (Test-Path "$Pack\BepInExPack_Valheim")) { Expand-Archive $BepZip $Pack -Force }
$bp = "$Pack\BepInExPack_Valheim"
function Install-Profile($game) {
    Copy-Item "$bp\winhttp.dll", "$bp\doorstop_config.ini" $game -Force
    if (Test-Path "$game\BepInEx") { Remove-Item "$game\BepInEx" -Recurse -Force }
    New-Item -ItemType Directory -Force "$game\BepInEx\config", "$game\BepInEx\plugins\Wubarrk-VikingOS", "$game\BepInEx\plugins\ValheimModding-JsonDotNET", "$game\BepInEx\plugins\VOSAutoTest" | Out-Null
    Copy-Item "$bp\BepInEx\core" "$game\BepInEx\" -Recurse -Force
    Copy-Item "$bp\BepInEx\config\BepInEx.cfg" "$game\BepInEx\config\" -Force
    Copy-Item $ModDll "$game\BepInEx\plugins\Wubarrk-VikingOS\" -Force
    Copy-Item $Json "$game\BepInEx\plugins\ValheimModding-JsonDotNET\" -Force
    Copy-Item $DriverDll "$game\BepInEx\plugins\VOSAutoTest\" -Force
}
foreach ($pair in @(@($SteamClient, $ClientGame), @($SteamServer, $ServerGame))) {
    Log "mirroring $($pair[0]) into $($pair[1]) (first time: a few GB; afterwards only what changed)"
    robocopy $pair[0] $pair[1] /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Log "copying failed (robocopy $LASTEXITCODE)"; exit 2 }
    Install-Profile $pair[1]
}
Get-ChildItem "$ClientGame\BepInEx\plugins", "$ServerGame\BepInEx\plugins" -Recurse -Filter *.dll | Get-FileHash | ForEach-Object { "$($_.Hash)  $($_.Path)" } | Set-Content "$W\dll.sha256"

# ---- safety baseline: the real game data and the registry -----------------------------------------------------------------------------------------
$RealData = @("$env:USERPROFILE\AppData\LocalLow\IronGate") + @(Get-ChildItem "$SteamRoot\userdata" -Directory -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName)\892970" } | Where-Object { Test-Path $_ })
function Hash-Real { $rows = foreach ($d in $RealData) { if (Test-Path $d) { Get-ChildItem $d -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$((Get-FileHash $_.FullName -ErrorAction SilentlyContinue).Hash)  $($_.FullName)" } } }; @($rows | Sort-Object) }
$realBefore = Hash-Real
$realBefore | Set-Content "$W\real-data-before.txt"
$RegKey = "HKCU\Software\IronGate"
$hadReg = $false
cmd /c "reg query `"$RegKey`" >nul 2>&1"
if ($LASTEXITCODE -eq 0) { cmd /c "reg export `"$RegKey`" `"$W\registry-before.reg`" /y >nul 2>&1"; $hadReg = $true }
Log "safety baseline: $($realBefore.Count) real game-data file(s) hashed; registry $RegKey $(if ($hadReg) { 'exported' } else { 'absent' })"

# ---- server and client ----------------------------------------------------------------------------------------------------------------------------
$script:server = $null
$script:client = $null
$script:couldNotRun = $null
$MpVars = "SteamAppId", "VOS_AUTOTEST_OUT", "VOS_AUTOTEST_TIMEOUT", "VOS_AUTOTEST_SAVEDIR", "VOS_MP_ROLE", "VOS_MP_TARGET", "VOS_MP_PASSWORD", "VOS_EXPECT_VERSION", "VOS_MP_JOINONLY"
function Clear-MpEnv { foreach ($v in $MpVars) { Remove-Item "Env:\$v" -ErrorAction SilentlyContinue } }

function Start-Server {
    Clear-MpEnv
    $env:SteamAppId = "892970"; $env:VOS_AUTOTEST_OUT = "$W\server-out"; $env:VOS_MP_ROLE = "server"; $env:VOS_AUTOTEST_TIMEOUT = "1500"
    $logFile = "$W\server-console.log"
    $script:server = Start-Process "$ServerGame\valheim_server.exe" -WorkingDirectory $ServerGame -PassThru -WindowStyle Hidden -ArgumentList @(
        "--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ServerGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-nographics", "-batchmode", "-name", "VosMP", "-port", "$Port", "-world", "VosMP", "-password", $Password,
        "-public", "0", "-savedir", "`"$W\saves`"", "-saveinterval", "1800", "-logFile", "`"$logFile`"")
    Clear-MpEnv
    $t0 = Get-Date
    while (-not $script:server.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt 400) {
        Start-Sleep -Seconds 2
        if (Select-String -Path $logFile -Pattern "Opened Steam server" -Quiet -ErrorAction SilentlyContinue) {
            Start-Sleep -Seconds 5
            Log "server up, pid $($script:server.Id), after $([int]((Get-Date) - $t0).TotalSeconds) s"
            return $true
        }
    }
    Log "the server did not open for joins; see $logFile"
    return $false
}

function Stop-Server {
    if (-not $script:server -or $script:server.HasExited) { return }
    Remove-Item "$W\server-out\stop-saved.txt" -ErrorAction SilentlyContinue
    Set-Content "$W\server-out\stop-request.txt" "stop" -Encoding ascii
    Log "asked the server to save and quit (stop-request.txt)"
    $t0 = Get-Date
    while (-not $script:server.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt 90) { Start-Sleep -Seconds 1 }
    $saved = if (Test-Path "$W\server-out\stop-saved.txt") { (Get-Content "$W\server-out\stop-saved.txt" -Raw).Trim() } else { "no stop-saved.txt" }
    if (-not $script:server.HasExited) { Log "the server did not quit in 90 s ($saved): killing it and waiting for it to exit"; [void](Stop-RigGame $script:server $ServerGame) }
    else { Log "the server quit: $saved" }
    Copy-Item "$ServerGame\BepInEx\LogOutput.log" "$W\server-out\LogOutput.log" -ErrorAction SilentlyContinue
}

function Run-Client {
    $O = "$W\client-1"
    Clear-MpEnv
    $env:SteamAppId = "892970"; $env:VOS_AUTOTEST_OUT = $O; $env:VOS_AUTOTEST_TIMEOUT = "900"; $env:VOS_AUTOTEST_SAVEDIR = "$W\client-saves"
    $env:VOS_MP_TARGET = "127.0.0.1:$Port"; $env:VOS_MP_PASSWORD = $Password; $env:VOS_EXPECT_VERSION = $Version
    if ($JoinOnly) { $env:VOS_MP_JOINONLY = "1" }
    $script:client = Start-Process "$ClientGame\valheim.exe" -WorkingDirectory $ClientGame -PassThru -ArgumentList @(
        "--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ClientGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-logFile", "`"$O\Player.log`"")
    Clear-MpEnv
    Log "client (pid $($script:client.Id); a Valheim window opens)"
    $t0 = Get-Date; $doneAt = $null
    # The watchdog (2026-12-13, as in run-autotest.ps1): a first driver line within 120 s, then a new one at least every 180 s (the driver's heartbeat is 60 s), or the
    # run cannot work and is stopped as "could not run" (exit 2), freeing the lane.
    while (-not $script:client.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt 1100) {
        if (-not $doneAt -and (Test-Path "$O\done.txt")) { $doneAt = Get-Date }
        if ($doneAt -and ((Get-Date) - $doneAt).TotalSeconds -gt 120) { break }
        if (-not $doneAt) {
            $dl = "$O\driver.log"
            if (-not (Test-Path $dl)) { if (((Get-Date) - $t0).TotalSeconds -gt 120) { $script:couldNotRun = "the client's driver wrote nothing within 120 s"; break } }
            elseif (((Get-Date) - (Get-Item $dl).LastWriteTime).TotalSeconds -gt 180) { $script:couldNotRun = "the client's driver has written nothing for 180 s (it writes a heartbeat every 60 s)"; break }
        }
        Start-Sleep -Seconds 2
    }
    if ($script:couldNotRun) { Log "WATCHDOG: $($script:couldNotRun): stopping the client" }
    if (-not $script:client.HasExited) {
        Log "the client is still up: stopping it"
        $script:client.CloseMainWindow() | Out-Null
        if (-not $script:client.WaitForExit(20000)) { $script:client.Kill(); $script:client.WaitForExit(10000) | Out-Null }
    }
    # Waited out, the rig's own client folder only (stop-game.ps1): the old wait looked at ANY valheim.exe, the owner's included.
    [void](Stop-RigGame $script:client $ClientGame)
    $script:client = $null
    Copy-Item "$ClientGame\BepInEx\LogOutput.log" "$O\" -ErrorAction SilentlyContinue
    $first = if (Test-Path "$O\results.txt") { (Get-Content "$O\results.txt" -TotalCount 1) } else { "no results" }
    Log "    $first"
}

$ranToEnd = $false
try {
    if (-not (Start-Server)) { throw "the server did not start" }
    Run-Client
    Stop-Server
    $ranToEnd = $true
}
catch { Log "stopped early: $($_.Exception.Message)" }
finally {
    $ErrorActionPreference = "Continue"
    if ($script:client -and -not $script:client.HasExited) { [void](Stop-RigGame $script:client $ClientGame) }
    if ($script:server -and -not $script:server.HasExited) { Stop-Server }
    # Never return while a game this rig started is alive: the last sweep of both its own game folders (stop-game.ps1).
    $leftRunning = (Stop-RigGame $null $ClientGame) + (Stop-RigGame $null $ServerGame)
    Clear-MpEnv
    if ($hadReg) {
        cmd /c "reg export `"$RegKey`" `"$W\registry-after-run.reg`" /y >nul 2>&1"
        cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"
        cmd /c "reg import `"$W\registry-before.reg`" >nul 2>&1"
        cmd /c "reg export `"$RegKey`" `"$W\registry-restored.reg`" /y >nul 2>&1"
        $regOk = -not (Compare-Object (Get-Content "$W\registry-before.reg") (Get-Content "$W\registry-restored.reg"))
    } else {
        cmd /c "reg query `"$RegKey`" >nul 2>&1"; if ($LASTEXITCODE -eq 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1" }
        $regOk = $true
    }
    $realAfter = Hash-Real
    $realAfter | Set-Content "$W\real-data-after.txt"
    $realDiff = @(Compare-Object $realBefore $realAfter | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
}

if ($script:couldNotRun) { Write-Output "==== VERDICT: COULD NOT RUN  (watchdog: $($script:couldNotRun))"; Write-Output "all output: $W"; exit 2 }

# ---- the verdict: FAIL > NOT ASSESSED > PASS, with the denominator ---------------------------------------------------------------------------------
$Res = "$W\results.txt"
$rows = foreach ($s in "server-out", "client-1") {
    if (Test-Path "$W\$s\results.txt") { Get-Content "$W\$s\results.txt" -Encoding utf8 | Where-Object { $_ -match '^(PASS|FAIL|INFO|WARN)' } | ForEach-Object { "[$s] $_" } }
}
# Every phase the client driver meant to run printed result lines of its own (phases-expected.txt, written from the driver's one table,
# Multiplayer.MultiplayerPhases): a phase with none FAILS here.
$PhaseCounts = @()
if (Test-Path "$W\client-1\phases-expected.txt") {
    $driverRows = if (Test-Path "$W\client-1\results.tsv") { @(Get-Content "$W\client-1\results.tsv" -Encoding utf8 | Select-Object -Skip 1) } else { @() }
    foreach ($id in @(Get-Content "$W\client-1\phases-expected.txt" -Encoding utf8 | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
        $n = @($driverRows | Where-Object { $c = $_ -split "`t"; $c.Count -ge 3 -and $c[1] -eq $id -and $c[2] -notlike "log during phase*" -and $c[2] -ne "the phase printed no result lines of its own" }).Count
        $PhaseCounts += "$id $n"
        $rows += "[rig] $(if ($n -gt 0) { 'PASS' } else { 'FAIL' })  phase $id printed result lines of its own ($n)$(if ($n -eq 0) { ': the phase did not run, or ran and said nothing' })"
    }
    Log "client phases run, with their own result lines: $($PhaseCounts -join ', ')"
} else {
    $rows += "[rig] FAIL  the client driver wrote the list of phases it meant to run (client-1\phases-expected.txt is missing)"
}
$rows += "[rig] $(if ($leftRunning -eq 0) { 'PASS' } else { 'FAIL' })  no Valheim process from this rig's own game folders is left running when the run ends ($leftRunning left)"
$rows += "[rig] $(if ($regOk) { 'PASS' } else { 'FAIL' })  the game's registry settings ($RegKey) are exactly as before"
$rows += "[rig] $(if ($realDiff.Count -eq 0) { 'PASS' } else { 'FAIL' })  the real game data ($($realBefore.Count) file(s)) is byte-identical before and after$(if ($realDiff.Count) { ': SAFETY VIOLATION ' + (($realDiff | Select-Object -First 3) -join ' | ') })"
function Has($file, $text) { (Test-Path $file) -and (Select-String -Path $file -SimpleMatch $text -Quiet) }
# the join through Start: it happened, with FastLink not installed, and no password of the run is in any of the client's logs
$fl = @(Get-ChildItem "$ClientGame\BepInEx" -Recurse -Filter "FastLink*.dll" -ErrorAction SilentlyContinue).Count
$clientLogs = @("$W\client-1\LogOutput.log", "$W\client-1\Player.log", "$W\client-1\driver.log", "$W\client-1\results.txt", "$W\client-1\results.tsv") | Where-Object { Test-Path $_ }
$leaked = @($clientLogs | Where-Object { Select-String -Path $_ -SimpleMatch $Password -Quiet }).Count
$rows += "[rig] $(if ($fl -eq 0) { 'PASS' } else { 'FAIL' })  no FastLink DLL in the client's BepInEx ($fl found)"
$rows += "[rig] $(if ($clientLogs.Count -ge 3 -and $leaked -eq 0) { 'PASS' } else { 'FAIL' })  the server's password is in none of the client's logs ($leaked of $($clientLogs.Count) files hold it)"
$rows += "[rig] $(if (Has "$W\client-1\results.txt" "join through the Start button: the mock file's server and password, into the world") { 'PASS' } else { 'FAIL' })  the client joined through the Start button"
$rows | Set-Content $Res -Encoding utf8
$nPass = @($rows | Where-Object { $_ -match '\] PASS' }).Count
$nFail = @($rows | Where-Object { $_ -match '\] FAIL' }).Count
$why = ""
if (-not $ranToEnd) { $why = "the run stopped early (see rig.log)" }
elseif (-not (Has "$W\server-out\results.txt" "server up")) { $why = "the server role never reported it was up" }
elseif (-not (Has "$W\client-1\results.txt" "join: the client is accepted")) { $why = "the client never joined" }
elseif (-not $JoinOnly -and -not (Has "$W\client-1\results.txt" "a second click shows the helmet to the second party again")) { $why = "the client never reached its last check" }
$nErr = 0
foreach ($f in @(Get-ChildItem "$W\client-1\LogOutput.log", "$W\server-out\LogOutput.log" -ErrorAction SilentlyContinue)) {
    $hits = @(Select-String -Path $f.FullName -Pattern '\[(Error|Fatal)|Exception' | Where-Object { $_.Line -notmatch 'RESULT' -and $_.Line -match '(?i)vikingos|barrkui|hall of arms' })
    $nErr += $hits.Count
    $hits | Select-Object -First 5 | ForEach-Object { "    $($f.Directory.Name)\$($f.Name): $($_.Line)" }
}
Get-Content $Res -Encoding utf8
$v = if ($nFail -gt 0 -or $nErr -gt 0) { "FAIL" } elseif ($why) { "NOT ASSESSED" } else { "PASS" }
Write-Output ""
Write-Output "==== VERDICT: $v  ($nPass pass, $nFail fail of $($nPass + $nFail) checks; $nErr VikingOS error lines across the client and server logs)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "     not covered: two real clients at once, a second human's eyes, the Wings slot, the chat Lock, the Preview layout$(if ($JoinOnly) { '; and, with -JoinOnly, every other two-player phase' })"
Write-Output "all output: $W"
Add-Content $Res "VERDICT: $v" -Encoding utf8
if (-not $Keep) { Remove-Item "$W\client-saves" -Recurse -Force -ErrorAction SilentlyContinue }
exit $(switch ($v) { "PASS" { 0 } "FAIL" { 1 } default { 4 } })
