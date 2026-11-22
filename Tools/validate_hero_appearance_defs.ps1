# Validates all defName references in HeroAppearance_Core.xml and HeroAppearance_DLC.xml
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$gameData = Join-Path (Split-Path -Parent (Split-Path -Parent $root)) 'Data'
$knownHairs = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$knownBeards = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$knownHeads = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$knownBodies = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$knownTattoos = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$knownHeroes = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

# Special built-in values
$knownBeards.Add("NoBeard") | Out-Null
$knownTattoos.Add("NoTattoo") | Out-Null

# Scan all XML in Data and Mod
$allXmls = @()
if (Test-Path $gameData) {
    $allXmls += Get-ChildItem -Path $gameData -Recurse -Filter '*.xml' | Select-Object -ExpandProperty FullName
}
$allXmls += Get-ChildItem -Path (Join-Path $root 'Defs') -Recurse -Filter '*.xml' | Select-Object -ExpandProperty FullName

Write-Output "Scanning $($allXmls.Count) XML files for Def definitions..."

foreach ($f in $allXmls) {
    try {
        $content = [IO.File]::ReadAllText($f, [Text.Encoding]::UTF8)
        # Fast regex matching for Def definitions
        $matches = [regex]::Matches($content, '<(HairDef|BeardDef|HeadTypeDef|BodyTypeDef|TattooDef|TurboMegaMod\.HeroDef|HeroDef)(?:\s+[^>]*)?>\s*<defName>([^<]+)</defName>')
        foreach ($m in $matches) {
            $tag = $m.Groups[1].Value
            $name = $m.Groups[2].Value.Trim()
            switch ($tag) {
                'HairDef' { $knownHairs.Add($name) | Out-Null }
                'BeardDef' { $knownBeards.Add($name) | Out-Null }
                'HeadTypeDef' { $knownHeads.Add($name) | Out-Null }
                'BodyTypeDef' { $knownBodies.Add($name) | Out-Null }
                'TattooDef' { $knownTattoos.Add($name) | Out-Null }
                { $_ -like '*HeroDef' } { $knownHeroes.Add($name) | Out-Null }
            }
        }
    } catch {
        # ignore parse errors in random files
    }
}

Write-Output "Found: $($knownHairs.Count) Hairs, $($knownBeards.Count) Beards, $($knownHeads.Count) Heads, $($knownBodies.Count) Bodies, $($knownTattoos.Count) Tattoos, $($knownHeroes.Count) Heroes."

# Now validate HeroAppearance_Core.xml and HeroAppearance_DLC.xml
$patchFiles = @('Patches/HeroAppearance_Core.xml', 'Patches/HeroAppearance_DLC.xml')
$errors = [System.Collections.Generic.List[string]]::new()

foreach ($pf in $patchFiles) {
    $p = Join-Path $root $pf
    if (!(Test-Path $p)) {
        $errors.Add("Missing patch file: $pf")
        continue
    }
    [xml]$xml = [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8)
    foreach ($op in $xml.Patch.Operation) {
        $xpath = $op.xpath
        if ($xpath -match 'defName="([^"]+)"') {
            $heroDef = $matches[1]
            if (!$knownHeroes.Contains($heroDef)) {
                $errors.Add("[$pf] Unknown hero def: $heroDef")
            }
        }
        
        $val = $op.value
        if ($null -ne $val) {
            # Check appearance node or direct nodes
            $app = if ($null -ne $val.appearance) { $val.appearance } else { $val }
            
            if ($null -ne $app.hair) {
                $h = $app.hair.Trim()
                if (!$knownHairs.Contains($h)) { $errors.Add("[$pf ($heroDef)] Unknown hair: $h") }
            }
            if ($null -ne $app.beard) {
                $b = $app.beard.Trim()
                if (!$knownBeards.Contains($b)) { $errors.Add("[$pf ($heroDef)] Unknown beard: $b") }
            }
            if ($null -ne $app.headType) {
                $hd = $app.headType.Trim()
                if (!$knownHeads.Contains($hd)) { $errors.Add("[$pf ($heroDef)] Unknown headType: $hd") }
            }
            if ($null -ne $app.bodyType) {
                $bd = $app.bodyType.Trim()
                if (!$knownBodies.Contains($bd)) { $errors.Add("[$pf ($heroDef)] Unknown bodyType: $bd") }
            }
            if ($null -ne $app.faceTattoo) {
                $ft = $app.faceTattoo.Trim()
                if (!$knownTattoos.Contains($ft)) { $errors.Add("[$pf ($heroDef)] Unknown faceTattoo: $ft") }
            }
            if ($null -ne $app.bodyTattoo) {
                $bt = $app.bodyTattoo.Trim()
                if (!$knownTattoos.Contains($bt)) { $errors.Add("[$pf ($heroDef)] Unknown bodyTattoo: $bt") }
            }
        }
    }
}

if ($errors.Count -gt 0) {
    Write-Warning "=== Validation Errors Found ($($errors.Count)) ==="
    foreach ($err in $errors) {
        Write-Warning $err
    }
    throw "Def validation failed with $($errors.Count) errors."
} else {
    Write-Output "SUCCESS: All appearance defName references exist in vanilla or mod!"
}
