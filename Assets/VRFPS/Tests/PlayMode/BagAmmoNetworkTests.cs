using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R4 : un client range un chargeur et une cartouche dans le sac ; l'hôte fait foi, le miroir suit.</summary>
    public class BagAmmoNetworkTests : NetcodeIntegrationTest
    {
        public BagAmmoNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        PlayerMagazines Owner => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerMagazines>();
        PlayerMagazines OnHost => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();

        [UnityTest]
        public IEnumerator Client_StoresAndTakesMag_HostMirrors()
        {
            yield return WaitForConditionOrTimeOut(() => OnHost.Server != null && OnHost.Server.PouchMags(AmmoType.Rifle556).Count > 0);
            AssertOnTimeout("plastron du client jamais rempli");
            Assert.IsTrue(OnHost.ServerTake(AmmoType.Rifle556, HandSide.Left));
            OnHost.ServerForceMagRounds(HandSide.Left, 17);
            yield return WaitForConditionOrTimeOut(() => Owner.Mirror.InHand(HandSide.Left)?.Rounds == 17);
            AssertOnTimeout("chargeur en main jamais vu");
            var id = Owner.Mirror.InHand(HandSide.Left).Id;

            Owner.RequestStoreInBag(HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => Owner.Mirror.BagMags().Any(m => m.Id == id));
            AssertOnTimeout("rangé jamais vu au miroir");
            Assert.AreEqual(MagLocation.Bag, OnHost.Server.Magazine(id).Where);
            Assert.AreEqual(17, OnHost.Server.Magazine(id).Rounds);

            Owner.RequestTakeFromBag(id, HandSide.Right);
            yield return WaitForConditionOrTimeOut(() => Owner.Mirror.InHand(HandSide.Right)?.Id == id);
            AssertOnTimeout("repris jamais vu");
            Assert.AreEqual(17, Owner.Mirror.InHand(HandSide.Right).Rounds);
        }

        [UnityTest]
        public IEnumerator Client_StoresShell_CountMirrored_RefusedTakeSignalled()
        {
            yield return WaitForConditionOrTimeOut(() => OnHost.Server != null && OnHost.Server.ChestShells > 0);
            AssertOnTimeout("cartouchière jamais remplie");
            Assert.IsTrue(OnHost.ServerTakeShell(HandSide.Left));
            Owner.RequestStoreShellInBag(HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => Owner.Mirror.BagShells == 1);
            AssertOnTimeout("cartouche du sac jamais vue");
            Assert.IsFalse(Owner.Mirror.ShellInHand(HandSide.Left));

            HandSide? refused = null;
            Owner.BagTakeRefused += h => refused = h;
            Owner.RequestTakeFromBag(new ItemId(123456), HandSide.Right);
            yield return WaitForConditionOrTimeOut(() => refused.HasValue);
            AssertOnTimeout("refus jamais signalé");
            Assert.AreEqual(HandSide.Right, refused.Value);
        }
    }
}
