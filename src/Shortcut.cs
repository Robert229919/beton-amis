using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BetonAmis
{
    using static Lang;

    [Flags]
    internal enum Modifiers { Aucun = 0, Ctrl = 1, Maj = 2, Alt = 4 }

    /// <summary>Touche ou raccourci qui ouvre le panneau, choisi en jeu.</summary>
    internal partial class Coop
    {
        private bool rebinding;

        private static Modifiers Held(Keyboard k)
        {
            var held = Modifiers.Aucun;
            if (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed) held |= Modifiers.Ctrl;
            if (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed) held |= Modifiers.Maj;
            if (k.leftAltKey.isPressed || k.rightAltKey.isPressed) held |= Modifiers.Alt;
            return held;
        }

        // Les modificateurs en trop sont ignorés : la touche marche aussi en courant (Maj enfoncée).
        private static bool PanelShortcutPressed(Keyboard k) =>
            k[Plugin.PanelKey.Value].wasPressedThisFrame &&
            (Held(k) & Plugin.PanelModifiers.Value) == Plugin.PanelModifiers.Value;

        /// <summary>Nom affiché, selon la disposition du clavier (AZERTY compris).</summary>
        private static string ShortcutName()
        {
            var name = "";
            var mods = Plugin.PanelModifiers.Value;
            if ((mods & Modifiers.Ctrl) != 0) name += "CTRL + ";
            if ((mods & Modifiers.Maj) != 0) name += L("MAJ + ", "SHIFT + ");
            if ((mods & Modifiers.Alt) != 0) name += "ALT + ";
            var keyboard = Keyboard.current;
            var key = keyboard != null ? keyboard[Plugin.PanelKey.Value].displayName : Plugin.PanelKey.Value.ToString();
            return name + key.ToUpperInvariant();
        }

        private static bool IsModifier(Key key) =>
            key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift ||
            key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftMeta || key == Key.RightMeta;

        private void CaptureShortcut(Keyboard k)
        {
            if (k.escapeKey.wasPressedThisFrame)
            {
                rebinding = false;
                return;
            }
            foreach (KeyControl control in k.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame || IsModifier(control.keyCode)) continue;
                var mods = Held(k);
                // La touche du chat seule est déjà prise.
                if (control.keyCode == Plugin.ChatKey.Value && mods == Modifiers.Aucun)
                {
                    status = L("Cette touche sert déjà au chat.", "This key is already used by the chat.");
                    return;
                }
                Plugin.PanelKey.Value = control.keyCode;
                Plugin.PanelModifiers.Value = mods;
                status = L("Nouveau raccourci : ", "New shortcut: ") + ShortcutName();
                rebinding = false;
                return;
            }
        }
    }
}
