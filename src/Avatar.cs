using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BetonAmis
{
    /// <summary>Petit personnage d'un ami : corps, tête, visière (pour voir où il regarde) et pseudo.</summary>
    internal class Avatar
    {
        public static readonly Color[] Palette =
        {
            new Color(0.95f, 0.35f, 0.25f), new Color(0.20f, 0.60f, 1.00f), new Color(0.30f, 0.85f, 0.35f),
            new Color(1.00f, 0.82f, 0.15f), new Color(0.75f, 0.40f, 0.95f), new Color(1.00f, 0.55f, 0.10f),
            new Color(0.15f, 0.90f, 0.85f), new Color(1.00f, 0.45f, 0.75f),
        };

        private static bool shaderLogged;

        private readonly GameObject root;
        private readonly Transform body;
        private readonly Material material;
        private readonly Material dark;
        private readonly TextMeshPro plate;
        private Vector3 target;
        private float targetYaw;
        private bool placed;
        private int colorIndex = -1;
        private bool scouting;
        private readonly string name;
        private Material ghost, ghostDark;
        private Renderer visor;

        public Avatar(string name, float height)
        {
            this.name = name;
            root = new GameObject("BetonAmis_" + name);
            Object.DontDestroyOnLoad(root);
            body = new GameObject("Corps").transform;
            body.SetParent(root.transform, false);
            material = NewMaterial();

            float r = height * 0.18f;
            Part(PrimitiveType.Capsule, new Vector3(0f, height * 0.36f, 0f), new Vector3(r * 2f, height * 0.36f, r * 2f), material);
            Part(PrimitiveType.Sphere, new Vector3(0f, height * 0.85f, 0f), Vector3.one * height * 0.30f, material);
            dark = new Material(material);
            Paint(dark, new Color(0.05f, 0.05f, 0.07f));
            Part(PrimitiveType.Cube, new Vector3(0f, height * 0.87f, height * 0.13f), new Vector3(height * 0.20f, height * 0.07f, height * 0.06f), dark);
            var renderers = body.GetComponentsInChildren<Renderer>(true);
            visor = renderers[renderers.Length - 1];

            var ghost = GhostManager.Instance != null ? GhostManager.Instance.ghostPrefab : null;
            var source = ghost != null ? ghost.GetComponentInChildren<TextMeshPro>(true) : null;
            if (source != null)
            {
                var go = Object.Instantiate(source.gameObject, root.transform, false);
                go.SetActive(true);
                plate = go.GetComponent<TextMeshPro>();
                plate.enabled = true;
                plate.richText = false;
                plate.text = name;
                plate.transform.localPosition = new Vector3(0f, height + 0.35f, 0f);
            }
            else
            {
                Plugin.Log.LogWarning("Étiquette de pseudo introuvable dans le jeu.");
            }
            root.SetActive(false);
        }

        private void Part(PrimitiveType type, Vector3 position, Vector3 scale, Material mat)
        {
            var part = GameObject.CreatePrimitive(type);
            // Aucune collision : on ne doit ni pousser un ami ni marcher dessus.
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(body, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material NewMaterial()
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (!shaderLogged)
            {
                shaderLogged = true;
                Plugin.Log.LogInfo("Shader du personnage : " + (shader != null ? shader.name : "aucun"));
            }
            return new Material(shader);
        }

        private static void Paint(Material mat, Color color)
        {
            mat.color = color * 0.7f; // assombri : l'éclairage du jeu délave les teintes
            if (mat.HasProperty("_EmissionColor"))
            {
                // Un peu de lumière propre pour rester visible dans les zones sombres.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.05f);
            }
        }

        /// <summary>En mode scout, l'ami n'est qu'une caméra : on le montre translucide.</summary>
        private void Ghostly(bool on)
        {
            var renderers = body.GetComponentsInChildren<Renderer>(true);
            if (on && ghost == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) return;
                ghost = new Material(shader);
                ghostDark = new Material(shader) { color = new Color(0.05f, 0.05f, 0.07f, 0.45f) };
            }
            if (on) ghost.color = new Color(Palette[colorIndex].r, Palette[colorIndex].g, Palette[colorIndex].b, 0.28f);
            foreach (var renderer in renderers)
                renderer.sharedMaterial = renderer == visor ? (on ? ghostDark : dark) : (on ? ghost : material);
            if (plate != null) plate.text = on ? name + "  (scout)" : name;
        }

        public void Set(Vector3 feet, float yaw, int color, bool isScouting)
        {
            target = feet;
            targetYaw = yaw;
            if (color != colorIndex)
            {
                colorIndex = color;
                Paint(material, Palette[Mathf.Clamp(color, 0, Palette.Length - 1)]);
                if (scouting) Ghostly(true);
            }
            if (isScouting != scouting)
            {
                scouting = isScouting;
                Ghostly(isScouting);
            }
        }

        public void Tick(bool visible, Camera cam)
        {
            if (root == null) return;
            if (!visible)
            {
                if (root.activeSelf) root.SetActive(false);
                placed = false;
                return;
            }
            if (!root.activeSelf) root.SetActive(true);

            var t = root.transform;
            if (!placed || (target - t.position).sqrMagnitude > 100f)
            {
                t.position = target;
                body.rotation = Quaternion.Euler(0f, targetYaw, 0f);
                placed = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
                t.position = Vector3.Lerp(t.position, target, k);
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.Euler(0f, targetYaw, 0f), k);
            }

            if (plate != null && cam != null)
            {
                Vector3 toCam = cam.transform.position - plate.transform.position;
                float d = toCam.magnitude;
                if (d > 0.01f)
                {
                    plate.transform.rotation = Quaternion.LookRotation(-toCam / d, Vector3.up);
                    plate.transform.localScale = Vector3.one * Mathf.Max(d, 3f) * 0.1f;
                }
            }
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
