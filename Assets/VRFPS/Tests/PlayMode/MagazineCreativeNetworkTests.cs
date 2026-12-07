using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Hôte en créatif : le miroir des clients applique les mêmes règles (mode de jeu répliqué).</summary>
    public class MagazineCreativeNetworkTests : NetcodeIntegrationTest
    {
        public MagazineCreativeNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;
        AmmoSettings _previous;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            _previous = PlayerMagazines.DefaultSettings;
            PlayerMagazines.DefaultSettings = new AmmoSettings { Mode = GameMode.Creative };
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            PlayerMagazines.DefaultSettings = _previous;
            Object.Destroy(_templates);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Client_Mirror_UsesHostMode()
        {
            ulong host = m_ServerNetworkManager.LocalClientId, client = m_ClientNetworkManagers[0].LocalClientId;
            var hostMags = m_PlayerNetworkObjects[host][host].GetComponent<PlayerMagazines>();
            var hostOnClient = m_PlayerNetworkObjects[client][host].GetComponent<PlayerMagazines>();
            var rifle = WeaponInventory.StarterItem(host, WeaponId.Rifle);
            hostMags.ServerForceState(rifle, 10, true);
            yield return WaitForConditionOrTimeOut(() => hostOnClient.View(rifle).Magazine == 10);
            AssertOnTimeout("état de l'hôte non reçu");
            Assert.AreEqual(GameMode.Creative, hostOnClient.Mirror.Settings.Mode);
            Assert.IsTrue(hostOnClient.Mirror.CanQuickSwap(rifle), "créatif : B accepté même sans chargeur plus plein");
            Assert.IsTrue(hostMags.Mirror.CanQuickSwap(rifle), "et chez l'hôte propriétaire");
        }
    }
}
