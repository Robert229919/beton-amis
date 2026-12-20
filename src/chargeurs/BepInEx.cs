using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace BetonAmis
{
    /// <summary>Point d'entrée BepInEx.</summary>
    [BepInPlugin(Plugin.Id, "Beton Amis", Plugin.Version)]
    public class BepInExEntry : BaseUnityPlugin
    {
        private void Awake()
        {
            Plugin.Start(new Journal(Logger.LogInfo, Logger.LogWarning, Logger.LogError), Info.Location, "BepInEx", "BetonAmis.dll");
            Plugin.PanelKey = Reglage(Config.Bind("Touches", "Panneau", UnityEngine.InputSystem.Key.F1, "Ouvre le panneau multijoueur."));
            Plugin.PanelModifiers = Reglage(Config.Bind("Touches", "PanneauModificateurs", Modifiers.Aucun, "Ctrl, Maj ou Alt à tenir avec la touche du panneau."));
            Plugin.ChatKey = Reglage(Config.Bind("Touches", "Chat", UnityEngine.InputSystem.Key.T, "Ouvre le chat."));
            new Harmony(Plugin.Id).PatchAll(typeof(Plugin).Assembly);
            Plugin.Launch();
        }

        private static Setting<T> Reglage<T>(ConfigEntry<T> entry)
        {
            return new Setting<T>(() => entry.Value, v => entry.Value = v);
        }
    }
}
