# Stages HeroAppearance assets from Delegation/StoryContent/HeroAppearance/55_*.md
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$srcDir = Join-Path $root 'Delegation/StoryContent/HeroAppearance'
$utf8 = New-Object System.Text.UTF8Encoding $false

Write-Output "=== 1. Extracting Patches/HeroAppearance_Core.xml ==="
$c1 = [IO.File]::ReadAllText((Join-Path $srcDir '55_1.md'), [Text.Encoding]::UTF8)
$c2 = [IO.File]::ReadAllText((Join-Path $srcDir '55_2.md'), [Text.Encoding]::UTF8)

# Match code block in 55_1.md
if ($c1 -match '(?s)```xml\r?\n(.*?)```') {
    $body1 = $matches[1].Trim()
} else { throw "Could not find xml block in 55_1.md" }

# Remove trailing continuation comment in body1
$body1 = [regex]::Replace($body1, '\s*<!-- Continuation in part 2.*?-->\s*$', '')

# Match code block in 55_2.md
if ($c2 -match '(?s)```xml\r?\n(.*?)```') {
    $body2 = $matches[1].Trim()
} else { throw "Could not find xml block in 55_2.md" }

# body2 starts with operations and ends with </Patch>
# Combine them
$combinedCore = $body1 + "`n`n" + $body2
[xml]$testXml1 = $combinedCore
Write-Output "Patches/HeroAppearance_Core.xml valid XML. Operations count: $($testXml1.Patch.Operation.Count)"
[IO.File]::WriteAllText((Join-Path $root 'Patches/HeroAppearance_Core.xml'), $combinedCore, $utf8)

Write-Output "=== 2. Extracting Patches/HeroAppearance_DLC.xml ==="
$c3 = [IO.File]::ReadAllText((Join-Path $srcDir '55_3.md'), [Text.Encoding]::UTF8)
if ($c3 -match '(?s)```xml\r?\n(.*?)```') {
    $dlcXml = $matches[1].Trim()
} else { throw "Could not find xml block in 55_3.md" }
[xml]$testXml2 = $dlcXml
Write-Output "Patches/HeroAppearance_DLC.xml valid XML. Operations count: $($testXml2.Patch.Operation.Count)"
[IO.File]::WriteAllText((Join-Path $root 'Patches/HeroAppearance_DLC.xml'), $dlcXml, $utf8)

Write-Output "=== 3. Extracting Defs/StyleItemDefs/Hairs_TMM.xml ==="
$c4 = [IO.File]::ReadAllText((Join-Path $srcDir '55_4.md'), [Text.Encoding]::UTF8)
if ($c4 -match '(?s)`Defs/StyleItemDefs/Hairs_TMM\.xml`\r?\n\r?\n```xml\r?\n(.*?)```') {
    $hairsXml = $matches[1].Trim()
} else { throw "Could not find Hairs_TMM.xml in 55_4.md" }
[xml]$testXml3 = $hairsXml
New-Item -ItemType Directory -Force (Join-Path $root 'Defs/StyleItemDefs') | Out-Null
[IO.File]::WriteAllText((Join-Path $root 'Defs/StyleItemDefs/Hairs_TMM.xml'), $hairsXml, $utf8)
Write-Output "Defs/StyleItemDefs/Hairs_TMM.xml saved."

Write-Output "=== 4. Extracting Defs/StyleItemDefs/Tattoos_TMM.xml and Translations ==="
$c5 = [IO.File]::ReadAllText((Join-Path $srcDir '55_5.md'), [Text.Encoding]::UTF8)
if ($c5 -match '(?s)`Defs/StyleItemDefs/Tattoos_TMM\.xml`\r?\n\r?\n```xml\r?\n(.*?)```') {
    $tattoosXml = $matches[1].Trim()
} else { throw "Could not find Tattoos_TMM.xml in 55_5.md" }
[xml]$testXml4 = $tattoosXml
[IO.File]::WriteAllText((Join-Path $root 'Defs/StyleItemDefs/Tattoos_TMM.xml'), $tattoosXml, $utf8)
Write-Output "Defs/StyleItemDefs/Tattoos_TMM.xml saved."

