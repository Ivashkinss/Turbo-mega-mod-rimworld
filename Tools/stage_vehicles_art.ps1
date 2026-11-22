# Extracts vehicle and turret SVGs from markdown answer parts and rasterizes them
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$u = New-Object Text.UTF8Encoding $false

$stagedDir = Join-Path $root "Delegation\StoryContent\Vehicles\Art\Vehicles"
New-Item -ItemType Directory -Force $stagedDir | Out-Null

$parts = Get-ChildItem "Delegation\StoryContent\Vehicles\52_[5-8].md" | Sort-Object Name
$src = ($parts | ForEach-Object { [IO.File]::ReadAllText($_.FullName, [Text.Encoding]::UTF8) }) -join "`n"

$m = [regex]::Matches($src, '(?s)[`*\s]*Art/Vehicles/([\w\-]+(?:\.svg)?)[`*\s]*\r?\n\s*```(?:svg|xml)?\s*\r?\n(.*?)```')
Write-Output "Found $($m.Count) vehicle SVG blocks"

foreach ($match in $m) {
    $filename = $match.Groups[1].Value
    if ($filename -notmatch '\.svg$') { $filename += '.svg' }
    $svg = $match.Groups[2].Value.Trim()
    if ($svg -notmatch '^<svg' -and $svg -notmatch '^<\?xml') {
        Write-Warning "Skipping $filename (invalid SVG content)"
        continue
    }
    $targetPath = Join-Path $stagedDir $filename
    [IO.File]::WriteAllText($targetPath, $svg, $u)
    Write-Output "Extracted: $filename"
}

# Now rasterize
$svgFiles = Get-ChildItem $stagedDir -Filter *.svg
foreach ($sf in $svgFiles) {
    $name = $sf.BaseName
    if ($name -match '^TMM_Turret_') {
        # Turret
        $png = Join-Path $root "Textures\Things\Vehicles\TMM\Turrets\$name.png"
        & (Join-Path $PSScriptRoot 'svg_to_png.ps1') -Svg $sf.FullName -Png $png -Size 256
        Write-Output "Rasterized Turret: $png"
    } elseif ($name -match '^(TMM_Vehicle_\w+)_(north|south|east)$') {
        $veh = $Matches[1]
        $rot = $Matches[2]
        $png = Join-Path $root "Textures\Things\Vehicles\TMM\$veh\${veh}_$rot.png"
        & (Join-Path $PSScriptRoot 'svg_to_png.ps1') -Svg $sf.FullName -Png $png -Size 256
        Write-Output "Rasterized Vehicle: $png"
    } else {
        Write-Warning "Unrecognized SVG filename pattern: $name"
    }
}

# Also generate gizmo icons for FireMode_Burst and FireMode_Auto so UI has nice textures
$gizmoDir = Join-Path $root "Textures\UI\Gizmos"
New-Item -ItemType Directory -Force $gizmoDir | Out-Null
Add-Type -AssemblyName System.Drawing

function Make-GizmoIcon($path, $text) {
    $bmp = New-Object Drawing.Bitmap 64, 64
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.Clear([Drawing.Color]::FromArgb(40, 45, 55))
    $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(200, 210, 225), 2)
    $g.DrawRectangle($pen, 2, 2, 59, 59)
    $font = New-Object Drawing.Font ("Arial", 12, [Drawing.FontStyle]::Bold)
    $brush = New-Object Drawing.SolidBrush ([Drawing.Color]::White)
    $sf = New-Object Drawing.StringFormat
    $sf.Alignment = [Drawing.StringAlignment]::Center
    $sf.LineAlignment = [Drawing.StringAlignment]::Center
    $g.DrawString($text, $font, $brush, (New-Object Drawing.RectangleF 0, 0, 64, 64), $sf)
    $bmp.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Output "Created Gizmo Icon: $path"
}

Make-GizmoIcon (Join-Path $gizmoDir "FireMode_Burst.png") "3x"
Make-GizmoIcon (Join-Path $gizmoDir "FireMode_Auto.png") "AUTO"

Write-Output "Vehicle art extraction and rasterization complete!"
