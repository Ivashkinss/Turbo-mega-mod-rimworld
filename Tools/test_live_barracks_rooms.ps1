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

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running BarracksRooms probe.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

$probeDll = Join-Path $PSScriptRoot 'Build\LiveBarracksRoomsProbe.dll'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.ScreenCaptureModule.dll','UnityEngine.TextRenderingModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managedPath $_) }
$refs += '/reference:' + $harmonyPath
$refs += '/reference:' + $modDll
& $compilerPath /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/out:' + $probeDll) (Join-Path $projectPath 'Tests\InGameRoomRolesProbe.cs') (Join-Path $projectPath 'Tests\InGameBunkBedProbe.cs')
if ($LASTEXITCODE -ne 0) { throw "Probe compile failed: $LASTEXITCODE" }

$testRoot = Join-Path $projectPath 'TestRuns\LiveBarracksRooms'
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

function Run-Pass($extraArgs, $waitFile, $logPrefix) {
    $proc = $null
    try {
        Write-Host "[$(Get-Date -Format HH:mm:ss)] Starting pass $logPrefix..."
        Copy-Item -LiteralPath $probeDll -Destination $installedProbe -Force
        $argsList = @(('"-savedatafolder=' + $testRoot + '"')) + $extraArgs
        $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput (Join-Path $testRoot ($logPrefix + '-stdout.log')) -RedirectStandardError (Join-Path $testRoot ($logPrefix + '-stderr.log')) -PassThru
        $null = $proc.Handle
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $reportPath = Join-Path $testRoot ('Config\' + $waitFile)
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ($proc.WaitForExit(1000)) {
                if (Test-Path -LiteralPath $reportPath) { break }
                throw "RimWorld exited before $waitFile was written."
            }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for $waitFile." }
        }
        Write-Host "[$(Get-Date -Format HH:mm:ss)] Report detected for $logPrefix; finalizing..."
        Start-Sleep -Seconds 2
        $runtimeErrors = @(Select-String -LiteralPath (Join-Path $testRoot ($logPrefix + '-stdout.log')) -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
        $content = [IO.File]::ReadAllText($reportPath, [Text.Encoding]::UTF8)
        return [ordered]@{ report = $content; runtimeErrors = $runtimeErrors.Count; log = (Join-Path $testRoot ($logPrefix + '-stdout.log')) }
    } finally {
        if ($proc -and !$proc.HasExited) { try { & taskkill /T /F /PID $proc.Id 2>&1 | Out-Null } catch {}; try { $proc.WaitForExit(3000) | Out-Null } catch {} }
        if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
        Write-Host "[$(Get-Date -Format HH:mm:ss)] Cleaned up pass $logPrefix."
    }
}

$roles = Run-Pass @('-quicktest', '-tmm-room-roles-probe') 'RoomRolesProbeReport.txt' 'roles'
$phase1 = Run-Pass @('-quicktest', '-tmm-bunk-bed-probe-phase1') 'BunkBedProbe_Phase1.txt' 'phase1'
$phase1Save = Join-Path $testRoot 'Saves\TMM_BunkBedProbeSave.rws'
if ($phase1.report -match 'RESULT=PASS' -and (Test-Path -LiteralPath $phase1Save)) {
    $phase2 = Run-Pass @('-tmm-bunk-bed-probe-phase2') 'BunkBedProbe_Phase2.txt' 'phase2'
} else {
    $phase2 = [ordered]@{ report = 'SKIPPED: phase1 did not produce a passing save.'; runtimeErrors = 0; log = $null }
}

$summary = [ordered]@{
    dllSha256 = $dllSha
    roles = $roles
    phase1 = $phase1
    phase2 = $phase2
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $testRoot 'Summary.json') -Encoding utf8
$summary | ConvertTo-Json -Depth 8
