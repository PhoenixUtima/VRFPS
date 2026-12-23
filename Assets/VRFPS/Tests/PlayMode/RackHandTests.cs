using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R2 : le râtelier à la main — on y prend une arme neuve, on l'y repose en la lâchant devant son emplacement.</summary>
    public class RackHandTests : NetcodeIntegrationTest
    {
        public RackHandTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        GameObject _templates, _floor;
        WeaponRack _rack;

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

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _rack = WeaponRack.CreateForTests(new Vector3(1f, 0f, 0f), Quaternion.identity);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            if (_rack) Object.Destroy(_rack.gameObject);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();

        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        Vector3 SlotOf(WeaponId model) => _rack.Slots[(int)model].position;

        IEnumerator GrabAtSlot(WeaponId model)
        {
            Avatar.RightHand.position = SlotOf(model);
            yield return null;
            Hands.GripPressed(HandSide.Right);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator GrabLog_TellsWhatWasInReach_AndWhatWasTaken()
        {
            yield return Stand();
            var rig = new GameObject("Rig");
            var inputs = rig.AddComponent<PlayerInputs>();
            inputs.Head = new GameObject("Head").transform;
            inputs.LeftHand = new GameObject("L").transform;
            inputs.RightHand = new GameObject("R").transform;
            foreach (var t in new[] { inputs.Head, inputs.LeftHand, inputs.RightHand }) t.SetParent(rig.transform, false);
            GrabLog.Wanted = true;
            try
            {
                Hands.OpenLog(inputs);
                yield return GrabAtSlot(WeaponId.Shotgun);
                LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(
                    "APPUI Right.*libre True.*ratelier Shotgun 0\\.0.*permis True.*PRIS par " + GrabOrder.Rack));
                Hands.GripReleased(HandSide.Right);
                Avatar.RightHand.position = new Vector3(0.6f, 1.9f, 0.6f);
                yield return null;
                Hands.GripPressed(HandSide.Right);
                LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("APPUI Right.*=> RIEN"));
            }
            finally
            {
                GrabLog.Wanted = false;
                Object.Destroy(rig);
            }
        }

        [UnityTest]
        public IEnumerator GripAtShotgunSlot_PutsNewShotgunInHand()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            yield return GrabAtSlot(WeaponId.Shotgun);
            Assert.AreEqual(WeaponId.Shotgun, Loadout.Inventory.SoleModel);
            Assert.GreaterOrEqual(Loadout.Inventory.Sole.Value.Serial, (uint)ItemSerials.FirstFree);
            Assert.AreEqual(GripPart.Grip, Loadout.HeldGrip().PartOf(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator Rack_SecondWeapon_WithFreeHand()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            Assert.IsTrue(Loadout.Equip(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Pistol), HandSide.Left));
            yield return GrabAtSlot(WeaponId.Shotgun);
            Assert.AreEqual(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Pistol), Loadout.Inventory.InHand(HandSide.Left),
                "le pistolet reste en main gauche");
            var right = Loadout.Inventory.InHand(HandSide.Right);
            Assert.IsTrue(right.HasValue, "pompe en main droite");
            Assert.AreEqual(WeaponId.Shotgun, Loadout.Inventory.Get(right.Value).Model);
            Assert.AreEqual(GripPart.Grip, Loadout.Held.For(right.Value).PartOf(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator Rack_PistolInLeft_RightHandTakesShotgun()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Pistol), HandSide.Left));
            yield return GrabAtSlot(WeaponId.Shotgun);
            var right = Loadout.Inventory.InHand(HandSide.Right);
            Assert.IsTrue(right.HasValue, "pistolet en main gauche : la main droite prend la pompe");
            Assert.AreEqual(WeaponId.Shotgun, Loadout.Inventory.Get(right.Value).Model);
            Assert.AreEqual(4, Loadout.Inventory.All.Count);
        }

        [UnityTest]
        public IEnumerator GripAtSlot_HolstersFull_TakesShotgun()
        {
            yield return Stand();
            yield return GrabAtSlot(WeaponId.Shotgun);
            Assert.AreEqual(WeaponId.Shotgun, Loadout.Inventory.SoleModel, "étuis pleins : la main libre prend quand même");
        }

        [UnityTest]
        public IEnumerator ReleaseNearOwnSlot_ReturnsToRack_ElsewhereDrops()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            yield return GrabAtSlot(WeaponId.Shotgun);
            var first = Loadout.Inventory.Sole.Value;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsFalse(Loadout.Inventory.Contains(first), "reposée au râtelier");
            Assert.IsFalse(DroppedWeapon.All.Any(w => w && w.Item == first), "pas au sol");

            yield return GrabAtSlot(WeaponId.Shotgun);
            var second = Loadout.Inventory.Sole.Value;
            Avatar.RightHand.position = new Vector3(-1f, 1.2f, 0.5f);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsTrue(DroppedWeapon.All.Any(w => w && w.Item == second), "lâchée loin du râtelier : au sol");
        }

        /// <summary>
        /// Retour casque : tenue à deux mains, poignée lâchée en premier — c'est la main du garde-main qui lâche en
        /// dernier, loin de l'emplacement ; l'arme posée sur sa copie (poignée sur l'emplacement) doit quand même s'y reposer.
        /// </summary>
        [UnityTest]
        public IEnumerator ReleaseBySupportHand_WeaponGripOnSlot_ReturnsToRack()
        {
            yield return Stand();
            var rifle = WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Rifle);
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            yield return null; yield return null;
            var rig = PlayerObj.GetComponent<WeaponRig>();
            Avatar.LeftHand.position = rig.Current.BarrelZone.bounds.center;
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().BarrelHand, "garde-main tenu");
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            var delta = SlotOf(WeaponId.Rifle) - rig.Current.GripPoint.position;
            Avatar.LeftHand.position += delta;
            Avatar.RightHand.position = new Vector3(-1f, 1.2f, 0.5f);
            yield return null; yield return null;
            Assert.Less(Vector3.Distance(rig.Current.GripPoint.position, SlotOf(WeaponId.Rifle)), 0.1f, "poignée sur l'emplacement");
            Assert.Greater(Vector3.Distance(Avatar.LeftHand.position, SlotOf(WeaponId.Rifle)), RackRules.ReturnReach, "main loin");
            Hands.GripReleased(HandSide.Left);
            yield return null; yield return null;
            Assert.IsFalse(Loadout.Inventory.Contains(rifle), "reposée au râtelier");
            Assert.IsFalse(DroppedWeapon.All.Any(w => w && w.Item == rifle), "pas au sol");
        }

        [UnityTest]
        public IEnumerator ReleaseAtOtherModelsSlot_Drops()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Rifle), HandSide.Right));
            yield return null;
            Avatar.RightHand.position = SlotOf(WeaponId.Sniper);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsTrue(DroppedWeapon.All.Any(w => w && w.Id == WeaponId.Rifle), "pas l'emplacement de son modèle");
        }

        /// <summary>
        /// Retour casque 2026-12-11 : arme rangée d'office (étuis pleins) → l'inventaire la gardait en main mais la main
        /// était déclarée libre : plus aucune prise possible de cette main. Sans étui libre, elle reste tenue.
        /// </summary>
        [UnityTest]
        public IEnumerator Stow_HolstersFull_WeaponStaysHeld_HandStillGrabs()
        {
            yield return Stand();
            yield return GrabAtSlot(WeaponId.Shotgun);
            var shotgun = Loadout.Inventory.InHand(HandSide.Right).Value;
            Loadout.Stow(shotgun);
            yield return null;
            Assert.AreEqual(shotgun, Loadout.Inventory.InHand(HandSide.Right), "aucun étui libre : reste en main");
            Assert.IsFalse(Loadout.HandFree(HandSide.Right), "la main la tient toujours");

            Avatar.RightHand.position = new Vector3(-1f, 1.2f, 0.5f);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsNull(Loadout.Inventory.InHand(HandSide.Right), "lâchée");
            Assert.IsTrue(DroppedWeapon.All.Any(w => w && w.Item == shotgun), "au sol");
            yield return GrabAtSlot(WeaponId.Pistol);
            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.SoleModel, "la main prend de nouveau");
        }

        [UnityTest]
        public IEnumerator SlotGreyed_AtLimit()
        {
            yield return Stand();
            _rack.Refresh(Loadout);
            Assert.IsFalse(_rack.IsGreyed(WeaponId.Shotgun), "étuis pleins mais mains libres");
            var rifle = WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Rifle);
            Assert.IsTrue(Loadout.Equip(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Pistol), HandSide.Left));
            Assert.IsTrue(Loadout.Equip(rifle, HandSide.Right));
            _rack.Refresh(Loadout);
            Assert.IsTrue(_rack.IsGreyed(WeaponId.Shotgun), "deux mains prises");
            Loadout.Stow(rifle);
            _rack.Refresh(Loadout);
            Assert.IsFalse(_rack.IsGreyed(WeaponId.Shotgun));
            Assert.IsNotNull(_rack.CopyOf(WeaponId.Shotgun), "copie exposée");
            yield return null; // destruction des colliders en fin d'image
            Assert.IsFalse(_rack.CopyOf(WeaponId.Shotgun).GetComponentsInChildren<Collider>().Any(), "copie sans collider");
        }
    }
}
