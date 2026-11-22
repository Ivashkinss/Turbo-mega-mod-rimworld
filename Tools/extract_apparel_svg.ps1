﻿# Extracts apparel SVGs from markdown answer parts in Delegation/StoryContent/ApparelArt
param([string]$Folder = "Delegation\StoryContent\ApparelArt")
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$dir = Join-Path $root $Folder
$outDir = Join-Path $dir "Art\Apparel"
New-Item -ItemType Directory -Force $outDir | Out-Null
$u = New-Object Text.UTF8Encoding $false

$parts = Get-ChildItem $dir -File -Filter *.md | Where-Object { $_.Name -notin 'README.md' } | Sort-Object Name
if (!$parts) { throw "no answer parts in $dir" }

$src = ($parts | ForEach-Object { [IO.File]::ReadAllText($_.FullName, [Text.Encoding]::UTF8) }) -join "`n"
$m = [regex]::Matches($src, '(?s)[`*\s]*Art/Apparel/([\w\-]+_(?:south|north|east)\.svg)[`*\s]*\r?\n\s*```(?:svg|xml)?\s*\r?\n(.*?)```')
Write-Output "Found $($m.Count) apparel SVG blocks"

$saved = 0
foreach ($match in $m) {
    $filename = $match.Groups[1].Value
    $svg = $match.Groups[2].Value.Trim()
    if ($svg -notmatch '^<svg' -and $svg -notmatch '^<\?xml') {
        Write-Warning "Skipping $filename (invalid SVG content)"
        continue
    }
    $targetPath = Join-Path $outDir $filename
    [IO.File]::WriteAllText($targetPath, $svg, $u)
    Write-Output "Extracted: $filename"
    $saved++
}

Write-Output "Extracted $saved SVG files to $outDir"
