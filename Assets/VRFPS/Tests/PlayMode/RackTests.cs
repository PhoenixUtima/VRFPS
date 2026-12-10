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
    /// <summary>R2 : prendre un exemplaire neuf au râtelier, le reposer ; limite d'exemplaires par joueur, vérifiée par l'hôte.</summary>
    public class RackTests : NetcodeIntegrationTest
    {
        public RackTests() : base(HostOrServer.Host) { }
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
        WeaponFiring HostFiring => m_PlayerNetworkObjects[HostId][HostId].GetComponent<WeaponFiring>();
        PlayerLoadout ClientLoadout => m_PlayerNetworkObjects[ClientId][ClientId].GetComponent<PlayerLoadout>();
        PlayerMagazines HostViewOfClientMags => m_PlayerNetworkObjects[HostId][ClientId].GetComponent<PlayerMagazines>();

        static IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>Repose les armes longues de départ : deux places libres dans le dos.</summary>
        static void ReturnLongGuns(PlayerLoadout l)
        {
            Assert.IsTrue(l.ReturnToRack(WeaponInventory.StarterItem(l.OwnerClientId, WeaponId.Sniper)));
            Assert.IsTrue(l.ReturnToRack(WeaponInventory.StarterItem(l.OwnerClientId, WeaponId.Rifle)));
        }

        ItemId Take(PlayerLoadout l)
        {
            if (l.Held.ItemAt(HandSide.Right) is ItemId prev) l.Stow(prev); // une arme tenue : la précédente est rangée
            Assert.IsTrue(l.TakeFromRack(WeaponId.Shotgun, HandSide.Right), "prise au râtelier");
            return l.Inventory.Sole.Value;
        }

        IEnumerator Drop(PlayerLoadout l, ItemId item)
        {
            var onHost = m_PlayerNetworkObjects[HostId][l.OwnerClientId].GetComponent<PlayerLoadout>();
            yield return WaitForConditionOrTimeOut(() => onHost.Loadout.Value.Location(item) != null);
            AssertOnTimeout("l'hôte n'a pas vu l'arme prise");
            l.ReleaseHeld(null, new Pose(new Vector3(1f, 1.2f, 0.5f), Quaternion.identity), Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => DroppedWeapon.All.Any(w => w && w.IsSpawned
                && w.NetworkManager == l.NetworkManager && w.Item == item));
            AssertOnTimeout("arme lâchée pas au sol");
            foreach (var w in DroppedWeapon.All.Where(w => w && w.NetworkManager == m_ServerNetworkManager))
                w.GetComponent<Rigidbody>().isKinematic = true;
        }

        [UnityTest]
        public IEnumerator TakeShotgun_NewNumber_LoadedByHost()
        {
            yield return Frames();
            Assert.IsTrue(HostLoadout.CanTakeFromRack(WeaponId.Shotgun), "étuis pleins mais mains libres");
            Assert.IsTrue(HostLoadout.ReturnToRack(WeaponInventory.StarterItem(HostId, WeaponId.Sniper)));
            var s = Take(HostLoadout);
            Assert.GreaterOrEqual(s.Serial, (uint)ItemSerials.FirstFree);
            Assert.AreEqual(WeaponId.Shotgun, HostLoadout.Inventory.SoleModel);
            yield return Frames();
            Assert.IsTrue(HostMags.Server.Chamber(s).Chambered);
            Assert.AreEqual(MagazineLedger.TubeCapacity(WeaponId.Shotgun), HostMags.Server.LoadedRounds(s));
        }

        [UnityTest]
        public IEnumerator TwoShotguns_ThirdRefused_ReturnOne_TakeAgain()
        {
            yield return Frames();
            ReturnLongGuns(HostLoadout);
            var a = Take(HostLoadout);
            Take(HostLoadout);
            Assert.AreEqual(2, HostLoadout.CopiesOf(WeaponId.Shotgun));
            Assert.IsFalse(HostLoadout.TakeFromRack(WeaponId.Shotgun, HandSide.Left), "limite de 2 exemplaires (main gauche libre)");
            Assert.IsTrue(HostLoadout.ReturnToRack(a));
            Assert.IsTrue(HostLoadout.TakeFromRack(WeaponId.Shotgun, HandSide.Left), "main gauche libre, une place reprise");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WeaponInHand_OtherHandTakesFromRack()
        {
            yield return Frames();
            var rifle = WeaponInventory.StarterItem(HostId, WeaponId.Rifle);
            Assert.IsTrue(HostLoadout.Equip(rifle, HandSide.Right));
            Assert.IsTrue(HostLoadout.CanTakeFromRack(WeaponId.Shotgun), "une main libre suffit");
            Assert.IsTrue(HostLoadout.TakeFromRack(WeaponId.Shotgun, HandSide.Left), "prise main gauche, fusil en main droite");
            Assert.AreEqual(2, HostLoadout.Inventory.Held.Count);
            Assert.IsFalse(HostLoadout.CanTakeFromRack(WeaponId.Pistol), "deux mains prises");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PistolInHand_SecondPistolFromRack()
        {
            yield return Frames();
            var pistol = WeaponInventory.StarterItem(HostId, WeaponId.Pistol);
            Assert.IsTrue(HostLoadout.Equip(pistol, HandSide.Left));
            Assert.IsTrue(HostLoadout.TakeFromRack(WeaponId.Pistol, HandSide.Right), "deuxième pistolet, autre main");
            Assert.AreEqual(2, HostLoadout.Inventory.CountOf(WeaponId.Pistol));
            yield return Frames(5);
            Assert.AreEqual(2, HostLoadout.Inventory.CountOf(WeaponId.Pistol), "pas refusé par l'hôte (limite 2)");
        }

        [UnityTest]
        public IEnumerator CopiesOnGroundCount()
        {
            yield return Frames();
            ReturnLongGuns(HostLoadout);
            var a = Take(HostLoadout);
            yield return Drop(HostLoadout, a);
            Take(HostLoadout);
            Assert.AreEqual(2, HostLoadout.CopiesOf(WeaponId.Shotgun), "une portée + une au sol");
            Assert.IsTrue(HostLoadout.Inventory.HasFreeHolster(WeaponId.Shotgun), "place libre dans le dos");
            Assert.IsFalse(HostLoadout.CanTakeFromRack(WeaponId.Shotgun), "mais limite atteinte");
        }

        [UnityTest]
        public IEnumerator ClientHasOwnLimit()
        {
            yield return Frames();
            ReturnLongGuns(HostLoadout);
            Take(HostLoadout);
            Take(HostLoadout);
            Assert.IsTrue(ClientLoadout.ReturnToRack(WeaponInventory.StarterItem(ClientId, WeaponId.Sniper)));
            var c = Take(ClientLoadout);
            Assert.IsTrue(c.CreatedFor(ClientId));
            yield return WaitForConditionOrTimeOut(() => HostViewOfClientMags.Server?.Chamber(c) != null);
            AssertOnTimeout("l'hôte n'a pas chargé la pompe du client");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(ClientLoadout.Inventory.Contains(c), "pas refusée : limite propre à chaque joueur");
        }

        [UnityTest]
        public IEnumerator ForgedCopyOverLimit_HostRefuses_OwnerLosesIt()
        {
            yield return Frames();
            ReturnLongGuns(ClientLoadout);
            var a = Take(ClientLoadout);
            yield return Drop(ClientLoadout, a);
            Take(ClientLoadout);
            // Troisième exemplaire forgé, sans passer par le râtelier.
            var forged = WeaponState.CreateDefault(ClientLoadout.Ids.Next(), WeaponCatalog.Get(WeaponId.Shotgun));
            Assert.IsTrue(ClientLoadout.Inventory.TryAddInHand(forged));
            ClientLoadout.Publish();
            yield return WaitForConditionOrTimeOut(() => !ClientLoadout.Inventory.Contains(forged.Item));
            AssertOnTimeout("l'hôte n'a pas refusé l'exemplaire en trop");
            yield return Frames(5);
            Assert.IsNull(HostViewOfClientMags.Server.Chamber(forged.Item), "pas de balles pour l'exemplaire refusé");
        }

        static readonly Pose DropPose = new Pose(new Vector3(1f, 1.2f, 0.5f), Quaternion.identity);

        bool OnGround(NetworkManager network, ItemId item) => DroppedWeapon.On(network).Any(w => w.Item == item);

        /// <summary>
        /// Arme prise puis lâchée dans la même image : l'état partagé ne la montre jamais à l'hôte. Elle tombe au sol,
        /// chargée comme une arme neuve, au lieu de revenir dans un étui.
        /// </summary>
        [UnityTest]
        public IEnumerator ClientTakesAndDrops_BeforeHostSawIt_FallsLoaded()
        {
            yield return Frames();
            ReturnLongGuns(ClientLoadout); // étuis libres : un refus la ferait revenir dans le dos
            yield return Frames(5);
            var a = Take(ClientLoadout);
            ClientLoadout.ReleaseHeld(null, DropPose, Vector3.zero, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => OnGround(m_ClientNetworkManagers[0], a) || ClientLoadout.Inventory.Contains(a));
            AssertOnTimeout("arme lâchée ni au sol ni rendue");
            Assert.IsFalse(ClientLoadout.Inventory.Contains(a), "pas revenue dans un étui");
            Assert.IsTrue(OnGround(m_ServerNetworkManager, a), "au sol chez l'hôte");
            Assert.IsNotNull(HostViewOfClientMags.Server.Chamber(a), "connue du registre de l'hôte");
            Assert.AreEqual(MagazineLedger.TubeCapacity(WeaponId.Shotgun), HostViewOfClientMags.Server.LoadedRounds(a), "chargée comme une arme neuve");
            yield return Frames(5);
            Assert.IsFalse(ClientLoadout.Inventory.Contains(a), "ni plus tard");
            Assert.AreEqual(1, ClientLoadout.CopiesOf(WeaponId.Shotgun));
        }

        /// <summary>Même lâcher immédiat, au-delà de la limite d'exemplaires (numéro forgé) : rien au sol, le client la perd.</summary>
        [UnityTest]
        public IEnumerator ForgedCopyOverLimit_DroppedBeforeHostSawIt_NotOnGround()
        {
            yield return Frames();
            ReturnLongGuns(ClientLoadout);
            var a = Take(ClientLoadout);
            yield return Drop(ClientLoadout, a);
            var b = Take(ClientLoadout);
            yield return Drop(ClientLoadout, b);
            var forged = WeaponState.CreateDefault(ClientLoadout.Ids.Next(), WeaponCatalog.Get(WeaponId.Shotgun));
            Assert.IsTrue(ClientLoadout.Inventory.TryAddInHand(forged));
            ClientLoadout.Publish();
            ClientLoadout.ReleaseHeld(null, DropPose, Vector3.zero, Vector3.zero);
            bool seen = false;
            for (int i = 0; i < 40; i++) { seen |= OnGround(m_ServerNetworkManager, forged.Item); yield return null; }
            Assert.IsFalse(seen, "exemplaire en trop jamais au sol");
            Assert.IsFalse(ClientLoadout.Inventory.Contains(forged.Item), "et perdu par le client");
        }

        [UnityTest]
        public IEnumerator Return_ForgetsAmmo_AndFiringState()
        {
            yield return Frames();
            Assert.IsTrue(HostLoadout.ReturnToRack(WeaponInventory.StarterItem(HostId, WeaponId.Sniper)));
            var s = Take(HostLoadout);
            yield return Frames();
            HostFiring.Control(s);
            Assert.IsTrue(HostFiring.HasFireState(s));
            Assert.IsTrue(HostLoadout.ReturnToRack(s));
            yield return Frames();
            Assert.IsFalse(HostLoadout.Inventory.Contains(s));
            Assert.IsNull(HostLoadout.Inventory.Sole);
            Assert.IsNull(HostMags.Server.Chamber(s), "balles oubliées");
            Assert.IsFalse(HostFiring.HasFireState(s), "état de tir purgé");
        }
    }
}
