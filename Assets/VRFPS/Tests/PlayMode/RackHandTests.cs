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
        public IEnumerator GripAtShotgunSlot_PutsNewShotgunInHand()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            yield return GrabAtSlot(WeaponId.Shotgun);
            Assert.AreEqual(WeaponId.Shotgun, Loadout.Inventory.InHandModel);
            Assert.GreaterOrEqual(Loadout.Inventory.InHand.Value.Serial, (uint)ItemSerials.FirstFree);
            Assert.AreEqual(GripPart.Grip, Loadout.GripModel.PartOf(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator GripAtSlot_CategoryFull_TakesNothing()
        {
            yield return Stand();
            yield return GrabAtSlot(WeaponId.Shotgun);
            Assert.IsNull(Loadout.Inventory.InHand, "deux armes longues déjà portées");
        }

        [UnityTest]
        public IEnumerator ReleaseNearOwnSlot_ReturnsToRack_ElsewhereDrops()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            yield return GrabAtSlot(WeaponId.Shotgun);
            var first = Loadout.Inventory.InHand.Value;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsFalse(Loadout.Inventory.Contains(first), "reposée au râtelier");
            Assert.IsFalse(DroppedWeapon.All.Any(w => w && w.Item == first), "pas au sol");

            yield return GrabAtSlot(WeaponId.Shotgun);
            var second = Loadout.Inventory.InHand.Value;
            Avatar.RightHand.position = new Vector3(-1f, 1.2f, 0.5f);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsTrue(DroppedWeapon.All.Any(w => w && w.Item == second), "lâchée loin du râtelier : au sol");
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

        [UnityTest]
        public IEnumerator SlotGreyed_AtLimit()
        {
            yield return Stand();
            _rack.Refresh(Loadout);
            Assert.IsTrue(_rack.IsGreyed(WeaponId.Shotgun), "pas de place dans le dos");
            Assert.IsTrue(Loadout.ReturnToRack(WeaponInventory.StarterItem(Loadout.OwnerClientId, WeaponId.Sniper)));
            _rack.Refresh(Loadout);
            Assert.IsFalse(_rack.IsGreyed(WeaponId.Shotgun));
            Assert.IsNotNull(_rack.CopyOf(WeaponId.Shotgun), "copie exposée");
            yield return null; // destruction des colliders en fin d'image
            Assert.IsFalse(_rack.CopyOf(WeaponId.Shotgun).GetComponentsInChildren<Collider>().Any(), "copie sans collider");
        }
    }
}
