using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BetonAmis
{
    /// <summary>
    /// Les menus du jeu (UI Toolkit) reçoivent les clics à travers notre interface : on pose dessus
    /// un voile invisible tant que le panneau ou le chat est ouvert.
    /// </summary>
    internal partial class Coop
    {
        private readonly List<VisualElement> shields = new List<VisualElement>();

        private void RaiseShields()
        {
            foreach (var document in FindObjectsOfType<UIDocument>())
            {
                var root = document.rootVisualElement;
                if (root == null) continue;
                var shield = root.Q("BetonAmisVoile");
                if (shield == null)
                {
                    shield = new VisualElement { name = "BetonAmisVoile", pickingMode = PickingMode.Position, focusable = true };
                    shield.style.position = Position.Absolute;
                    shield.style.left = shield.style.top = shield.style.right = shield.style.bottom = 0;
                    root.Add(shield);
                    shields.Add(shield);
                    // Le focus quitte le bouton du jeu, pour qu'Entrée ou Espace ne l'activent pas.
                    shield.Focus();
                }
                shield.BringToFront();
            }
        }

        private void DropShields()
        {
            foreach (var shield in shields) shield.RemoveFromHierarchy();
            shields.Clear();
        }
    }
}
