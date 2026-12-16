using System;
using System.Collections.Generic;
using System.IO;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetonAmis
{
    /// <summary>Salon Steam, échange des positions, liste des joueurs, chat et téléportation.</summary>
    internal partial class Coop : MonoBehaviour
    {
        private const int Channel = 7;
        private const byte Protocol = 2;
        private const float SendInterval = 0.05f;
        private const ulong FakeId = 1;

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
        private string status = "Aucun salon.";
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

        private Vector3 fakeAnchor;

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
                if (IsCurrent(l)) AddChat("* " + f.Name + " a rejoint la partie");
            };
            SteamMatchmaking.OnLobbyMemberLeave += OnLeft;
            SteamMatchmaking.OnLobbyMemberDisconnected += OnLeft;
            SteamMatchmaking.OnChatMessage += (l, f, message) =>
            {
                if (IsCurrent(l)) AddChat(f.Name + " : " + message);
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
            status = "Création du salon...";
            try
            {
                Leave();
                var created = await SteamMatchmaking.CreateLobbyAsync(8);
                if (!created.HasValue)
                {
                    status = "Steam a refusé la création du salon.";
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
                status = "Erreur : " + e.Message;
                Plugin.Log.LogError(e);
            }
            finally { busy = false; }
        }

        private async void Join(SteamId id)
        {
            if (busy) return;
            busy = true;
            status = "Connexion au salon...";
            try
            {
                Leave();
                var joined = await SteamMatchmaking.JoinLobbyAsync(id);
                if (!joined.HasValue)
                {
                    status = "Impossible de rejoindre ce salon.";
                    return;
                }
                if (joined.Value.GetData("betonamis") != Protocol.ToString())
                {
                    joined.Value.Leave();
                    status = "Version du mod différente chez l'hôte.";
                    return;
                }
                Entered(joined.Value);
            }
            catch (Exception e)
            {
                status = "Erreur : " + e.Message;
                Plugin.Log.LogError(e);
            }
            finally { busy = false; }
        }

        private void OnEntered(Lobby l)
        {
            if (IsCurrent(l)) status = "Dans le salon.";
        }

        private void Entered(Lobby l)
        {
            lobby = l;
            status = "Dans le salon.";
            AddChat("* Salon prêt. " + Plugin.ChatKey.Value + " pour écrire, " + ShortcutName() + " pour le panneau.");
        }

        private void Leave()
        {
            if (lobby.HasValue)
            {
                foreach (var id in remotes.Keys)
                    if (id != FakeId) SteamNetworking.CloseP2PSessionWithUser(id);
                lobby.Value.Leave();
                lobby = null;
                status = "Aucun salon.";
            }
            foreach (var remote in remotes.Values) remote.Avatar?.Destroy();
            remotes.Clear();
        }

        private void OnLeft(Lobby l, Friend friend)
        {
            if (!IsCurrent(l)) return;
            AddChat("* " + friend.Name + " est parti");
            Remove(friend.Id.Value);
            if (IsOwner) lobby.Value.SetData(ColorKey(friend.Id.Value), "");
            SteamNetworking.CloseP2PSessionWithUser(friend.Id);
        }

        private void Remove(ulong id)
        {
            if (!remotes.TryGetValue(id, out var remote)) return;
            remote.Avatar?.Destroy();
            remotes.Remove(id);
        }

        private void OnApplicationQuit() => Leave();

        // ---------------------------------------------------------------- Jeu

        /// <summary>Carte en cours, ou chaîne vide si l'on n'est pas en train de jouer.</summary>
        private static string CurrentMap()
        {
            var modes = GameModeManager.Instance;
            if (modes == null || !(modes.ActiveGameMode is MainGameMode || modes.ActiveGameMode is PracticeGameMode || modes.ActiveGameMode is CustomMapGameMode))
                return "";
            var editor = MapEditor.Instance;
            if (!(modes.ActiveGameMode is MainGameMode) && editor != null && !string.IsNullOrEmpty(editor.mapDirPath))
                return "perso:" + (editor.isDownloaded ? editor.downloadedMapID : editor.mapName);
            return "officielle:" + modes.stats.CurrentStatsMode;
        }

        private static string MapLabel(string map)
        {
            if (map == "") return "au menu";
            if (map == "officielle:Main") return "BETON BRUTAL";
            if (map == "officielle:DLC1") return "BETON BATH";
            if (map == "officielle:Birthday") return "BETON BIRTHDAY";
            return "carte perso";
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

        private void Update()
        {
            if (!hooked)
            {
                if (!SteamReady) return;
                Hook();
            }

            var player = Player;
            if (player != null) Measure(player);

            Keys();
            // Le jeu peut changer d'écran entre-temps : le voile doit rester au-dessus.
            if (panelOpen || chatOpen) RaiseShields();
            AssignColors();
            Receive();
            Send(player);
            UpdateFake(player);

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
                if (pair.Key != FakeId) remote.Color = ColorOf(pair.Key);
                if (visible) remote.Avatar.Set(remote.Position + Vector3.down * groundOffset, remote.Yaw, remote.Color);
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

        private int FreeColor()
        {
            var used = new HashSet<int> { ColorOf(SteamClient.SteamId.Value) };
            foreach (var pair in remotes)
                if (pair.Key != FakeId) used.Add(ColorOf(pair.Key));
            for (int color = 0; color < Avatar.Palette.Length; color++)
                if (!used.Contains(color)) return color;
            return 0;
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

        // ---------------------------------------------------------------- Ami fictif (essai en solo)

        private void ToggleFake()
        {
            if (remotes.ContainsKey(FakeId))
            {
                Remove(FakeId);
                return;
            }
            var player = Player;
            if (player == null || CurrentMap() == "")
            {
                status = "Lance d'abord une partie.";
                return;
            }
            // Dans la direction horizontale la plus dégagée, et on tourne la caméra vers lui.
            var eye = player.cam.transform.position;
            float start = player.cam.transform.eulerAngles.y, bestYaw = start, best = 0f;
            for (int i = 0; i < 8; i++)
            {
                float yaw = start + i * 45f;
                var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float free = Physics.Raycast(eye, direction, out var wall, 5f, player.groundMask, QueryTriggerInteraction.Ignore) ? wall.distance : 5f;
                if (free > best + 0.5f) { best = free; bestYaw = yaw; }
            }
            fakeAnchor = player.ct.position + Quaternion.Euler(0f, bestYaw, 0f) * Vector3.forward * Mathf.Max(best - 0.8f, 1.2f);
            player.SetCamRotation(15f, bestYaw);
            var fake = Get(FakeId, "Ami fictif");
            fake.Color = FreeColor();
        }

        private void UpdateFake(PlayerController player)
        {
            if (player == null || !remotes.TryGetValue(FakeId, out var fake)) return;
            fake.Map = CurrentMap();
            fake.Position = fakeAnchor;
            var toMe = player.ct.position - fakeAnchor;
            fake.Yaw = Mathf.Atan2(toMe.x, toMe.z) * Mathf.Rad2Deg;
            fake.Height = Mathf.FloorToInt(fakeAnchor.y - 0.5f);
            fake.LastSeen = Time.unscaledTime;
        }

        // ---------------------------------------------------------------- Téléportation

        private static bool CanTeleport =>
            GameModeManager.Instance != null && GameModeManager.Instance.ActiveGameMode is PracticeGameMode &&
            GameModeManager.Instance.stats.IsPracticing;

        private void Teleport(Remote remote)
        {
            var player = Player;
            if (player == null || !CanTeleport || remote.Map != CurrentMap()) return;
            // Au-dessus de la limite d'entraînement du jeu, on la lève jusqu'à la sortie de ce mode.
            Plugin.HeightLimitLifted = true;
            if (player.practiceModeBarrier != null) player.practiceModeBarrier.SetActive(false);
            var destination = remote.Position + Vector3.up * 0.1f;
            player.ct.position = destination;
            player.ct.transform.position = destination;
            player.ct.velocity = Vector3.zero;
            player.ClearFrozenVelocity();
            ClosePanel();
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
