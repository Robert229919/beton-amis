using System;
using System.Collections.Generic;
using System.IO;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetonAmis
{
    using static Lang;

    /// <summary>Salon Steam, échange des positions, liste des joueurs, chat et téléportation.</summary>
    internal partial class Coop : MonoBehaviour
    {
        private const int Channel = 7;
        private const byte Protocol = 3;
        private const float SendInterval = 0.05f;

        private class Remote
        {
            public string Name;
            public string Map = "";
            public Vector3 Position;
            public float Yaw;
            public int Height;
            public bool Flying;
            public int Color;
            public float LastSeen = -100f;
            public Avatar Avatar;
        }

        private readonly Dictionary<ulong, Remote> remotes = new Dictionary<ulong, Remote>();
        private readonly List<string> chat = new List<string>();
        private readonly List<InputActionMap> disabledMaps = new List<InputActionMap>();

        private Lobby? lobby;
        private bool hooked;
        private bool busy;
        private float nextSend;
        private float chatVisibleUntil;
        private string status = L("Aucun salon.", "No lobby.");
        private string codeInput = "";
        private string chatInput = "";

        private bool panelOpen;
        private bool chatOpen;
        private bool froze;
        private bool focusChat;

        // Mesurés sur notre propre personnage : ils valent pour tous les joueurs.
        private float groundOffset = 0.8f;
        private float bodyHeight = 1.75f;
        private bool measured;

        private static bool SteamReady => SteamManager.Instance != null && SteamManager.Instance.initialized;
        private static PlayerController Player => GameModeManager.Instance != null ? GameModeManager.Instance.player : null;

        // ---------------------------------------------------------------- Steam

        private void Hook()
        {
            hooked = true;
            SteamNetworking.AllowP2PPacketRelay(true);
            SteamNetworking.OnP2PSessionRequest += id =>
            {
                if (lobby.HasValue && IsMember(id)) SteamNetworking.AcceptP2PSessionWithUser(id);
            };
            SteamMatchmaking.OnLobbyEntered += OnEntered;
            SteamMatchmaking.OnLobbyMemberJoined += (l, f) =>
            {
                if (IsCurrent(l)) AddChat("* " + f.Name + L(" a rejoint la partie", " joined the game"));
            };
            SteamMatchmaking.OnLobbyMemberLeave += OnLeft;
            SteamMatchmaking.OnLobbyMemberDisconnected += OnLeft;
            SteamMatchmaking.OnChatMessage += (l, f, message) =>
            {
                if (!IsCurrent(l)) return;
                if (message.StartsWith(SyncPrefix)) OnSync(f.Id.Value, f.Name, message.Substring(SyncPrefix.Length));
                else AddChat(f.Name + " : " + message);
            };
            SteamFriends.OnGameLobbyJoinRequested += (l, friend) => Join(l.Id);

            // Jeu lancé en acceptant une invitation.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id))
                    Join(id);
        }

        private bool IsCurrent(Lobby l) => lobby.HasValue && lobby.Value.Id.Value == l.Id.Value;

        private bool IsMember(SteamId id)
        {
            foreach (var member in lobby.Value.Members)
                if (member.Id.Value == id.Value) return true;
            return false;
        }

        private async void Create()
        {
            if (busy) return;
            busy = true;
            status = L("Création du salon...", "Creating lobby...");
            try
            {
                Leave();
                var created = await SteamMatchmaking.CreateLobbyAsync(8);
                if (!created.HasValue)
                {
                    status = L("Steam a refusé la création du salon.", "Steam refused to create the lobby.");
                    return;
                }
                var l = created.Value;
                l.SetFriendsOnly();
                l.SetData("betonamis", Protocol.ToString());
                Entered(l);
                Plugin.Log.LogInfo("Salon créé.");
            }
            catch (Exception e)
            {
                status = L("Erreur : ", "Error: ") + e.Message;
                Plugin.Log.LogError(e);
            }
            finally { busy = false; }
        }

        private async void Join(SteamId id)
        {
            if (busy) return;
            busy = true;
            status = L("Connexion au salon...", "Joining lobby...");
            try
            {
                Leave();
                var joined = await SteamMatchmaking.JoinLobbyAsync(id);
                if (!joined.HasValue)
                {
                    status = L("Impossible de rejoindre ce salon.", "Could not join this lobby.");
                    return;
                }
                if (joined.Value.GetData("betonamis") != Protocol.ToString())
                {
                    joined.Value.Leave();
                    status = L("Version du mod différente chez l'hôte.", "The host has a different mod version.");
                    return;
                }
                Entered(joined.Value);
            }
            catch (Exception e)
            {
                status = L("Erreur : ", "Error: ") + e.Message;
                Plugin.Log.LogError(e);
            }
            finally { busy = false; }
        }

        private void OnEntered(Lobby l)
        {
            if (IsCurrent(l)) status = L("Dans le salon.", "In the lobby.");
        }

        private void Entered(Lobby l)
        {
            lobby = l;
            status = L("Dans le salon.", "In the lobby.");
            AddChat(L("* Salon prêt. ", "* Lobby ready. ") + Plugin.ChatKey.Value + L(" pour écrire, ", " to chat, ") + ShortcutName() + L(" pour le panneau.", " for the panel."));
            AddChat(L("* Clic molette : montrer un endroit à tes amis.", "* Middle click: ping a spot for your friends."));
        }

        private void Leave()
        {
            if (lobby.HasValue)
            {
                foreach (var id in remotes.Keys) SteamNetworking.CloseP2PSessionWithUser(id);
                lobby.Value.Leave();
                lobby = null;
                status = L("Aucun salon.", "No lobby.");
            }
            pings.Clear();
            sync = null;
            startAt = 0f;
            teleportTarget = null;
            foreach (var remote in remotes.Values) remote.Avatar?.Destroy();
            remotes.Clear();
        }

        private void OnLeft(Lobby l, Friend friend)
        {
            if (!IsCurrent(l)) return;
            AddChat("* " + friend.Name + L(" est parti", " left"));
            Remove(friend.Id.Value);
            sync = null;
            if (IsOwner) lobby.Value.SetData(ColorKey(friend.Id.Value), "");
            SteamNetworking.CloseP2PSessionWithUser(friend.Id);
        }

        private void Remove(ulong id)
        {
            if (!remotes.TryGetValue(id, out var remote)) return;
            remote.Avatar?.Destroy();
            remotes.Remove(id);
        }

        private void OnApplicationQuit()
        {
            // Steam peut déjà être fermé quand le jeu quitte : le salon se vide alors tout seul.
            try { Leave(); }
            catch (NullReferenceException) { }
        }

        // ---------------------------------------------------------------- Jeu

        /// <summary>Carte en cours, ou chaîne vide si l'on n'est pas en train de jouer.</summary>
        private string CurrentMap()
        {
            var modes = GameModeManager.Instance;
            if (modes == null || !(modes.ActiveGameMode is MainGameMode || modes.ActiveGameMode is PracticeGameMode || modes.ActiveGameMode is CustomMapGameMode))
                return "";
            var editor = MapEditor.Instance;
            if (inCustomMap && editor != null && !string.IsNullOrEmpty(editor.mapDirPath))
                return "perso:" + (editor.isDownloaded ? editor.downloadedMapID : editor.mapName);
            return "officielle:" + modes.stats.CurrentStatsMode;
        }

        private static string MapLabel(string map)
        {
            if (map == "") return L("au menu", "in menus");
            if (map == "officielle:Main") return "BETON BRUTAL";
            if (map == "officielle:DLC1") return "BETON BATH";
            if (map == "officielle:Birthday") return "BETON BIRTHDAY";
            return L("carte perso", "custom map");
        }

        private static int HeightOf(PlayerController player) => Mathf.FloorToInt(player.ct.position.y - 0.5f);

        // Taille tirée du corps du joueur, identique chez tout le monde. Une mesure jusqu'au sol
        // donnait un géant quand on se tenait au bord d'une marche.
        private void Measure(PlayerController player)
        {
            if (measured || player.isSneaking || player.Collider == null) return;
            var bounds = player.Collider.bounds;
            if (bounds.size.y < 0.5f) return;
            measured = true;
            bodyHeight = bounds.size.y;
            groundOffset = player.ct.position.y - bounds.min.y;
            float ground = Physics.Raycast(player.ct.position, Vector3.down, out var hit, 3f, player.groundMask, QueryTriggerInteraction.Ignore) ? hit.distance : -1f;
            Plugin.Log.LogInfo("Taille du personnage : " + bodyHeight + ", centre-pieds : " + groundOffset + ", sol : " + ground);
        }

        private void Start() => StartCoroutine(CheckUpdate());

        private void Update()
        {
            if (!hooked)
            {
                if (!SteamReady) return;
                Hook();
            }

            var player = Player;
            if (player != null) Measure(player);

            // L'entraînement ne dit pas sur quelle carte on est : on garde celle d'où l'on vient.
            var mode = GameModeManager.Instance != null ? GameModeManager.Instance.ActiveGameMode : null;
            if (mode is MainGameMode) inCustomMap = false;
            else if (mode is CustomMapGameMode) inCustomMap = true;

            Keys();
            PingKey();
            // Le jeu peut changer d'écran entre-temps : le voile doit rester au-dessus.
            if (panelOpen || chatOpen || updatePrompt) RaiseShields();
            AssignColors();
            Receive();
            Send(player);
            UpdateSync();

            var practicing = GameModeManager.Instance != null && GameModeManager.Instance.ActiveGameMode is PracticeGameMode;
            if (!practicing) Plugin.HeightLimitLifted = false;
        }

        private void LateUpdate()
        {
            var player = Player;
            string map = CurrentMap();
            foreach (var pair in remotes)
            {
                var remote = pair.Value;
                bool visible = player != null && map != "" && remote.Map == map && Time.unscaledTime - remote.LastSeen < 3f;
                if (visible && remote.Avatar == null) remote.Avatar = new Avatar(remote.Name, bodyHeight);
                if (remote.Avatar == null) continue;
                remote.Color = ColorOf(pair.Key);
                if (visible) remote.Avatar.Set(remote.Position + Vector3.down * groundOffset, remote.Yaw, remote.Color, remote.Flying);
                remote.Avatar.Tick(visible, player != null ? player.cam : null);
            }
        }

        // ---------------------------------------------------------------- Couleurs

        private float nextColorCheck;

        private static string ColorKey(ulong id) => "c" + id;
        private bool IsOwner => lobby.HasValue && lobby.Value.Owner.Id.Value == SteamClient.SteamId.Value;

        private int ColorOf(ulong id) =>
            lobby.HasValue && int.TryParse(lobby.Value.GetData(ColorKey(id)), out var color) && color >= 0 && color < Avatar.Palette.Length
                ? color : 0;

        /// <summary>L'hôte donne à chaque membre la première couleur libre ; elle ne change plus ensuite.</summary>
        private void AssignColors()
        {
            if (Time.unscaledTime < nextColorCheck || !IsOwner) return;
            nextColorCheck = Time.unscaledTime + 0.5f;
            var used = new HashSet<int>();
            var waiting = new List<ulong>();
            foreach (var member in lobby.Value.Members)
            {
                ulong id = member.Id.Value;
                if (int.TryParse(lobby.Value.GetData(ColorKey(id)), out var color) && color >= 0 && color < Avatar.Palette.Length && used.Add(color)) continue;
                waiting.Add(id);
            }
            foreach (var id in waiting)
                for (int color = 0; color < Avatar.Palette.Length; color++)
                    if (used.Add(color))
                    {
                        lobby.Value.SetData(ColorKey(id), color.ToString());
                        break;
                    }
        }

        // ---------------------------------------------------------------- Réseau

        private void Send(PlayerController player)
        {
            if (!lobby.HasValue || player == null || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + SendInterval;

            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            var position = player.ct.position;
            writer.Write(Protocol);
            writer.Write(CurrentMap());
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
            writer.Write(player.cam.transform.eulerAngles.y);
            writer.Write(HeightOf(player));
            writer.Write(player.IsFlying);
            var data = stream.ToArray();

            foreach (var member in lobby.Value.Members)
                if (member.Id.Value != SteamClient.SteamId.Value)
                    SteamNetworking.SendP2PPacket(member.Id, data, data.Length, Channel, P2PSend.UnreliableNoDelay);
        }

        private void Receive()
        {
            while (SteamNetworking.IsP2PPacketAvailable(Channel))
            {
                var packet = SteamNetworking.ReadP2PPacket(Channel);
                if (!packet.HasValue) break;
                ulong id = packet.Value.SteamId.Value;
                if (!lobby.HasValue || !IsMember(id)) continue;
                try
                {
                    var reader = new BinaryReader(new MemoryStream(packet.Value.Data));
                    if (reader.ReadByte() != Protocol) continue;
                    var remote = Get(id, new Friend(id).Name);
                    remote.Map = reader.ReadString();
                    remote.Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    remote.Yaw = reader.ReadSingle();
                    remote.Height = reader.ReadInt32();
                    remote.Flying = reader.ReadBoolean();
                    remote.LastSeen = Time.unscaledTime;
                }
                catch (IOException) { /* paquet tronqué : on attend le suivant */ }
            }
        }

        private Remote Get(ulong id, string name)
        {
            if (!remotes.TryGetValue(id, out var remote))
            {
                remote = new Remote { Name = name };
                remotes.Add(id, remote);
            }
            return remote;
        }

        // ---------------------------------------------------------------- Clavier et fenêtres

        private void Keys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (chatOpen) return; // Entrée et Échap sont gérés par la zone de saisie.

            if (rebinding)
            {
                CaptureShortcut(keyboard);
                return;
            }

            if (PanelShortcutPressed(keyboard))
            {
                if (panelOpen) ClosePanel(); else OpenPanel();
            }
            else if (panelOpen && keyboard.escapeKey.wasPressedThisFrame) ClosePanel();
            else if (!panelOpen && lobby.HasValue && CurrentMap() != "" && Player != null && !Player.IsFrozen &&
                     keyboard[Plugin.ChatKey.Value].wasPressedThisFrame)
            {
                chatOpen = true;
                focusChat = true;
                chatInput = "";
                BlockGame();
            }
        }

        /// <summary>Fige le joueur et coupe les touches du jeu pendant qu'on clique ou qu'on écrit.</summary>
        private void BlockGame()
        {
            if (updatePrompt && disabledMaps.Count > 0) return;
            var player = Player;
            froze = player != null && CurrentMap() != "" && !player.IsFrozen;
            if (froze) player.Freeze(true);
            RaiseShields();
            disabledMaps.Clear();
            if (PlayerInput.InputMap == null) return;
            foreach (var map in PlayerInput.InputMap.asset.actionMaps)
                if (map.enabled)
                {
                    disabledMaps.Add(map);
                    map.Disable();
                }
        }

        private void UnblockGame()
        {
            DropShields();
            foreach (var map in disabledMaps) map.Enable();
            disabledMaps.Clear();
            if (froze && Player != null) Player.Freeze(false);
            froze = false;
        }

        private void OpenPanel()
        {
            panelOpen = true;
            panelOpenedAt = Time.unscaledTime;
            PauseTimer(true);
            BlockGame();
        }

        private static void PauseTimer(bool paused)
        {
            Plugin.TimerPaused = paused;
            // L'enregistrement du replay s'arrête avec le chrono, sinon le fantôme se décale.
            var replay = ReplayManager.Instance;
            if (replay == null) return;
            replay.runRecorder?.Pause(paused);
            replay.customMapRecorder?.Pause(paused);
        }

        private void ClosePanel()
        {
            if (!panelOpen) return;
            panelOpen = false;
            rebinding = false;
            teleportTarget = null;
            PauseTimer(false);
            UnblockGame();
        }

        private void CloseChat()
        {
            chatOpen = false;
            UnblockGame();
        }

        private void AddChat(string line)
        {
            chat.Add(line);
            if (chat.Count > 8) chat.RemoveAt(0);
            chatVisibleUntil = Time.unscaledTime + 10f;
        }
    }
}
