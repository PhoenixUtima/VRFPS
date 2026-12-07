using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace VRFPS.Tests
{
    /// <summary>
    /// Plusieurs dossiers de travail lancent leurs tests réseau en même temps : chaque test prend un port UDP libre
    /// (au lieu du 7777 par défaut, qui fait échouer le démarrage avec « Failed to start instances »).
    /// </summary>
    public static class TestNetwork
    {
        public static ushort FreePort()
        {
            using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)probe.Client.LocalEndPoint).Port;
        }

        /// <summary>À appeler dans OnServerAndClientsCreated : même port libre pour l'hôte et ses clients.</summary>
        public static void UseFreePort(NetworkManager[] managers)
        {
            ushort port = FreePort();
            foreach (var m in managers)
                if (m && m.NetworkConfig.NetworkTransport is UnityTransport t) t.ConnectionData.Port = port;
        }

        /// <summary>À appeler dans OnNewClientCreated : le client arrivé en cours de partie vise le port de l'hôte.</summary>
        public static void Follow(NetworkManager host, NetworkManager client)
        {
            if (host.NetworkConfig.NetworkTransport is UnityTransport h && client.NetworkConfig.NetworkTransport is UnityTransport c)
                c.ConnectionData.Port = h.ConnectionData.Port;
        }
    }
}
