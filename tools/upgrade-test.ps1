# upgrade-test.ps1 -OldZip <zip> -NewZip <zip> [-ExpectStale] [-Wait SEC] [-Dry] : an UPDATE of VikingOS as a mod manager does it, on a
# private dedicated server (no screen). Written 2026-12-13 for 0.13.0 after Fatty's upgrade test found the stale plugin cache.
#
# ALWAYS through the machine's gate:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G vikingos-upgrade <this file> -OldZip ... -NewZip ...
#
# THE FAULT IT GUARDS (BepInEx 5.4.2360 as packed in libs-Tools\denikson-BepInExPack_Valheim-5.4.2360.zip, decompiled with ilspycmd):
#   Chainloader.cs:302     plugins are found through TypeLoader.FindPluginTypes(Paths.PluginPath, ..., "chainloader"): WITH a cache.
#   TypeLoader.cs:116      a cached entry is used when File.GetLastWriteTimeUtc(path).Ticks == its Timestamp: the path and the write time,
#                          nothing about the bytes. So a NEW DLL extracted with the OLD one's write time (every zip entry stamped 1980-01-01)
#                          runs new code under the old cached BepInPlugin version, BepInProcess filters and BepInDependency list.
#   AssemblyPatcher.cs:76  patchers are found through TypeLoader.FindPluginTypes(directory, ToPatcherPlugin) with NO cache name, and
#                          TypeLoader.cs:107 only reads a cache when one is named: a PATCHER DLL is read afresh on every start and
#                          cannot meet this fault.
# The owner's ruling (2026-12-13, through the lead): zip entries carry the build time, so an update always lands a new write time.
#
# WHAT IT DOES: installs -OldZip's plugin files into a fresh profile, extracted the way a mod manager extracts them (each file keeps
# its zip entry's time: .NET ZipFile.ExtractToFile sets it), starts the server once and stops it; then removes them, extracts -NewZip's
# files into the same place, KEEPING BepInEx\cache, and starts again. It reads BepInEx's own "Loading [VikingOS x]" line and the cache file
# itself (BepInEx\cache\chainloader_typeloader.dat, in the layout of TypeLoader.LoadAssemblyCache and PluginInfo.Load) and compares
# the cached version and dependency list with the NEW DLL's own attributes, read with Mono.Cecil from the pack.
#   -ExpectStale   the control: the zips are both stamped alike on purpose, and the test PASSES when the stale load is reproduced
#                  (it shows the check can see the fault).
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([Parameter(Mandatory = $true)][string]$OldZip, [Parameter(Mandatory = $true)][string]$NewZip, [switch]$ExpectStale, [int]$Wait = 300, [switch]$Dry)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\stop-game.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path (@("$Mod\..\libs-Tools", "$Mod\..\..\..\..\libs-Tools") | Where-Object { Test-Path "$_\ServerSync.cs" } | Select-Object -First 1)).Path   # beside the repo; from a git worktree, four folders further up
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-vikingos"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Json = "$LT\Newtonsoft.Json.dll"
$Out = "$Base\upgrade-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + $(if ($ExpectStale) { '-control' })

foreach ($f in @($OldZip, $NewZip, $Json, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "upgrade: missing $f"; exit 2 } }
if (@(Get-Process valheim_server, valheim -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'upgrade: a Valheim client or server is already running: not starting'; exit 3 }
$OldZip = (Resolve-Path $OldZip).Path; $NewZip = (Resolve-Path $NewZip).Path
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2592, 2594, 2596, 2598) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'upgrade: ports 2592-2599 are all in use'; exit 3 }

function Zip-Info($zip) {
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $m = $z.GetEntry('manifest.json'); $r = New-Object IO.StreamReader($m.Open()); $man = $r.ReadToEnd() | ConvertFrom-Json; $r.Close()
        $dll = $z.GetEntry('plugins/VikingOS.dll')
        [pscustomobject]@{ Version = $man.version_number; DllTime = $dll.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss'); Sha = (Get-FileHash $zip).Hash.ToLower() }
    } finally { $z.Dispose() }
}
$oi = Zip-Info $OldZip; $ni = Zip-Info $NewZip
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); port $Port; control $([bool]$ExpectStale)" | Write-Output
"old zip $OldZip  version $($oi.Version)  VikingOS.dll entry time $($oi.DllTime)  sha256 $($oi.Sha)" | Write-Output
"new zip $NewZip  version $($ni.Version)  VikingOS.dll entry time $($ni.DllTime)  sha256 $($ni.Sha)" | Write-Output
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $Out, "$Out\saves" | Out-Null
robocopy $Steam $Game /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Output "upgrade: copying the server failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force
$Prof = "$Out\profile"
$Plug = "$Prof\BepInEx\plugins\Wubarrk-VikingOS"
foreach ($d in 'BepInEx\plugins\ValheimModding-JsonDotNET', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Json "$Prof\BepInEx\plugins\ValheimModding-JsonDotNET\"

# A mod manager's install: the package's plugins\ folder into BepInEx\plugins\<Team-Name>\, each file with its zip entry's time.
function Install-Zip($zip) {
    if (Test-Path $Plug) { Remove-Item $Plug -Recurse -Force }
    New-Item -ItemType Directory -Force $Plug | Out-Null
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($e in $z.Entries) {
            if ($e.FullName -like 'plugins/*' -and $e.Name) { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, (Join-Path $Plug $e.Name), $true) }
        }
    } finally { $z.Dispose() }
    return (Get-Item "$Plug\VikingOS.dll").LastWriteTimeUtc
}

