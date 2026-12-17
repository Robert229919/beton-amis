using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace BetonAmis
{
    using static Lang;

    /// <summary>Téléportation vers un ami et départ synchronisé.</summary>
    internal partial class Coop
    {
        // ---------------------------------------------------------------- Téléportation

        private Remote teleportTarget; // en attente de confirmation
        private bool inCustomMap;

        private static bool CanTeleport =>
            GameModeManager.Instance != null && GameModeManager.Instance.ActiveGameMode is PracticeGameMode &&
            GameModeManager.Instance.stats.IsPracticing;

        /// <summary>
        /// La téléportation n'a lieu qu'en mode entraînement, que le jeu n'enregistre jamais : ni record,
        /// ni classement, même si le mod est retiré ensuite.
        /// </summary>
        private void StartPractice()
        {
            var modes = GameModeManager.Instance;
            var player = Player;
            if (modes == null || player == null || CurrentMap() == "" || CanTeleport) return;
            player.ToggleScouting(false);
            modes.SwitchToGameMode<PracticeGameMode>();
            modes.stats.IsPracticing = true;
            if (inCustomMap) modes.stats.SaveStats();
            else modes.stats.SaveCurrentMainStats();
        }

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
        }

        // ---------------------------------------------------------------- Départ synchronisé

        // Passe par le chat du salon : livraison garantie et dans l'ordre.
        private const string SyncPrefix = "#BA#";

        private class Sync
        {
            public ulong From;
            public string Name;
            public string Map;
            public bool Accepted;
            public float Expires;
            public HashSet<ulong> Waiting; // rempli chez celui qui propose
        }

        private Sync sync;
        private float startAt;
        private string startMap;

        private static ulong Me => SteamClient.SteamId.Value;

        private void SendSync(string message) => lobby?.SendChatString(SyncPrefix + message);

        private bool FriendsHere(string map)
        {
            foreach (var r in remotes.Values)
                if (r.Map == map) return true;
            return false;
        }

        private void ProposeReset()
        {
            var map = CurrentMap();
            if (!lobby.HasValue || map == "" || sync != null) return;
            var waiting = new HashSet<ulong>();
            foreach (var pair in remotes)
                if (pair.Value.Map == map) waiting.Add(pair.Key);
            if (waiting.Count == 0) return;
            sync = new Sync { From = Me, Name = "Toi", Map = map, Accepted = true, Expires = Time.unscaledTime + 60f, Waiting = waiting };
            SendSync("propose|" + map);
        }

        private void AnswerReset(bool yes)
        {
            if (sync == null) return;
            if (yes) sync.Accepted = true;
            SendSync((yes ? "oui|" : "non|") + sync.From);
            if (!yes) sync = null;
        }

        private void OnSync(ulong from, string name, string message)
        {
            if (message.StartsWith("ping|")) { ReceivePing(from, name, message); return; }
            var parts = message.Split('|');
            if (parts.Length != 2) return;
            if (parts[0] == "propose")
            {
                if (from == Me || parts[1] != CurrentMap()) return;
                sync = new Sync { From = from, Name = name, Map = parts[1], Expires = Time.unscaledTime + 60f };
                AddChat("* " + name + L(" propose de repartir de zéro", " wants to restart from zero"));
                return;
            }
            if (sync == null || !ulong.TryParse(parts[1], out var proposer) || proposer != sync.From) return;
            if (parts[0] == "oui")
            {
                if (sync.Waiting == null || from == Me) return;
                sync.Waiting.Remove(from);
                if (sync.Waiting.Count == 0) SendSync("go|" + sync.From);
            }
            else if (parts[0] == "non")
            {
                AddChat("* " + name + L(" a refusé de repartir de zéro", " declined the restart"));
                sync = null;
            }
            else if (parts[0] == "go" && from == sync.From && sync.Accepted)
            {
                startMap = sync.Map;
                startAt = Time.unscaledTime + 3f;
                sync = null;
                ClosePanel();
            }
        }

        private void UpdateSync()
        {
            if (sync != null && (!lobby.HasValue || Time.unscaledTime > sync.Expires)) sync = null;
            if (startAt <= 0f || Time.unscaledTime < startAt) return;
            startAt = 0f;
            if (CurrentMap() == startMap) ResetRun();
            else AddChat(L("* Départ annulé pour toi : tu n'étais plus en jeu sur cette carte", "* Restart cancelled for you: you were no longer playing on this map"));
        }

        /// <summary>Même enchaînement que le « Start new Run » du jeu.</summary>
        private void ResetRun()
        {
            var modes = GameModeManager.Instance;
            var player = Player;
            if (modes == null || player == null) return;
            if (chatOpen) CloseChat();
            ClosePanel();
            player.ToggleScouting(false);
            modes.SwitchToGameMode<MenuGameMode>();
            if (inCustomMap)
            {
                MapEditor.Instance.TeleportPlayerToMapSpawn();
                player.Freeze(false);
                GameUI.Instance.SwitchToScreen<CustomMapHUDScreen>();
                modes.SwitchToGameMode<CustomMapGameMode>().ResetRun();
            }
            else
            {
                modes.stats.ResetRun();
                modes.stats.SaveCurrentMainStats();
                player.Freeze(false);
                GameUI.Instance.HUDScreen.CompleteRun(false);
                modes.SwitchToGameMode<MainGameMode>();
                GameUI.Instance.SwitchToScreen<HUDScreen>();
            }
            Plugin.Log.LogInfo("Partie relancée à zéro avec les amis.");
        }
    }
}
