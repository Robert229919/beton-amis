# Compile le mod pour BepInEx et pour MelonLoader. Le jeu doit être fermé pour y copier la version BepInEx.
#   -Melon : dossier contenant MelonLoader\net35 (celui d'un jeu où MelonLoader est installé, ou le zip MelonLoader.x64 extrait).
param(
    [string]$Jeu = 'C:\Program Files (x86)\Steam\steamapps\common\BETON BRUTAL',
    [string]$Melon = ''
)
$ErrorActionPreference = 'Stop'

$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Select-Object -Last 1
$sortie = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $sortie | Out-Null

# Les dll natives du dossier Managed sont écartées.
$jeuRefs = Get-ChildItem "$Jeu\BetonBrutal_Data\Managed\*.dll" | Where-Object {
    try { [Reflection.AssemblyName]::GetAssemblyName($_.FullName) | Out-Null; $true } catch { $false }
}
$commun = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName

function Compiler($nom, $refs, $entree) {
    $options = @('-nologo', '-target:library', '-nostdlib', '-optimize', "-out:$sortie\$nom")
    $options += ($jeuRefs + $refs) | ForEach-Object { "-r:$($_.FullName)" }
    $options += $commun
    $options += "$PSScriptRoot\src\chargeurs\$entree"
    & dotnet $csc.FullName @options
    if ($LASTEXITCODE -ne 0) { throw "La compilation de $nom a échoué." }
    "$nom compilé."
}

# BepInEx
if (Test-Path "$Jeu\BepInEx\core\BepInEx.dll") {
    Compiler 'BetonAmis.dll' (Get-Item "$Jeu\BepInEx\core\BepInEx.dll", "$Jeu\BepInEx\core\0Harmony.dll") 'BepInEx.cs'
    New-Item -ItemType Directory -Force "$Jeu\BepInEx\plugins" | Out-Null
    Copy-Item "$sortie\BetonAmis.dll" "$Jeu\BepInEx\plugins\" -Force
    'Version BepInEx installée dans le jeu.'
} else { 'BepInEx absent du jeu : version BepInEx ignorée.' }

# MelonLoader
if (-not $Melon) {
    foreach ($c in @("$Jeu", "$env:TEMP\melon")) { if (Test-Path "$c\MelonLoader\net35\MelonLoader.dll") { $Melon = $c; break } }
}
if ($Melon -and (Test-Path "$Melon\MelonLoader\net35\MelonLoader.dll")) {
    Compiler 'BetonAmis-MelonLoader.dll' (Get-Item "$Melon\MelonLoader\net35\MelonLoader.dll", "$Melon\MelonLoader\net35\0Harmony.dll") 'MelonLoader.cs'
} else { 'MelonLoader introuvable (option -Melon) : version MelonLoader ignorée.' }
