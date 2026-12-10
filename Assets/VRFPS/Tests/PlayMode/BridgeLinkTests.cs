using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Invité en WebSocket à travers le relais, sans Internet ni certificat : la partie marche, et la mesure aussi.</summary>
    public class BridgeLinkTests : NetcodeIntegrationTest
    {
        public BridgeLinkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        BridgeLink _link;

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            var host = (UnityTransport)m_ServerNetworkManager.NetworkConfig.NetworkTransport;
            var guest = (UnityTransport)m_ClientNetworkManagers[0].NetworkConfig.NetworkTransport;
            _link = new BridgeLink("127.0.0.1", host.ConnectionData.Port, secure: false);
            host.UseWebSockets = guest.UseWebSockets = true;
            guest.ConnectionData.Port = _link.Port;
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            _link?.Dispose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Guest_Plays_ThroughTheRelay_AndIsMeasured()
        {
            var guest = m_ClientNetworkManagers[0];
            Assert.IsTrue(guest.IsConnectedClient);
            Assert.AreEqual(2, guest.SpawnManager.SpawnedObjects.Count, "les deux joueurs");
            Assert.Greater(_link.BytesIn, 0);
            Assert.Greater(_link.BytesOut, 0);

            NetworkProbe.Attach(m_ServerNetworkManager, 2);
            var probe = NetworkProbe.Attach(guest, 2, _link);
            float limit = Time.realtimeSinceStartup + 15f;
            while (!probe.Done && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsTrue(probe.Done);
            Assert.Greater(probe.Fast.Count, 10, probe.Summary());
            Assert.Greater(probe.Safe.Count, 10, probe.Summary());
            Assert.Greater(probe.Gaps.Count, 10, probe.Summary());
        }

        [UnityTest]
        public IEnumerator RelayClosed_GuestIsDisconnected()
        {
            var guest = m_ClientNetworkManagers[0];
            _link.Dispose();
            float limit = Time.realtimeSinceStartup + 15f;
            while (guest.IsConnectedClient && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsFalse(guest.IsConnectedClient, "le jeu voit la coupure");
        }
    }
}
