# gate-run.ps1 [-WithScreen] [-Baseline] [-Dry] [-QuestDll <path>] : VikingOS's test chain, in the order of Order of Ops v1 (libs-Tools\ORDER-OF-OPS-v1.md).
# Written 2026-12-13 for 0.13.0 from StackIT's tools\gate-run.ps1 (its Step function, hash line and verdict rule).
#
# ONE GATE JOB PER STEP (the rule; section 3 of the standard): the chain is started plainly, each step is its own heavy.ps1 call with
# its own cap, the chain stops at the first step that does not pass, and the verdict is the worst step: FAIL over NOT ASSESSED over PASS.
# A step the chain did not run is NOT ASSESSED, by name, never a pass.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gate-run.ps1                 steps 1 to 7: nobody needed
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gate-run.ps1 -WithScreen     adds steps 8 and 9 (the client autotest and the
#                                                                                           two-player test): they TAKE THE SCREEN, only on the owner's go
#   -Baseline   with -WithScreen: after step 9, the client again WITHOUT VikingOS (run-autotest.ps1 -Baseline), for the inventory hitch's
#               baseline (phase I; reported as a measurement, its own verdict line)
#   -Dry        prints the plan and runs nothing
#   -QuestDll   the quest mod's PACKED QuestMod.dll (from its own chain): step 7 checks its API against the frozen contract
#
# Steps (Order of Ops v1, section 2):
#   1 build, Release (4G, -warnaserror)   2 reference check, client then server (4G)   3 offline: the translation checker, the SlotMap test (4G)
#   4 stage the DLL and PDB (a copy)       5 build the driver (4G)                      6 server smoke (6G)
#   7 joint test: the quest mod's API shape (-QuestDll; see below)
#   8 client autotest (6G, screen)         9 two-player test (12G, screen)              10 pictures on a review page: a person (not run here)
#   11 design check (not scripted yet: the design-check skill, by hand)                12 forge + zip + the DLL hash check (not scripted here)
# After step 4 any rebuild starts the chain again from step 1.
param([switch]$WithScreen, [switch]$Baseline, [switch]$Dry, [string]$QuestDll)
$ErrorActionPreference = "Stop"
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path (@("$Mod\..\libs-Tools", "$Mod\..\..\..\..\libs-Tools") | Where-Object { Test-Path "$_\ServerSync.cs" } | Select-Object -First 1)).Path   # beside the repo; from a git worktree, four folders further up
$Gate = "$env:USERPROFILE\valheim-testbed\heavy.ps1"
$Dll = "$Mod\bin\Release\net48\VikingOS.dll"
$Pdb = "$Mod\bin\Release\net48\VikingOS.pdb"
$Ev = "$Mod\evidence\chain-" + (Get-Date -Format yyyyMMdd-HHmmss)
$SteamCl = "C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\Managed"
$SteamSv = "C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server\valheim_server_Data\Managed"
$PS = "powershell"; $PSArgs = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File")
$Version = (Select-String "$Mod\Plugin.cs" -Pattern 'PluginVersion = "([^"]+)"').Matches[0].Groups[1].Value

