# Stages ColonyRankCeremony assets from Delegation/StoryContent/RankCeremony/54_*.md
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$srcDir = Join-Path $root 'Delegation/StoryContent/RankCeremony'
$utf8 = New-Object System.Text.UTF8Encoding $false
$buildDir = Join-Path $root 'Tools/Build/GeminiNeonRankCeremony'
New-Item -ItemType Directory -Force $buildDir | Out-Null

$mdFiles = Get-ChildItem $srcDir -Filter '*.md' | Sort-Object Name
Write-Output "Found $($mdFiles.Count) markdown files in $srcDir"

$extractedCount = 0
foreach ($f in $mdFiles) {
    $content = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
    $pattern = '(?s)\x60([^\x60\r\n]+)\x60\r?\n\r?\n\x60\x60\x60(?:csharp|xml)?\r?\n(.*?)\x60\x60\x60'
    $matches = [regex]::Matches($content, $pattern)
    foreach ($m in $matches) {
        $relPath = $m.Groups[1].Value.Trim()
        $fileBody = $m.Groups[2].Value.Trim()
        
        # Save backup copy of Neon's version in build dir
        $safeName = $relPath -replace '[\\/]', '_'
        [IO.File]::WriteAllText((Join-Path $buildDir $safeName), $fileBody, $utf8)

        # Target path in mod
        $destPath = Join-Path $root $relPath
        $destDir = Split-Path $destPath
        if (!(Test-Path $destDir)) { New-Item -ItemType Directory -Force $destDir | Out-Null }

        [IO.File]::WriteAllText($destPath, $fileBody, $utf8)
        Write-Output "Extracted: $relPath ($($fileBody.Length) chars)"
        $extractedCount++
    }
}

Write-Output "Staged $extractedCount files successfully."
