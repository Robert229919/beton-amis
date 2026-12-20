using System;
using MelonLoader;

[assembly: MelonInfo(typeof(BetonAmis.MelonEntry), "Beton Amis", BetonAmis.Plugin.Version, "Robert229919", "https://github.com/Robert229919/beton-amis")]

namespace BetonAmis
{
    /// <summary>Point d'entrée MelonLoader. Les correctifs Harmony sont appliqués par MelonLoader lui-même.</summary>
    public class MelonEntry : MelonMod
    {
        private MelonPreferences_Category category;

        public override void OnInitializeMelon()
        {
            var log = LoggerInstance;
            Plugin.Start(new Journal(m => log.Msg(m), m => log.Warning(m), m => log.Error(m)), MelonAssembly.Location, "MelonLoader", "BetonAmis-MelonLoader.dll");
            category = MelonPreferences.CreateCategory("BetonAmis", "Beton Amis");
            Plugin.PanelKey = Reglage("Panneau", UnityEngine.InputSystem.Key.F1, "Ouvre le panneau multijoueur.");
            Plugin.PanelModifiers = Reglage("PanneauModificateurs", Modifiers.Aucun, "Ctrl, Maj ou Alt à tenir avec la touche du panneau.");
            Plugin.ChatKey = Reglage("Chat", UnityEngine.InputSystem.Key.T, "Ouvre le chat.");
            Plugin.Launch();
        }

        // Stockée en texte : le fichier reste lisible, et une valeur inconnue retombe sur la valeur par défaut.
        private Setting<T> Reglage<T>(string name, T defaut, string description) where T : struct
        {
            var entry = category.CreateEntry<string>(name, defaut.ToString(), name, description);
            return new Setting<T>(
                () => { try { return (T)Enum.Parse(typeof(T), entry.Value); } catch (Exception) { return defaut; } },
                v => { entry.Value = v.ToString(); category.SaveToFile(false); });
        }
    }
}
