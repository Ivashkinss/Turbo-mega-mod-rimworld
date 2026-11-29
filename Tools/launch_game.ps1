$ErrorActionPreference = 'Stop'
$modRoot = Split-Path -Parent $PSScriptRoot
$gameRoot = Split-Path -Parent (Split-Path -Parent $modRoot)
$gameExe = Join-Path $gameRoot 'RimWorld.exe'
$dllPath = Join-Path $modRoot 'Assemblies\TurboMegaMod.dll'
$sourceDir = Join-Path $modRoot 'Source'

if (!(Test-Path -LiteralPath $gameExe)) {
    throw "RimWorld.exe not found at: $gameExe"
}

$needsBuild = $false
if (!(Test-Path -LiteralPath $dllPath)) {
    $needsBuild = $true
} else {
    $dllTime = (Get-Item -LiteralPath $dllPath).LastWriteTimeUtc
    $newerSource = Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs' -Recurse -File |
        Where-Object { $_.LastWriteTimeUtc -gt $dllTime } |
        Select-Object -First 1
    if ($newerSource) {
        $needsBuild = $true
    }
}

if ($needsBuild) {
    Write-Host '[Turbo mega mod] Newer C# sources detected, rebuilding TurboMegaMod.dll...'
    & (Join-Path $PSScriptRoot 'build_assembly.ps1')
    Write-Host '[Turbo mega mod] Build succeeded.'
} else {
    Write-Host '[Turbo mega mod] TurboMegaMod.dll is up to date.'
}

Write-Host "[Turbo mega mod] Launching $gameExe ..."
Start-Process -FilePath $gameExe -WorkingDirectory $gameRoot
