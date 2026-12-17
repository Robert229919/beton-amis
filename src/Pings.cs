using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetonAmis
{
    using static Lang;

    /// <summary>Clic molette : montre un endroit de la carte aux amis du salon.</summary>
    internal partial class Coop
    {
        private const float PingDuration = 8f;
        private const float PingRange = 150f;

        private class Ping
        {
            public string Name;
            public string Map;
            public Vector3 Position;
            public float Born;
        }

        private readonly Dictionary<ulong, Ping> pings = new Dictionary<ulong, Ping>(); // un seul par joueur
        private float nextPing;
        private AudioSource speaker;
        private AudioClip pingClip;
        private Texture2D diamond, ring, arrow;

        private void PingKey()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.middleButton.wasPressedThisFrame) return;
            var player = Player;
            if (!lobby.HasValue || player == null || player.IsFrozen || panelOpen || chatOpen || CurrentMap() == "") return;
            PlacePing();
        }

        private void PlacePing()
        {
            var player = Player;
            if (Time.unscaledTime < nextPing) return;
            var eye = player.cam.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, PingRange, player.groundMask, QueryTriggerInteraction.Ignore)) return;
            nextPing = Time.unscaledTime + 0.5f;
            var map = CurrentMap();
            AddPing(Me, L("Toi", "You"), map, hit.point);
            // Nombres au format universel : un PC français écrirait des virgules.
            SendSync(string.Format(CultureInfo.InvariantCulture, "ping|{0}|{1}|{2}|{3}", hit.point.x, hit.point.y, hit.point.z, map));
        }

        private void ReceivePing(ulong from, string name, string message)
        {
            if (from == Me) return; // déjà affiché à l'envoi
            var parts = message.Split(new[] { '|' }, 5);
            if (parts.Length != 5) return;
            var v = new float[3];
            for (int i = 0; i < 3; i++)
                if (!float.TryParse(parts[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || float.IsNaN(v[i]) || float.IsInfinity(v[i])) return;
            if (parts[4] == CurrentMap()) AddPing(from, name, parts[4], new Vector3(v[0], v[1], v[2]));
        }

        private void AddPing(ulong id, string name, string map, Vector3 position)
        {
            pings[id] = new Ping { Name = name, Map = map, Position = position, Born = Time.unscaledTime };
            PlayPing();
        }

        // ---------------------------------------------------------------- Son

        /// <summary>Trois notes montantes, calculées : aucun fichier son.</summary>
        private static AudioClip MakePingClip()
        {
            const int rate = 44100;
            var notes = new[] { 988f, 1245f, 1482f };
            var data = new float[(int)(rate * 0.2f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, sum = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float u = t - n * 0.06f, length = n == notes.Length - 1 ? 0.055f : 0.034f;
                    if (u < 0f || u > length + 0.012f) continue;
                    float gate = Mathf.Min(1f, u / 0.003f) * (u < length ? 1f : 1f - (u - length) / 0.012f);
                    float w = 2f * Mathf.PI * notes[n] * u;
                    sum += (Mathf.Sin(w) + 0.3f * Mathf.Sin(3f * w) + 0.09f * Mathf.Sin(2f * w)) * gate * 0.55f;
                }
                data[i] = Mathf.Clamp(sum * 0.55f, -1f, 1f);
            }
            var clip = AudioClip.Create("BetonAmisPing", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void PlayPing()
        {
            if (speaker == null)
            {
                speaker = gameObject.AddComponent<AudioSource>();
                speaker.spatialBlend = 0f;
                speaker.playOnAwake = false;
                pingClip = MakePingClip();
            }
            var settings = SettingsManager.Instance;
            // Suit le volume général réglé dans le jeu.
            speaker.PlayOneShot(pingClip, settings != null ? Mathf.Clamp01(settings.masterVolume / 100f) * 0.6f : 0.4f);
        }

        // ---------------------------------------------------------------- Affichage

        private static Texture2D Shape(int size, Func<float, float, float> alpha)
        {
            var t = NewTexture(size, size);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f))));
            t.Apply();
            return t;
        }

        private static void Tinted(Rect rect, Texture2D texture, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = previous;
        }

        private static void Diamond(Vector2 at, float radius, Color color, Texture2D shape)
        {
            Tinted(new Rect(at.x - radius - 1.5f, at.y - radius - 1.5f, 2f * radius + 3f, 2f * radius + 3f), shape, new Color(1f, 1f, 1f, color.a));
            Tinted(new Rect(at.x - radius, at.y - radius, 2f * radius, 2f * radius), shape, color);
        }

        private void DrawPings(float width, float height, string map)
        {
            var player = Player;
            if (player == null || pings.Count == 0) return;
            if (diamond == null)
            {
                diamond = Shape(32, (x, y) => (1f - Mathf.Abs(x) - Mathf.Abs(y)) * 16f);
                ring = Shape(128, (x, y) => 1f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.95f) * 32f);
                arrow = Shape(32, (x, y) => ((1f - x) * 0.5f - Mathf.Abs(y)) * 16f); // pointe vers la droite
            }
            var cam = player.cam;
            foreach (var pair in pings)
            {
                var ping = pair.Value;
                float age = Time.unscaledTime - ping.Born;
                if (ping.Map != map || age > PingDuration) continue;
                var color = Avatar.Palette[ColorOf(pair.Key)];
                color.a = Mathf.Clamp01(PingDuration - age);
                var view = cam.WorldToViewportPoint(ping.Position);
                int distance = Mathf.RoundToInt(Vector3.Distance(cam.transform.position, ping.Position));

                if (view.z > 0f && view.x > 0.02f && view.x < 0.98f && view.y > 0.03f && view.y < 0.97f)
                {
                    var at = new Vector2(view.x * width, (1f - view.y) * height);
                    // Caché derrière un mur : un peu plus pâle.
                    if (Physics.Linecast(cam.transform.position, Vector3.MoveTowards(ping.Position, cam.transform.position, 0.3f), player.groundMask, QueryTriggerInteraction.Ignore))
                        color.a *= 0.65f;
                    float wave = (age % 1.4f) / 1.4f, size = 12f + wave * 50f;
                    Tinted(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), ring, new Color(color.r, color.g, color.b, color.a * (1f - wave)));
                    Diamond(at, 8f, color, diamond);
                    PingLabel(new Vector2(at.x, at.y - 24f), distance + " m", color.a);
                }
                else
                {
                    // Hors champ : une flèche au bord de l'écran indique de quel côté tourner.
                    var local = cam.transform.InverseTransformPoint(ping.Position);
                    var direction = new Vector2(local.x, -local.y);
                    if (direction.sqrMagnitude < 0.01f) direction = Vector2.up;
                    direction.Normalize();
                    float reach = Mathf.Min((width / 2f - 60f) / Mathf.Max(Mathf.Abs(direction.x), 0.001f), (height / 2f - 60f) / Mathf.Max(Mathf.Abs(direction.y), 0.001f));
                    var at = new Vector2(width / 2f, height / 2f) + direction * reach;
                    var matrix = GUI.matrix;
                    GUI.matrix = matrix * Matrix4x4.Translate(at) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg)) * Matrix4x4.Translate(-at);
                    Tinted(new Rect(at.x - 14f, at.y - 14f, 28f, 28f), arrow, color);
                    GUI.matrix = matrix;
                    var line = ping.Name + "  " + distance + " m";
                    // Décalée vers le centre d'une demi-étiquette de plus, pour laisser la flèche visible.
                    float half = gaugeText.CalcSize(new GUIContent(line)).x / 2f;
                    PingLabel(at - new Vector2(direction.x * (half + 30f), direction.y * 34f), line, color.a);
                }
            }
        }

        private void PingLabel(Vector2 center, string line, float alpha)
        {
            var size = gaugeText.CalcSize(new GUIContent(line));
            var box = new Rect(center.x - size.x / 2f - 6f, center.y - 10f, size.x + 12f, 20f);
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Fill(box, new Color(0.08f, 0.08f, 0.08f, 0.8f * alpha));
            GUI.Label(new Rect(box.x + 6f, box.y, size.x + 2f, 20f), line, gaugeText);
            GUI.color = previous;
        }
    }
}
