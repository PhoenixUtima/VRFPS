using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>
    /// Entrée de Cloudflare. L'adresse d'un pont gratuit n'existe parfois que plusieurs minutes après son ouverture (cloudflared,
    /// ticket 1835), et un DNS interrogé trop tôt retient « inconnue » jusqu'à une demi-heure : on demande donc à Cloudflare
    /// même, par une adresse connue, en lui donnant le nom du pont.
    /// </summary>
    public static class BridgeEdge
    {
        /// <summary>Nom toujours connu, servi par la même entrée que les ponts.</summary>
        const string Door = "api.trycloudflare.com";
        const int TimeoutMs = 8000;

        /// <summary>Où joindre ce pont : son adresse, ou l'entrée commune si le DNS ne le connaît pas (encore).</summary>
        /// <exception cref="SocketException">Pas d'Internet.</exception>
        public static IPAddress Resolve(string hostName)
        {
            try { return Pick(Dns.GetHostAddresses(hostName)); }
            catch (SocketException) { return Pick(Dns.GetHostAddresses(Door)); }
        }

        static IPAddress Pick(IPAddress[] all)
        {
            foreach (var a in all) if (a.AddressFamily == AddressFamily.InterNetwork) return a;
            return all.Length > 0 ? all[0] : throw new SocketException((int)SocketError.HostNotFound);
        }

        /// <summary>Le pont est joignable depuis Internet. Ne lève rien : pas de réponse = pas encore.</summary>
        public static Task<bool> Reachable(string hostName) => Task.Run(() =>
        {
            try { return Ask(Pick(Dns.GetHostAddresses(Door)), BridgeRules.SecurePort, hostName, true); }
            catch (Exception e) when (e is SocketException || e is IOException || e is System.Security.Authentication.AuthenticationException) { return false; }
        });

        /// <param name="secure">Faux : essais automatiques, sans certificat.</param>
        public static bool Ask(IPAddress address, int port, string hostName, bool secure)
        {
            using var client = new TcpClient(address.AddressFamily) { SendTimeout = TimeoutMs, ReceiveTimeout = TimeoutMs };
            client.Connect(address, port);
            Stream stream = client.GetStream();
            if (secure)
            {
                var tls = new SslStream(stream);
                tls.AuthenticateAsClient(hostName);
                stream = tls;
            }
            var ask = Encoding.ASCII.GetBytes($"HEAD / HTTP/1.1\r\nHost: {hostName}\r\nConnection: close\r\n\r\n");
            stream.Write(ask, 0, ask.Length);
            stream.Flush();
            using var reader = new StreamReader(stream, Encoding.ASCII);
            return BridgeRules.Published(reader.ReadLine());
        }
    }
}