$script:ran = @(); $script:worst = "PASS"; $script:notRun = @()
function Rank($v) { switch ($v) { "FAIL" { 3 } "NOT ASSESSED" { 2 } default { 1 } } }
function Note($n, $what, $verdict, $detail) {
    $script:ran += "step $n $what : $verdict $detail"
    Write-Output ("[chain] step {0,-2} {1,-46} {2}  {3}" -f $n, $what, $verdict, $detail)
    if ((Rank $verdict) -gt (Rank $script:worst)) { $script:worst = $verdict }
}
function Finish($why) {
    # a step the chain never reached is NOT ASSESSED, so a clean run of fewer steps is not a PASS (Order of Ops v1, section 4, rule 4)
    if ($script:worst -eq "PASS" -and $script:notRun.Count -gt 0) { $script:worst = "NOT ASSESSED" }
    $total = 12
    $hash = if (Test-Path $Dll) { (Get-FileHash $Dll).Hash } else { "no DLL" }
    $line = "==== CHAIN: $($script:worst) at $why ($($script:ran.Count) step line(s) of $total steps; $($script:notRun.Count) NOT ASSESSED: $($script:notRun -join '; ')); VikingOS $Version DLL sha256 $hash"
    Write-Output $line
    New-Item -ItemType Directory -Force $Ev | Out-Null
    ($script:ran + $line) | Set-Content "$Ev\chain.txt" -Encoding utf8
    Write-Output "evidence: $Ev\chain.txt"
    exit $(switch ($script:worst) { "PASS" { 0 } "FAIL" { 1 } default { 4 } })
}
# Run one step through the memory gate. $ok = the exit codes that are a PASS; 4 (the rigs' NOT ASSESSED) stops the chain too.
function Step($n, $what, $cap, $label, [string[]]$cmd, [int[]]$ok = @(0)) {
    if ($Dry) { Write-Output "[plan] step $n $what : heavy.ps1 $cap $label $($cmd -join ' ')"; return }
    # Windows PowerShell 5.1: with "Stop" in force, ANY line a native program writes to stderr becomes a terminating error at this
    # redirect, the chain dies mid-step and the gate's job object kills the running job with no END line in heavy.log (found on
    # ALICE's fold, 2026-12-13). So "Continue" around the native call, and pass or fail from $LASTEXITCODE only.
    $eap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try { $out = & $PS @PSArgs $Gate $cap $label @cmd 2>&1 | Where-Object { $_ -notmatch 'heavy\.ps1: waiting' } | ForEach-Object { "$_" } }
    finally { $ErrorActionPreference = $eap }
    $code = $LASTEXITCODE
    New-Item -ItemType Directory -Force $Ev | Out-Null
    $out | Set-Content "$Ev\step-$n-$label.txt" -Encoding utf8
    $tail = ($out | Where-Object { "$_".Trim() } | Select-Object -Last 3 | ForEach-Object { "$_".Trim() }) -join " | "
    $verdict = if ($ok -contains $code) { "PASS" } elseif ($code -eq 4) { "NOT ASSESSED" } else { "FAIL" }
    Note $n $what $verdict "(exit $code) $tail"
    if ($verdict -ne "PASS") { Finish "step $n $what" }
}

Set-Location $Mod
Write-Output "[chain] VikingOS ${Version}: screen steps $(if ($WithScreen) { 'ON' } else { 'off' })"

# 1a. Line endings (2026-12-13): a tracked text file whose working copy has other line endings than a checkout writes builds another
#     DLL than the commit (the DLL embeds text files and carries the PDB id, which hashes the sources). Every tracked text file must
#     read w/crlf (.gitattributes "* text=auto eol=crlf"); a file marked -text (the quest-API contract copy) is exempt. No gate job: git only.
if ($Dry) { Write-Output "[plan] step 1a every tracked text file has the checkout's line endings (git ls-files --eol)" }
else {
    $drift = @(git -C $Mod ls-files --eol | Where-Object { $_ -notmatch 'attr/-text' -and $_ -match 'w/(lf|mixed)' } | ForEach-Object { ($_ -split "`t")[-1] })
    Note "1a" "line endings match the checkout" $(if ($drift.Count -eq 0) { "PASS" } else { "FAIL" }) $(if ($drift.Count -eq 0) { "every tracked text file reads w/crlf" } else { "$($drift.Count) file(s) differ: " + ($drift -join ", ") + " (git rm --cached and checkout again, or rewrite with CRLF)" })
    if ($drift.Count -gt 0) { Finish "step 1a line endings" }
}
Step 1 "build, Release" "4G" "vikingos-build" @("dotnet", "build", "BarrkUI.csproj", "-c", "Release", "-nologo", "-v", "q", "-warnaserror")
Step 1 "build the boot-splash patcher, Release" "4G" "vikingos-splash-build" @("dotnet", "build", "Splash\VikingOS.Splash.csproj", "-c", "Release", "-nologo", "-v", "q")
Step 2 "reference check, client" "4G" "vikingos-refcheck" @("dotnet", "run", "--project", "$LT\refcheck", "-c", "Release", "--", $Dll, "--refs", $SteamCl, "--refs", $LT)
Step 2 "reference check, the patcher against the client" "4G" "vikingos-refcheck" @("dotnet", "run", "--project", "$LT\refcheck", "-c", "Release", "--", "$Mod\Splash\bin\VikingOS.Splash.dll", "--refs", $SteamCl, "--refs", $LT)
Step 2 "reference check, dedicated server" "4G" "vikingos-refcheck" @("dotnet", "run", "--project", "$LT\refcheck", "-c", "Release", "--", $Dll, "--refs", $SteamSv, "--refs", $LT)
Step 3 "offline: the translation checker" "4G" "vikingos-translations" @("python", "-I", "tools\check_translations.py")
Step 3 "offline: every patch class is applied" "4G" "vikingos-patch-list" @("python", "-I", "tools\check_patch_list.py")
Step 3 "offline: the SlotMap test" "4G" "vikingos-slotmap-test" @("dotnet", "run", "--project", "tools\slotmap-test\SlotMapTest.csproj", "-c", "Release")
Step 3 "offline: the menu pack's rules" "4G" "vikingos-menupack-test" @("dotnet", "run", "--project", "tools\menupack-test\MenuPackTest.csproj", "-c", "Release")
# 0.13.1, the Start button: its reader of FastLink's servers file and the start-screen guard. Held against a FastLink.dll (for the example
# servers FastLink writes) and the server packs' files when this machine has them; without them that part is NOT ASSESSED by name.
$FastLink = "$env:APPDATA\com.kesomannen.gale\valheim\profiles\New Dawn - EndUser\BepInEx\plugins\Azumatt-FastLink\FastLink.dll"
$ServerFiles = @("$LT\..\NewDawn-Modpack\fastlink-servers.yml", "$LT\..\BloodFury-Modpack\fastlink-servers.yml") | Where-Object { Test-Path $_ }
$FastLinkArgs = @(@($FastLink) + $ServerFiles | Where-Object { Test-Path $_ })
$FastLinkFull = (Test-Path $FastLink) -and ($ServerFiles.Count -gt 0)
Step 3 "offline: the Start button's reader and guard" "4G" "vikingos-fastlink-test" (@("dotnet", "run", "--project", "tools\fastlink-test\FastLinkTest.csproj", "-c", "Release", "--") + $FastLinkArgs) $(if ($FastLinkFull) { @(0) } else { @(0, 4) })
if (-not $FastLinkFull) { $script:notRun += "step 3 the Start button's reader against FastLink.dll and the server packs' files (not on this machine)" }

