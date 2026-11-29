param([int]$PerFixtureTimeoutSeconds = 180)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'
$sha = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running melior story check.' }
if (Test-Path -LiteralPath $installedProbe) { throw 'TurboMegaMod.TestProbe.dll already exists.' }

& (Join-Path $PSScriptRoot 'test_component.ps1') -Component StoryEngine -UseBuiltAssembly -CompileProbeOnly | Out-Null
$probeAssembly = Join-Path $projectPath 'Tools\Build\StoryEngineProbe.dll'
if (!(Test-Path -LiteralPath $probeAssembly)) { throw "Missing $probeAssembly" }

$allCases = Get-Content (Join-Path $projectPath 'Delegation\ReleaseFinalRegression\SAVE-FIXTURES.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$cases = @()
foreach ($c in $allCases) {
    if ($c.fixture -eq 'Melior' -or $c.fixture -eq 'Autosave-2') { $cases += $c }
}
if ($cases.Count -ne 2) { throw "Expected 2 Melior cases, found $($cases.Count)." }

$batch = Get-Date -Format 'yyyyMMdd-HHmmss'
$outDir = Join-Path $projectPath "TestRuns\LiveMeliorStory-$batch"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$oldStorySave = $env:TMM_STORY_SAVE
$results = @()
try {
    foreach ($case in $cases) {
        $inputSave = Join-Path $projectPath $case.path
        if ((Get-FileHash -LiteralPath $inputSave -Algorithm SHA256).Hash -ne $case.sha256) {
            throw "Fixture SHA mismatch: $($case.fixture)"
        }
        $fixtureDir = Split-Path -Parent (Split-Path -Parent $inputSave)
        $profile = Join-Path $projectPath ("TestRuns\LiveMeliorStory-$($case.fixture)-$batch")
        New-Item -ItemType Directory -Path (Join-Path $profile 'Saves') -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $fixtureDir 'Config') -Destination $profile -Recurse
        Copy-Item -LiteralPath $inputSave -Destination (Join-Path $profile 'Saves\TMM-Story-melior.rws')

        $env:TMM_STORY_SAVE = 'melior'
        $proc = $null
        $probe = $null
        $activity = $null
        $errMsg = $null
        $runtimeErrors = @()
        $brokenRefs = @()
        $gpuLost = $false
        $stdoutLog = Join-Path $profile 'reload-stdout.log'
        try {
            Copy-Item -LiteralPath $probeAssembly -Destination $installedProbe -Force
            $argsList = @(('"-savedatafolder=' + $profile + '"'), '-tmm-story-reload', '-tmm-render-probe')
            $proc = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $argsList -WindowStyle Hidden -RedirectStandardOutput $stdoutLog -RedirectStandardError (Join-Path $profile 'reload-stderr.log') -PassThru
            $deadline = [DateTime]::UtcNow.AddSeconds($PerFixtureTimeoutSeconds)
            $storyReport = Join-Path $profile 'StoryReloadProbe.json'
            $gpuReport = Join-Path $profile 'GpuMapProbe.json'
            while (!(Test-Path -LiteralPath $storyReport) -or !(Test-Path -LiteralPath $gpuReport)) {
                if ($proc.WaitForExit(1000)) { throw "RimWorld exited before probes completed for $($case.fixture)." }
                if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out waiting for Melior story probes for $($case.fixture)." }
            }
            Start-Sleep -Seconds 2
            $probe = Get-Content -LiteralPath $storyReport -Raw -Encoding UTF8 | ConvertFrom-Json
            $activity = Get-Content -LiteralPath $gpuReport -Raw -Encoding UTF8 | ConvertFrom-Json
            $runtimeErrors = @(Select-String -LiteralPath $stdoutLog -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
            $gpuLost = [bool](Select-String -LiteralPath $stdoutLog -SimpleMatch 'VK_ERROR_DEVICE_LOST')
            $brokenRefs = @(Select-String -LiteralPath $stdoutLog -Pattern 'Could not find think node with key|Could not resolve cross-reference|Could not resolve reference to object with loadID|Could not find class|missing reference|Failed to load reference|Could not load reference')
        } catch {
            $errMsg = $_.Exception.Message
        } finally {
            if ($proc -and !$proc.HasExited) { $proc.Kill(); $proc.WaitForExit(5000) | Out-Null }
            if (Test-Path -LiteralPath $installedProbe) { Remove-Item -LiteralPath $installedProbe -Force }
        }

        $ok = ($null -eq $errMsg) -and ($null -ne $probe) -and ($probe.passed -eq $true) -and ($null -ne $activity) -and ($activity.framesAdvanced -gt 0) -and ($activity.ticksAdvanced -gt 0) -and ($runtimeErrors.Count -eq 0) -and ($brokenRefs.Count -eq 0) -and (!$gpuLost)
        $results += [ordered]@{
            fixture = $case.fixture
            profile = $profile
            dllSha256 = $sha
            passed = $ok
            checksCount = if ($probe) { $probe.checksCount } else { 0 }
            runtimeErrors = $runtimeErrors.Count
            unresolvedReferences = $brokenRefs.Count
            gpuLost = $gpuLost
            error = $errMsg
        }
    }
} finally {
    $env:TMM_STORY_SAVE = $oldStorySave
}

$summary = [ordered]@{
    dllSha256 = $sha
    passed = ($results.Count -eq 2) -and (@($results | Where-Object { !$_.passed }).Count -eq 0)
    results = $results
}
$summaryPath = Join-Path $outDir 'Summary.json'
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding utf8
$summary | ConvertTo-Json -Depth 8
if (!$summary.passed) { throw "Melior story regression failed. Inspect $summaryPath" }
