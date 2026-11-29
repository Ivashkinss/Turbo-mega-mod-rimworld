param(
    [string]$ScriptPath,
    [string[]]$ScriptArgs = @(),
    [string]$Command,
    [int]$TimeoutSeconds = 180,
    [switch]$PreserveProbeDll
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ScriptPath) -and [string]::IsNullOrWhiteSpace($Command)) {
    throw 'Specify -ScriptPath or -Command.'
}
if ($TimeoutSeconds -lt 1) {
    throw 'TimeoutSeconds must be >= 1.'
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$probeDll = Join-Path $projectRoot 'Assemblies\TurboMegaMod.TestProbe.dll'
$hadProbeBefore = Test-Path -LiteralPath $probeDll

$tempDir = Join-Path $PSScriptRoot 'Build\GuardedLogs'
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$outFile = Join-Path $tempDir ("run-$stamp-out.log")
$errFile = Join-Path $tempDir ("run-$stamp-err.log")
$runnerScript = Join-Path $tempDir ("run-$stamp.ps1")

if (![string]::IsNullOrWhiteSpace($ScriptPath)) {
    $resolvedScript = (Resolve-Path -LiteralPath $ScriptPath).Path
    $escapedArgs = ($ScriptArgs | ForEach-Object {
        if ($_ -match '^-[A-Za-z_][A-Za-z0-9_]*$') { $_ } else { "'" + ($_ -replace "'", "''") + "'" }
    }) -join ' '
    $body = "`$ErrorActionPreference = 'Stop'`r`n& '$($resolvedScript -replace "'", "''")' $escapedArgs`r`nexit `$LASTEXITCODE"
} else {
    $body = "`$ErrorActionPreference = 'Stop'`r`n" + $Command
}
[IO.File]::WriteAllText($runnerScript, $body, [Text.UTF8Encoding]::new($true))

$psExe = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$psArgs = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $runnerScript + '"'))

$proc = $null
$timedOut = $false
try {
    $proc = Start-Process -FilePath $psExe -WorkingDirectory $projectRoot -ArgumentList $psArgs `
        -WindowStyle Hidden -RedirectStandardOutput $outFile -RedirectStandardError $errFile -PassThru
    $null = $proc.Handle

    if (!$proc.WaitForExit($TimeoutSeconds * 1000)) {
        $timedOut = $true
        # Kill the entire process tree (powershell + any hung RimWorld/child processes)
        & taskkill /T /F /PID $proc.Id 2>&1 | Out-Null
        try { $proc.WaitForExit(5000) | Out-Null } catch {}
        Start-Sleep -Milliseconds 500
    }

    function Read-SharedText([string]$path) {
        if (!(Test-Path -LiteralPath $path)) { return '' }
        $fs = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
        try {
            $sr = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8)
            try { return $sr.ReadToEnd() } finally { $sr.Dispose() }
        } finally {
            $fs.Dispose()
        }
    }

    $stdout = Read-SharedText $outFile
    if ($stdout) { Write-Host $stdout.TrimEnd() }
    $stderr = Read-SharedText $errFile
    if ($stderr) { [Console]::Error.WriteLine($stderr.TrimEnd()) }

    if ($timedOut) {
        throw "Guarded execution timed out after ${TimeoutSeconds}s and process tree (PID $($proc.Id)) was terminated."
    }

    if ($proc.ExitCode -ne 0) {
        throw "Guarded execution failed with exit code $($proc.ExitCode)."
    }

    exit 0
} finally {
    if (!$PreserveProbeDll -and !$hadProbeBefore -and (Test-Path -LiteralPath $probeDll)) {
        Remove-Item -LiteralPath $probeDll -Force -ErrorAction SilentlyContinue
        Write-Warning 'Removed leftover Assemblies\TurboMegaMod.TestProbe.dll after guarded run.'
    }
    Remove-Item -LiteralPath $runnerScript, $outFile, $errFile -Force -ErrorAction SilentlyContinue
}
