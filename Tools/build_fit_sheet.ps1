# Builds fit_sheet.png previewing apparel overlaid on vanilla naked body templates
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $root "Tools\Build\GeminiNeonApparelArt"
New-Item -ItemType Directory -Force $outDir | Out-Null
$outPng = Join-Path $outDir "fit_sheet.png"

$defs = @(
    "TMM_Apparel_demon_infernal_trenchcoat",
    "TMM_Apparel_angel_vessel_trenchcoat",
    "TMM_Apparel_bos_t60_power_armor",
    "TMM_Apparel_enclave_x01_power_armor",
    "TMM_Apparel_bos_t60_helmet",
    "TMM_Apparel_minutemen_tricorn_hat"
)

$bodies = @("Male", "Female", "Thin", "Hulk", "Fat")

$cellSize = 256
$headerHeight = 50
$cols = 1 + $bodies.Count
$rows = $defs.Count

$width = $cols * $cellSize
$height = $headerHeight + ($rows * $cellSize)

$bmp = New-Object Drawing.Bitmap $width, $height
$g = [Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAlias

# Background
$bgBrush = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(30, 34, 43))
$g.FillRectangle($bgBrush, 0, 0, $width, $height)

# Fonts & Brushes
$headerFont = New-Object Drawing.Font ("Segoe UI", 14, [Drawing.FontStyle]::Bold)
$labelFont = New-Object Drawing.Font ("Segoe UI", 10, [Drawing.FontStyle]::Regular)
$defFont = New-Object Drawing.Font ("Segoe UI", 11, [Drawing.FontStyle]::Bold)
$textBrush = New-Object Drawing.SolidBrush ([Drawing.Color]::White)
$subTextBrush = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(180, 190, 205))
$gridPen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(55, 62, 75), 1)

# Header
$g.DrawString("Item (Icon)", $headerFont, $textBrush, 20, 15)
for ($b = 0; $b -lt $bodies.Count; $b++) {
    $x = ($b + 1) * $cellSize
    $g.DrawString($bodies[$b], $headerFont, $textBrush, ($x + 90), 15)
}
$g.DrawLine($gridPen, 0, $headerHeight, $width, $headerHeight)

for ($r = 0; $r -lt $defs.Count; $r++) {
    $def = $defs[$r]
    $y = $headerHeight + ($r * $cellSize)

    # Grid line
    $g.DrawLine($gridPen, 0, ($y + $cellSize), $width, ($y + $cellSize))

    # Col 0: Item Icon + DefName
    $iconPath = Join-Path $root "Textures\Things\Item\TMM\Apparel\$def.png"
    if (Test-Path $iconPath) {
        $iconImg = [Drawing.Image]::FromFile($iconPath)
        $iconX = 20
        $iconY = $y + 30
        $g.DrawImage($iconImg, $iconX, $iconY, 192, 192)
        $iconImg.Dispose()
    }
    $cleanName = $def -replace '^TMM_Apparel_', ''
    $g.DrawString($cleanName, $defFont, $textBrush, 15, ($y + 10))

    # Col 1..5: Body types
    for ($b = 0; $b -lt $bodies.Count; $b++) {
        $body = $bodies[$b]
        $x = ($b + 1) * $cellSize

        $g.DrawLine($gridPen, $x, $headerHeight, $x, $height)

        # Draw naked body template
        $tmplPath = Join-Path $root "Tools\Build\ArtTemplates\Naked_${body}_south.png"
        if (Test-Path $tmplPath) {
            $tmplImg = [Drawing.Image]::FromFile($tmplPath)
            $g.DrawImage($tmplImg, $x, $y, $cellSize, $cellSize)
            $tmplImg.Dispose()
        }

        # Draw worn apparel
        $appPath = Join-Path $root "Textures\Things\Pawn\Humanlike\Apparel\TMM\$def\${def}_${body}_south.png"
        if (!(Test-Path $appPath)) {
            $appPath = Join-Path $root "Textures\Things\Pawn\Humanlike\Apparel\TMM\$def\${def}_south.png"
        }
        if (Test-Path $appPath) {
            $appImg = [Drawing.Image]::FromFile($appPath)
            $g.DrawImage($appImg, $x, $y, $cellSize, $cellSize)
            $appImg.Dispose()
        }

        $g.DrawString("$cleanName ($body)", $labelFont, $subTextBrush, ($x + 10), ($y + $cellSize - 25))
    }
}

$bmp.Save($outPng, [Drawing.Imaging.ImageFormat]::Png)
Write-Output "Saved preview sheet: $outPng (${width}x${height})"

$outDir2 = Join-Path $root "Tools\Build\GeminiNeonApparelArt2"
New-Item -ItemType Directory -Force $outDir2 | Out-Null
$outPng2 = Join-Path $outDir2 "fit_sheet.png"
$bmp.Save($outPng2, [Drawing.Imaging.ImageFormat]::Png)
Write-Output "Saved preview sheet: $outPng2 (${width}x${height})"

$g.Dispose()
$bmp.Dispose()
