param([int]$TimeoutSeconds = 240)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$game = Split-Path -Parent (Split-Path -Parent $project)
$managed = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$production = Join-Path $project 'Assemblies\TurboMegaMod.dll'
$installed = Join-Path $project 'Assemblies\TurboMegaMod.TestProbe.dll'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$profile = Join-Path $project ('TestRuns\ColonyPatrol-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))

if ((Get-Process RimWorld -ErrorAction SilentlyContinue) -or (Test-Path -LiteralPath $installed)) {
    throw 'A RimWorld session or test probe is already active.'
}

$dllSha = (Get-FileHash -LiteralPath $production).Hash
New-Item -ItemType Directory -Path (Join-Path $profile 'Config') | Out-Null
$probe = Join-Path $profile 'ColonyPatrolProbe.dll'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.CoreModule.dll',
    'UnityEngine.IMGUIModule.dll','Unity.Mathematics.dll','Assembly-CSharp.dll') |
    ForEach-Object { '/reference:' + (Join-Path $managed $_) }
& $compiler /noconfig /nologo /target:library /optimize+ /nostdlib+ @refs ('/reference:' + $production) ('/out:' + $probe) (Join-Path $project 'Tests\InGameColonyPatrolProbe.cs')
if ($LASTEXITCODE -ne 0) { throw 'Patrol test probe failed to compile.' }

$modList = @('<li>ludeon.rimworld</li>')
foreach ($dlc in @('Royalty','Ideology','Biotech','Anomaly','Odyssey')) {
    if (Test-Path -LiteralPath (Join-Path $game "Data\$dlc\About\About.xml")) {
        $modList += '<li>ludeon.rimworld.' + $dlc.ToLowerInvariant() + '</li>'
    }
}
$modList += '<li>colonyproject.integrated</li>'
$mods = '<ModsConfigData><version>1.7.5000 rev1275</version><activeMods>' + ($modList -join '') + '</activeMods></ModsConfigData>'
$prefs = '<PrefsData><langFolderName>Russian (Русский)</langFolderName><devMode>True</devMode><screenWidth>1280</screenWidth><screenHeight>800</screenHeight><fullscreen>False</fullscreen><runInBackground>True</runInBackground><volumeMaster>0</volumeMaster></PrefsData>'
[IO.File]::WriteAllText((Join-Path $profile 'Config\ModsConfig.xml'), $mods)
[IO.File]::WriteAllText((Join-Path $profile 'Config\Prefs.xml'), $prefs)
$cache = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\TrueTerrainColorsCache.xml'
if (Test-Path -LiteralPath $cache) { Copy-Item -LiteralPath $cache -Destination (Join-Path $profile 'Config') }

function Invoke-PatrolPass($phase, $reportFile, $flags) {
    $report = Join-Path $profile $reportFile
    $stdout = Join-Path $profile "$phase-stdout.log"
    $launch = @{
        FilePath = Join-Path $game 'RimWorld.exe'
        WorkingDirectory = $game
        ArgumentList = @(('"-savedatafolder=' + $profile + '"')) + $flags
        WindowStyle = 'Hidden'
        RedirectStandardOutput = $stdout
        RedirectStandardError = Join-Path $profile "$phase-stderr.log"
        PassThru = $true
    }
    $process = Start-Process @launch
    try {
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        while (!(Test-Path -LiteralPath $report)) {
            if ($process.WaitForExit(1000)) { throw "Game exited without a $phase patrol report." }
            if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for the $phase patrol report." }
        }
        $lines = @(Get-Content -LiteralPath $report)
        $lines | Write-Host
        if ($lines[0] -ne 'PASS') { throw "Patrol check failed in $phase." }
        $logPattern = '^\d+:\d+:\d+\s+(ERROR|CRIT)|Could not find think node|Could not resolve cross-reference|VK_ERROR_DEVICE_LOST'
        $unexpected = @(Select-String -LiteralPath $stdout -Pattern $logPattern)
        if ($unexpected.Count) {
            $unexpected | Select-Object -First 10 | Write-Host
            throw "Game logged $($unexpected.Count) errors or unresolved references in $phase."
        }
        return $lines.Count - 1
    } finally {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
    }
}

Write-Host "TestRoot: $profile"
$probeInstalled = $false
try {
    if ((Get-Process RimWorld -ErrorAction SilentlyContinue) -or (Test-Path -LiteralPath $installed)) {
        throw 'A RimWorld session or test probe began during test preparation.'
    }
    Copy-Item -LiteralPath $probe -Destination $installed
    $probeInstalled = $true
    $fresh = Invoke-PatrolPass 'fresh' 'PatrolFresh.txt' @('-quicktest','-tmm-patrol-fresh')
    $reload = Invoke-PatrolPass 'reload' 'PatrolReload.txt' @('-tmm-patrol-reload')
    if ((Get-FileHash -LiteralPath $production).Hash -ne $dllSha) { throw 'Production DLL changed during the patrol test.' }
    $result = [ordered]@{ passed = $true; productionAssemblySha256 = $dllSha; fresh = $fresh; reload = $reload }
    $result | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $profile 'Result.json') -Encoding utf8
    $result | ConvertTo-Json
} finally {
    if ($probeInstalled) { Remove-Item -LiteralPath $installed }
}
