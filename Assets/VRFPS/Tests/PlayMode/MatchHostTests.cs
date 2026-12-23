using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Tests
{
    /// <summary>Entrée dans une partie : code, places, place donnée par l'hôte.</summary>
    public class MatchHostTests : NetcodeIntegrationTest
    {
        const string Code = "ABC234";
        string _ticket;

        public MatchHostTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            MatchHost.Attach(m_ServerNetworkManager, new MatchSetup(Opposition.PlayersOnly, 2, MatchAccess.Solo), 0, Code);
        }

        protected override void OnNewClientCreated(NetworkManager client)
        {
            TestNetwork.Follow(m_ServerNetworkManager, client);
            client.NetworkConfig.ConnectionApproval = true;
            client.NetworkConfig.ConnectionData = JoinTicket.Write(_ticket, "");
            base.OnNewClientCreated(client);
        }

        IEnumerator Refused(string ticket, JoinAnswer why)
        {
            _ticket = ticket;
            var client = CreateNewClient();
            client.StartClient();
            yield return WaitForConditionOrTimeOut(() => !string.IsNullOrEmpty(client.DisconnectReason));
            AssertOnTimeout("Pas de raison reçue");
            Assert.AreEqual(JoinTicket.Reason(why), client.DisconnectReason);
            Assert.IsFalse(client.IsConnectedClient);
        }

        [UnityTest]
        public IEnumerator WrongCode_IsRefused_WithTheReason() => Refused("ZZZ999", JoinAnswer.WrongCode);

        [UnityTest]
        public IEnumerator GoodCode_Enters_OnItsOwnSpot_ThenTheMatchIsFull()
        {
            _ticket = Code;
            yield return CreateAndStartNewClient();
            var client = m_ClientNetworkManagers.Last();
            Assert.AreEqual(0, m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>().Spot);
            Assert.AreEqual(1, client.LocalClient.PlayerObject.GetComponent<PlayerAvatar>().Spot, "connue de l'invité dès son apparition");
            yield return Refused(Code, JoinAnswer.Full);
        }
    }

    /// <summary>Recherche sur le réseau local et ouverture du pont, sans Cloudflare.</summary>
    public class MatchOpeningTests
    {
        static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        [UnityTest]
        public IEnumerator Lan_FindsTheMatchOfThisCode_Only()
        {
            int port = TestNetwork.FreePort();
            using var beacon = new LanBeacon("ABC234", 7788, port);
            var found = LanBeacon.Search("ABC234", 2f, port);
            yield return Wait(() => found.IsCompleted, 5f, "recherche");
            Assert.IsNotNull(found.Result);
            Assert.AreEqual(7788, found.Result.Port);
            var other = LanBeacon.Search("ZZZ999", 0.4f, port);
            yield return Wait(() => other.IsCompleted, 5f, "autre recherche");
            Assert.IsNull(other.Result);
        }

        [Test]
        public void Bridge_TakesTheProgramShippedWithTheGame_First()
        {
            var game = System.IO.Path.Combine(Application.temporaryCachePath, "jeu-" + System.Guid.NewGuid().ToString("N"));
            var folder = System.IO.Path.Combine(game, BridgeHost.Folder);
            var elsewhere = BridgeHost.Find(game);
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var own = System.IO.Path.Combine(folder, "cloudflared.exe");
                Assert.AreNotEqual(own, elsewhere);
                System.IO.File.WriteAllText(own, "");
                Assert.AreEqual(own, BridgeHost.Find(game));
            }
            finally { System.IO.Directory.Delete(game, true); }
        }

        [Test]
        public void Bridge_IsReachable_OnlyOnceCloudflareKnowsIt([Values(530, 502)] int code)
        {
            var edge = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            edge.Start();
            try
            {
                var asked = System.Threading.Tasks.Task.Run(() =>
                {
                    using var client = edge.AcceptTcpClient();
                    var stream = client.GetStream();
                    var buffer = new byte[1024];
                    int n = stream.Read(buffer, 0, buffer.Length);
                    var answer = System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 {code} x\r\nConnection: close\r\n\r\n");
                    stream.Write(answer, 0, answer.Length);
                    return System.Text.Encoding.ASCII.GetString(buffer, 0, n);
                });
                int port = ((System.Net.IPEndPoint)edge.LocalEndpoint).Port;
                Assert.AreEqual(code != 530, BridgeEdge.Ask(System.Net.IPAddress.Loopback, port, "un-deux.trycloudflare.com", false));
                StringAssert.Contains("Host: un-deux.trycloudflare.com\r\n", asked.Result);
            }
            finally { edge.Stop(); }
        }

        static BridgeHost Fake(string lines) => new BridgeHost("cmd.exe", "/c \"(" + lines + ") 1>&2\"");

        [UnityTest]
        public IEnumerator Bridge_OpensWhenRegistered_AndItsProgramStopsWithIt()
        {
            var bridge = Fake("echo INF https://un-deux.trycloudflare.com & echo INF Registered tunnel connection & ping -n 60 127.0.0.1");
            yield return Wait(() => bridge.State == BridgeState.Open, 5f, "pont ouvert");
            Assert.AreEqual("un-deux.trycloudflare.com", bridge.HostName);
            int id = bridge.ProcessId;
            bridge.Dispose();
            yield return Wait(() => !Running(id), 5f, "programme fermé");
        }

        static bool Running(int id)
        {
            try { using var p = Process.GetProcessById(id); return !p.HasExited; }
            catch (ArgumentException) { return false; }
        }

        [UnityTest]
        public IEnumerator Bridge_ProgramThatStops_IsAFailure()
        {
            using var bridge = Fake("echo INF rien");
            yield return Wait(() => bridge.State == BridgeState.Failed, 5f, "échec vu");
            Assert.IsNull(bridge.HostName);
        }
    }
}
