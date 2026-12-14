# run-autotest.ps1 [-Timeout SEC] [-Keep] [-Dry] [-Baseline]
#
# VikingOS's unattended in-game test on WINDOWS. Copied from AwayFromHome's tools/afh-autotest/run-autotest.ps1 (2026-12-06).
# The real Valheim client, WINDOWED 1920 x 1080 (Autotester Standard v2.2), single-player world, BepInEx 5.4.2360 + VikingOS + Newtonsoft.Json (its one
# dependency) + the VOSAutoTest driver. A fresh BepInEx folder every run, so VikingOS starts from its default settings.
#
# IT IS ONE HEAVY JOB (a game client): one at a time on this machine, and only with the owner's go.
#   heavy.ps1 6G vikingos-client powershell -NoProfile -ExecutionPolicy Bypass -File tools\vos-autotest\run-autotest.ps1
#
# What it never touches:
#   - the Steam install: the client is MIRRORED to %USERPROFILE%\valheim-testbed\autotest-vikingos\client-game, and BepInEx (winhttp.dll) goes only there;
#   - any Gale profile, any real save: the driver sends every character and world to <run>\saves (Utils.SetSaveDataPath) and refuses to run otherwise;
#   - the game's settings in the registry (HKCU\Software\IronGate): exported before and put back after, then compared;
#   - checked independently: every file under AppData\LocalLow\IronGate and Steam's userdata\*\892970 is hashed before and after.
#
# -Baseline (0.13.0, the inventory hitch): the same client WITHOUT VikingOS or the mods it works with, and instead of the driver the
# standalone tools\vos-hitch-baseline plugin (it references the game only): it enters the same world and runs the twenty inventory
# open/close cycles of phase I, writing hitch-baseline.tsv to compare with a
# normal run's hitch.tsv. Same safety rules, same gate, same owner's go (it takes the screen).
#
# Exit: 0 PASS, 1 FAIL, 2 setup error (nothing run), 3 not safe to start, 4 NOT ASSESSED (did not finish, or checks skipped).
# -QuestDll <path>: the quest mod's DLL as its own chain passed it (copied into plugins\QuestMod, never built against), for phase QA.
param([int]$Timeout = 1500, [switch]$Keep, [switch]$Dry, [switch]$Baseline, [string]$Only = "", [string]$QuestDll = "", [int]$Width = 1920, [int]$Height = 1080, [switch]$QuestTestQuests, [switch]$ApiTest, [switch]$MenuPack, [switch]$ExampleScene, [switch]$Backpacks)
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\..\stop-game.ps1"