# 4. stage: a copy, then the copy's hash must be the build's
if ($Dry) { Write-Output "[plan] step 4 stage the DLL and PDB into HexiumDist\plugins and compare hashes (no gate job: a copy)" }
else {
    New-Item -ItemType Directory -Force "$Mod\HexiumDist\plugins" | Out-Null
    Copy-Item $Dll, $Pdb "$Mod\HexiumDist\plugins\" -Force
    $a = (Get-FileHash $Dll).Hash; $b = (Get-FileHash "$Mod\HexiumDist\plugins\VikingOS.dll").Hash
    Note 4 "stage the DLL and PDB" $(if ($a -eq $b) { "PASS" } else { "FAIL" }) "DLL sha256 $a (staged $($b.Substring(0,12)))"
    if ($a -ne $b) { Finish "step 4 stage" }
    # the boot-splash patcher ships in the package's patchers\ (installed to BepInEx\patchers\Wubarrk-VikingOS), and the example menu
    # pack in plugins\MenuPack-Example (inactive: its file is vikingos-menu.example.json)
    $Splash = "$Mod\Splash\bin\VikingOS.Splash.dll"
    New-Item -ItemType Directory -Force "$Mod\HexiumDist\patchers", "$Mod\HexiumDist\plugins\MenuPack-Example" | Out-Null
    Copy-Item $Splash, ($Splash -replace '\.dll$', '.pdb') "$Mod\HexiumDist\patchers\" -Force   # with its PDB (the fold packs and checks both)
    Copy-Item "$Mod\Menu\ExamplePack\*" "$Mod\HexiumDist\plugins\MenuPack-Example\" -Force
    $c = (Get-FileHash $Splash).Hash; $d = (Get-FileHash "$Mod\HexiumDist\patchers\VikingOS.Splash.dll").Hash
    Note 4 "stage the patcher and the example pack" $(if ($c -eq $d) { "PASS" } else { "FAIL" }) "VikingOS.Splash.dll sha256 $c"
    if ($c -ne $d) { Finish "step 4 stage the patcher" }
}

