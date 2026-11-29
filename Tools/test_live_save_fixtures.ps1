param([int]$PerFixtureTimeoutSeconds = 180)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$modDll = Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'
$sha = (Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant()
$cases = Get-Content (Join-Path $projectPath 'Delegation\ReleaseFinalRegression\SAVE-FIXTURES.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$reload = Join-Path $projectPath 'Tools\Build\ClaudeShared\reload.ps1'

if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before running save fixtures.' }
& (Join-Path $PSScriptRoot 'test_component.ps1') -Component ColonyRoles -UseBuiltAssembly -CompileProbeOnly | Out-Null

$batch = Get-Date -Format 'yyyyMMdd-HHmmss'
$outDir = Join-Path $projectPath ("TestRuns\LiveSaveFixtures-$batch")
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$oldWatch = $env:TMM_ROLES_WATCH
$oldTicks = $env:TMM_ROLES_TICKS
$results = @()
try {
    foreach ($case in $cases) {
        if ((Get-FileHash -LiteralPath $modDll -Algorithm SHA256).Hash.ToLowerInvariant() -ne $sha) {
            throw 'Production DLL changed during save fixture series.'
        }
        $inputSave = Join-Path $projectPath $case.path
        if ((Get-FileHash -LiteralPath $inputSave -Algorithm SHA256).Hash -ne $case.sha256) {
            throw "Fixture SHA mismatch: $($case.fixture)"
        }
        $fixtureDir = Split-Path -Parent (Split-Path -Parent $inputSave)
        $profile = Join-Path $projectPath ("TestRuns\LiveSave-$($case.fixture)-$batch")
        New-Item -ItemType Directory -Path (Join-Path $profile 'Saves') -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $fixtureDir 'Config') -Destination $profile -Recurse
        Copy-Item -LiteralPath $inputSave -Destination (Join-Path $profile 'Saves\TMM-RolesSave.rws')

        $env:TMM_ROLES_WATCH = $case.pawnId
        $env:TMM_ROLES_TICKS = '8000'
        $errMsg = $null
        try {
            & $reload -ProjectRoot $projectPath -Profile $profile -Component ColonyRoles -Prefix ColonyRolesSave -SaveName TMM-RolesSave -ReloadFlag '-tmm-colony-roles-save' -TimeoutSeconds $PerFixtureTimeoutSeconds -OldSaveOnly *> (Join-Path $outDir "$($case.fixture).log")
        } catch {
            $errMsg = $_.Exception.Message
        }

        $evidence = Join-Path $profile 'ReloadResult.json'
        $result = if (Test-Path -LiteralPath $evidence) { Get-Content -LiteralPath $evidence -Raw -Encoding UTF8 | ConvertFrom-Json } else { $null }
        $ok = ($null -eq $errMsg) -and ($null -ne $result) -and ($result.passed -eq $true) -and ($result.productionAssemblySha256 -eq $sha) -and ($result.unresolvedReferences -eq 0) -and ($result.runtimeErrors -eq 0) -and ($result.gpuLost -eq $false)
        $results += [ordered]@{
            fixture = $case.fixture
            pawnId = $case.pawnId
            pawnName = $case.pawnName
            profile = $profile
            dllSha256 = $sha
            passed = $ok
            runtimeErrors = if ($result) { $result.runtimeErrors } else { -1 }
            unresolvedReferences = if ($result) { $result.unresolvedReferences } else { -1 }
            gpuLost = if ($result) { $result.gpuLost } else { $true }
            error = $errMsg
        }
    }
} finally {
    $env:TMM_ROLES_WATCH = $oldWatch
    $env:TMM_ROLES_TICKS = $oldTicks
}

$summary = [ordered]@{
    dllSha256 = $sha
    passed = (@($results | Where-Object { !$_.passed }).Count -eq 0)
    results = $results
}
$summaryPath = Join-Path $outDir 'Summary.json'
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath -Encoding utf8
$summary | ConvertTo-Json -Depth 8
if (!$summary.passed) { throw "One or more save fixtures failed. Inspect $summaryPath" }
