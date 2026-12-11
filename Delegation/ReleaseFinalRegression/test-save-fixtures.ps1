param(
    [Parameter(Mandatory=$true)][string]$ProjectRoot,
    [string]$OutputDirectory
)
$ErrorActionPreference='Stop'
$workspace=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$mod=(Resolve-Path -LiteralPath $ProjectRoot).Path
$build=(Join-Path $workspace 'Tools/Build')+[IO.Path]::DirectorySeparatorChar
if(!$mod.StartsWith($build,[StringComparison]::OrdinalIgnoreCase)){throw 'Specify an isolated mod under Tools/Build.'}
if(Get-Process RimWorld -ErrorAction SilentlyContinue){throw 'RimWorld is already in use.'}
$library=Join-Path $mod 'Assemblies/TurboMegaMod.dll'
$sha=(Get-FileHash -LiteralPath $library).Hash
$cases=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SAVE-FIXTURES.json') -Raw -Encoding UTF8|ConvertFrom-Json
$reload=Join-Path $workspace 'Tools/Build/ClaudeShared/reload.ps1'
$batch=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
if(!$OutputDirectory){$OutputDirectory=Join-Path $mod "TestRuns/ReleaseSaveFixtures-$batch"}
$out=[IO.Path]::GetFullPath($OutputDirectory)
if(!$out.StartsWith($build,[StringComparison]::OrdinalIgnoreCase)){throw 'Output directory must be under Tools/Build.'}
New-Item -ItemType Directory -Path $out -Force|Out-Null
& (Join-Path $mod 'Tools/test_component.ps1') -Component ColonyRoles -UseBuiltAssembly -CompileProbeOnly
$oldWatch=$env:TMM_ROLES_WATCH
$oldTicks=$env:TMM_ROLES_TICKS
$results=@()
try {
    foreach($case in $cases) {
        if((Get-FileHash -LiteralPath $library).Hash -ne $sha){throw 'Production DLL changed during the series.'}
        $inputSave=Join-Path $workspace $case.path
        if((Get-FileHash -LiteralPath $inputSave).Hash -ne $case.sha256){throw "Fixture changed: $($case.fixture)"}
        $fixture=Split-Path -Parent (Split-Path -Parent $inputSave)
        $profile=Join-Path $mod "TestRuns/ReleaseSave-$($case.fixture)-$batch"
        New-Item -ItemType Directory -Path (Join-Path $profile 'Saves') -Force|Out-Null
        Copy-Item -LiteralPath (Join-Path $fixture 'Config') -Destination $profile -Recurse
        Copy-Item -LiteralPath $inputSave -Destination (Join-Path $profile 'Saves/TMM-RolesSave.rws')
        $env:TMM_ROLES_WATCH=$case.pawnId
        $env:TMM_ROLES_TICKS='8000'
        $errorMessage=$null
        try {
            & $reload -ProjectRoot $mod -Profile $profile -Component ColonyRoles -Prefix ColonyRolesSave -SaveName TMM-RolesSave -ReloadFlag '-tmm-colony-roles-save' -OldSaveOnly *> (Join-Path $out "$($case.fixture).log")
        } catch {
            $errorMessage=$_.Exception.Message
        }
        $evidence=Join-Path $profile 'ReloadResult.json'
        $result=if(Test-Path -LiteralPath $evidence){Get-Content -LiteralPath $evidence -Raw -Encoding UTF8|ConvertFrom-Json}
        $ok=$null -eq $errorMessage -and $result.passed -eq $true -and $result.productionAssemblySha256 -eq $sha -and $result.unresolvedReferences -eq 0 -and $result.runtimeErrors -eq 0
        $results += [ordered]@{fixture=$case.fixture;pawn=$case.pawnId;profile=$profile;dllSha256=$sha;passed=$ok;error=$errorMessage}
        if(!$ok){break}
    }
} finally {
    $env:TMM_ROLES_WATCH=$oldWatch
    $env:TMM_ROLES_TICKS=$oldTicks
    ConvertTo-Json -InputObject $results -Depth 5|Set-Content -LiteralPath (Join-Path $out 'save-fixtures-results.json') -Encoding UTF8
}
if($results.Count -ne $cases.Count -or @($results|Where-Object {!$_.passed}).Count){throw 'The save fixture series is incomplete or failed.'}
