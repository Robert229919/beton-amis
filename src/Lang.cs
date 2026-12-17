using System;
using System.IO;
using UnityEngine;

namespace BetonAmis
{
    /// <summary>Français ou anglais, choisi à l'installation puis modifiable dans le panneau.</summary>
    internal static class Lang
    {
        public static bool English;

        // Écrit aussi par l'installeur : "fr" ou "en".
        private static string Choice => Path.Combine(Path.GetDirectoryName(Plugin.Location), "BetonAmis.lang");

        public static void Load()
        {
            English = Application.systemLanguage != SystemLanguage.French;
            try
            {
                if (File.Exists(Choice)) English = File.ReadAllText(Choice).Trim() == "en";
            }
            catch (Exception e) { Plugin.Log.LogWarning("Langue non lue : " + e.Message); }
        }

        public static void Toggle()
        {
            English = !English;
            try { File.WriteAllText(Choice, English ? "en" : "fr"); }
            catch (Exception e) { Plugin.Log.LogWarning("Langue non enregistrée : " + e.Message); }
        }

        public static string L(string fr, string en) => English ? en : fr;
    }
}
