# Beton Amis

**Grimpez BETON BRUTAL à plusieurs.** Ce petit mod vous montre vos amis sur la même carte, avec leur pseudo et leur couleur, à distance et sans rien configurer.

![Deux amis vus en jeu, dont un en mode scout](docs/jeu.jpg)

## Ce qu'on peut faire

- **Jouer ensemble** : invitation Steam, jusqu'à 8 joueurs, aucun port à ouvrir ni adresse IP à donner.
- **Se repérer** : personnage et pseudo de chacun, jauge de la tour avec les hauteurs, chat.
- **Partir en même temps** : « Repartir de zéro ensemble » remet tout le monde en bas avec le chrono à zéro, après accord de chacun.
- **Rejoindre un ami** : « Aller vers » vous téléporte à côté de lui.
- **Voir qui est en scout** : un ami en mode scout apparaît translucide.
- **Montrer un endroit** : clic molette, vos amis voient un repère à travers les murs et entendent un petit son.
- **Français ou anglais** : choix à l'installation, modifiable dans le panneau.
- **Rester à jour** : le mod prévient au lancement quand une nouvelle version existe et l'installe en un clic.

![Le panneau du mod](docs/panneau.jpg)

## Installer (Windows)

1. Téléchargez `BetonAmis.exe` sur la page [Releases](../../releases/latest).
2. Fermez le jeu, lancez le programme, cliquez sur **Installer**, puis **Terminer**.
3. Lancez le jeu.

Pour retirer le mod, relancez le programme (une copie est dans le dossier du jeu) et cliquez sur **Désinstaller**.

Le programme n'est pas signé : Windows peut afficher « Windows a protégé votre ordinateur » et un antivirus peut réagir à `winhttp.dll`, qui sert à charger le mod. En cas de doute, ne l'exécutez pas : tout le code est ici et vous pouvez le compiler vous-même.

## Jouer

1. Soyez amis sur Steam, avec la même version du mod.
2. Appuyez sur **F1** (ou cliquez sur « Beton Amis » en bas à gauche des menus).
3. L'un clique sur **Créer un salon**, puis **Inviter des amis**. Les autres acceptent.

| Action | Comment |
|---|---|
| Ouvrir le panneau (met votre chrono en pause) | F1, ou la touche de votre choix |
| Écrire dans le chat | T, puis Entrée |
| Montrer un endroit (ping) | Clic molette |
| Changer la touche du panneau | « Ouvrir avec... Changer » dans le panneau |

**Téléportation et classement.** Se téléporter fait passer votre partie en mode entraînement du jeu : son temps n'est jamais enregistré, ni sur votre PC ni au classement. Le mod vous prévient avant.

## État du projet

Les positions, pseudos et couleurs ont été essayés entre deux PC. Le départ ensemble, la téléportation et le mode scout n'ont été essayés qu'avec des joueurs simulés. Les cartes personnalisées et BETON BATH n'ont pas été essayés.

## Compiler

Il faut le jeu, [BepInEx 5.4.23.6 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) décompressé dans le dossier du jeu, et le SDK .NET.

```powershell
.\compiler.ps1
```

```powershell
.\creer-installeur.ps1 -Chargeur <dossier où BepInEx a été décompressé seul>
```

Licences des composants fournis : [LICENCES-TIERCES.txt](LICENCES-TIERCES.txt).

## In English

Unofficial mod to see your friends climbing the same BETON BRUTAL map: Steam invites, names and colours, chat, synchronised restart, middle-click pings, teleport (practice mode only) and one-click updates. The installer and the game interface are available in English. Download `BetonAmis.exe` from [Releases](../../releases/latest).

---

> **À savoir.** Projet amateur et gratuit, fait pour jouer entre amis. Il n'est ni officiel ni lié aux créateurs de BETON BRUTAL ou à Valve. Il est fourni sans garantie et vous l'utilisez sous votre responsabilité. Détails dans les [conditions d'utilisation](CONDITIONS.md).
