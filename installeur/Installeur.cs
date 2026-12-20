// Beton Amis : un seul programme qui installe le mod, le met à jour ou le retire selon ce qu'il trouve.
// Écrit en C# 5 pour le compilateur fourni avec Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Beton Amis")]
[assembly: AssemblyProduct("Beton Amis")]
[assembly: AssemblyVersion("1.7.0.0")]

static class Programme
{
    const string NomDuJeu = "BETON BRUTAL";
    const string Executable = "BetonBrutal.exe";
    // Deux chargeurs possibles : BepInEx (installé par ce programme) ou MelonLoader (déjà présent chez le joueur).
    const string Plugin = @"BepInEx\plugins\BetonAmis.dll";
    const string PluginMelon = @"Mods\BetonAmis-MelonLoader.dll";
    const string NomCopie = "BetonAmis.exe";
    const string FichierLangue = @"BepInEx\plugins\BetonAmis.lang"; // lu par le mod
    const string FichierLangueMelon = @"Mods\BetonAmis.lang";

    static bool anglais;

    static string L(string fr, string en) { return anglais ? en : fr; }

    /// <summary>MelonLoader est-il en place dans ce jeu, sans BepInEx ? Dans ce cas le mod va dans le dossier Mods.</summary>
    static bool UtiliseMelon(string dossier)
    {
        if (string.IsNullOrEmpty(dossier)) return false;
        bool melon = File.Exists(Path.Combine(dossier, @"MelonLoader\net35\MelonLoader.dll")) || File.Exists(Path.Combine(dossier, @"MelonLoader\net6\MelonLoader.dll"));
        bool bepinex = File.Exists(Path.Combine(dossier, @"BepInEx\core\BepInEx.dll"));
        return melon && !bepinex;
    }

    /// <summary>Le fichier de langue de la version installée (BepInEx par défaut).</summary>
    static string CheminLangue(string dossier)
    {
        bool melon = File.Exists(Path.Combine(dossier, PluginMelon)) && !File.Exists(Path.Combine(dossier, Plugin));
        return Path.Combine(dossier, melon ? FichierLangueMelon : FichierLangue);
    }

    /// <summary>La langue déjà choisie pour ce jeu, sinon celle de Windows.</summary>
    static bool LangueAnglaise(string dossier)
    {
        if (!string.IsNullOrEmpty(dossier) && File.Exists(CheminLangue(dossier)))
            return File.ReadAllText(CheminLangue(dossier)).Trim() == "en";
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "fr";
    }

    static void EcrireLangue(string dossier)
    {
        File.WriteAllText(CheminLangue(dossier), anglais ? "en" : "fr");
    }

    static readonly Color Jaune = Color.FromArgb(245, 197, 24);
    static readonly Color Noir = Color.FromArgb(21, 21, 21);
    static readonly Color Creme = Color.FromArgb(242, 238, 226);

