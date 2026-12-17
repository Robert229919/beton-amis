using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace BetonAmis
{
    using static Lang;

    /// <summary>Interface « Chantier » : panneau jaune et noir, jauge de la tour et chat.</summary>
    internal partial class Coop
    {
        private static readonly Color32 Yellow = new Color32(245, 197, 24, 255);
        private static readonly Color32 Black = new Color32(21, 21, 21, 244);
        private static readonly Color32 Row = new Color32(36, 36, 36, 255);
        private static readonly Color32 Cream = new Color32(242, 238, 226, 255);
        private static readonly Color32 Grey = new Color32(160, 158, 150, 255);

        private const float PanelWidth = 340f;

        private Font font;
        private Texture2D stripes, dot;
        private GUIStyle title, text, textRight, small, primary, outline, field, gaugeText;
        private float panelOpenedAt, panelHeight = 300f;

        private struct Entry
        {
            public string Name;
            public string Map;
            public int Height;
            public int Color;
            public bool Flying;
            public Remote Remote; // null pour soi-même
        }

        // ---------------------------------------------------------------- Ressources

        private void BuildStyles()
        {
            var found = new List<string>();
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Font>())
            {
                found.Add(candidate.name);
                if (font == null && candidate.name.ToLowerInvariant().Contains("bebas")) font = candidate;
            }
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift Condensed", "Bahnschrift", "Arial Narrow", "Arial" }, 24);
            Plugin.Log.LogInfo("Police : " + font.name + " (polices du jeu : " + string.Join(", ", found) + ")");

            title = Style(36, Yellow, TextAnchor.MiddleLeft);
            text = Style(22, Cream, TextAnchor.MiddleLeft);
            textRight = Style(22, Cream, TextAnchor.MiddleRight);
            small = Style(17, Grey, TextAnchor.MiddleLeft);
            small.wordWrap = true;
            gaugeText = Style(18, Cream, TextAnchor.MiddleRight);

            primary = Style(24, new Color32(21, 21, 21, 255), TextAnchor.MiddleCenter);
            States(primary, Solid(Yellow), Solid(new Color32(255, 218, 80, 255)));
            outline = Style(19, Cream, TextAnchor.MiddleCenter);
            outline.border = new RectOffset(2, 2, 2, 2);
            States(outline, Framed(Black, new Color32(119, 119, 119, 255)), Framed(Row, Yellow));
            field = Style(19, Cream, TextAnchor.MiddleLeft);
            field.padding = new RectOffset(8, 8, 2, 2);
            field.border = new RectOffset(2, 2, 2, 2);
            field.clipping = TextClipping.Clip;
            States(field, Framed(Row, new Color32(119, 119, 119, 255)), Framed(Row, Yellow));

            stripes = Stripes();
            dot = Disc(32);
        }

        private GUIStyle Style(int size, Color color, TextAnchor anchor)
        {
            var style = new GUIStyle { font = font, fontSize = size, alignment = anchor, richText = false, clipping = TextClipping.Clip };
            style.normal.textColor = color;
            return style;
        }

        private static void States(GUIStyle style, Texture2D normal, Texture2D hover)
        {
            var color = style.normal.textColor;
            style.normal.background = normal;
            style.hover.background = style.active.background = style.focused.background = hover;
            style.hover.textColor = style.active.textColor = style.focused.textColor = color;
        }

        private static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        }

        private static Texture2D Solid(Color32 color)
        {
            var t = NewTexture(1, 1);
            t.SetPixel(0, 0, color);
            t.Apply();
            return t;
        }

        private static Texture2D Framed(Color32 fill, Color32 edge)
        {
            var t = NewTexture(8, 8);
            t.filterMode = FilterMode.Point;
            for (int x = 0; x < 8; x++)
                for (int y = 0; y < 8; y++)
                    t.SetPixel(x, y, x == 0 || y == 0 || x == 7 || y == 7 ? edge : fill);
            t.Apply();
            return t;
        }

        /// <summary>Motif diagonal répétable.</summary>
        private static Texture2D Stripes()
        {
            var t = NewTexture(20, 20);
            t.wrapMode = TextureWrapMode.Repeat;
            for (int x = 0; x < 20; x++)
                for (int y = 0; y < 20; y++)
                    t.SetPixel(x, y, (x + 20 - y) % 20 < 10 ? (Color)Yellow : (Color)new Color32(21, 21, 21, 255));
            t.Apply();
            return t;
        }

        private static Texture2D Disc(int size)
        {
            var t = NewTexture(size, size);
            float r = size / 2f;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            t.Apply();
            return t;
        }

        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // ---------------------------------------------------------------- Affichage

        private void OnGUI()
        {
            if (!hooked) return;
            if (title == null) BuildStyles();

            float scale = Mathf.Max(0.7f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale, height = Screen.height / scale;

            string map = CurrentMap();
            if (map != "" && (lobby.HasValue || remotes.Count > 0)) DrawGauge(width, height, map);
            if (map != "" && lobby.HasValue) DrawPings(width, height, map);

            // Dans les menus, un bouton ouvre le panneau : utile si la touche manque sur le clavier.
            if (!panelOpen && !chatOpen && !updatePrompt && map == "" &&
                GUI.Button(new Rect(20f, height - 44f, 250f, 32f), "BETON AMIS  (" + ShortcutName() + ")", outline))
                OpenPanel();

            UpdateDialog(width, height, map);
            if (map != "") DrawStart(width, height);

            if (panelOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                DrawPanel(map);
            }

            if (chatOpen || Time.unscaledTime < chatVisibleUntil) DrawChat(height);
        }

        /// <summary>Tous les joueurs, soi compris, du plus haut au plus bas.</summary>
        private List<Entry> Entries(string map)
        {
            var list = new List<Entry>();
            var player = Player;
            if (player != null)
                list.Add(new Entry
                {
                    Name = SteamManager.Instance.PlayerName + L(" (toi)", " (you)"), Map = map, Height = HeightOf(player),
                    Color = ColorOf(SteamClient.SteamId.Value), Flying = player.IsFlying,
                });
            foreach (var r in remotes.Values)
                list.Add(new Entry { Name = r.Name, Map = r.Map, Height = r.Height, Color = r.Color, Flying = r.Flying, Remote = r });
            list.Sort((a, b) =>
            {
                bool here = a.Map == map, there = b.Map == map;
                return here != there ? (here ? -1 : 1) : b.Height.CompareTo(a.Height);
            });
            return list;
        }

        private void DrawPanel(string map)
        {
            var entries = Entries(map);
            float h = panelHeight; // hauteur mesurée à l'image précédente
            // Petite glissade à l'ouverture.
            float t = Mathf.Clamp01((Time.unscaledTime - panelOpenedAt) / 0.16f);
            float x = Mathf.Lerp(-PanelWidth, 20f, 1f - (1f - t) * (1f - t));
            float y = 90f;

            Fill(new Rect(x - 2f, y - 2f, PanelWidth + 4f, h + 4f), Yellow);
            Fill(new Rect(x, y, PanelWidth, h), Black);
            GUI.DrawTextureWithTexCoords(new Rect(x, y, PanelWidth, 10f), stripes, new Rect(0f, 0f, PanelWidth / 20f, 0.5f));

            float left = x + 16f, inner = PanelWidth - 32f, half = (inner - 8f) / 2f;
            float cy = y + 22f;
            GUI.Label(new Rect(left, cy, inner, 40f), "BETON AMIS", title);
            if (map != "") GUI.Label(new Rect(left, cy, inner, 40f), L("CHRONO EN PAUSE", "TIMER PAUSED"), textRight);
            cy += 40f;
            GUI.Label(new Rect(left, cy, inner, 24f), status, small);
            cy += 32f;

            if (!lobby.HasValue)
            {
                if (GUI.Button(new Rect(left, cy, inner, 40f), L("CRÉER UN SALON", "CREATE A LOBBY"), primary)) Create();
                cy += 48f;
                codeInput = GUI.TextField(new Rect(left, cy, half + 30f, 34f), codeInput, 20, field);
                if (codeInput.Length == 0) GUI.Label(new Rect(left + 9f, cy, half, 34f), L("Code du salon", "Lobby code"), small);
                if (GUI.Button(new Rect(left + half + 38f, cy, half - 30f, 34f), L("REJOINDRE", "JOIN"), outline) && ulong.TryParse(codeInput.Trim(), out var code)) Join(code);
            }
            else
            {
                if (GUI.Button(new Rect(left, cy, inner, 40f), L("INVITER DES AMIS", "INVITE FRIENDS"), primary)) SteamFriends.OpenGameInviteOverlay(lobby.Value.Id);
                cy += 48f;
                if (GUI.Button(new Rect(left, cy, half, 34f), L("COPIER LE CODE", "COPY CODE"), outline)) GUIUtility.systemCopyBuffer = lobby.Value.Id.Value.ToString();
                if (GUI.Button(new Rect(left + half + 8f, cy, half, 34f), L("QUITTER", "LEAVE"), outline)) Leave();
            }
            cy += 48f;

            Remote target = null;
            foreach (var entry in entries)
            {
                bool here = entry.Map == map && map != "";
                var row = new Rect(left, cy, inner, 32f);
                Fill(row, Row);
                Fill(new Rect(left, cy, 5f, 32f), Avatar.Palette[entry.Color]);
                bool canGo = entry.Remote != null && here;
                GUI.Label(new Rect(left + 14f, cy, canGo ? 150f : 200f, 32f), entry.Name, text);
                if (canGo && GUI.Button(new Rect(left + inner - 156f, cy + 4f, 86f, 24f), L("ALLER VERS", "GO TO"), outline)) target = entry.Remote;
                string where = here ? entry.Height + " M" : MapLabel(entry.Map);
                GUI.Label(new Rect(left + inner - 110f, cy, 102f, 32f), where, textRight);
                cy += 35f;
            }

            // Hors entraînement, on prévient avant : la partie en cours ne comptera plus.
            if (target != null)
            {
                if (CanTeleport) { Teleport(target); ClosePanel(); }
                else teleportTarget = target;
            }
            if (teleportTarget != null)
            {
                GUI.Label(new Rect(left, cy + 4f, inner, 62f), L("Ta partie en cours passera en entraînement : son temps ne sera jamais enregistré. Continuer ?", "Your current run will switch to practice mode: its time will never be saved. Continue?"), small);
                cy += 70f;
                if (GUI.Button(new Rect(left, cy, half, 34f), L("Y ALLER", "GO"), primary))
                {
                    var destination = teleportTarget;
                    StartPractice();
                    Teleport(destination);
                    ClosePanel();
                }
                if (GUI.Button(new Rect(left + half + 8f, cy, half, 34f), L("ANNULER", "CANCEL"), outline)) teleportTarget = null;
                cy += 42f;
            }

            if (sync != null && sync.Waiting == null && !sync.Accepted)
            {
                GUI.Label(new Rect(left, cy + 4f, inner, 44f), sync.Name + L(" propose de repartir de zéro. Ta partie en cours sera effacée.", " wants to restart from zero. Your current run will be erased."), small);
                cy += 52f;
                if (GUI.Button(new Rect(left, cy, half, 34f), L("ACCEPTER", "ACCEPT"), primary)) AnswerReset(true);
                if (GUI.Button(new Rect(left + half + 8f, cy, half, 34f), L("REFUSER", "DECLINE"), outline)) AnswerReset(false);
                cy += 42f;
            }
            else if (sync != null)
            {
                GUI.Label(new Rect(left, cy + 4f, inner, 26f), L("En attente des autres joueurs...", "Waiting for the other players..."), small);
                cy += 34f;
            }
            else if (lobby.HasValue && map != "" && FriendsHere(map))
            {
                cy += 6f;
                if (GUI.Button(new Rect(left, cy, inner, 34f), L("REPARTIR DE ZÉRO ENSEMBLE", "RESTART TOGETHER"), outline)) ProposeReset();
                cy += 42f;
            }
            cy += 10f;

            if (GUI.Button(new Rect(left, cy, inner, 32f), L("FERMER", "CLOSE"), outline)) ClosePanel();
            cy += 40f;
            var binding = rebinding ? L("APPUIE SUR UNE TOUCHE... (ÉCHAP : ANNULER)", "PRESS A KEY... (ESC: CANCEL)") : L("OUVRIR AVEC : ", "OPEN WITH: ") + ShortcutName() + L("  -  CHANGER", "  -  CHANGE");
            if (GUI.Button(new Rect(left, cy, inner, 32f), binding, outline)) rebinding = !rebinding;
            cy += 40f;
            if (GUI.Button(new Rect(left, cy, inner, 32f), L("LANGUE : FRANÇAIS  -  ENGLISH", "LANGUAGE: ENGLISH  -  FRANÇAIS"), outline))
            {
                Lang.Toggle();
                status = lobby.HasValue ? L("Dans le salon.", "In the lobby.") : L("Aucun salon.", "No lobby.");
            }
            panelHeight = cy + 46f - y;
        }

        /// <summary>Compte à rebours, ou rappel qu'une proposition attend une réponse.</summary>
        private void DrawStart(float width, float height)
        {
            string line = null;
            if (startAt > 0f) line = L("DÉPART DANS ", "START IN ") + Mathf.CeilToInt(startAt - Time.unscaledTime);
            else if (!panelOpen && sync != null && !sync.Accepted)
                line = sync.Name + L(" PROPOSE DE REPARTIR DE ZÉRO  -  ", " WANTS TO RESTART  -  ") + ShortcutName() + L(" POUR RÉPONDRE", " TO ANSWER");
            if (line == null) return;
            var size = title.CalcSize(new GUIContent(line));
            var box = new Rect((width - size.x) / 2f - 20f, height * 0.18f, size.x + 40f, 52f);
            Fill(box, Black);
            Fill(new Rect(box.x, box.yMax - 4f, box.width, 4f), Yellow);
            GUI.Label(new Rect(box.x + 20f, box.y, size.x + 4f, 48f), line, title);
        }

        /// <summary>La tour vue de côté, avec une pastille par joueur présent sur la même carte.</summary>
        private void DrawGauge(float width, float height, string map)
        {
            var entries = Entries(map);
            entries.RemoveAll(e => e.Map != map);
            if (entries.Count == 0) return;

            float top = height * 0.46f, bottom = height * 0.86f, x = width - 34f;
            float max = map.StartsWith("officielle:") ? GameModeManager.Instance.stats.CurrentRunCompleteHeight : 50f;
            foreach (var e in entries) max = Mathf.Max(max, e.Height);

            Fill(new Rect(x - 6f, top - 8f, 12f, bottom - top + 16f), Black);
            Fill(new Rect(x - 1f, top, 2f, bottom - top), Grey);
            Fill(new Rect(x - 12f, top - 1f, 24f, 2f), Yellow);
            Fill(new Rect(x - 12f, bottom - 1f, 24f, 2f), Yellow);
            GUI.Label(new Rect(x - 60f, top - 30f, 72f, 20f), Mathf.FloorToInt(max) + " M", gaugeText);

            foreach (var pair in pings)
            {
                if (pair.Value.Map != map || Time.unscaledTime - pair.Value.Born > PingDuration || diamond == null) continue;
                float py = Mathf.Lerp(bottom, top, Mathf.Clamp01((pair.Value.Position.y - 0.5f) / max));
                Diamond(new Vector2(x + 14f, py), 6f, Avatar.Palette[ColorOf(pair.Key)], diamond);
            }

            // Du plus haut au plus bas : les étiquettes trop proches se poussent vers le bas.
            float lastLabel = -100f;
            foreach (var e in entries)
            {
                float y = Mathf.Lerp(bottom, top, Mathf.Clamp01(e.Height / max));
                GUI.color = Avatar.Palette[e.Color];
                GUI.DrawTexture(new Rect(x - 8f, y - 8f, 16f, 16f), dot);
                GUI.color = Color.white;

                float labelY = Mathf.Max(y - 11f, lastLabel + 20f);
                lastLabel = labelY;
                string who = e.Remote == null ? L("TOI", "YOU") : e.Name;
                string line = who + "  " + e.Height + (e.Flying ? " (scout)" : "");
                var size = gaugeText.CalcSize(new GUIContent(line));
                Fill(new Rect(x - 22f - size.x - 6f, labelY, size.x + 12f, 20f), Black);
                Fill(new Rect(x - 16f, labelY, 3f, 20f), Avatar.Palette[e.Color]);
                GUI.Label(new Rect(x - 22f - size.x, labelY, size.x, 20f), line, gaugeText);
            }
        }

        private void DrawChat(float height)
        {
            float y = height - 120f - chat.Count * 27f;
            foreach (var line in chat)
            {
                float w = Mathf.Min(text.CalcSize(new GUIContent(line)).x + 24f, 560f);
                Fill(new Rect(20f, y, w, 25f), Black);
                Fill(new Rect(20f, y, 4f, 25f), Yellow);
                GUI.Label(new Rect(32f, y, w - 16f, 25f), line, text);
                y += 27f;
            }
            if (!chatOpen) return;

            var e = Event.current;
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.keyCode == KeyCode.Escape))
            {
                var message = chatInput.Trim();
                if (e.keyCode != KeyCode.Escape && message.Length > 0 && lobby.HasValue) lobby.Value.SendChatString(message);
                e.Use();
                chatVisibleUntil = Time.unscaledTime + 10f;
                CloseChat();
                return;
            }
            GUI.SetNextControlName("chat");
            chatInput = GUI.TextField(new Rect(20f, height - 112f, 440f, 32f), chatInput, 120, field);
            if (focusChat)
            {
                GUI.FocusControl("chat");
                // La touche qui ouvre le chat ne doit pas s'écrire dedans.
                if (e.type == EventType.Repaint) { focusChat = false; chatInput = ""; }
            }
        }
    }
}
