using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// R2 : une arme au sol se ramasse par n'importe qui, avec son état et ses balles ; l'hôte réserve la prise
    /// (un seul preneur) ; une arme tombée hors du monde disparaît.
    /// </summary>
    public class GroundPickUpTests : NetcodeIntegrationTest
    {
        public GroundPickUpTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedWeapon");
            m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab = DroppedWeapon.Configure(dropped);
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
        PlayerLoadout HostLoadout => m_PlayerNetworkObjects[HostId][HostId].GetComponent<PlayerLoadout>();
        PlayerMagazines HostMags => m_PlayerNetworkObjects[HostId][HostId].GetComponent<PlayerMagazines>();
        PlayerLoadout ClientLoadout => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();
        PlayerMagazines ClientMags => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerMagazines>();
        PlayerMagazines HostViewOfClientMags => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();
        PlayerLoadout HostViewOfClientLoadout => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerLoadout>();
        ItemId HostRifle => WeaponInventory.StarterItem(HostId, WeaponId.Rifle);

        DroppedWeapon On(NetworkManager nm, ItemId item) =>
            DroppedWeapon.All.FirstOrDefault(w => w && w.IsSpawned && w.NetworkManager == nm && w.Item == item);

        /// <summary>L'hôte tire <paramref name="shots"/> balles puis lâche son fusil, figé en l'air, vu du client.</summary>
        IEnumerator HostDropsRifle(int shots, float y = 1.2f)
        {
            for (int i = 0; i < shots; i++) HostMags.ServerConsumeShot(HostRifle);
            Assert.IsTrue(HostLoadout.Equip(HostRifle, HandSide.Right));
            yield return null;
            HostLoadout.ReleaseHeld(null, new Pose(new Vector3(0.5f, y, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            if (y <= DroppedWeapon.LostBelowY) yield break;
            yield return WaitForConditionOrTimeOut(() => On(m_ServerNetworkManager, HostRifle));
            AssertOnTimeout("l'hôte n'a pas fait apparaître son arme lâchée");
            On(m_ServerNetworkManager, HostRifle).GetComponent<Rigidbody>().isKinematic = true;
            yield return WaitForConditionOrTimeOut(() => On(m_ClientNetworkManagers[0], HostRifle));
            AssertOnTimeout("le client ne voit pas l'arme au sol");
        }

        static readonly Vector3 DropPoint = new Vector3(0.5f, 1.2f, 0.5f);

        /// <summary>Le client pose sa main ici et attend que l'hôte la voie (l'hôte vérifie la portée du ramassage).</summary>
        IEnumerator ClientHandAt(Vector3 p, HandSide side = HandSide.Right)
        {
            m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerAvatar>().Hand(side).position = p;
            var seen = m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerAvatar>().Hand(side);
            yield return WaitForConditionOrTimeOut(() => Vector3.Distance(seen.position, p) < 0.01f);
            AssertOnTimeout("main du client pas reçue par l'hôte");
        }

        [UnityTest]
        public IEnumerator FarHand_PickUpRefusedByHost_StaysOnGround()
        {
            yield return HostDropsRifle(0);
            ClientFreesLongGunSlot();
            yield return ClientHandAt(DropPoint + new Vector3(0f, 0f, 6f));
            Assert.IsTrue(ClientLoadout.PickUp(On(m_ClientNetworkManagers[0], HostRifle), HandSide.Right, GripPart.Grip),
                "client trafiqué : prise prédite de loin");
            yield return WaitForConditionOrTimeOut(() => !ClientLoadout.Inventory.Contains(HostRifle));
            AssertOnTimeout("l'hôte a accepté un ramassage à 6 m");
            Assert.IsNotNull(On(m_ServerNetworkManager, HostRifle), "l'arme reste au sol");
            Assert.IsNotNull(HostMags.Server.Chamber(HostRifle), "ses balles restent à l'hôte");
        }

        /// <summary>Le client repose son fusil d'assaut (deux armes longues au plus) : place libre pour celui de l'hôte.</summary>
        void ClientFreesLongGunSlot()
        {
            ClientLoadout.Inventory.Remove(WeaponInventory.StarterItem(ClientId, WeaponId.Rifle));
            ClientLoadout.Publish();
        }

        /// <summary>Retour casque (2026-12-10) : pistolet lâché culasse bloquée → culasse en arrière au sol, chez tous.</summary>
        [UnityTest]
        public IEnumerator DroppedPistol_SlideLockedBack_SeenByAll()
        {
            var pistol = WeaponInventory.StarterItem(HostId, WeaponId.Pistol);
            HostMags.ServerForceState(pistol, 0, false); // vide : culasse bloquée en arrière
            Assert.IsTrue(HostMags.Server.Chamber(pistol).BoltLocked);
            Assert.IsTrue(HostLoadout.Equip(pistol, HandSide.Right));
            yield return null;
            HostLoadout.ReleaseHeld(null, new Pose(new Vector3(0.5f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => On(m_ServerNetworkManager, pistol));
            AssertOnTimeout("pistolet pas au sol chez l'hôte");
            On(m_ServerNetworkManager, pistol).GetComponent<Rigidbody>().isKinematic = true; // pas de sol dans le test
            yield return WaitForConditionOrTimeOut(() => On(m_ClientNetworkManagers[0], pistol));
            AssertOnTimeout("le client ne voit pas le pistolet");
            float back = ActionRules.For(WeaponId.Pistol).MaxTravel;
            yield return WaitForConditionOrTimeOut(() =>
                Mathf.Abs(On(m_ClientNetworkManagers[0], pistol).View.ActionMoving.localPosition.magnitude - back) < 1e-4f);
            AssertOnTimeout("le client voit la culasse en avant");
            var host = On(m_ServerNetworkManager, pistol).View;
            Assert.AreEqual(back, host.ActionMoving.localPosition.magnitude, 1e-4f, "culasse en arrière chez l'hôte");

            HostMags.ServerForceState(pistol, 5, true); // rechargé (diagnostic) : culasse revenue en avant
            yield return WaitForConditionOrTimeOut(() => On(m_ClientNetworkManagers[0], pistol).View.ActionMoving.localPosition.magnitude < 1e-4f);
            AssertOnTimeout("culasse restée en arrière");
        }

        [UnityTest]
        public IEnumerator HandsFull_PickUpRefused_FreeHand_PicksUpDespiteFullHolsters()
        {
            yield return HostDropsRifle(0);
            yield return ClientHandAt(DropPoint);
            var pistol = WeaponInventory.StarterItem(ClientId, WeaponId.Pistol);
            var rifle = WeaponInventory.StarterItem(ClientId, WeaponId.Rifle);
            Assert.IsTrue(ClientLoadout.Equip(pistol, HandSide.Left));
            Assert.IsTrue(ClientLoadout.Equip(rifle, HandSide.Right));
            Assert.IsFalse(ClientLoadout.PickUp(On(m_ClientNetworkManagers[0], HostRifle), HandSide.Right, GripPart.Grip),
                "deux mains prises");
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsNotNull(On(m_ServerNetworkManager, HostRifle), "reste au sol");
            ClientLoadout.Stow(rifle);
            Assert.IsTrue(ClientLoadout.PickUp(On(m_ClientNetworkManagers[0], HostRifle), HandSide.Right, GripPart.Grip),
                "étuis pleins, main libre : ramassée");
            yield return WaitForConditionOrTimeOut(() => On(m_ServerNetworkManager, HostRifle) == null);
            AssertOnTimeout("toujours au sol chez l'hôte");
        }

        IEnumerator ClientHasRifleAmmo()
        {
            yield return WaitForConditionOrTimeOut(() => HostViewOfClientMags.Server?.Chamber(HostRifle) != null
                && ClientMags.Mirror.Chamber(HostRifle) != null);
            AssertOnTimeout("les balles ne sont pas passées au client");
        }

        [UnityTest]
        public IEnumerator ClientPicksHostsDroppedWeapon_WithStateNumberAndRounds()
        {
            yield return HostDropsRifle(5);
            ClientFreesLongGunSlot();
            yield return ClientHandAt(DropPoint);
            var w = On(m_ClientNetworkManagers[0], HostRifle);
            Assert.AreEqual(Optic.RedDot, w.Slot.Optic);
            Assert.IsTrue(ClientLoadout.PickUp(w, HandSide.Right, GripPart.Grip), "n'importe qui ramasse");
            yield return ClientHasRifleAmmo();
            Assert.AreEqual(HostRifle, ClientLoadout.Inventory.Sole, "même numéro");
            Assert.AreEqual(Optic.RedDot, ClientLoadout.Inventory.Get(HostRifle).Optic, "même viseur");
            Assert.AreEqual(24, ClientMags.Mirror.LoadedRounds(HostRifle));
            Assert.IsTrue(ClientMags.Mirror.Chamber(HostRifle).Chambered);
            Assert.IsNull(HostMags.Server.Chamber(HostRifle), "le registre de l'hôte n'a plus l'arme");
            Assert.IsNull(On(m_ServerNetworkManager, HostRifle), "plus au sol");
        }

        [UnityTest]
        public IEnumerator PickedUp_LoadoutFirst_NoFreshMagazine()
        {
            yield return HostDropsRifle(5);
            ClientFreesLongGunSlot();
            yield return ClientHandAt(DropPoint);
            var w = On(m_ClientNetworkManagers[0], HostRifle);
            // L'état partagé du client annonce l'arme avant la demande de prise.
            Assert.IsTrue(ClientLoadout.Inventory.TryAddInHand(DroppedWeapon.StateFrom(w)));
            ClientLoadout.Publish();
            yield return WaitForConditionOrTimeOut(() => HostViewOfClientLoadout.Loadout.Value.Location(HostRifle) != null);
            AssertOnTimeout("état partagé du client pas reçu");
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsNull(HostViewOfClientMags.Server.Chamber(HostRifle), "pas d'état neuf : l'arme est au sol");
            ClientLoadout.Inventory.Remove(HostRifle);
            ClientLoadout.Held.Clear();
            ClientLoadout.Publish();
            Assert.IsTrue(ClientLoadout.PickUp(w, HandSide.Right, GripPart.Grip));
            yield return ClientHasRifleAmmo();
            Assert.AreEqual(24, ClientMags.Mirror.LoadedRounds(HostRifle), "pas de chargeur neuf gratuit");
        }

        [UnityTest]
        public IEnumerator TwoPlayers_GrabSameGroundWeapon_OnlyOneGetsIt()
        {
            yield return HostDropsRifle(0);
            ClientFreesLongGunSlot();
            yield return ClientHandAt(DropPoint);
            m_PlayerNetworkObjects[HostId][HostId].GetComponent<PlayerAvatar>().RightHand.position = DropPoint;
            Assert.IsTrue(ClientLoadout.PickUp(On(m_ClientNetworkManagers[0], HostRifle), HandSide.Right, GripPart.Grip));
            Assert.IsTrue(HostLoadout.PickUp(On(m_ServerNetworkManager, HostRifle), HandSide.Right, GripPart.Grip));
            yield return WaitForConditionOrTimeOut(() => !ClientLoadout.Inventory.Contains(HostRifle));
            AssertOnTimeout("le client garde une arme fantôme");
            Assert.AreEqual(HostRifle, HostLoadout.Inventory.Sole, "l'hôte, premier servi, l'a");
            Assert.IsNull(ClientLoadout.Inventory.Sole);
            Assert.IsFalse(ClientLoadout.Held.Items.Count > 0, "main du client vide");
            Assert.IsNotNull(HostMags.Server.Chamber(HostRifle));
            Assert.IsNull(HostViewOfClientMags.Server.Chamber(HostRifle));
        }

        [UnityTest]
        public IEnumerator PickedByOther_FormerCarrierCannotDropIt()
        {
            yield return HostDropsRifle(0);
            ClientFreesLongGunSlot();
            yield return ClientHandAt(DropPoint);
            var w = On(m_ClientNetworkManagers[0], HostRifle);
            var state = DroppedWeapon.StateFrom(w);
            Assert.IsTrue(ClientLoadout.PickUp(w, HandSide.Right, GripPart.Grip));
            yield return ClientHasRifleAmmo();
            yield return WaitForConditionOrTimeOut(() => HostViewOfClientLoadout.Loadout.Value.Location(HostRifle) != null);
            AssertOnTimeout("l'hôte n'a pas vu l'arme chez le client");
            // L'ancien porteur forge une copie et la lâche.
            Assert.IsTrue(HostLoadout.Inventory.TryAddInHand(state));
            HostLoadout.Publish();
            HostLoadout.ReleaseHeld(null, new Pose(new Vector3(0.5f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsNull(On(m_ServerNetworkManager, HostRifle), "refusé : le client la porte");
            Assert.AreEqual(HostRifle, ClientLoadout.Inventory.Sole);
            Assert.IsNotNull(HostViewOfClientMags.Server.Chamber(HostRifle), "les balles restent au client");
        }

        [UnityTest]
        public IEnumerator FellBelowWorld_Despawned_AndForgotten()
        {
            yield return HostDropsRifle(0, DroppedWeapon.LostBelowY - 5f);
            for (int i = 0; i < 3; i++) yield return null;
            yield return WaitForConditionOrTimeOut(() => !On(m_ServerNetworkManager, HostRifle));
            AssertOnTimeout("arme tombée hors du monde toujours là");
            Assert.IsFalse(HostLoadout.Inventory.Contains(HostRifle), "elle disparaît : on en reprend une au râtelier");
            Assert.IsNull(HostMags.Server.Chamber(HostRifle), "registre oublié");
        }
    }
}
