using System;
using System.Collections.Generic;
using System.Text;

namespace VRFPS.Core
{
    /// <summary>Partie à travers un pont Cloudflare (calculs purs) : <c>BridgeLink</c> fait le transport.</summary>
    public static class BridgeRules
    {
        /// <summary>Port chiffré de tous les ponts.</summary>
        public const int SecurePort = 443;
        const string QuickTunnel = ".trycloudflare.com";

        /// <summary>Nom de domaine d'un pont (« https://… », « wss://… » ou « ….trycloudflare.com ») ; null : adresse directe.</summary>
        public static string HostName(string typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            var name = typed.Trim();
            bool secure = false;
            foreach (var scheme in new[] { "https://", "wss://" })
                if (name.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(scheme.Length);
                    secure = true;
                    break;
                }
            name = name.TrimEnd('/').ToLowerInvariant();
            if (Uri.CheckHostName(name) != UriHostNameType.Dns) return null;
            return secure || name.EndsWith(QuickTunnel, StringComparison.Ordinal) ? name : null;
        }

        /// <summary>Adresse du pont annoncée dans une ligne de cloudflared (« https://….trycloudflare.com ») ; null : pas celle-ci.</summary>
        public static string TunnelHost(string line)
        {
            int end = line.IndexOf(QuickTunnel, StringComparison.OrdinalIgnoreCase);
            int start = end < 0 ? -1 : line.LastIndexOf("https://", end, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return null;
            var host = HostName(line.Substring(start, end - start) + QuickTunnel);
            return host == "api" + QuickTunnel ? null : host; // le service lui-même, cité dans ses erreurs
        }

        /// <summary>Le pont est relié à Cloudflare : on peut y passer.</summary>
        public static bool TunnelReady(string line) => line.Contains("Registered tunnel connection");

        /// <summary>
        /// Première ligne répondue par Cloudflare pour ce pont : 530, il ne le connaît pas encore ; autre chose, il y mène (l'hôte
        /// répond mal à une page web, 502 compris : peu importe).
        /// </summary>
        public static bool Published(string statusLine)
        {
            var parts = (statusLine ?? "").Split(' ');
            return parts.Length >= 2 && parts[0].StartsWith("HTTP/", StringComparison.Ordinal)
                && int.TryParse(parts[1], out int code) && code != 530 && code != 429;
        }

        /// <summary>
        /// Première demande d'Unity Transport, avec le nom de domaine dans « Host » : Unity y met l'adresse IP, et Cloudflare,
        /// qui choisit le destinataire d'après ce nom, répond 403. Null : en-têtes pas encore entiers.
        /// </summary>
        public static byte[] WithHost(byte[] request, int length, string hostName)
        {
            var text = Encoding.ASCII.GetString(request, 0, length);
            int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (end < 0) return null;
            int start = text.IndexOf("\r\nHost:", 0, end, StringComparison.OrdinalIgnoreCase);
            var line = Encoding.ASCII.GetBytes("\r\nHost: " + hostName);
            int cut = start < 0 ? end : start;
            int resume = start < 0 ? end : text.IndexOf("\r\n", start + 2, StringComparison.Ordinal);
            var result = new byte[cut + line.Length + length - resume];
            Buffer.BlockCopy(request, 0, result, 0, cut);
            Buffer.BlockCopy(line, 0, result, cut, line.Length);
            Buffer.BlockCopy(request, resume, result, cut + line.Length, length - resume);
            return result;
        }
    }

    /// <summary>Mesures d'une liaison (ms) : médiane, pires cas, dépassements.</summary>
    public class LinkStats
    {
        readonly List<float> _values = new List<float>();
        bool _sorted = true;

        public int Count => _values.Count;

        public void Add(float ms)
        {
            _values.Add(ms);
            _sorted = false;
        }

        public void Clear() => _values.Clear();

        /// <summary>Valeur sous laquelle se trouvent <paramref name="percent"/> % des mesures ; 0 sans mesure.</summary>
        public float Percentile(int percent)
        {
            if (_values.Count == 0) return 0f;
            if (!_sorted) _values.Sort();
            _sorted = true;
            int rank = (_values.Count * percent + 99) / 100;
            return _values[Math.Max(0, Math.Min(_values.Count, rank) - 1)];
        }

        public int Above(float ms)
        {
            int n = 0;
            foreach (var v in _values) if (v > ms) n++;
            return n;
        }
    }
}
