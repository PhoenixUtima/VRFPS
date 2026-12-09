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
            Assert.AreEqual(3, HostMags.Chambers.Count, "pistolet, fusil d'assaut, précision (pompe au râtelier)");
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
    
        // ---------- E3 : intentions par main ----------

        static readonly Pose AwayPose = new Pose(new Vector3(0f, 1f, 0.5f), Quaternion.identity);
        PlayerMagazines ClientMags => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerMagazines>();

        IEnumerator ClientReady()
        {
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count == 3);
            AssertOnTimeout("chargeurs du client jamais publiés");
        }

        IEnumerator ClientEquip(WeaponId model, HandSide hand)
        {
            var owner = m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();
            Assert.IsTrue(owner.Equip(model, hand));
            var hostView = m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerLoadout>();
            yield return WaitForConditionOrTimeOut(() => hostView.Grip.Value.Holds(hand));
            AssertOnTimeout("prise du client jamais vue par l'hôte");
        }

        [UnityTest]
        public IEnumerator Client_TakesFromChest_HostAndClientAgree()
        {
            yield return ClientReady();
            ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
            AssertOnTimeout("chargeur jamais arrivé en main");
            Assert.AreEqual(ServerViewOfClientMags.Server.InHand(HandSide.Left).Id, ClientMags.Mirror.InHand(HandSide.Left).Id);
            Assert.AreEqual(2, ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count);
        }

        [UnityTest]
        public IEnumerator Client_TakeThenReleaseAtOnce_EndsInPouch()
        {
            yield return ClientReady();
            ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
            ClientMags.RequestRelease(HandSide.Left, true, AwayPose, Vector3.zero, Vector3.zero); // même image
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null
                                                      && ClientMags.Mirror.PouchMags(AmmoType.Rifle556).Count == 3
                                                      && ServerViewOfClientMags.Server.PouchMags(AmmoType.Rifle556).Count == 3);
            AssertOnTimeout("le chargeur n'est pas revenu dans sa poche");
            Assert.AreEqual(0, DroppedMagazine.All.Count);
        }

        [UnityTest]
        public IEnumerator Server_RefusesTake_WithHandHoldingWeapon()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            Assert.IsFalse(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, HandSide.Right));
            Assert.IsTrue(ServerViewOfClientMags.ServerTake(AmmoType.Rifle556, HandSide.Left));
        }

        // ---------- E4 : retirer et insérer à la main ----------

        PlayerLoadout ClientOwnerLoadout => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();
        PlayerLoadout ServerViewOfClientLoadout => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerLoadout>();
        ItemId ClientItem(WeaponId model) => ClientOwnerLoadout.Inventory.FindModel(model).Value;
        ItemId ClientRifle => ClientItem(WeaponId.Rifle);

        IEnumerator ClientSetMode(ItemId item, FireMode mode)
        {
            ClientOwnerLoadout.Inventory.Get(item).Mode = mode;
            ClientOwnerLoadout.Publish();
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientLoadout.Loadout.Value.Get(item).Mode == mode);
            AssertOnTimeout("mode du client jamais vu par l'hôte");
        }

        /// <summary>Bug mineur : arrêtoir et culasse manœuvrés par un client = prédits, sans attendre l'hôte, puis confirmés.</summary>
        [UnityTest]
        public IEnumerator Client_LockOpenAndRack_PredictedAtOnce_ThenConfirmed()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            int loaded = ClientMags.Mirror.LoadedRounds(ClientRifle);
            Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).Chambered);

            ClientMags.RequestLockOpen(ClientRifle);
            Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).BoltLocked, "bloquée tout de suite");
            Assert.IsFalse(ClientMags.Mirror.Chamber(ClientRifle).Chambered, "balle partie tout de suite");
            ClientMags.RequestRack(ClientRifle);
            Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).Chambered, "rechambrée tout de suite");
            Assert.AreEqual(loaded - 1, ClientMags.Mirror.LoadedRounds(ClientRifle));

            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.LoadedRounds(ClientRifle) == loaded - 1);
            AssertOnTimeout("l'hôte n'a jamais traité les manœuvres");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(loaded - 1, ClientMags.Mirror.LoadedRounds(ClientRifle), "pas rejouées deux fois");
            Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).Chambered);
            Assert.IsFalse(ClientMags.Mirror.Chamber(ClientRifle).BoltLocked);
        }

        [UnityTest]
        public IEnumerator Client_TakesMagOutInSafe_ThenInsertsFromChest()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            yield return ClientSetMode(ClientRifle, FireMode.Safe);
            ClientMags.RequestTakeFromWeapon(ClientRifle, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
            AssertOnTimeout("chargeur jamais sorti");
            Assert.IsTrue(ClientMags.Mirror.Chamber(ClientRifle).Inserted.IsNone);
            ServerViewOfClientMags.ServerStore(HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) == null);
            ClientMags.RequestTake(AmmoType.Rifle556, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => ClientMags.Mirror.InHand(HandSide.Left) != null);
            AssertOnTimeout("chargeur jamais pris sur la plaque");
            ClientMags.RequestInsert(ClientRifle, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => !ClientMags.Mirror.Chamber(ClientRifle).Inserted.IsNone);
            AssertOnTimeout("chargeur jamais engagé");
            Assert.IsNull(ClientMags.Mirror.InHand(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Server_RefusesTakeOut_NotSafe_WithRounds()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientRifle, HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Server_RefusesTakeOut_WithHandHoldingWeapon_OrWeaponNotInHand()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            yield return ClientSetMode(ClientRifle, FireMode.Safe);
            Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientRifle, HandSide.Right), "main qui tient l'arme");
            Assert.IsFalse(ServerViewOfClientMags.ServerTakeFromWeapon(ClientItem(WeaponId.Sniper), HandSide.Left), "arme pas en main");
            Assert.IsTrue(ServerViewOfClientMags.ServerTakeFromWeapon(ClientRifle, HandSide.Left));
        }

        [UnityTest]
        public IEnumerator Client_TakeOutThenInsertAtOnce_EndsInserted()
        {
            yield return ClientReady();
            yield return ClientEquip(WeaponId.Rifle, HandSide.Right);
            yield return ClientSetMode(ClientRifle, FireMode.Safe);
            ClientMags.RequestTakeFromWeapon(ClientRifle, HandSide.Left);
            ClientMags.RequestInsert(ClientRifle, HandSide.Left); // même image
            yield return WaitForConditionOrTimeOut(() => ServerViewOfClientMags.Server.InHand(HandSide.Left) == null
                                                      && !ServerViewOfClientMags.Server.Chamber(ClientRifle).Inserted.IsNone
                                                      && ClientMags.Mirror.InHand(HandSide.Left) == null);
            AssertOnTimeout("le chargeur aurait dû revenir dans l'arme");
        }
    }
}
