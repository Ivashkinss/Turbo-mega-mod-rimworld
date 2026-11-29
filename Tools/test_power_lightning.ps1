param([int]$TimeoutSeconds = 240)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$testRoot = Join-Path $projectPath 'TestRuns\PowerLightningProbe'

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running PowerLightningProbe.' }

$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managedPath = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$harmonyPath = & (Join-Path $PSScriptRoot 'get_harmony_reference.ps1')
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$builtProbe = Join-Path $PSScriptRoot 'Build\PowerLightningProbe.dll'
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'

$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','UnityEngine.ScreenCaptureModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
$refs += '/reference:' + $harmonyPath
$refs += '/reference:' + $modDll

& $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $builtProbe) (Join-Path $projectPath 'Tests\InGamePowerLightningProbe.cs')
if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }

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

if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

function Run-RimWorldPass {
    param([string[]]$ExtraArgs, [string]$ReportName, [string]$LogPrefix)
    $proc = $null
    try {
        Copy-Item -LiteralPath $builtProbe -Destination $installedProbe -Force
        $argsList = @(('"-savedatafolder=' + $testRoot + '"')) + $ExtraArgs
        $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput (Join-Path $testRoot ($LogPrefix + '-stdout.log')) -RedirectStandardError (Join-Path $testRoot ($LogPrefix + '-stderr.log')) -PassThru
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $reportPath = Join-Path $testRoot $ReportName
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ($proc.WaitForExit(1000)) { throw "RimWorld exited before $ReportName was written." }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for $ReportName." }
        }
        Start-Sleep -Seconds 2
        return (Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json)
    } finally {
        if ($proc -and !$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
    }
}

$fresh = Run-RimWorldPass -ExtraArgs @('-quicktest','-tmm-power-lightning-probe') -ReportName 'PowerLightningProbe.json' -LogPrefix 'fresh'
$reload = Run-RimWorldPass -ExtraArgs @('-tmm-power-lightning-reload') -ReportName 'PowerLightningReloadProbe.json' -LogPrefix 'reload'

$dllHash = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()
$freshErrors = @(Select-String -LiteralPath (Join-Path $testRoot 'fresh-stdout.log') -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
$reloadErrors = @(Select-String -LiteralPath (Join-Path $testRoot 'reload-stdout.log') -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')

$summary = [ordered]@{
    dllSha256 = $dllHash
    fresh = $fresh
    reload = $reload
    freshRuntimeErrors = $freshErrors.Count
    reloadRuntimeErrors = $reloadErrors.Count
    testRoot = $testRoot
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $testRoot 'Summary.json') -Encoding utf8
$summary | ConvertTo-Json -Depth 8
