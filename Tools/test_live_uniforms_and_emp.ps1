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

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running UniformsAndEmp probe.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

$probeDll = Join-Path $PSScriptRoot 'Build\UniformsAndEmpProbe.dll'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
$refs += '/reference:' + $harmonyPath
$refs += '/reference:' + $modDll
& $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $probeDll) (Join-Path $projectPath 'Tests\InGameUniformsAndEmpProbe.cs')
if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }

$testRoot = Join-Path $projectPath 'TestRuns\LiveUniformsAndEmp'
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
[IO.File]::WriteAllText((Join-Path $testRoot 'Config\Prefs.xml'), '<PrefsData><langFolderName>Russian (Русский)</langFolderName><devMode>True</devMode><screenWidth>1280</screenWidth><screenHeight>800</screenHeight><fullscreen>False</fullscreen><runInBackground>True</runInBackground><volumeMaster>0</volumeMaster></PrefsData>')
$existingColors = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\TrueTerrainColorsCache.xml'
if (Test-Path -LiteralPath $existingColors) { Copy-Item -LiteralPath $existingColors -Destination (Join-Path $testRoot 'Config\TrueTerrainColorsCache.xml') -Force }

function Run-Pass($extraArgs, $waitFile, $logPrefix) {
    $proc = $null
    try {
        Copy-Item -LiteralPath $probeDll -Destination $installedProbe -Force
        $argsList = @(('"-savedatafolder=' + $testRoot + '"')) + $extraArgs
        $stdoutLog = Join-Path $testRoot ($logPrefix + '-stdout.log')
        $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput $stdoutLog -RedirectStandardError (Join-Path $testRoot ($logPrefix + '-stderr.log')) -PassThru
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $reportPath = Join-Path $testRoot $waitFile
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ($proc.WaitForExit(1000)) { throw "RimWorld exited before $waitFile was written." }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for $waitFile." }
        }
        Start-Sleep -Seconds 2
        $runtimeErrors = @(Select-String -LiteralPath $stdoutLog -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
        $gpuLost = [bool](Select-String -LiteralPath $stdoutLog -SimpleMatch 'VK_ERROR_DEVICE_LOST')
        $brokenRefs = @(Select-String -LiteralPath $stdoutLog -Pattern 'Could not find think node with key|Could not resolve cross-reference|Could not find class|missing reference|Failed to load reference|Could not load reference')
        $probe = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
        return [ordered]@{ probe = $probe; runtimeErrors = $runtimeErrors.Count; unresolvedReferences = $brokenRefs.Count; gpuLost = $gpuLost }
    } finally {
        if ($proc -and !$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
    }
}

$fresh = Run-Pass @('-quicktest', '-tmm-uniforms-emp-fresh') 'UniformsAndEmpFreshProbe.json' 'fresh'
$reload = if ($fresh.probe.passed -and (Test-Path -LiteralPath (Join-Path $testRoot 'Saves\TMM-UniformsEmpTest.rws'))) {
    Run-Pass @('-tmm-uniforms-emp-reload') 'UniformsAndEmpReloadProbe.json' 'reload'
} else {
    [ordered]@{ skipped = $true; reason = 'fresh failed or save missing' }
}

$summary = [ordered]@{ dllSha256 = $dllSha; fresh = $fresh; reload = $reload }
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $testRoot 'Summary.json') -Encoding utf8
$summary | ConvertTo-Json -Depth 8
