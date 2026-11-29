param([int]$TimeoutSeconds = 180)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managedPath = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$harmonyPath = & (Join-Path $PSScriptRoot 'get_harmony_reference.ps1')
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'
$dllSha = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running regression.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

function Compile-Probe($srcPath, $outDll) {
    $refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.ScreenCaptureModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
        ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
    $refs += '/reference:' + $harmonyPath
    $refs += '/reference:' + $modDll
    & $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $outDll) $srcPath
    if ($LASTEXITCODE -ne 0) { throw "Probe compile failed for $srcPath : $LASTEXITCODE" }
}

function Init-Profile($testRoot) {
    if (Test-Path -LiteralPath $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $testRoot 'Config') -Force | Out-Null
    $ids = @('ludeon.rimworld')
    foreach ($expansion in @('Royalty','Ideology','Biotech','Anomaly','Odyssey')) {
        if (Test-Path -LiteralPath (Join-Path $gamePath ('Data\' + $expansion + '\About\About.xml'))) { $ids += 'ludeon.rimworld.' + $expansion.ToLowerInvariant() }
    }
    $ids += 'colonyproject.integrated'
    $modsXml = '<ModsConfigData><version>1.7.5000 rev1275</version><activeMods>' + (($ids | ForEach-Object { '<li>' + $_ + '</li>' }) -join '') + '</activeMods></ModsConfigData>'
    [IO.File]::WriteAllText((Join-Path $testRoot 'Config\ModsConfig.xml'), $modsXml)
    [IO.File]::WriteAllText((Join-Path $testRoot 'Config\Prefs.xml'), '<PrefsData><langFolderName>Russian (Русский)</langFolderName><devMode>True</devMode><screenWidth>1280</screenWidth><screenHeight>800</screenHeight><fullscreen>False</fullscreen><runInBackground>True</runInBackground><volumeMaster>0</volumeMaster></PrefsData>')
    $existingColors = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\TrueTerrainColorsCache.xml'
    if (Test-Path -LiteralPath $existingColors) { Copy-Item -LiteralPath $existingColors -Destination (Join-Path $testRoot 'Config\TrueTerrainColorsCache.xml') -Force }
}

function Run-Pass($testRoot, $probeDll, $extraArgs, $waitFile, $logPrefix) {
    $proc = $null
    try {
        Copy-Item -LiteralPath $probeDll -Destination $installedProbe -Force
        $argsList = @(('"-savedatafolder=' + $testRoot + '"')) + $extraArgs
        $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput (Join-Path $testRoot ($logPrefix + '-stdout.log')) -RedirectStandardError (Join-Path $testRoot ($logPrefix + '-stderr.log')) -PassThru
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $reportPath = Join-Path $testRoot $waitFile
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ($proc.WaitForExit(1000)) { throw "RimWorld exited before $waitFile was written." }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for $waitFile." }
        }
        Start-Sleep -Seconds 2
        $runtimeErrors = @(Select-String -LiteralPath (Join-Path $testRoot ($logPrefix + '-stdout.log')) -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
        $probe = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        return [ordered]@{ probe = $probe; runtimeErrors = $runtimeErrors.Count; log = (Join-Path $testRoot ($logPrefix + '-stdout.log')) }
    } finally {
        if ($proc -and !$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
    }
}

# Scenario 2: LegacyRefill saved-bill verify
$legacyRoot = Join-Path $projectPath 'TestRuns\LiveRegLegacyRefill'
Init-Profile $legacyRoot
New-Item -ItemType Directory -Path (Join-Path $legacyRoot 'Saves') -Force | Out-Null
$fixtureDir = Join-Path $projectPath 'Tools\Build\ClaudeReleaseFinalRegression\Game\Mods\TurboMegaMod\TestRuns\LegacyRefill-Integrated-20261128-211420'
Copy-Item -LiteralPath (Join-Path $fixtureDir 'Saves\TMM-LegacyRefill.rws') -Destination (Join-Path $legacyRoot 'Saves\TMM-LegacyRefill.rws') -Force
Copy-Item -LiteralPath (Join-Path $fixtureDir 'LegacyRefillBaseline.txt') -Destination (Join-Path $legacyRoot 'LegacyRefillBaseline.txt') -Force
$legacyDll = Join-Path $PSScriptRoot 'Build\LiveRegLegacyRefill.dll'
Compile-Probe (Join-Path $projectPath 'Tools\Build\GeminiPermanentBoraxSavedBillAcceptancePrep\Tests\InGameLegacyRefillSaveProbe.cs') $legacyDll
$legacyRes = Run-Pass $legacyRoot $legacyDll @('-tmm-legacy-refill-save-verify') 'LegacyRefillSaveProbe.json' 'legacy'

# Scenario 3b: RoomBlueprints placement & undo
$roomRoot = Join-Path $projectPath 'TestRuns\LiveRegRoomLayouts'
Init-Profile $roomRoot
$roomDll = Join-Path $PSScriptRoot 'Build\LiveRegRoomLayouts.dll'
Compile-Probe (Join-Path $projectPath 'Tests\InGameRoomLayoutsProbe.cs') $roomDll
$roomRes = Run-Pass $roomRoot $roomDll @('-quicktest', '-tmm-room-layouts-probe') 'RoomLayoutsProbe.json' 'room'

# Scenario 3a: Ideology Leader Rank (fresh + reload)
$rankRoot = Join-Path $projectPath 'TestRuns\LiveRegColonyRanks'
Init-Profile $rankRoot
$rankDll = Join-Path $PSScriptRoot 'Build\LiveRegColonyRanks.dll'
Compile-Probe (Join-Path $projectPath 'Tools\Build\CodexNightIdeologyLeaderRank\Tests\InGameColonyRanksProbe.cs') $rankDll
$rankFresh = Run-Pass $rankRoot $rankDll @('-quicktest', '-tmm-colony-ranks-probe', ('-tmm-probe-dir=' + $rankRoot)) 'ColonyRanksProbe.json' 'rank-fresh'
$rankReload = Run-Pass $rankRoot $rankDll @('-tmm-leader-rank-reload', ('-tmm-probe-dir=' + $rankRoot)) 'ColonyRanksReloadProbe.json' 'rank-reload'

$summary = [ordered]@{
    dllSha256 = $dllSha
    legacyRefill = $legacyRes
    roomLayouts = $roomRes
    colonyRanksFresh = $rankFresh
    colonyRanksReload = $rankReload
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $projectPath 'TestRuns\LiveRegSummary23.json') -Encoding utf8
$summary | ConvertTo-Json -Depth 8
