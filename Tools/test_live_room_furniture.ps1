param([int]$TimeoutSeconds = 180, [switch]$CompileProbeOnly)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managedPath = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$harmonyPath = & (Join-Path $PSScriptRoot 'get_harmony_reference.ps1')
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'
$dllSha = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()

if (Get-Process RimWorld* -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running RoomFurniture probe.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

$probeDll = Join-Path $PSScriptRoot 'Build\RoomFurnitureProbe.dll'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
$refs += '/reference:' + $harmonyPath
$refs += '/reference:' + $modDll
& $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $probeDll) (Join-Path $projectPath 'Tests\InGameRoomFurnitureProbe.cs')
if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }

if ($CompileProbeOnly) { return }

function Init-Profile($testRoot) {
    if (Test-Path -LiteralPath $testRoot) { throw "RoomFurniture test profile already exists: $testRoot" }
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
    $probeInstalled = $false
    try {
        if (Get-Process RimWorld* -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running RoomFurniture probe.' }
        if (Test-Path -LiteralPath $installedProbe) { throw 'A test probe is already installed.' }
        if ((Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash -ne $dllSha) { throw 'Production DLL changed during RoomFurniture tests.' }
        [IO.File]::Copy($probeDll, $installedProbe)
        $probeInstalled = $true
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
            $proc.Kill()
            if (!$proc.WaitForExit(10000)) { throw 'RoomFurniture test process did not exit.' }
        }
        $stdoutText = [IO.File]::ReadAllText($stdoutPath, [Text.Encoding]::UTF8)
        $runtimeErrors = @([regex]::Matches($stdoutText, '(?m)^\d+:\d+:\d+\s+(ERROR|CRIT)')).Count
        $unresolvedReferences = @([regex]::Matches($stdoutText, 'Could not resolve cross-reference|Could not resolve reference to object with loadID|Could not resolve reference|Could not find think node with key|Could not find class|missing reference|Failed to load reference|Could not load reference')).Count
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
        try {
            if ($proc -and !$proc.HasExited) {
                $proc.Kill()
                if (!$proc.WaitForExit(10000)) { throw 'RoomFurniture test process did not exit.' }
            }
        } finally {
            if ($probeInstalled -and (Test-Path -LiteralPath $installedProbe)) {
                Remove-Item -LiteralPath $installedProbe -Force
            }
        }
    }
}

$mainRoot = Join-Path $projectPath ('TestRuns\LiveRoomFurniture-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
Init-Profile $mainRoot
Write-Output ("TestRoot: " + $mainRoot)
$fresh = Run-Pass $mainRoot @('-quicktest', '-tmm-room-furniture-fresh') 'RoomFurnitureFreshProbe.json' 'fresh'
$reload = if (Test-Path -LiteralPath (Join-Path $mainRoot 'Saves\TMM-RoomFurniture.rws')) {
    $prefs = Join-Path $mainRoot 'Config\Prefs.xml'
    $settings = [IO.File]::ReadAllText($prefs)
    $settings = $settings -replace '<langFolderName>[^<]*</langFolderName>', '<langFolderName>English</langFolderName>'
    [IO.File]::WriteAllText($prefs, $settings)
    Run-Pass $mainRoot @('-tmm-room-furniture-reload') 'RoomFurnitureReloadProbe.json' 'reload'
}

$passed = [bool]($reload -and $fresh.probe.passed -and $reload.probe.passed -and
    !$fresh.runtimeErrors -and !$reload.runtimeErrors -and !$fresh.unresolvedReferences -and
    !$reload.unresolvedReferences -and !$fresh.gpuLost -and !$reload.gpuLost)

$summary = [ordered]@{
    dllSha256 = $dllSha
    profile = $mainRoot
    passed = $passed
    fresh = $fresh
    reload = $reload
}
$jsonOut = $summary | ConvertTo-Json -Depth 8
[IO.File]::WriteAllText((Join-Path $projectPath 'TestRuns\LiveRoomFurnitureSummary.json'), $jsonOut, [Text.Encoding]::UTF8)
[IO.File]::WriteAllText((Join-Path $mainRoot 'Summary.json'), $jsonOut, [Text.Encoding]::UTF8)
$jsonOut
if ((Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash -ne $dllSha) { throw 'Production DLL changed during RoomFurniture tests.' }
if (!$passed) { throw "RoomFurniture verification failed. See $mainRoot." }