$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path (@("$Mod\..\libs-Tools", "$Mod\..\..\..\..\libs-Tools") | Where-Object { Test-Path "$_\ServerSync.cs" } | Select-Object -First 1)).Path   # beside the repo; from a git worktree, four folders further up
$BepZip = "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip"
$Json = "$LT\Newtonsoft.Json.dll"
$SteamClient = "C:\Program Files (x86)\Steam\steamapps\common\Valheim"
$Base = "$env:USERPROFILE\valheim-testbed\autotest-vikingos"
$ClientGame = "$Base\client-game"
$Pack = "$Base\pack"
$ModDll = "$Mod\bin\Release\net48\VikingOS.dll"
$DriverDll = "$Here\bin\VOSAutoTest.dll"
# -Baseline runs this plugin alone instead of the driver: the driver cannot load without VikingOS (tools\vos-hitch-baseline\VOSHitchBaseline.csproj).
$BaselineDll = "$Here\..\vos-hitch-baseline\bin\VOSHitchBaseline.dll"
$Version = (Select-String "$Mod\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value
$Ts = Get-Date -Format yyyyMMdd-HHmmss
$Run = "$Base\runs\$Ts$(if ($Baseline) { '-baseline' })"
$Results = "$Run\results-rig.txt"

function Log($text) { $line = "[rig $(Get-Date -Format HH:mm:ss)] $text"; Write-Output $line; Add-Content "$Run\rig.log" $line -Encoding utf8 }
function Check($id, $what, [bool]$ok, $why = "") {
    $line = if ($ok) { "PASS`trig`t$id $what`t" } else { "FAIL`trig`t$id $what`t$why" }
    Write-Output ($line -replace "`t", "  "); Add-Content $Results $line -Encoding utf8
}

# ---- preflight (nothing changes before these pass) ------------------------------------------------------------------------------------------------
foreach ($f in @($BepZip, $Json, "$SteamClient\valheim.exe", $DriverDll, $ModDll)) { if (-not (Test-Path $f)) { Write-Output "missing $f"; exit 2 } }
if ($QuestDll -and -not (Test-Path $QuestDll)) { Write-Output "missing $QuestDll (-QuestDll)"; exit 2 }
# -ApiTest: the separate test plugin that uses VikingRunes/VikingWidgets as a stranger's mod would (tools\vos-apitest; never packed).
$ApiTestDll = "$Here\..\vos-apitest\bin\VOSApiTest.dll"
# VikingOS.Splash.dll, the boot-splash patcher that ships in the package (patchers\): installed whenever it is built, as a player gets it.
$SplashDll = "$Mod\Splash\bin\VikingOS.Splash.dll"
# -MenuPack: the TEST menu pack (tools\vos-autotest\menu-pack-test, made by make_test_pack.py) in the run's config, for phase MM and the splash.
$TestPack = "$Here\menu-pack-test"
if ($MenuPack -and -not (Test-Path "$TestPack\vikingos-menu.json")) { Write-Output "missing $TestPack (-MenuPack: run make_test_pack.py first)"; exit 2 }
if ($MenuPack -and $ExampleScene) { Write-Output "-MenuPack and -ExampleScene are two different packs: give one"; exit 2 }
if ($MenuPack -and -not (Test-Path $SplashDll)) { Write-Output "missing $SplashDll (-MenuPack: build Splash\VikingOS.Splash.csproj first)"; exit 2 }
if ($ApiTest -and -not (Test-Path $ApiTestDll)) { Write-Output "missing $ApiTestDll (-ApiTest: build tools\vos-apitest first)"; exit 2 }
# The window is 1920 x 1080 (Autotester Standard v2.2); -Width/-Height give another, for a check at a second resolution (the demo layouts).
if ($Width -lt 1280 -or $Width -gt 3840 -or $Height -lt 720 -or $Height -gt 2160) { Write-Output "-Width $Width -Height $Height is outside 1280x720 to 3840x2160"; exit 2 }
$newer = @(Get-ChildItem $Mod -Include *.cs -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|tools|HexiumDist|compat-against|HELPER)\\' } | Where-Object { $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
if ($newer.Count -gt 0) { Write-Output "the mod source is newer than $ModDll ($($newer[0].Name)): rebuild first"; exit 2 }
$newerDrv = @(Get-ChildItem "$Here\src" -Filter *.cs -File | Where-Object { $_.LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime })
if ($newerDrv.Count -gt 0) { Write-Output "the driver source is newer than $DriverDll ($($newerDrv[0].Name)): rebuild first"; exit 2 }
# The driver must have been built against THIS VikingOS.dll: compared by hash (VOSAutoTest.csproj writes it), not by file time.
$builtAgainst = "$Here\bin\VOSAutoTest.built-against.txt"
if (-not (Test-Path $builtAgainst)) { Write-Output "the driver does not record the VikingOS.dll it was built against ($builtAgainst): rebuild the driver first"; exit 2 }
$wantHash = (Get-Content $builtAgainst -TotalCount 1).Trim(); $haveHash = (Get-FileHash $ModDll -Algorithm SHA256).Hash
if ($wantHash -ne $haveHash) { Write-Output "VikingOS.dll ($($haveHash.Substring(0,12))) is not the one the driver was built against ($($wantHash.Substring(0, [Math]::Min(12, $wantHash.Length)))): rebuild the driver first"; exit 2 }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { Write-Output "REFUSING: Steam is not running (the game cannot start SteamAPI without it)"; exit 3 }
$foreign = @(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue)
if ($foreign.Count -gt 0) { Write-Output "REFUSING: a Valheim client or server is already running (pid $($foreign.Id -join ', ')): the owner may be playing, or another job is running"; exit 3 }
$freeMb = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024)
if ($freeMb -lt 6000) { Write-Output "REFUSING: only $freeMb MB of RAM free (the client needs about 3 GB, plus room for the desktop)"; exit 3 }
Write-Output "VikingOS $Version ($ModDll, sha256 $((Get-FileHash $ModDll).Hash.Substring(0,12))), driver $((Get-FileHash $DriverDll).Hash.Substring(0,12)), timeout ${Timeout}s, $freeMb MB free"
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $Run, "$Run\saves" | Out-Null
New-Item -ItemType File -Force $Results | Out-Null
Log "run $Ts"

