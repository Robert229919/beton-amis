using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("1.5.0.0")]

namespace BetonAmis
{
    [BepInPlugin(Id, "Beton Amis", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "fr.betonamis.coop";
        public const string Version = "1.5.0";

        internal static ManualLogSource Log;
        internal static string Location;
        internal static ConfigEntry<UnityEngine.InputSystem.Key> PanelKey;
        internal static ConfigEntry<Modifiers> PanelModifiers;
        internal static ConfigEntry<UnityEngine.InputSystem.Key> ChatKey;

        /// <summary>Vrai après une téléportation au-dessus de la hauteur autorisée en entraînement.</summary>
        internal static bool HeightLimitLifted;

        /// <summary>Vrai tant que le panneau F1 est ouvert : le chrono est arrêté, comme dans la pause du jeu.</summary>
        internal static bool TimerPaused;

        private void Awake()
        {
            Log = Logger;
            Location = Info.Location;
            Lang.Load();
            PanelKey = Config.Bind("Touches", "Panneau", UnityEngine.InputSystem.Key.F1, "Ouvre le panneau multijoueur.");
            PanelModifiers = Config.Bind("Touches", "PanneauModificateurs", Modifiers.Aucun, "Ctrl, Maj ou Alt à tenir avec la touche du panneau.");
            ChatKey = Config.Bind("Touches", "Chat", UnityEngine.InputSystem.Key.T, "Ouvre le chat.");

            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);

            // Objet à part, caché, pour qu'aucun chargement de scène ne le détruise.
            var host = new GameObject("BetonAmis") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<Coop>();
            Log.LogInfo("Beton Amis " + Version + " chargé.");
        }
    }

    [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.UpdateTimer))]
    internal static class TimerPatch
    {
        private static bool Prefix() => !Plugin.TimerPaused;
    }

    // Le chronomètre de section du mode entraînement s'arrête lui aussi.
    [HarmonyPatch(typeof(PracticeGameMode), nameof(PracticeGameMode.OnUpdate))]
    internal static class PracticeTimerPatch
    {
        private static bool Prefix() => !Plugin.TimerPaused;
    }

    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.LimitPracticeHeight))]
    internal static class LimitPracticeHeightPatch
    {
        private static bool Prefix() => !Plugin.HeightLimitLifted;
    }
}