Step 5 "build the driver" "4G" "vikingos-driver-build" @("dotnet", "build", "tools\vos-autotest\VOSAutoTest.csproj", "-c", "Release", "-nologo", "-v", "q")
Step 6 "server smoke" "6G" "vikingos-server" (@($PS) + $PSArgs + @("tools\server-smoke.ps1"))
# 7. Joint tests. (a) The quest mod's API (0.13.0, Quests\QuestApiReader.cs): the given QuestMod.dll, the PACKED one the quest mod's
#    own chain passed, against the frozen contract copied into tools\questapi-shape. With no -QuestDll it is NOT ASSESSED by name and the
#    chain goes on. The in-game rows (the rune toggling the real journal, the widget hosted and saved in a preset) need that DLL in the
#    client test and stay NOT ASSESSED until then. (b) The Guilds/Groups chat colours are client-side only: step 8 checks them.
if ($QuestDll) {
    Step 7 "joint: the quest mod's API shape" "4G" "vikingos-questapi-shape" @("dotnet", "run", "--project", "tools\questapi-shape\QuestApiShape.csproj", "-c", "Release", "--", (Resolve-Path $QuestDll).Path)
} else {
    $script:notRun += "step 7 the quest mod's API shape (no packed QuestMod.dll given: -QuestDll)"
    Write-Output "[chain] step 7  joint: the quest mod's API shape              NOT ASSESSED  no packed QuestMod.dll given (-QuestDll)"
}
if (-not ($QuestDll -and $WithScreen)) { $script:notRun += "step 7 the quest mod in game: journal rune and pinned widget (needs the packed QuestMod.dll in the client test: -QuestDll with -WithScreen)" }

# A client step's exit 4 (NOT ASSESSED) is a PASS only when every SKIP line it printed is one another step of this chain covers: step 8's
# HK12-13 (the separate test plugin: 8d), NC12-13 (Backpacks: 8d) and MM7-8 (a menu pack: 8c); an -Only run's 4 (the phases it did not
# run) with no SKIP line at all. Any other SKIP keeps the chain NOT ASSESSED (2026-12-13: 8c's -Only run used to stop the chain every time).
function SkipsCovered($n, $label, [string]$covered) {
    $file = "$Ev\step-$n-$label.txt"
    if (-not (Test-Path $file)) { return }
    $left = @(Get-Content $file | Where-Object { $_ -match '^SKIP\s' -and ($covered -eq '' -or $_ -notmatch $covered) })
    if ($left.Count -gt 0) {
        Note $n "SKIP lines no other step covers" "NOT ASSESSED" (($left | Select-Object -First 4) -join ' | ')
        Finish "step $n"
    }
}

if ($WithScreen) {
    # 8: the whole client test, with the quest mod's packed DLL when given (phase QA); the separate test plugin and Backpacks are left to
    # 8d, because both change the rune row and the gear panel in every other phase's pictures
    $full = @("tools\vos-autotest\run-autotest.ps1")
    if ($QuestDll) { $full += @("-QuestDll", (Resolve-Path $QuestDll).Path) }
    Step 8 "client autotest (takes the screen)" "6G" "vikingos-client" (@($PS) + $PSArgs + $full) @(0, 4)
    SkipsCovered 8 "vikingos-client" '\s(HK12|NC12|MM7)'
    Step 9 "two-player test (takes the screen)" "12G" "vikingos-mp" (@($PS) + $PSArgs + @("tools\vos-autotest\run-mp.ps1"))
    Step "8c" "client with the TEST menu pack: phase MM and the boot splash (takes the screen)" "6G" "vikingos-client-menupack" (@($PS) + $PSArgs + @("tools\vos-autotest\run-autotest.ps1", "-MenuPack", "-Only", "MM")) @(0, 4)
    SkipsCovered "8c" "vikingos-client-menupack" ''
    Step "8d" "client with the separate test plugin and Backpacks: phases HK and NC (takes the screen)" "6G" "vikingos-client-apitest" (@($PS) + $PSArgs + @("tools\vos-autotest\run-autotest.ps1", "-ApiTest", "-Backpacks", "-Only", "HK,NC")) @(0, 4)
    SkipsCovered "8d" "vikingos-client-apitest" ''
    # the menu pack's offline rules, saved for the design check (D8.7, D9.6 cite its PASS lines)
    Step "3m" "offline: the menu pack's rules, results for the design check" "4G" "vikingos-menupack-test" @("dotnet", "run", "--project", "tools\menupack-test\MenuPackTest.csproj", "-c", "Release")
    if ($Baseline) { Step "8b" "client WITHOUT VikingOS: the hitch baseline (takes the screen)" "6G" "vikingos-baseline" (@($PS) + $PSArgs + @("tools\vos-autotest\run-autotest.ps1", "-Baseline")) }
} else {
    $script:notRun += "step 8 client autotest (needs -WithScreen and the owner's go)"
    $script:notRun += "step 9 two-player test (needs -WithScreen and the owner's go)"
}
$script:notRun += "step 10 pictures approved on a review page (a person)"
$script:notRun += "step 11 design check (the design-check skill, run by hand against this chain's evidence)"
$script:notRun += "step 12 forge, zip and the hash check (fold-packages.py, after the owner's Approve)"

if ($Dry) { exit 0 }
Finish "the end"
