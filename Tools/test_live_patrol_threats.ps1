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

if (Get-Process RimWorld* -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running PatrolThreats probe.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

$probeDll = Join-Path $PSScriptRoot 'Build\PatrolThreatsProbe.dll'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
$refs += '/reference:' + $harmonyPath
$refs += '/reference:' + $modDll
& $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $probeDll) (Join-Path $projectPath 'Tests\InGamePatrolThreatsProbe.cs')
if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }

function Init-Profile($testRoot) {
    if (Test-Path -LiteralPath $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $testRoot 'Config') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $testRoot 'Saves') -Force | Out-Null
    $ids = @('ludeon.rimworld')
    foreach ($expansion in @('Royalty','Ideology','Biotech','Anomaly','Odyssey')) {
        if (Test-Path -LiteralPath (Join-Path $gamePath ('Data\' + $expansion + '\About\About.xml'))) { $ids += 'ludeon.rimworld.' + $expansion.ToLowerInvariant() }
    }
    $ids += 'colonyproject.integrated'
    $modsXml = '<ModsConfigData><version>1.7.5000 rev1275</version><activeMods>' + (($ids | ForEach-Object { '<li>' + $_ + '</li>' }) -join '') + '</activeMods></ModsConfigData>'
    [IO.File]::WriteAllText((Join-Path $testRoot 'Config\ModsConfig.xml'), $modsXml)
    $ruLang = [regex]::Unescape('Russian (\u0420\u0443\u0441\u0441\u043a\u0438\u0439)')
    [IO.File]::WriteAllText((Join-Path $testRoot 'Config\Prefs.xml'), "<PrefsData><langFolderName>$ruLang</langFolderName><devMode>True</devMode><screenWidth>1280</screenWidth><screenHeight>800</screenHeight><fullscreen>False</fullscreen><runInBackground>True</runInBackground><volumeMaster>0</volumeMaster></PrefsData>")
    $existingColors = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\TrueTerrainColorsCache.xml'
    if (Test-Path -LiteralPath $existingColors) { Copy-Item -LiteralPath $existingColors -Destination (Join-Path $testRoot 'Config\TrueTerrainColorsCache.xml') -Force }
}

function Run-Pass($testRoot, $extraArgs, $waitFile, $logPrefix) {
    $proc = $null
    try {
        Copy-Item -LiteralPath $probeDll -Destination $installedProbe -Force
        $argsList = @(('"-savedatafolder=' + $testRoot + '"')) + $extraArgs
        $stdoutPath = Join-Path $testRoot ($logPrefix + '-stdout.log')
        $stderrPath = Join-Path $testRoot ($logPrefix + '-stderr.log')
        $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput $stdoutPath -RedirectStandardError $stderrPath -PassThru
        $null = $proc.Handle
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $reportPath = Join-Path $testRoot $waitFile
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ($proc.WaitForExit(1000)) { throw "RimWorld exited before $waitFile was written." }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for $waitFile." }
        }
        Start-Sleep -Seconds 2
        if ($proc -and !$proc.HasExited) {
            try { & taskkill /PID $proc.Id /T /F | Out-Null } catch {}
            $proc.WaitForExit()
        }
        $stdoutText = [IO.File]::ReadAllText($stdoutPath, [Text.Encoding]::UTF8)
        $runtimeErrors = @([regex]::Matches($stdoutText, '(?m)^\d+:\d+:\d+\s+(ERROR|CRIT)')).Count
        $unresolvedReferences = @([regex]::Matches($stdoutText, 'Could not resolve reference')).Count
        $gpuLost = $stdoutText.Contains('VK_ERROR_DEVICE_LOST')
        $probeJson = [IO.File]::ReadAllText($reportPath, [Text.Encoding]::UTF8)
        $probe = $probeJson | ConvertFrom-Json
        return [ordered]@{
            probe = $probe
            runtimeErrors = $runtimeErrors
            unresolvedReferences = $unresolvedReferences
            gpuLost = $gpuLost
            log = $stdoutPath
        }
    } finally {
        if ($proc -and !$proc.HasExited) {
            try { & taskkill /PID $proc.Id /T /F | Out-Null } catch {}
            $proc.WaitForExit()
        }
        if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
    }
}

$mainRoot = Join-Path $projectPath 'TestRuns\LivePatrolThreats'
Init-Profile $mainRoot
$fresh = Run-Pass $mainRoot @('-quicktest', '-tmm-patrol-threats-fresh') 'PatrolThreatsFreshProbe.json' 'fresh'
if (!$fresh.probe.passed) {
    throw ("PatrolThreats fresh failed: " + ($fresh.probe.errors -join '; '))
}
$reload = Run-Pass $mainRoot @('-tmm-patrol-threats-reload') 'PatrolThreatsReloadProbe.json' 'reload'

$summary = [ordered]@{
    dllSha256 = $dllSha
    fresh = $fresh
    reload = $reload
}
$jsonOut = $summary | ConvertTo-Json -Depth 8
[IO.File]::WriteAllText((Join-Path $projectPath 'TestRuns\LivePatrolThreatsSummary.json'), $jsonOut, [Text.Encoding]::UTF8)
$jsonOut
