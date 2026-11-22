param([string]$Pattern = "*")
$root = Split-Path -Parent $PSScriptRoot
$harmony = [Reflection.Assembly]::LoadFrom((Join-Path $root 'Components/Harmony/1.6/Assemblies/0Harmony.dll'))
$read = $harmony.GetType('Mono.Cecil.AssemblyDefinition').GetMethod('ReadAssembly', [type[]]@([string]))
$asm = $read.Invoke($null, [object[]]@((Resolve-Path 'Components/VehicleFramework/1.6/Assemblies/Vehicles.dll').Path))
$asm.MainModule.Types | Where-Object { $_.FullName -like $Pattern } | Select-Object -ExpandProperty FullName