$script:runs = 0
function Start-Once($label) {
    $script:runs++
    $log = "$Prof\BepInEx\LogOutput.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $env:SteamAppId = '892970'
    $p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
      '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
      '-nographics', '-batchmode', '-name', 'VOSUpgrade', '-port', "$Port", '-world', 'VOSUpgrade', '-password', 'vosupgrade1234',
      '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console-$label.log`"")
    $up = $false; $t0 = Get-Date; $left = -1
    try {
        while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
            Start-Sleep -Seconds 3
            if (Select-String -Path $log -Pattern 'Chainloader startup complete' -Quiet -ErrorAction SilentlyContinue) { $up = $true; Start-Sleep -Seconds 5; break }
        }
    }
    finally {
        $left = Stop-RigGame $p $Game
        Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
    }
    Copy-Item $log "$Out\LogOutput-$label.log" -ErrorAction SilentlyContinue
    $lines = if (Test-Path "$Out\LogOutput-$label.log") { Get-Content "$Out\LogOutput-$label.log" -Encoding utf8 } else { @() }
    [pscustomobject]@{ Up = $up; Left = $left; Lines = $lines
        Loading = (@($lines | Where-Object { $_ -match 'Loading \[VikingOS [^\]]+\]' }) | Select-Object -First 1)
        Loaded = (@($lines | Where-Object { $_ -match 'VikingOS v\S+ loaded successfully' }) | Select-Object -First 1)
        Errors = @($lines | Where-Object { $_ -match '\[(Error|Fatal)|Exception' -and $_ -match 'VikingOS|BarrkUI|Hall of Arms' }) }
}

# The cache, read the way BepInEx reads it (TypeLoader.LoadAssemblyCache, PluginInfo.Load, BepInDependency.Load).
function Read-Cache {
    $path = "$Prof\BepInEx\cache\chainloader_typeloader.dat"
    if (-not (Test-Path $path)) { return $null }
    $br = New-Object IO.BinaryReader([IO.File]::OpenRead($path))
    try {
        $found = $null
        $n = $br.ReadInt32()
        for ($i = 0; $i -lt $n; $i++) {
            $key = $br.ReadString(); $ticks = $br.ReadInt64(); $count = $br.ReadInt32()
            for ($j = 0; $j -lt $count; $j++) {
                $type = $br.ReadString(); $guid = $br.ReadString(); $name = $br.ReadString(); $ver = $br.ReadString()
                $procs = @(); $np = $br.ReadInt32(); for ($k = 0; $k -lt $np; $k++) { $procs += $br.ReadString() }
                $deps = @(); $nd = $br.ReadInt32(); for ($k = 0; $k -lt $nd; $k++) { $g = $br.ReadString(); $fl = $br.ReadInt32(); $mv = $br.ReadString(); $deps += "$g/$fl/$mv" }
                $ni2 = $br.ReadInt32(); for ($k = 0; $k -lt $ni2; $k++) { [void]$br.ReadString() }
                [void]$br.ReadString()
                if ($key -like '*\Wubarrk-VikingOS\VikingOS.dll') { $found = [pscustomobject]@{ Ticks = $ticks; Version = $ver; Deps = (@($deps | Sort-Object) -join ', '); Procs = ($procs -join ', ') } }
            }
        }
        return $found
    } finally { $br.Close() }
}

