using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Armes dans le dos / à la cuisse, arme lâchée au sol, arme tenue bloquée par les murs.</summary>
    public class BodyStorageTests : NetcodeIntegrationTest
    {
        public BodyStorageTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        GameObject _templates, _floor, _wall;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            var dropped = CreateNetworkObjectPrefab("DroppedWeapon");
            m_PlayerPrefab.GetComponent<PlayerLoadout>().DroppedPrefab = DroppedWeapon.Configure(dropped);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.name = "Floor";
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            if (_wall) Object.Destroy(_wall);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        WeaponRig Rig => PlayerObj.GetComponent<WeaponRig>();
        HolsterRig Holsters => PlayerObj.GetComponent<HolsterRig>();

        /// <summary>Joueur debout à l'origine, tête à 1,6 m regardant vers +Z, mains devant lui.</summary>
        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            yield return null; yield return null;
        }

        static DroppedWeapon FindDropped(WeaponId id)
        {
            foreach (var w in DroppedWeapon.All) if (w && w.Id == id) return w;
            return null;
        }

        [UnityTest]
        public IEnumerator HolsteredWeapons_AreVisibleOnTheBody()
        {
            yield return Stand();
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Rifle), "fusil dans le dos");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Sniper), "précision dans le dos");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Pistol), "pistolet à la cuisse");
            Assert.IsNull(Holsters.ViewFor(WeaponId.Shotgun), "pompe en réserve, invisible");
            var gp = Holsters.GrabPoint(WeaponLocation.BackRight);
            var rifle = Holsters.ViewFor(WeaponId.Rifle);
            Assert.Less(Vector3.Distance(rifle.GripPoint.position, gp), 0.01f);
        }

        [UnityTest]
        public IEnumerator ReachOverRightShoulder_DrawsRifle()
        {
            yield return Stand();
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight);
            Hands.GripPressed(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHand);
            Assert.AreEqual(HandSide.Right, Loadout.GripModel.GripHand);
            Assert.AreEqual(WeaponLocation.Hand, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.IsNull(Holsters.ViewFor(WeaponId.Rifle), "n'est plus affiché dans le dos");
            Assert.IsNotNull(Rig.Current);
        }

        [UnityTest]
        public IEnumerator Thigh_DrawsPistol()
        {
            yield return Stand();
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            Hands.GripPressed(HandSide.Right);
            yield return null;
            Assert.AreEqual(WeaponId.Pistol, Loadout.Inventory.InHand);
        }

        [UnityTest]
        public IEnumerator ReleaseBehindShoulder_Holsters()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null;
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.BackRight) + new Vector3(0.02f, 0.03f, 0f);
            yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.IsNull(Loadout.Inventory.InHand);
            Assert.AreEqual(WeaponLocation.BackRight, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            Assert.IsNull(FindDropped(WeaponId.Rifle), "rangée, pas lâchée");
            Assert.IsNotNull(Holsters.ViewFor(WeaponId.Rifle));
        }

        [UnityTest]
        public IEnumerator ReleaseInAir_DropsAndFalls_ThenPickUpByGrip()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;

            Assert.IsNull(Loadout.Inventory.InHand);
            Assert.AreEqual(WeaponLocation.Dropped, Loadout.Loadout.Value.Location(WeaponId.Rifle));
            var dropped = FindDropped(WeaponId.Rifle);
            Assert.IsNotNull(dropped, "objet au sol créé");
            Assert.IsNotNull(dropped.View, "avec le modèle de l'arme");
            float y0 = dropped.transform.position.y;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(dropped.transform.position.y, y0 - 0.5f, "tombe");
            Assert.Greater(dropped.transform.position.y, -0.2f, "posée sur le sol");

            Avatar.RightHand.position = dropped.View.GripPoint.position;
            Hands.GripPressed(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHand);
            Assert.AreEqual(HandSide.Right, Loadout.GripModel.GripHand);
            Assert.IsNull(FindDropped(WeaponId.Rifle), "l'objet au sol a disparu");
        }

        [UnityTest]
        public IEnumerator PickUpByBarrel_HangsFromHand()
        {
            yield return Stand();
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(1.5f);
            var dropped = FindDropped(WeaponId.Rifle);
            Avatar.LeftHand.position = dropped.View.BarrelZone.transform.position;
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.InHand);
            Assert.AreEqual(HandSide.Left, Loadout.GripModel.BarrelHand);
            Assert.IsNull(Loadout.GripModel.GripHand);
        }

        [UnityTest]
        public IEnumerator LongGunReleasedAtThigh_Drops()
        {
            yield return Stand();
            Loadout.Equip(WeaponId.Shotgun, HandSide.Right);
            yield return null;
            Avatar.RightHand.position = Holsters.GrabPoint(WeaponLocation.Thigh);
            yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null; yield return null;
            Assert.AreEqual(WeaponLocation.Dropped, Loadout.Loadout.Value.Location(WeaponId.Shotgun));
            Assert.IsNotNull(FindDropped(WeaponId.Shotgun));
        }

        [UnityTest]
        public IEnumerator HeldWeapon_IsBlockedByWall()
        {
            yield return Stand();
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.name = "Wall";
            _wall.transform.position = new Vector3(0f, 1.5f, 0.95f);   // face avant à z = 0,7
            _wall.transform.localScale = new Vector3(4f, 3f, 0.5f);
            Physics.SyncTransforms();
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;

            var view = Rig.Current;
            Assert.IsTrue(Rig.InWallContact, "contact détecté");
            Assert.Greater(Rig.WallPush, 0.1f, "la bouche (z = 1,1 sans mur) est repoussée");
            var body = view.transform.Find("Body").GetComponent<BoxCollider>();
            var wallCol = _wall.GetComponent<Collider>();
            Assert.IsFalse(Physics.ComputePenetration(body, view.transform.position, view.transform.rotation,
                wallCol, _wall.transform.position, _wall.transform.rotation, out _, out var d) && d > 0.005f, "plus d'enfoncement");

            Object.Destroy(_wall); _wall = null;
            yield return null; yield return null;
            Assert.IsFalse(Rig.InWallContact);
            Assert.Greater(Rig.Current.Muzzle.position.z, 1f, "revient dans la main sans mur");
        }

        [UnityTest]
        public IEnumerator Wheel_DroppedWeaponIsGreyed()
        {
            yield return Stand();
            Loadout.Equip(WeaponId.Rifle, HandSide.Right);
            yield return null; yield return null;
            Hands.GripReleased(HandSide.Right);
            yield return null;
            var wheel = PlayerObj.GetComponent<VRFPS.UI.WeaponWheel>();
            Hands.ToggleWeaponWheel();
            Avatar.LeftHand.position = wheel.SlotPosition(WeaponId.Rifle);
            Hands.GripPressed(HandSide.Left);
            yield return null;
            Assert.AreEqual(WeaponLocation.Dropped, Loadout.Inventory.Location(WeaponId.Rifle));
            Assert.IsNull(Loadout.Inventory.InHand);
        }
    }
}