if ($c5 -match '(?s)`Languages/Russian/DefInjected/HairDef/Hairs_TMM\.xml`\r?\n\r?\n```xml\r?\n(.*?)```') {
    $ruHairXml = $matches[1].Trim()
    New-Item -ItemType Directory -Force (Join-Path $root 'Languages/Russian/DefInjected/HairDef') | Out-Null
    [IO.File]::WriteAllText((Join-Path $root 'Languages/Russian/DefInjected/HairDef/Hairs_TMM.xml'), $ruHairXml, $utf8)
    Write-Output "Languages/Russian/DefInjected/HairDef/Hairs_TMM.xml saved."
} else { throw "Could not find ru HairDef in 55_5.md" }

if ($c5 -match '(?s)`Languages/Russian/DefInjected/TattooDef/Tattoos_TMM\.xml`\r?\n\r?\n```xml\r?\n(.*?)```') {
    $ruTattooXml = $matches[1].Trim()
    New-Item -ItemType Directory -Force (Join-Path $root 'Languages/Russian/DefInjected/TattooDef') | Out-Null
    [IO.File]::WriteAllText((Join-Path $root 'Languages/Russian/DefInjected/TattooDef/Tattoos_TMM.xml'), $ruTattooXml, $utf8)
    Write-Output "Languages/Russian/DefInjected/TattooDef/Tattoos_TMM.xml saved."
} else { throw "Could not find ru TattooDef in 55_5.md" }

Write-Output "=== 5. Extracting and Rasterizing SVGs ==="
$tempSvgDir = Join-Path $env:TEMP ('tmm-hero-appearance-svg-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $tempSvgDir | Out-Null

$hairTexDir = Join-Path $root 'Textures/Things/Pawn/Humanlike/Hairs/TMM'
$tattooTexDir = Join-Path $root 'Textures/Things/Pawn/Humanlike/Tattoos/TMM'
New-Item -ItemType Directory -Force $hairTexDir | Out-Null
New-Item -ItemType Directory -Force $tattooTexDir | Out-Null

try {
    # Extract Hairs SVG from 55_4.md
    $hairMatches = [regex]::Matches($c4, '(?s)`Art/Hair/([A-Za-z0-9_]+\.svg)`\r?\n\r?\n```xml\r?\n(.*?)```')
    Write-Output "Found $($hairMatches.Count) hair SVGs"
    foreach ($m in $hairMatches) {
        $svgName = $m.Groups[1].Value
        $svgContent = $m.Groups[2].Value.Trim()
        $svgFile = Join-Path $tempSvgDir $svgName
        [IO.File]::WriteAllText($svgFile, $svgContent, $utf8)
        
        $baseName = [IO.Path]::GetFileNameWithoutExtension($svgName)
        $pngPath = Join-Path $hairTexDir ($baseName + '.png')
        Write-Output "Rasterizing $svgName -> $pngPath"
        & "$root/Tools/svg_to_png.ps1" -Svg $svgFile -Png $pngPath -Size 128
    }

    # Extract Tattoo SVG from 55_5.md
    $tattooMatches = [regex]::Matches($c5, '(?s)`Art/Tattoo/([A-Za-z0-9_]+\.svg)`\r?\n\r?\n```xml\r?\n(.*?)```')
    Write-Output "Found $($tattooMatches.Count) tattoo SVGs"
    foreach ($m in $tattooMatches) {
        $svgName = $m.Groups[1].Value
        $svgContent = $m.Groups[2].Value.Trim()
        $svgFile = Join-Path $tempSvgDir $svgName
        [IO.File]::WriteAllText($svgFile, $svgContent, $utf8)
        
        $baseName = [IO.Path]::GetFileNameWithoutExtension($svgName)
        $pngPath = Join-Path $tattooTexDir ($baseName + '.png')
        Write-Output "Rasterizing $svgName -> $pngPath"
        & "$root/Tools/svg_to_png.ps1" -Svg $svgFile -Png $pngPath -Size 128
    }
} finally {
    Remove-Item -Recurse -Force $tempSvgDir -ErrorAction SilentlyContinue
}

Write-Output "=== 6. Validating Def References ==="
$checkScript = Join-Path $root 'Tools/validate_hero_appearance_defs.ps1'
if (Test-Path $checkScript) {
    & $checkScript
}
Write-Output "=== Stage Hero Appearance Complete ==="
