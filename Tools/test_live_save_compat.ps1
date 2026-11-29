param([int]$TimeoutSeconds = 360)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managedPath = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$harmonyPath = & (Join-Path $PSScriptRoot 'get_harmony_reference.ps1')
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'
$dllSha = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running SaveCompat.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

function Compile-Probe($sources, $outDll) {
    $refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.ScreenCaptureModule.dll','UnityEngine.TextRenderingModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
        ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
    $refs += '/reference:' + $harmonyPath
    $refs += '/reference:' + $modDll
    & $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $outDll) @sources
    if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }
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

# Series 1a: Clean load of TMM-LegacyRefill.rws
$legacyRoot = Join-Path $projectPath 'TestRuns\LiveSaveCompatLegacyRefill'
Init-Profile $legacyRoot
New-Item -ItemType Directory -Path (Join-Path $legacyRoot 'Saves') -Force | Out-Null
$fixtureDir = Join-Path $projectPath 'Tools\Build\ClaudeReleaseFinalRegression\Game\Mods\TurboMegaMod\TestRuns\LegacyRefill-Integrated-20261128-211420'
Copy-Item -LiteralPath (Join-Path $fixtureDir 'Saves\TMM-LegacyRefill.rws') -Destination (Join-Path $legacyRoot 'Saves\TMM-LegacyRefill.rws') -Force
Copy-Item -LiteralPath (Join-Path $fixtureDir 'LegacyRefillBaseline.txt') -Destination (Join-Path $legacyRoot 'LegacyRefillBaseline.txt') -Force
$legacyDll = Join-Path $PSScriptRoot 'Build\LiveRegLegacyRefill.dll'
Compile-Probe @((Join-Path $projectPath 'Tools\Build\GeminiPermanentBoraxSavedBillAcceptancePrep\Tests\InGameLegacyRefillSaveProbe.cs')) $legacyDll
$legacyRes = Run-Pass $legacyRoot $legacyDll @('-tmm-legacy-refill-save-verify') 'LegacyRefillSaveProbe.json' 'legacy'

# Series 1b: Non-empty RankWeaponPreferences + GuestBedLoadOrder
$scRoot = Join-Path $projectPath 'TestRuns\LiveSaveCompatRankGuest'
Init-Profile $scRoot
$scDll = Join-Path $PSScriptRoot 'Build\LiveSaveCompat.dll'
Compile-Probe @((Join-Path $projectPath 'Tests\InGameSaveCompatProbe.cs')) $scDll
$scFresh = Run-Pass $scRoot $scDll @('-quicktest', '-tmm-save-compat-fresh') 'SaveCompatFreshProbe.json' 'sc-fresh'
$scReload = Run-Pass $scRoot $scDll @('-tmm-save-compat-reload') 'SaveCompatReloadProbe.json' 'sc-reload'

# Series 2: Equipment fresh + reload with temporary TestChargedWeaponMod.xml
$eqRoot = Join-Path $projectPath 'TestRuns\LiveSaveCompatEquipment'
Init-Profile $eqRoot
$eqDll = Join-Path $PSScriptRoot 'Build\LiveSaveCompatEquipment.dll'
Compile-Probe @((Join-Path $PSScriptRoot 'Build\ProbeWindowsStub.cs'), (Join-Path $projectPath 'Tools\Build\GeminiPermanentBoraxChargedProbeFixture\Tests\InGameEquipmentProbe.cs')) $eqDll
$tempXmlDest = Join-Path $projectPath 'Defs\ThingDefs\TestChargedWeaponMod.xml'
$tempXmlSrc = Join-Path $projectPath 'Tools\Build\CodexPermanentBoraxDiagnostics\TestChargedWeaponMod.xml'
$eqFresh = $null
$eqReload = $null
try {
    Copy-Item -LiteralPath $tempXmlSrc -Destination $tempXmlDest -Force
    $eqFresh = Run-Pass $eqRoot $eqDll @('-quicktest', '-tmm-equipment-probe') 'EquipmentProbe.json' 'eq-fresh'
    $eqReload = Run-Pass $eqRoot $eqDll @('-tmm-equipment-reload') 'EquipmentReloadProbe.json' 'eq-reload'
} finally {
    if (Test-Path -LiteralPath $tempXmlDest) { Remove-Item -LiteralPath $tempXmlDest -Force }
}

$summary = [ordered]@{
    dllSha256 = $dllSha
    legacyRefill = $legacyRes
    saveCompatFresh = $scFresh
    saveCompatReload = $scReload
    equipmentFresh = $eqFresh
    equipmentReload = $eqReload
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $projectPath 'TestRuns\LiveSaveCompatSummary.json') -Encoding utf8
$summary | ConvertTo-Json -Depth 8
