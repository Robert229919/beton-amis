# Beton Amis

> **Projet amateur, fait pour le fun, uniquement pour jouer entre amis.**
> Non officiel, non affilié aux créateurs de BETON BRUTAL ni à Valve. Aucune garantie : vous l'utilisez à vos risques, et l'auteur se désolidarise de tout problème, dans les limites permises par la loi. Lisez les [conditions d'utilisation](CONDITIONS.md) avant d'installer.

Un petit mod pour voir ses amis grimper sur la même carte de BETON BRUTAL.

## Ce qu'il fait

- Salon Steam avec invitation : pas de port à ouvrir ni d'adresse IP à donner.
- Personnage et pseudo de chaque ami, une couleur différente pour chacun (8 joueurs au plus).
- Jauge de la tour avec la hauteur de chacun, et chat.
- Téléportation vers un ami, en mode entraînement seulement : aucun temps n'est alors envoyé au classement.
- F1 ouvre le panneau et met votre chrono en pause, T ouvre le chat. La touche d'ouverture se change en jeu (touche seule ou avec Ctrl, Maj, Alt), et un bouton dans le menu ouvre aussi le panneau.

## Installation (Windows)

1. Téléchargez `BetonAmis.exe` depuis la page [Releases](../../releases/latest).
2. Fermez le jeu, lancez le programme, cliquez sur **Installer**.
3. Lancez le jeu et appuyez sur F1.

Relancer le programme permet de **désinstaller** (une copie est placée dans le dossier du jeu).

Le programme n'est pas signé : Windows peut afficher « Windows a protégé votre ordinateur » et un antivirus peut réagir à `winhttp.dll`, qui sert à charger le mod. Si vous avez un doute, ne l'exécutez pas : le code source est ici et vous pouvez le compiler vous-même.

## État du projet

Essayé en solo avec un « ami fictif ». **Pas encore essayé entre deux ordinateurs**, ni sur les cartes personnalisées ou BETON BATH.

Tout le monde doit avoir la même version du mod et être ami sur Steam.

## Compiler

Il faut le jeu, [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) décompressé dans le dossier du jeu, et le SDK .NET.

```powershell
.\compiler.ps1
```

```powershell
.\creer-installeur.ps1 -Chargeur <dossier où BepInEx a été décompressé seul>
```

## Licences

Code de Beton Amis : voir [CONDITIONS.md](CONDITIONS.md) (usage personnel et non commercial). Composants distribués avec le mod : [LICENCES-TIERCES.txt](LICENCES-TIERCES.txt).