# The NEW DLL's own attributes (Mono.Cecil from the pack): the truth the cache must hold after the update.
function Read-Attributes($dll) {
    Add-Type -Path "$Pack\BepInEx\core\Mono.Cecil.dll" -ErrorAction SilentlyContinue
    # BepInDependency's flags are an enum in BepInEx.dll: without its folder to resolve from, Cecil cannot decode them, and
    # PowerShell turns that into a null (the first VikingOS run stopped here, before the second start, 2026-12-14).
    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    $resolver.AddSearchDirectory("$Pack\BepInEx\core")
    $rp = New-Object Mono.Cecil.ReaderParameters
    $rp.AssemblyResolver = $resolver
    $asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll, $rp)
    try {
        $ver = $null; $deps = @(); $procs = @()
        foreach ($t in $asm.MainModule.Types) {
            foreach ($a in $t.CustomAttributes) {
                switch ($a.AttributeType.FullName) {
                    'BepInEx.BepInPlugin' { $ver = [string]$a.ConstructorArguments[2].Value }
                    'BepInEx.BepInDependency' {
                        $g = [string]$a.ConstructorArguments[0].Value
                        if ($a.ConstructorArguments.Count -ge 2 -and $a.ConstructorArguments[1].Type.FullName -eq 'System.String') { $deps += "$g/1/$([Version][string]$a.ConstructorArguments[1].Value)" }
                        else { $fl = if ($a.ConstructorArguments.Count -ge 2) { [int]$a.ConstructorArguments[1].Value } else { 1 }; $deps += "$g/$fl/0.0" }
                    }
                    'BepInEx.BepInProcess' { $procs += [string]$a.ConstructorArguments[0].Value }
                }
            }
        }
        [pscustomobject]@{ Version = $ver; Deps = (@($deps | Sort-Object) -join ', '); Procs = ($procs -join ', ') }
    } finally { $asm.Dispose() }
}

# The game's registry settings, exported before and put back after (as server-smoke.ps1 does).
$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
try {
    $t1 = Install-Zip $OldZip
    $first = Start-Once 'old'
    $c1 = Read-Cache
    $t2 = Install-Zip $NewZip
    $want = Read-Attributes "$Plug\VikingOS.dll"
    $second = Start-Once 'new'
    $c2 = Read-Cache
}
finally {
    $ErrorActionPreference = 'Continue'
    $null = Stop-RigGame $null $Game
    cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
    $regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
    if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
    cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
    $regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))
}

"first start:  $($first.Loading)  |  $($first.Loaded)" | Write-Output
"second start: $($second.Loading)  |  $($second.Loaded)" | Write-Output
"VikingOS.dll write time: old $($t1.ToString('o')), new $($t2.ToString('o'))" | Write-Output
"cache after the first start:  $(if ($c1) { "version $($c1.Version); dependencies $($c1.Deps); ticks $($c1.Ticks)" } else { 'no VikingOS entry' })" | Write-Output
"cache after the second start: $(if ($c2) { "version $($c2.Version); dependencies $($c2.Deps); ticks $($c2.Ticks)" } else { 'no VikingOS entry' })" | Write-Output
"the new DLL's own attributes: version $($want.Version); dependencies $($want.Deps); processes '$($want.Procs)'" | Write-Output

$sameTime = $t1.Ticks -eq $t2.Ticks
$freshLoad = [bool]($second.Loading -match "Loading \[VikingOS $([regex]::Escape($want.Version))\]")
$freshCache = $c2 -and $c2.Version -eq $want.Version -and $c2.Deps -eq $want.Deps -and $c2.Procs -eq $want.Procs
$why = ''
if (-not $first.Up -or -not $second.Up) { $why = "a server start never reached 'Chainloader startup complete' within ${Wait}s" }
elseif (-not $c1) { $why = 'no VikingOS entry in the cache after the first start (is the assembly cache off?)' }
if ($ExpectStale) {
    $checks = @(
      @("the control: both zips stamp VikingOS.dll alike, so the write time is unchanged by the update ($($t1.ToString('u')))", $sameTime),
      @("the control reproduces the fault: BepInEx loads the new DLL under the OLD cached version ($($second.Loading))", (-not $freshLoad)),
      @("no Valheim process from this rig's own game folder is left running when the run ends ($($first.Left + $second.Left) left)", (($first.Left + $second.Left) -eq 0))
    )
} else {
    $checks = @(
      @("the old zip's VikingOS loaded on the first start ($($first.Loading))", [bool]($first.Loading -match "Loading \[VikingOS $([regex]::Escape($oi.Version))\]")),
      @("the update lands a new write time on VikingOS.dll (old $($t1.ToString('u')), new $($t2.ToString('u')))", (-not $sameTime)),
      @("after the update BepInEx reports the new version ($($second.Loading); the DLL says $($want.Version))", $freshLoad),
      @("after the update the cached plugin entry is the new DLL's: version, dependency list and process filters", [bool]$freshCache),
      @("the mod's own line names the new version ($($second.Loaded))", [bool]($second.Loaded -match "VikingOS v$([regex]::Escape($want.Version)) loaded successfully")),
      @("0 error / exception lines naming VikingOS across both starts ($($first.Errors.Count + $second.Errors.Count))", (($first.Errors.Count + $second.Errors.Count) -eq 0)),
      @("no Valheim process from this rig's own game folder is left running when the run ends ($($first.Left + $second.Left) left)", (($first.Left + $second.Left) -eq 0))
    )
}
$checks += ,@("registry $RegKey exactly as before", [bool]$regRestored)
$nf = 0
foreach ($c in $checks) { if (-not $c[1]) { $nf++ }; Write-Output ("{0}  {1}" -f $(if ($c[1]) { 'PASS' } else { 'FAIL' }), $c[0]) }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
