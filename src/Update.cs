using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace BetonAmis
{
    /// <summary>
    /// Au lancement, compare la version avec la dernière publiée sur GitHub. Rien n'est installé sans un clic,
    /// et le fichier téléchargé doit correspondre à l'empreinte annoncée par GitHub.
    /// </summary>
    internal partial class Coop
    {
        private const string LatestRelease = "https://api.github.com/repos/Robert229919/beton-amis/releases/latest";
        private const string Downloads = "https://github.com/Robert229919/beton-amis/releases/download/";

        private class Asset { public string browser_download_url; public string digest; }

        private Asset update;
        private string updateVersion;
        private string updateStatus;
        private bool updatePrompt, updateDismissed, updating, updated;

        private IEnumerator CheckUpdate()
        {
            try { File.Delete(Plugin.Location + ".old"); }
            catch (Exception) { /* sera retiré à un prochain lancement */ }

            using (var request = UnityWebRequest.Get(LatestRelease))
            {
                request.SetRequestHeader("User-Agent", "BetonAmis");
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Plugin.Log.LogInfo("Mise à jour non vérifiée : " + request.error);
                    yield break;
                }
                Read(request.downloadHandler.text);
            }
        }

        // Lecture à la main : l'outil JSON d'Unity ne remplit pas les classes venant d'un mod.
        private void Read(string json)
        {
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
            if (!tag.Success || !Version.TryParse(tag.Groups[1].Value, out var latest)) return;
            Plugin.Log.LogInfo("Dernière version publiée : " + latest);
            if (latest <= new Version(Plugin.Version)) return;
            var file = Regex.Match(json, "\"name\"\\s*:\\s*\"BetonAmis\\.dll\"");
            if (!file.Success) return;
            var rest = json.Substring(file.Index);
            var digest = Regex.Match(rest, "\"digest\"\\s*:\\s*\"(sha256:[0-9a-f]{64})\"");
            var url = Regex.Match(rest, "\"browser_download_url\"\\s*:\\s*\"([^\"]+/BetonAmis\\.dll)\"");
            if (!digest.Success || !url.Success || !url.Groups[1].Value.StartsWith(Downloads, StringComparison.Ordinal)) return;
            update = new Asset { browser_download_url = url.Groups[1].Value, digest = digest.Groups[1].Value };
            updateVersion = latest.ToString();
        }

        private IEnumerator Download(string url, string digest, string target)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = 60;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    updateStatus = "Téléchargement impossible : " + request.error;
                    yield break;
                }
                try
                {
                    var data = request.downloadHandler.data;
                    string actual;
                    using (var sha = SHA256.Create())
                        actual = "sha256:" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
                    if (actual != digest)
                    {
                        updateStatus = "Fichier reçu incorrect : rien n'a été changé.";
                        yield break;
                    }
                    // Windows interdit d'écraser un mod chargé, mais permet de le renommer.
                    File.WriteAllBytes(target + ".new", data);
                    File.Delete(target + ".old");
                    if (File.Exists(target)) File.Move(target, target + ".old");
                    File.Move(target + ".new", target);
                    updated = true;
                    updateStatus = "Mise à jour installée. Ferme puis relance le jeu.";
                }
                catch (Exception e)
                {
                    updateStatus = "Erreur : " + e.Message;
                    Plugin.Log.LogError(e);
                }
            }
        }

        private IEnumerator Apply()
        {
            updating = true;
            updateStatus = "Téléchargement...";
            yield return Download(update.browser_download_url, update.digest, Plugin.Location);
            updating = false;
        }

        /// <summary>La proposition s'affiche dans les menus, et bloque les clics vers le jeu tant qu'elle est là.</summary>
        private void UpdateDialog(float width, float height, string map)
        {
            bool wanted = update != null && !updateDismissed && !panelOpen && !chatOpen && map == "";
            if (wanted != updatePrompt)
            {
                updatePrompt = wanted;
                if (wanted) BlockGame();
                else if (!panelOpen && !chatOpen) UnblockGame();
            }
            if (!updatePrompt) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var box = new Rect((width - 440f) / 2f, (height - 210f) / 2f, 440f, 210f);
            Fill(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), Yellow);
            Fill(box, Black);
            GUI.DrawTextureWithTexCoords(new Rect(box.x, box.y, box.width, 10f), stripes, new Rect(0f, 0f, box.width / 20f, 0.5f));
            float left = box.x + 20f, inner = box.width - 40f;
            GUI.Label(new Rect(left, box.y + 22f, inner, 40f), "MISE À JOUR " + updateVersion, title);
            GUI.Label(new Rect(left, box.y + 70f, inner, 48f),
                updateStatus ?? "Tu as la version " + Plugin.Version + ". Tes amis doivent avoir la même que toi.", small);
            if (!updated && !updating && GUI.Button(new Rect(left, box.y + 126f, inner, 36f), "METTRE À JOUR", primary)) StartCoroutine(Apply());
            if (!updating && GUI.Button(new Rect(left, box.y + 170f, inner, 28f), updated ? "OK" : "PLUS TARD", outline)) updateDismissed = true;
        }
    }
}
