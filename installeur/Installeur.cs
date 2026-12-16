// Beton Amis : un seul programme qui installe le mod, le met à jour ou le retire selon ce qu'il trouve.
// Écrit en C# 5 pour le compilateur fourni avec Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Beton Amis")]
[assembly: AssemblyProduct("Beton Amis")]
[assembly: AssemblyVersion("1.3.1.0")]

static class Programme
{
    const string NomDuJeu = "BETON BRUTAL";
    const string Executable = "BetonBrutal.exe";
    const string Plugin = @"BepInEx\plugins\BetonAmis.dll";
    const string NomCopie = "BetonAmis.exe";

    static readonly Color Jaune = Color.FromArgb(245, 197, 24);
    static readonly Color Noir = Color.FromArgb(21, 21, 21);
    static readonly Color Creme = Color.FromArgb(242, 238, 226);

    [STAThread]
    static int Main(string[] args)
    {
        // Options pour les essais : /dossier <chemin> /silencieux [/installer|/desinstaller] /journal <fichier> /capture <image>
        string dossier = null, journal = null, capture = null, voulu = null;
        bool silencieux = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "/dossier" && i + 1 < args.Length) dossier = args[++i];
            else if (args[i] == "/journal" && i + 1 < args.Length) journal = args[++i];
            else if (args[i] == "/capture" && i + 1 < args.Length) capture = args[++i];
            else if (args[i] == "/silencieux") silencieux = true;
            else if (args[i] == "/installer" || args[i] == "/desinstaller") voulu = args[i];
        }
        if (dossier == null)
        {
            // La copie posée dans le dossier du jeu agit sur ce dossier.
            string ici = AppDomain.CurrentDomain.BaseDirectory;
            dossier = File.Exists(Path.Combine(ici, Executable)) ? ici : TrouverJeu();
        }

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
            Text = "BETON AMIS", Bounds = new Rectangle(20, 22, 520, 44), ForeColor = Jaune,
            Font = new Font("Bahnschrift Condensed", 24f, FontStyle.Bold),
        };
        var explication = new Label
        {
            Text = "Mod multijoueur entre amis pour BETON BRUTAL (projet amateur, non officiel).",
            Bounds = new Rectangle(20, 70, 520, 24),
        };
        var chemin = new TextBox
        {
            Text = dossier ?? "", ReadOnly = true, TabStop = false, Bounds = new Rectangle(20, 100, 410, 26),
            BackColor = Color.FromArgb(36, 36, 36), ForeColor = Creme, BorderStyle = BorderStyle.FixedSingle,
        };
        var parcourir = Bouton("Parcourir...", new Rectangle(440, 98, 100, 30), false);
        var etat = new Label { Bounds = new Rectangle(20, 134, 520, 54) };
        var principal = Bouton("", new Rectangle(20, 194, 520, 40), true);
        var miseAJour = Bouton("Mettre à jour", new Rectangle(370, 194, 170, 40), false);

        // Les boutons suivent ce qui est réellement présent dans le dossier choisi.
        Action actualiser = delegate
        {
            string jeu = chemin.Text;
            bool trouve = jeu.Length > 0 && File.Exists(Path.Combine(jeu, Executable));
            bool installe = trouve && EstInstalle(jeu);
            bool ancien = installe && !AJour(jeu);
            principal.Text = installe ? "Désinstaller" : "Installer";
            principal.Width = ancien ? 340 : 520;
            principal.Enabled = trouve;
            miseAJour.Visible = ancien;
            etat.ForeColor = Creme;
            etat.Text = !trouve ? "Jeu introuvable : clique sur Parcourir et choisis le dossier de BETON BRUTAL."
                : ancien ? "Une autre version du mod est installée."
                : installe ? "Le mod est installé." : "Jeu trouvé, le mod n'est pas installé.";
        };
        Action<bool> lancer = delegate(bool retirer)
        {
            string resultat;
            bool ok = Executer(chemin.Text, retirer, out resultat);
            actualiser();
            etat.ForeColor = ok ? Color.FromArgb(120, 224, 140) : Color.FromArgb(255, 120, 100);
            etat.Text = resultat;
        };

        parcourir.Click += delegate
        {
            using (var choix = new FolderBrowserDialog { Description = "Choisis le dossier BETON BRUTAL (celui qui contient BetonBrutal.exe)." })
            {
                if (choix.ShowDialog(f) == DialogResult.OK)
                {
                    chemin.Text = choix.SelectedPath;
                    actualiser();
                }
            }
        };
        principal.Click += delegate { lancer(EstInstalle(chemin.Text)); };
        miseAJour.Click += delegate { lancer(false); };

        f.Controls.AddRange(new Control[] { bande, titre, explication, chemin, parcourir, etat, principal, miseAJour });
        actualiser();
        return f;
    }

    static bool EstInstalle(string dossier)
    {
        return !string.IsNullOrEmpty(dossier) && File.Exists(Path.Combine(dossier, Plugin));
    }

    /// <summary>Le mod installé est-il identique à celui que contient ce programme ?</summary>
    static bool AJour(string dossier)
    {
        using (var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream("mod.zip"))
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Read))
        {
            foreach (var entree in zip.Entries)
            {
                if (!entree.FullName.Replace('/', '\\').Equals(Plugin, StringComparison.OrdinalIgnoreCase)) continue;
                var contenu = new MemoryStream();
                using (var source = entree.Open()) source.CopyTo(contenu);
                return Convert.ToBase64String(contenu.ToArray()) == Convert.ToBase64String(File.ReadAllBytes(Path.Combine(dossier, Plugin)));
            }
        }
        return true;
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
                resultat = "Dossier du jeu introuvable.";
                return false;
            }
            if (Process.GetProcessesByName("BetonBrutal").Length > 0)
            {
                resultat = "Ferme BETON BRUTAL, puis réessaie.";
                return false;
            }
            resultat = retirer ? Retirer(dossier) : Installer(dossier);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            resultat = "Windows refuse l'accès : clic droit sur ce programme, puis « Exécuter en tant qu'administrateur ».";
        }
        catch (Exception e)
        {
            resultat = "Erreur : " + e.Message;
        }
        return false;
    }

    static string Installer(string dossier)
    {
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
        // Copie de ce programme dans le jeu, pour pouvoir désinstaller plus tard.
        string copie = Path.GetFullPath(Path.Combine(dossier, NomCopie));
        if (!copie.Equals(Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath, copie, true);
        return "Mod installé. Lance le jeu : F1, ou le bouton « Beton Amis » en bas du menu.";
    }

    static string Retirer(string dossier)
    {
        string plugin = Path.Combine(dossier, Plugin);
        bool present = File.Exists(plugin);
        if (present) File.Delete(plugin);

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
        if (!present) return "Le mod n'était pas installé dans ce dossier.";
        return autresMods ? "Mod retiré. BepInEx est conservé car d'autres mods l'utilisent." : "Mod retiré : le jeu est revenu à son état d'origine.";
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