    [STAThread]
    static int Main(string[] args)
    {
        // Options pour les essais : /dossier <chemin> /silencieux [/installer|/desinstaller] /journal <fichier> /capture <image>
        string dossier = null, journal = null, capture = null, voulu = null, langue = null;
        bool silencieux = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "/dossier" && i + 1 < args.Length) dossier = args[++i];
            else if (args[i] == "/journal" && i + 1 < args.Length) journal = args[++i];
            else if (args[i] == "/capture" && i + 1 < args.Length) capture = args[++i];
            else if (args[i] == "/langue" && i + 1 < args.Length) langue = args[++i];
            else if (args[i] == "/silencieux") silencieux = true;
            else if (args[i] == "/installer" || args[i] == "/desinstaller") voulu = args[i];
        }
        if (dossier == null)
        {
            // La copie posée dans le dossier du jeu agit sur ce dossier.
            string ici = AppDomain.CurrentDomain.BaseDirectory;
            dossier = File.Exists(Path.Combine(ici, Executable)) ? ici : TrouverJeu();
        }

        anglais = langue != null ? langue == "en" : LangueAnglaise(dossier);

        if (silencieux)
        {
            string resultat;
            bool retirer = voulu == null ? EstInstalle(dossier) : voulu == "/desinstaller";
            bool ok = Executer(dossier, retirer, out resultat);
            if (journal != null) File.WriteAllText(journal, (ok ? "OK " : "ECHEC ") + dossier + Environment.NewLine + resultat);
            return ok ? 0 : 1;
        }

        Application.EnableVisualStyles();
        Form fenetre = Fenetre(dossier);
        if (capture != null)
        {
            fenetre.Show();
            Application.DoEvents();
            using (var image = new Bitmap(fenetre.Width, fenetre.Height))
            {
                fenetre.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                image.Save(capture);
            }
            return 0;
        }
        Application.Run(fenetre);
        return 0;
    }

    static Form Fenetre(string dossier)
    {
        var f = new Form
        {
            Text = "Beton Amis",
            ClientSize = new Size(560, 250), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Noir, ForeColor = Creme, Font = new Font("Segoe UI", 10f), AutoScaleMode = AutoScaleMode.Dpi,
        };
        var bande = new Panel { Bounds = new Rectangle(0, 0, 560, 10), BackColor = Jaune };
        var titre = new Label
        {
            Text = "BETON AMIS", Bounds = new Rectangle(20, 22, 320, 44), ForeColor = Jaune,
            Font = new Font("Bahnschrift Condensed", 24f, FontStyle.Bold),
        };
        var explication = new Label
        {
            Bounds = new Rectangle(20, 70, 520, 24),
        };
        var chemin = new TextBox
        {
            Text = dossier ?? "", ReadOnly = true, TabStop = false, Bounds = new Rectangle(20, 100, 410, 26),
            BackColor = Color.FromArgb(36, 36, 36), ForeColor = Creme, BorderStyle = BorderStyle.FixedSingle,
        };
        var parcourir = Bouton("", new Rectangle(440, 98, 100, 30), false);
        var francais = Bouton("Français", new Rectangle(352, 30, 92, 30), false);
        var english = Bouton("English", new Rectangle(448, 30, 92, 30), false);
        var etat = new Label { Bounds = new Rectangle(20, 134, 520, 54) };
        var principal = Bouton("", new Rectangle(20, 194, 520, 40), true);
        var miseAJour = Bouton("", new Rectangle(370, 194, 170, 40), false);

        // Après une action réussie, le bouton principal ne fait plus que fermer le programme.
        bool termine = false;

        // Les boutons suivent ce qui est réellement présent dans le dossier choisi.
        Action actualiser = delegate
        {
            termine = false;
            string jeu = chemin.Text;
            bool trouve = jeu.Length > 0 && File.Exists(Path.Combine(jeu, Executable));
            bool installe = trouve && EstInstalle(jeu);
            bool ancien = installe && !AJour(jeu);
            explication.Text = L("Mod multijoueur entre amis pour BETON BRUTAL (projet amateur, non officiel).",
                "Multiplayer mod to play BETON BRUTAL with friends (unofficial fan project).");
            parcourir.Text = L("Parcourir...", "Browse...");
            miseAJour.Text = L("Mettre à jour", "Update");
            francais.ForeColor = anglais ? Creme : Jaune;
            english.ForeColor = anglais ? Jaune : Creme;
            francais.FlatAppearance.BorderColor = anglais ? Color.Gray : Jaune;
            english.FlatAppearance.BorderColor = anglais ? Jaune : Color.Gray;
            principal.Text = installe ? L("Désinstaller", "Uninstall") : L("Installer", "Install");
            principal.Width = ancien ? 340 : 520;
            principal.Enabled = trouve;
            miseAJour.Visible = ancien;
            etat.ForeColor = Creme;
            etat.Text = !trouve ? L("Jeu introuvable : clique sur Parcourir et choisis le dossier de BETON BRUTAL.", "Game not found: click Browse and pick the BETON BRUTAL folder.")
                : ancien ? L("Une autre version du mod est installée.", "Another version of the mod is installed.")
                : installe ? L("Le mod est installé.", "The mod is installed.") : L("Jeu trouvé, le mod n'est pas installé.", "Game found, the mod is not installed.");
        };
        Action<bool> lancer = delegate(bool retirer)
        {
            string resultat;
            bool ok = Executer(chemin.Text, retirer, out resultat);
            actualiser();
            etat.ForeColor = ok ? Color.FromArgb(120, 224, 140) : Color.FromArgb(255, 120, 100);
            etat.Text = resultat;
            if (!ok) return;
            termine = true;
            principal.Text = L("Terminer", "Finish");
            principal.Width = 520;
            miseAJour.Visible = false;
        };

        // Le choix vaut pour ce programme et pour le mod.
        Action<bool> choisirLangue = delegate(bool en)
        {
            anglais = en;
            bool fini = termine;
            string jeu = chemin.Text;
            bool installe = EstInstalle(jeu);
            if (installe)
            {
                try { EcrireLangue(jeu); }
                catch (Exception) { /* dossier protégé : la langue sera écrite à la prochaine installation */ }
            }
            actualiser();
            if (!fini) return;
            termine = true;
            principal.Text = L("Terminer", "Finish");
            principal.Width = 520;
            miseAJour.Visible = false;
            etat.Text = installe ? L("Le mod est installé.", "The mod is installed.") : L("Mod retiré.", "Mod removed.");
        };
        francais.Click += delegate { choisirLangue(false); };
        english.Click += delegate { choisirLangue(true); };

        parcourir.Click += delegate
        {
            using (var choix = new FolderBrowserDialog { Description = L("Choisis le dossier BETON BRUTAL (celui qui contient BetonBrutal.exe).", "Pick the BETON BRUTAL folder (the one containing BetonBrutal.exe).") })
            {
                if (choix.ShowDialog(f) == DialogResult.OK)
                {
                    chemin.Text = choix.SelectedPath;
                    actualiser();
                }
            }
        };
        principal.Click += delegate { if (termine) f.Close(); else lancer(EstInstalle(chemin.Text)); };
        miseAJour.Click += delegate { lancer(false); };

        f.Controls.AddRange(new Control[] { bande, titre, explication, chemin, parcourir, etat, principal, miseAJour, francais, english });
        francais.BringToFront();
        english.BringToFront();
        actualiser();
        return f;
    }

    static bool EstInstalle(string dossier)
    {
        return !string.IsNullOrEmpty(dossier) && (File.Exists(Path.Combine(dossier, Plugin)) || File.Exists(Path.Combine(dossier, PluginMelon)));
    }

    /// <summary>Le mod installé est-il au moins aussi récent que celui de ce programme ? (Il se met aussi à jour depuis le jeu.)</summary>
    static bool AJour(string dossier)
    {
        string fichier = File.Exists(Path.Combine(dossier, Plugin)) ? Plugin : PluginMelon;
        var installee = AssemblyName.GetAssemblyName(Path.GetFullPath(Path.Combine(dossier, fichier))).Version;
        return installee >= Assembly.GetExecutingAssembly().GetName().Version;
    }

    static Button Bouton(string texte, Rectangle zone, bool principal)
    {
        var b = new Button
        {
            Text = texte, Bounds = zone, FlatStyle = FlatStyle.Flat,
            BackColor = principal ? Jaune : Noir, ForeColor = principal ? Noir : Creme,
        };
        b.FlatAppearance.BorderColor = principal ? Jaune : Color.Gray;
        if (principal) b.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        return b;
    }

    // ---------------------------------------------------------------- Recherche du jeu

    static string TrouverJeu()
    {
        var bibliotheques = new List<string>();
        foreach (var cle in new[] {
            @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath" })
        {
            var parties = cle.Split('|');
            var steam = Registry.GetValue(parties[0], parties[1], null) as string;
            if (string.IsNullOrEmpty(steam)) continue;
            steam = steam.Replace('/', '\\');
            bibliotheques.Add(steam);
            var liste = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(liste)) continue;
            foreach (Match m in Regex.Matches(File.ReadAllText(liste), "\"path\"\\s+\"([^\"]+)\""))
                bibliotheques.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        foreach (var bibliotheque in bibliotheques)
        {
            var jeu = Path.Combine(bibliotheque, @"steamapps\common\" + NomDuJeu);
            if (File.Exists(Path.Combine(jeu, Executable))) return jeu;
        }
        return null;
    }

    // ---------------------------------------------------------------- Installation

    static bool Executer(string dossier, bool retirer, out string resultat)
    {
        try
        {
            if (string.IsNullOrEmpty(dossier) || !File.Exists(Path.Combine(dossier, Executable)))
            {
                resultat = L("Dossier du jeu introuvable.", "Game folder not found.");
                return false;
            }
            if (Process.GetProcessesByName("BetonBrutal").Length > 0)
            {
                resultat = L("Ferme BETON BRUTAL, puis réessaie.", "Close BETON BRUTAL, then try again.");
                return false;
            }
            resultat = retirer ? Retirer(dossier) : Installer(dossier);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            resultat = L("Windows refuse l'accès : clic droit sur ce programme, puis « Exécuter en tant qu'administrateur ».", "Windows denied access: right-click this program, then \"Run as administrator\".");
        }
        catch (Exception e)
        {
            resultat = L("Erreur : ", "Error: ") + e.Message;
        }
        return false;
    }

    /// <summary>MelonLoader est déjà là : seul le mod est posé dans Mods. Ce programme n'installe jamais MelonLoader.</summary>
    static string InstallerPourMelon(string dossier)
    {
        using (var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream("melon.dll"))
        {
            string cible = Path.Combine(dossier, PluginMelon);
            Directory.CreateDirectory(Path.GetDirectoryName(cible));
            using (var sortie = File.Create(cible)) flux.CopyTo(sortie);
        }
        EcrireLangue(dossier);
        string copie = Path.GetFullPath(Path.Combine(dossier, NomCopie));
        if (!copie.Equals(Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath, copie, true);
        return L("Mod installé pour MelonLoader. Lance le jeu : F1, ou le bouton « Beton Amis » en bas du menu.", "Mod installed for MelonLoader. Start the game: press F1, or the \"Beton Amis\" button at the bottom of the menu.");
    }

    static string Installer(string dossier)
    {
        if (UtiliseMelon(dossier)) return InstallerPourMelon(dossier);
        // Un chargeur BepInEx déjà en place (autres mods) est conservé tel quel.
        bool dejaLa = File.Exists(Path.Combine(dossier, @"BepInEx\core\BepInEx.dll")) && File.Exists(Path.Combine(dossier, "winhttp.dll"));
        using (var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream("mod.zip"))
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Read))
        {
            foreach (var entree in zip.Entries)
            {
                if (entree.Name.Length == 0) continue;
                string relatif = entree.FullName.Replace('/', '\\');
                if (dejaLa && !relatif.Equals(Plugin, StringComparison.OrdinalIgnoreCase)) continue;
                string cible = Path.Combine(dossier, relatif);
                Directory.CreateDirectory(Path.GetDirectoryName(cible));
                entree.ExtractToFile(cible, true);
            }
        }
        EcrireLangue(dossier);
        // Copie de ce programme dans le jeu, pour pouvoir désinstaller plus tard.
        string copie = Path.GetFullPath(Path.Combine(dossier, NomCopie));
        if (!copie.Equals(Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath, copie, true);
        return L("Mod installé. Lance le jeu : F1, ou le bouton « Beton Amis » en bas du menu.", "Mod installed. Start the game: press F1, or the \"Beton Amis\" button at the bottom of the menu.");
    }

    static string Retirer(string dossier)
    {
        // Version MelonLoader : on retire seulement le mod, MelonLoader reste en place.
        string melon = Path.Combine(dossier, PluginMelon);
        if (File.Exists(melon) || File.Exists(melon + ".old"))
        {
            bool etait = File.Exists(melon);
            File.Delete(melon);
            File.Delete(melon + ".old");
            string langueMelon = Path.Combine(dossier, FichierLangueMelon);
            if (File.Exists(langueMelon)) File.Delete(langueMelon);
            if (!File.Exists(Path.Combine(dossier, Plugin)))
            {
                SupprimerCopie(dossier);
                return etait ? L("Mod retiré. MelonLoader est conservé.", "Mod removed. MelonLoader is kept.") : L("Le mod n'était pas installé dans ce dossier.", "The mod was not installed in this folder.");
            }
        }
        string plugin = Path.Combine(dossier, Plugin);
        bool present = File.Exists(plugin);
        if (present) File.Delete(plugin);
        File.Delete(plugin + ".old");
        string langue = Path.Combine(dossier, FichierLangue);
        if (File.Exists(langue)) File.Delete(langue);

        string bepinex = Path.Combine(dossier, "BepInEx");
        bool autresMods = false;
        foreach (var sous in new[] { "plugins", "patchers" })
        {
            var chemin = Path.Combine(bepinex, sous);
            if (Directory.Exists(chemin) && Directory.GetFiles(chemin, "*.dll", SearchOption.AllDirectories).Length > 0) autresMods = true;
        }
        if (present && !autresMods)
        {
            Directory.Delete(bepinex, true);
            foreach (var nom in new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt", "LISEZMOI-BetonAmis.txt" })
            {
                var fichier = Path.Combine(dossier, nom);
                if (File.Exists(fichier)) File.Delete(fichier);
            }
        }
        SupprimerCopie(dossier);
        if (!present) return L("Le mod n'était pas installé dans ce dossier.", "The mod was not installed in this folder.");
        return autresMods ? L("Mod retiré. BepInEx est conservé car d'autres mods l'utilisent.", "Mod removed. BepInEx is kept because other mods use it.") : L("Mod retiré : le jeu est revenu à son état d'origine.", "Mod removed: the game is back to its original state.");
    }

    /// <summary>Efface la copie laissée dans le jeu, même si c'est elle qui tourne.</summary>
    static void SupprimerCopie(string dossier)
    {
        string copie = Path.GetFullPath(Path.Combine(dossier, NomCopie));
        if (!File.Exists(copie)) return;
        if (!copie.Equals(Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(copie);
            return;
        }
        AppDomain.CurrentDomain.ProcessExit += delegate
        {
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + copie + "\"")
            { CreateNoWindow = true, UseShellExecute = false });
        };
    }
}
