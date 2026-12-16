# Compile le mod et le copie dans le jeu. Le jeu doit être fermé.
param([string]$Jeu = 'C:\Program Files (x86)\Steam\steamapps\common\BETON BRUTAL')
$ErrorActionPreference = 'Stop'

$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Select-Object -Last 1
$sortie = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $sortie | Out-Null

# Les dll natives du dossier Managed sont écartées.
$refs = Get-ChildItem "$Jeu\BetonBrutal_Data\Managed\*.dll" | Where-Object {
    try { [Reflection.AssemblyName]::GetAssemblyName($_.FullName) | Out-Null; $true } catch { $false }
}
$refs += Get-Item "$Jeu\BepInEx\core\BepInEx.dll", "$Jeu\BepInEx\core\0Harmony.dll"

$options = @('-nologo', '-target:library', '-nostdlib', '-optimize', "-out:$sortie\BetonAmis.dll")
$options += $refs | ForEach-Object { "-r:$($_.FullName)" }
$options += Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object FullName

& dotnet $csc.FullName @options
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }

New-Item -ItemType Directory -Force "$Jeu\BepInEx\plugins" | Out-Null
Copy-Item "$sortie\BetonAmis.dll" "$Jeu\BepInEx\plugins\" -Force
"Mod compilé et installé."
