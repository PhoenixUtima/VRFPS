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
    /// <summary>Munitions par chargeurs numérotés : ledger de l'hôte, listes diffusées, miroir sur chaque machine.</summary>
    public class MagazineNetworkTests : NetcodeIntegrationTest
    {
        public MagazineNetworkTests() : base(HostOrServer.Host) { }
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
        PlayerMagazines HostMags => m_PlayerNetworkObjects[HostId][HostId].GetComponent<PlayerMagazines>();
        PlayerMagazines ClientViewOfHostMags => m_PlayerNetworkObjects[ClientId][HostId].GetComponent<PlayerMagazines>();
        PlayerMagazines ServerViewOfClientMags => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();
        ItemId Item(WeaponId model) => WeaponInventory.StarterItem(HostId, model);

        [UnityTest]
        public IEnumerator HostSpawn_LoadsEveryWeapon_AndFillsChest()
        {
            yield return null;
            Assert.AreEqual(4, HostMags.Chambers.Count);
            Assert.AreEqual(11, HostMags.Magazines.Count);
            Assert.AreEqual(8, HostMags.ChestShells.Value);
            Assert.AreEqual(29, HostMags.Mirror.LoadedRounds(Item(WeaponId.Rifle)));
            Assert.IsTrue(HostMags.Mirror.Chamber(Item(WeaponId.Rifle)).Chambered);
            Assert.AreEqual(90, HostMags.Mirror.ChestRounds(AmmoType.Rifle556));
        }

        [UnityTest]
        public IEnumerator Client_SeesHostAmmo()
        {
            HostMags.ServerConsumeShot(Item(WeaponId.Rifle));
            yield return WaitForConditionOrTimeOut(() => ClientViewOfHostMags.Mirror.LoadedRounds(Item(WeaponId.Rifle)) == 28);
            AssertOnTimeout("munitions de l'hôte non vues par le client");
            Assert.AreEqual(new AmmoState(28, true, 90), ClientViewOfHostMags.View(Item(WeaponId.Rifle)));
        }

        /// <summary>Chez le propriétaire (le client), l'inventaire affiché suit le miroir de ce que l'hôte décide.</summary>
        [UnityTest]
        public IEnumerator Owner_InventoryView_FollowsServer()
        {
            var clientRifle = WeaponInventory.StarterItem(ClientId, WeaponId.Rifle);
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server?.Chamber(clientRifle) != null);
            AssertOnTimeout("armes du client jamais chargées chez l'hôte");
            ServerViewOfClientMags.ServerForceState(clientRifle, 7, false);
            var ownerLoadout = m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();
            yield return WaitForConditionOrTimeOut(() => ownerLoadout.Inventory.Get(clientRifle).Ammo.Magazine == 7);
            AssertOnTimeout("inventaire du propriétaire non recopié du miroir");
            Assert.AreEqual(new AmmoState(7, false, 90), ownerLoadout.Inventory.Get(clientRifle).Ammo);
        }

        /// <summary>Le LoadoutNet du client arrive après son spawn chez l'hôte : ses armes sont chargées à l'arrivée.</summary>
        [UnityTest]
        public IEnumerator ClientWeapons_LoadedOnHost_WhenLoadoutArrives()
        {
            var clientRifle = WeaponInventory.StarterItem(ClientId, WeaponId.Rifle);
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server?.Chamber(clientRifle) != null);
            AssertOnTimeout("armes du client jamais chargées chez l'hôte");
            Assert.AreEqual(29, ServerViewOfClientMags.Server.LoadedRounds(clientRifle));
        }

        [UnityTest]
        public IEnumerator ServerConsumeShot_UnknownWeaponFromLoadout_IsLoadedFirst()
        {
            var item = Item(WeaponId.Pistol);
            HostMags.Server.Restore(new MagazineState[0], new ChamberState[0], 0);     // simule un spawn avant LoadoutNet
            Assert.IsTrue(HostMags.ServerConsumeShot(item));
            yield return null;
            yield return null;
            Assert.AreEqual(13, HostMags.Mirror.LoadedRounds(item));
        }

        /// <summary>
        /// Latence : un miroir reconstruit avant que l'hôte ait traité le tir prédit garde ce tir (pas de balle qui
        /// « revient », donc pas de tir fantôme en fin de chargeur).
        /// </summary>
        [UnityTest]
        public IEnumerator Owner_PredictedShot_SurvivesStaleRebuild()
        {
            var clientRifle = WeaponInventory.StarterItem(ClientId, WeaponId.Rifle);
            var owner = m_PlayerNetworkObjects[ClientId][ClientId];
            var ownerMags = owner.GetComponent<PlayerMagazines>();
            Assert.IsTrue(owner.GetComponent<PlayerLoadout>().Equip(clientRifle, HandSide.Right));
            var hostView = m_PlayerNetworkObjects[HostId][ClientId];
            yield return WaitForConditionOrTimeOut(() => hostView.GetComponent<PlayerLoadout>().InHandItem == clientRifle
                && ownerMags.View(clientRifle).Chambered);
            AssertOnTimeout("arme du client pas en main chez l'hôte, ou pas chargée");

            owner.GetComponent<WeaponFiring>().RequestFire(clientRifle, new Vector3(0f, 1.4f, 0f), Vector3.forward);
            ownerMags.AdoptServer(); // reconstruction depuis des listes encore en retard
            Assert.AreEqual(28, ownerMags.View(clientRifle).Magazine, "tir prédit gardé");

            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.LoadedRounds(clientRifle) == 28
                && ownerMags.LastShotSeq.Value >= 1);
            AssertOnTimeout("tir jamais traité par l'hôte");
            yield return null;
            Assert.AreEqual(28, ownerMags.View(clientRifle).Magazine, "acquitté : pas compté deux fois");
        }

        [UnityTest]
        public IEnumerator Server_IsNullOnClient_MirrorEverywhere()
        {
            yield return null;
            Assert.IsNull(ClientViewOfHostMags.Server);
            Assert.IsNotNull(ClientViewOfHostMags.Mirror);
        }
    }
}
