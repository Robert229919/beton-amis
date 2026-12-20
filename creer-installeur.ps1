# Fabrique BetonAmis.exe, qui installe ou désinstalle (après compiler.ps1).
# -Chargeur : dossier où BepInEx_win_x64 a été décompressé. Par défaut, le zip BetonAmis.zip est réutilisé.
param([string]$Chargeur)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$sortie = Join-Path $PSScriptRoot 'a-envoyer'
$build = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $sortie, $build | Out-Null

# Contenu installé : BepInEx + le mod à jour.
$zip = Join-Path $PSScriptRoot 'BetonAmis.zip'
if ($Chargeur) {
    Compress-Archive -Path (Get-ChildItem $Chargeur -Force).FullName -DestinationPath $zip -Force
}
$archive = [IO.Compression.ZipFile]::Open($zip, 'Update')
try {
    foreach ($paire in @(
        @('BepInEx/plugins/BetonAmis.dll', "$build\BetonAmis.dll"),
        @('LISEZMOI-BetonAmis.txt', "$PSScriptRoot\LISEZMOI.txt"),
        @('BepInEx/LICENCES-TIERCES.txt', "$PSScriptRoot\LICENCES-TIERCES.txt"))) {
        @($archive.Entries | Where-Object { $_.FullName.Replace('\', '/') -eq $paire[0] }) | ForEach-Object { $_.Delete() }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $paire[1], $paire[0]) | Out-Null
    }
} finally { $archive.Dispose() }

$source = Join-Path $PSScriptRoot 'installeur\Installeur.cs'
$commun = '/nologo', '/target:winexe', '/optimize', '/codepage:65001',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll'

& $csc @commun "/resource:$zip,mod.zip" "/resource:$build\BetonAmis-MelonLoader.dll,melon.dll" "/out:$sortie\BetonAmis.exe" $source
if ($LASTEXITCODE -ne 0) { throw 'Installeur : échec.' }
Copy-Item "$build\BetonAmis.dll", "$build\BetonAmis-MelonLoader.dll" $sortie -Force
Get-ChildItem $sortie | ForEach-Object { '{0}  {1:N0} Ko' -f $_.Name, ($_.Length / 1KB) }
