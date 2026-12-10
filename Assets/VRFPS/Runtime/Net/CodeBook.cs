using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>
    /// Annuaire des codes (service « annuaire/ » du dépôt) : un code à 6 caractères, l'adresse du pont de l'hôte. Les tâches
    /// ne lancent jamais d'erreur : elles rendent une raison à montrer au joueur.
    /// </summary>
    public static class CodeBook
    {
        public const string DefaultUrl = "https://vrfps-codes.jdrplay.workers.dev";
        public const string Silent = "L'annuaire des codes ne répond pas. Vérifie ta connexion Internet.";

        // Noms des champs du service.
        [Serializable] class Entry { public string adresse, code, cle; }

        public readonly struct Answer
        {
            public string Address { get; }
            public string Code { get; }
            /// <summary>Preuve d'être l'hôte : prolonger ou fermer ce code.</summary>
            public string Key { get; }
            /// <summary>Null : c'est fait.</summary>
            public string Error { get; }
            /// <summary>Le service a répondu que ce code n'existe pas (ou plus).</summary>
            public bool Unknown { get; }

            public Answer(string address, string code, string key)
            {
                Address = address;
                Code = code;
                Key = key;
                Error = null;
                Unknown = false;
            }

            public Answer(string error, bool unknown)
            {
                Address = Code = Key = null;
                Error = error;
                Unknown = unknown;
            }
        }

        static readonly HttpClient s_http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        static string Url => (Desktop.DesktopMode.Launch.Directory ?? DefaultUrl).TrimEnd('/') + "/parties";

        /// <summary>Hôte : un code neuf pour cette adresse.</summary>
        public static Task<Answer> Open(string address) =>
            Ask(HttpMethod.Post, Url, JsonUtility.ToJson(new Entry { adresse = address }), null);

        /// <summary>Invité : où est la partie de ce code.</summary>
        public static Task<Answer> Find(string code) => Ask(HttpMethod.Get, Url + "/" + code, null, null);

        /// <summary>Hôte : le code reste bon encore 10 minutes.</summary>
        public static Task<Answer> Renew(string code, string key) => Ask(HttpMethod.Put, Url + "/" + code, null, key);

        public static Task<Answer> Close(string code, string key) => Ask(HttpMethod.Delete, Url + "/" + code, null, key);

        static Task<Answer> Ask(HttpMethod method, string url, string json, string key) => Task.Run(async () =>
        {
            try
            {
                using var request = new HttpRequestMessage(method, url);
                if (json != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                if (key != null) request.Headers.Add("x-cle", key);
                using var response = await s_http.SendAsync(request).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound) return new Answer("Aucune partie ouverte avec ce code.", true);
                if ((int)response.StatusCode == 429) return new Answer("Trop d'essais : attends une minute.", false);
                if (!response.IsSuccessStatusCode) return new Answer(Silent, false);
                var entry = JsonUtility.FromJson<Entry>(await response.Content.ReadAsStringAsync().ConfigureAwait(false)) ?? new Entry();
                // Seulement un pont : le service ne peut pas envoyer l'invité ailleurs.
                if (method == HttpMethod.Get && BridgeRules.HostName(entry.adresse) == null) return new Answer(Silent, false);
                if (method == HttpMethod.Post && !JoinCode.IsComplete(entry.code)) return new Answer(Silent, false);
                return new Answer(entry.adresse, entry.code, entry.cle);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VRFPS] annuaire : " + e.Message);
                return new Answer(Silent, false);
            }
        });
    }
}
