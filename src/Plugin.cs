using System;
using HarmonyLib;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.7.0.0")]

namespace BetonAmis
{
    /// <summary>Un réglage lu et écrit par le chargeur (BepInEx ou MelonLoader) : le reste du mod l'ignore.</summary>
    internal sealed class Setting<T>
    {
        private readonly Func<T> get;
        private readonly Action<T> set;
        public Setting(Func<T> get, Action<T> set) { this.get = get; this.set = set; }
        public T Value { get { return get(); } set { set(value); } }
    }

    /// <summary>Le journal du chargeur, sous un nom unique.</summary>
    internal sealed class Journal
    {
        private readonly Action<string> info, warning, error;
        public Journal(Action<string> info, Action<string> warning, Action<string> error) { this.info = info; this.warning = warning; this.error = error; }
        public void LogInfo(object message) { info(Convert.ToString(message)); }
        public void LogWarning(object message) { warning(Convert.ToString(message)); }
        public void LogError(object message) { error(Convert.ToString(message)); }
    }

    /// <summary>
    /// Tout ce qui est commun aux deux chargeurs. Le point d'entrée de chacun (dossier chargeurs) appelle Start.
    /// </summary>
    internal static class Plugin
    {
        public const string Id = "fr.betonamis.coop";
        public const string Version = "1.7.0";

        /// <summary>Nom du fichier à télécharger dans la release GitHub pour se mettre à jour.</summary>
        internal static string AssetName = "BetonAmis.dll";
        internal static string Loader = "BepInEx";

        internal static Journal Log;
        internal static string Location;
        internal static Setting<UnityEngine.InputSystem.Key> PanelKey;
        internal static Setting<Modifiers> PanelModifiers;
        internal static Setting<UnityEngine.InputSystem.Key> ChatKey;

        /// <summary>Vrai après une téléportation au-dessus de la hauteur autorisée en entraînement.</summary>
        internal static bool HeightLimitLifted;

        /// <summary>Vrai tant que le panneau F1 est ouvert : le chrono est arrêté, comme dans la pause du jeu.</summary>
        internal static bool TimerPaused;

        internal static void Start(Journal journal, string location, string loader, string assetName)
        {
            Log = journal;
            Location = location;
            Loader = loader;
            AssetName = assetName;
            Lang.Load();
        }

        /// <summary>À appeler une fois les réglages et les correctifs Harmony en place.</summary>
        internal static void Launch()
        {
            // Objet à part, caché, pour qu'aucun chargement de scène ne le détruise.
            var host = new GameObject("BetonAmis") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<Coop>();
            Log.LogInfo("Beton Amis " + Version + " chargé (" + Loader + ").");
        }
    }

    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.UpdateTimer))]
    internal static class TimerPatch
    {
        private static bool Prefix() { return !Plugin.TimerPaused; }
    }

    // Le chronomètre de section du mode entraînement s'arrête lui aussi.
    [HarmonyPatch(typeof(PracticeGameMode), nameof(PracticeGameMode.OnUpdate))]
    internal static class PracticeTimerPatch
    {
        private static bool Prefix() { return !Plugin.TimerPaused; }
    }

    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.LimitPracticeHeight))]
    internal static class LimitPracticeHeightPatch
    {
        private static bool Prefix() { return !Plugin.HeightLimitLifted; }
    }
}