# ---- private game copy, BepInEx, the mods ---------------------------------------------------------------------------------------------------------
Log "mirroring the client into $ClientGame (first time: a few GB; afterwards only what changed)"
robocopy $SteamClient $ClientGame /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Log "copying the client failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path "$Pack\BepInExPack_Valheim")) { Expand-Archive $BepZip $Pack -Force }
$bp = "$Pack\BepInExPack_Valheim"
Copy-Item "$bp\winhttp.dll", "$bp\doorstop_config.ini" $ClientGame -Force
if (Test-Path "$ClientGame\BepInEx") { Remove-Item "$ClientGame\BepInEx" -Recurse -Force }
New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config", "$ClientGame\BepInEx\plugins\Wubarrk-VikingOS", "$ClientGame\BepInEx\plugins\ValheimModding-JsonDotNET", "$ClientGame\BepInEx\plugins\VOSAutoTest" | Out-Null
Copy-Item "$bp\BepInEx\core" "$ClientGame\BepInEx\" -Recurse -Force
Copy-Item "$bp\BepInEx\config\BepInEx.cfg" "$ClientGame\BepInEx\config\" -Force
if ($Baseline) { Remove-Item "$ClientGame\BepInEx\plugins\Wubarrk-VikingOS" -Recurse -Force; Log "BASELINE: VikingOS and the mods it works with are NOT installed" }
else { Copy-Item $ModDll "$ClientGame\BepInEx\plugins\Wubarrk-VikingOS\" -Force }
# The quest mod for phase QA, under its own folder name (as its own rig installs it). Removed when not asked for, so a run without
# -QuestDll never carries a stale copy.
if (Test-Path "$ClientGame\BepInEx\plugins\QuestMod") { Remove-Item "$ClientGame\BepInEx\plugins\QuestMod" -Recurse -Force }
if (Test-Path "$ClientGame\BepInEx\plugins\VOSApiTest") { Remove-Item "$ClientGame\BepInEx\plugins\VOSApiTest" -Recurse -Force }
if (Test-Path "$ClientGame\BepInEx\patchers\Wubarrk-VikingOS") { Remove-Item "$ClientGame\BepInEx\patchers\Wubarrk-VikingOS" -Recurse -Force }
if (Test-Path "$ClientGame\BepInEx\config\VikingOS\MenuPack") { Remove-Item "$ClientGame\BepInEx\config\VikingOS\MenuPack" -Recurse -Force }
if (-not $Baseline -and (Test-Path $SplashDll)) {
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\patchers\Wubarrk-VikingOS" | Out-Null
    Copy-Item $SplashDll "$ClientGame\BepInEx\patchers\Wubarrk-VikingOS\" -Force
    Log "the boot-splash patcher: $SplashDll, sha256 $((Get-FileHash $SplashDll).Hash)"
}
if ($MenuPack) {
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config\VikingOS\MenuPack" | Out-Null
    Copy-Item "$TestPack\*" "$ClientGame\BepInEx\config\VikingOS\MenuPack\" -Force
    Log "the TEST menu pack is in the run's config (-MenuPack)"
    # the scene's asset bundle: TerroritySmellatory's guards (Unity 6000.0.61f1, loads in Valheim), copied in for the run only, never committed
    $Guards = "$LT\..\TerroritySmellatory\Assets\terroritysmellatory-guards.bundle"
    if (Test-Path $Guards) { Copy-Item $Guards "$ClientGame\BepInEx\config\VikingOS\MenuPack\guards.bundle" -Force; Log "the scene's test bundle: $Guards, sha256 $((Get-FileHash $Guards).Hash)" }
    else { Log "no test bundle ($Guards missing): the bundle check will be NOT ASSESSED" }
}
if ($ExampleScene) {
    # the EXAMPLE pack as it ships (Menu\ExamplePack, its scene approved by the owner 2026-12-13), made active the way its README says:
    # copied to config\VikingOS\MenuPack and its file named vikingos-menu.json
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config\VikingOS\MenuPack" | Out-Null
    Copy-Item "$Mod\Menu\ExamplePack\*" "$ClientGame\BepInEx\config\VikingOS\MenuPack\" -Force
    Move-Item "$ClientGame\BepInEx\config\VikingOS\MenuPack\vikingos-menu.example.json" "$ClientGame\BepInEx\config\VikingOS\MenuPack\vikingos-menu.json" -Force
    Log "the EXAMPLE menu pack, as it ships, is in the run's config (-ExampleScene)"
}
if ($ApiTest) {
    # Installed even with -Baseline (VikingOS absent): then it must do nothing and log once.
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\VOSApiTest" | Out-Null
    Copy-Item $ApiTestDll "$ClientGame\BepInEx\plugins\VOSApiTest\VOSApiTest.dll" -Force
    Log "the API test plugin: $ApiTestDll, sha256 $((Get-FileHash $ApiTestDll).Hash)"
}
if ($QuestDll -and -not $Baseline) {
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\QuestMod" | Out-Null
    Copy-Item $QuestDll "$ClientGame\BepInEx\plugins\QuestMod\QuestMod.dll" -Force
    Log "the quest mod for phase QA: $QuestDll, sha256 $((Get-FileHash $QuestDll).Hash)"
}
Copy-Item $Json "$ClientGame\BepInEx\plugins\ValheimModding-JsonDotNET\" -Force
if ($Baseline) {
    if (-not (Test-Path $BaselineDll)) { Log "missing $BaselineDll (build tools\vos-hitch-baseline first)"; exit 2 }
    Remove-Item "$ClientGame\BepInEx\plugins\VOSAutoTest" -Recurse -Force
    New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\VOSHitchBaseline" | Out-Null
    Copy-Item $BaselineDll "$ClientGame\BepInEx\plugins\VOSHitchBaseline\" -Force
    Log "BASELINE: the driver is VOSHitchBaseline.dll alone (no VikingOS, no VOSAutoTest)"
}
else { Copy-Item $DriverDll "$ClientGame\BepInEx\plugins\VOSAutoTest\" -Force }
# The mods VikingOS works with, when they are on this machine: phase V wears the wings, and the chat bar shows its lock. Read only; only
# these private copies are loaded. A missing one is a SKIP in the results, never a pass.
$Gale = "$env:APPDATA\com.kesomannen.gale\valheim\profiles\Blood Fury - Admin\BepInEx\plugins"
$softMods = if ($Baseline) { @() } else { @("$LT\..\WingsoftheValkyrie\bin\Release\net48\WingsoftheValkyrie.dll", "$Gale\Smoothbrain-Groups\Groups.dll", "$Gale\Smoothbrain-Guilds\Guilds.dll") }
# -Backpacks: Smoothbrain's Backpacks (the owner's note on the nearby-chests button), COPIED from the Gale profile into this run's own client
# copy only (Gale folders are read only: nothing is written there or run from there). Phase NC's NC12-NC13.
if ($Backpacks -and -not $Baseline) { $softMods += "$Gale\Smoothbrain-Backpacks\Backpacks.dll" }
elseif (Test-Path "$ClientGame\BepInEx\plugins\Backpacks") { Remove-Item "$ClientGame\BepInEx\plugins\Backpacks" -Recurse -Force }   # never left loaded by an earlier -Backpacks run
foreach ($soft in $softMods) {
    if (-not (Test-Path $soft)) { Log "not in the pack (missing): $soft"; continue }
    $into = "$ClientGame\BepInEx\plugins\$([IO.Path]::GetFileNameWithoutExtension($soft))"
    New-Item -ItemType Directory -Force $into | Out-Null
    Copy-Item $soft $into -Force
}
# 9L (phase L): a player's override folder that adds a language (one real key, one unknown), and a broken file that must be skipped
$Tr = "$ClientGame\BepInEx\config\VikingOS\Translations"
New-Item -ItemType Directory -Force "$Tr\Swedish", "$Tr\French" | Out-Null
Set-Content "$Tr\Swedish\test.json" '{ "vos_ui_close": "Stang", "vos_not_a_key": "x" }' -Encoding ascii
Set-Content "$Tr\French\broken.json" '{ "vos_ui_close": ' -Encoding ascii
Get-ChildItem "$ClientGame\BepInEx\plugins" -Recurse -Filter *.dll | Get-FileHash | ForEach-Object { "$($_.Hash)  $($_.Path)" } | Set-Content "$Run\dll.sha256"

# ---- safety baseline: the real game data and the registry -----------------------------------------------------------------------------------------
$RealData = @("$env:USERPROFILE\AppData\LocalLow\IronGate") + @(Get-ChildItem "C:\Program Files (x86)\Steam\userdata" -Directory -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName)\892970" } | Where-Object { Test-Path $_ })
function Hash-Real { $rows = foreach ($d in $RealData) { if (Test-Path $d) { Get-ChildItem $d -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$((Get-FileHash $_.FullName -ErrorAction SilentlyContinue).Hash)  $($_.FullName)" } } }; @($rows | Sort-Object) }
$realBefore = Hash-Real
$realBefore | Set-Content "$Run\real-data-before.txt"
$RegKey = "HKCU\Software\IronGate"
$hadReg = $false
cmd /c "reg query `"$RegKey`" >nul 2>&1"
if ($LASTEXITCODE -eq 0) { cmd /c "reg export `"$RegKey`" `"$Run\registry-before.reg`" /y >nul 2>&1"; $hadReg = $true }
Log "safety baseline: $($realBefore.Count) real game-data file(s) hashed in $($RealData.Count) folder(s); registry $RegKey $(if ($hadReg) { 'exported' } else { 'absent' })"

# ---- the run --------------------------------------------------------------------------------------------------------------------------------------
$client = $null; $finished = $false
$envNames = "SteamAppId", "VOS_AUTOTEST_OUT", "VOS_AUTOTEST_TIMEOUT", "VOS_EXPECT_VERSION", "VOS_AUTOTEST_SAVEDIR", "VOS_AUTOTEST_TRANSLATIONS", "VOS_HITCH_BASELINE", "VOS_ONLY", "VOS_QUEST_TESTQUESTS", "VOS_MENU_PACK", "VOS_SPLASH_SHOTS"
try {
    $env:SteamAppId = "892970"
    $env:VOS_AUTOTEST_OUT = $Run
    $env:VOS_AUTOTEST_TIMEOUT = "$Timeout"
    $env:VOS_EXPECT_VERSION = ($Version -replace '-(alpha|beta|rc)\.\d+$', '')
    $env:VOS_AUTOTEST_SAVEDIR = "$Run\saves"
    $env:VOS_AUTOTEST_TRANSLATIONS = "$Mod\Translations"
    if ($Baseline) { $env:VOS_HITCH_BASELINE = "1" }
    if ($MenuPack) { $env:VOS_MENU_PACK = "1"; $env:VOS_SPLASH_SHOTS = "$Run\img" }
    if ($ExampleScene) { $env:VOS_MENU_PACK = "example"; $env:VOS_SPLASH_SHOTS = "$Run\img" }
    if ($QuestTestQuests) { $env:VOS_QUEST_TESTQUESTS = "1"; Log "the quest mod's test quests are switched on for the whole run (-QuestTestQuests)" }
    if ($Only) { $env:VOS_ONLY = $Only; Log "ONLY phases $Only (a short run: the other phases are not run, and the verdict is NOT ASSESSED for them)" }
    $cliArgs = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ClientGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-screen-fullscreen", "0", "-screen-width", "$Width", "-screen-height", "$Height", "-logFile", "`"$Run\Player.log`"")
    $client = Start-Process "$ClientGame\valheim.exe" -ArgumentList $cliArgs -WorkingDirectory $ClientGame -PassThru
    Log "started the client (pid $($client.Id), $Width x $Height); waiting for $Run\done.txt (up to $($Timeout + 180) s)"
    $t0 = Get-Date
    $doneAt = $null
    # THE WATCHDOG (2026-12-13, after run 20261213-090713-baseline held the machine 28 minutes with no driver running): the driver must
    # write its first line to driver.log within $FirstLineSec of the client starting, and a new line at least every $SilenceSec after
    # that. Otherwise the run cannot work: the client is stopped, the verdict is "could not run" (exit 2) and the lane is freed.
    $FirstLineSec = 120; $SilenceSec = 180   # the driver writes a heartbeat line every 60 s
    $script:couldNotRun = $null
    while (-not $client.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt ($Timeout + 180)) {
        if (-not $doneAt -and (Test-Path "$Run\done.txt")) { $doneAt = Get-Date; $finished = $true; Log "results written after $([int]((Get-Date) - $t0).TotalSeconds) s; letting the game log out and quit" }
        if ($doneAt -and ((Get-Date) - $doneAt).TotalSeconds -gt 120) { Log "the game did not quit 120 s after its results: stopping it"; break }
        if (-not $doneAt) {
            $dl = "$Run\driver.log"
            $age = ((Get-Date) - $t0).TotalSeconds
            if (-not (Test-Path $dl)) {
                if ($age -gt $FirstLineSec) { $script:couldNotRun = "the driver wrote nothing within $FirstLineSec s of the client starting (not loaded? see LogOutput.log)"; break }
            } elseif (((Get-Date) - (Get-Item $dl).LastWriteTime).TotalSeconds -gt $SilenceSec) {
                $script:couldNotRun = "the driver has written nothing for $SilenceSec s (last: $((Get-Content $dl -Tail 1)))"; break
            }
        }
        Start-Sleep -Seconds 2
    }
    if ($script:couldNotRun) { Log "WATCHDOG: $($script:couldNotRun): stopping the client" }
    if (-not $finished -and (Test-Path "$Run\done.txt")) { $finished = $true }
    if (-not $client.HasExited) {
        if (-not $doneAt) { Log "no results after $($Timeout + 180) s: stopping the game" }
        $client.CloseMainWindow() | Out-Null
        if (-not $client.WaitForExit(20000)) { $client.Kill(); $client.WaitForExit(10000) | Out-Null }
    }
    Log "the client exited"
}
finally {
    $ErrorActionPreference = "Continue"
    # Never return while the client is alive (the watchdog's stop included): stopped, waited out, and any valheim.exe left from this
    # rig's own client-game folder too (stop-game.ps1). A Valheim outside that folder is never touched: it may be the owner's.
    $leftRunning = Stop-RigGame $client $ClientGame
    Check "R93-no-game-left" "no Valheim process from this rig's own game folder is left running when the run ends ($leftRunning left)" ($leftRunning -eq 0) "$leftRunning still running from $ClientGame after 60 s"
    foreach ($v in $envNames) { Remove-Item "Env:\$v" -ErrorAction SilentlyContinue }
    Copy-Item "$ClientGame\BepInEx\LogOutput.log" "$Run\LogOutput.log" -ErrorAction SilentlyContinue
    Copy-Item "$ClientGame\BepInEx\config\wubarrk.VikingOS.cfg" "$Run\wubarrk.VikingOS.cfg" -ErrorAction SilentlyContinue
    Copy-Item "$ClientGame\BepInEx\config\VikingOS\layout.json" "$Run\layout.json" -ErrorAction SilentlyContinue
    if ($hadReg) {
        cmd /c "reg export `"$RegKey`" `"$Run\registry-after-run.reg`" /y >nul 2>&1"
        $changed = [bool](Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-after-run.reg" -ErrorAction SilentlyContinue))
        cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"
        cmd /c "reg import `"$Run\registry-before.reg`" >nul 2>&1"
        cmd /c "reg export `"$RegKey`" `"$Run\registry-restored.reg`" /y >nul 2>&1"
        $same = -not (Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-restored.reg"))
        Check "R92-registry" "the game's registry settings ($RegKey) are exactly as before ($(if ($changed) { 'the run wrote to them; put back from the export' } else { 'untouched' }))" $same "the restored export differs; see $Run\registry-*.reg"
    } else {
        $exists = $false; cmd /c "reg query `"$RegKey`" >nul 2>&1"; if ($LASTEXITCODE -eq 0) { $exists = $true; cmd /c "reg export `"$RegKey`" `"$Run\registry-created.reg`" /y >nul 2>&1"; cmd /c "reg delete `"$RegKey`" /f >nul 2>&1" }
        Check "R92-registry" "the game's registry settings ($RegKey) did not exist before and do not now$(if ($exists) { ' (the run created them; removed)' })" $true
    }
    $realAfter = Hash-Real
    $realAfter | Set-Content "$Run\real-data-after.txt"
    $diff = @(Compare-Object $realBefore $realAfter | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
    Check "R90-real-data" "the real game data ($($realBefore.Count) file(s) under AppData\LocalLow\IronGate and Steam Cloud's 892970) is byte-identical before and after" ($diff.Count -eq 0) ("SAFETY VIOLATION: " + (($diff | Select-Object -First 5) -join " | "))
}

# ---- report ---------------------------------------------------------------------------------------------------------------------------------------
$errs = @(Select-String -Path "$Run\LogOutput.log" -Pattern "\[(Error|Fatal)|Exception" -ErrorAction SilentlyContinue | Where-Object { $_.Line -notmatch "RESULT" } | ForEach-Object { $_.Line })
if (-not $Keep) { Remove-Item "$Run\saves" -Recurse -Force -ErrorAction SilentlyContinue }

# The boot splash (it runs before any plugin, so the rig reads the log and the splash's own pictures)
if (-not $Baseline -and (Test-Path $SplashDll)) {
    $lo = Get-Content "$Run\LogOutput.log" -Raw -ErrorAction SilentlyContinue
    Check "R-splash-patched" "the boot-splash patcher adds its call to SceneLoader.Awake" ($lo -match 'SceneLoader\.Awake calls VikingOS\.Splash') "see [VikingOS.Splash] lines"
    Check "R-splash-released" "the splash cards release Valheim's own start-up (SceneLoader released, the menu reached)" ($lo -match 'SceneLoader released at') "see [VikingOS.Splash] lines"
    if ($MenuPack) {
        Check "R-splash-cards" "VikingOS's studio card, then the pack's card, each photographed at full strength" ((Test-Path "$Run\img\splash-card-1.png") -and (Test-Path "$Run\img\splash-card-2.png")) "splash-card-1.png / -2.png in img"
        # placed is what the patcher logs once the picture stands behind the progress bar; the picture of it is taken 0.5 s after the bar
        # shows, and a menu that loads sooner leaves no picture (run 20261213-222936): the check rests on the placement, the picture is extra
        $loadingShot = Test-Path "$Run\img\splash-loading.png"
        Check "R-splash-loading" "the pack's loading picture behind Valheim's progress bar" ($lo -match "the pack's loading picture \(\d+x\d+\) is behind the progress bar") $(if ($loadingShot) { "placed; splash-loading.png in img" } else { "placed (the log); no picture: the progress bar was up less than 0.5 s" })
        Check "R-pack-refused" "the pack's request to hide Start Game is refused with a log line" ($lo -match 'hideButtons "start" is not one VikingOS hides') ""
    }
}

# -ApiTest with -Baseline: VikingOS is absent, so the test plugin must have done nothing and said so, once.
if ($ApiTest -and $Baseline) {
    $absent = @(Select-String -Path "$Run\LogOutput.log" -SimpleMatch "VikingOS is not installed: nothing to register." -ErrorAction SilentlyContinue).Count
    Check "R-apitest-absent" "with VikingOS absent the API test plugin does nothing and logs it once ($absent line(s))" ($absent -eq 1) "$absent line(s)"
}

# Every phase the driver meant to run printed result lines of its own. The list is the DRIVER's (phases-expected.txt, written from its one
# phase table, AutoTest.SinglePlayerPhases), never a second list kept here, so a phase added to the driver is expected here at once.
# A phase with none FAILS: "skipped without a word" cannot pass (the lead's lesson from ALICE's run, 2026-12-13).
$PhaseCounts = @()
if (-not $Baseline) {
    if (Test-Path "$Run\phases-expected.txt") {
        $driverRows = if (Test-Path "$Run\results.tsv") { @(Get-Content "$Run\results.tsv" -Encoding utf8 | Select-Object -Skip 1) } else { @() }
        foreach ($id in @(Get-Content "$Run\phases-expected.txt" -Encoding utf8 | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
            $n = @($driverRows | Where-Object { $c = $_ -split "`t"; $c.Count -ge 3 -and $c[1] -eq $id -and $c[2] -notlike "log during phase*" -and $c[2] -ne "the phase printed no result lines of its own" }).Count
            $PhaseCounts += "$id $n"
            Check "R-phase-$id" "phase $id printed result lines of its own ($n)" ($n -gt 0) "0 lines: the phase did not run, or ran and said nothing"
        }
        Log "phases run, with their own result lines: $($PhaseCounts -join ', ')"
    } else {
        Check "R-phases" "the driver wrote the list of phases it meant to run (phases-expected.txt)" $false "missing: which phases were meant to run is unknown"
    }
}
$rows = @()
if (Test-Path "$Run\results.tsv") { $rows += @(Get-Content "$Run\results.tsv" -Encoding utf8 | Select-Object -Skip 1) }
$rows += @(Get-Content $Results -Encoding utf8)
$p = @($rows | Where-Object { $_ -match "^PASS`t" }).Count
$f = @($rows | Where-Object { $_ -match "^FAIL`t" }).Count
$s = @($rows | Where-Object { $_ -match "^SKIP`t" }).Count
$why = ""
if ($script:couldNotRun) {
    Write-Output ""; Write-Output "==== VERDICT: COULD NOT RUN  (watchdog: $($script:couldNotRun))"; Write-Output "all output: $Run"
    Add-Content "$Run\results.txt" "VERDICT: COULD NOT RUN ($($script:couldNotRun))" -Encoding utf8
    exit 2
}
if (-not $finished) { $why = "no done.txt: the run never finished" }
elseif ((Get-Content "$Run\done.txt" -Raw) -match "overall timeout|safety refusal") { $why = (Get-Content "$Run\done.txt" -Raw).Trim() }
elseif ($p + $f -eq 0) { $why = "0 checks reported a result" }
elseif ($s -gt 0) { $why = "$s check(s) were skipped" }
elseif ($Only) { $why = "a short run of phases $Only only" }
Write-Output ""
Write-Output "==== results ($Run\results.txt)"
if (Test-Path "$Run\results.txt") { Get-Content "$Run\results.txt" -Encoding utf8 }
Get-Content $Results -Encoding utf8 | ForEach-Object { $_ -replace "`t", "  " }
Write-Output ""
Write-Output "==== $($errs.Count) error line(s) in LogOutput.log"
$errs | Select-Object -First 30
$verdict = if ($f -gt 0) { "FAIL" } elseif ($why) { "NOT ASSESSED" } else { "PASS" }
Write-Output ""
Write-Output "==== VERDICT: $verdict  ($p pass, $f fail, $s skipped of $($p + $f + $s) checks; $($errs.Count) error lines)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "all output: $Run"
Add-Content "$Run\results.txt" "VERDICT: $verdict" -Encoding utf8
exit $(if ($f -gt 0) { 1 } elseif ($why) { 4 } else { 0 })
