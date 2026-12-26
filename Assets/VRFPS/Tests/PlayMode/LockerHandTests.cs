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
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>R3 : le casier à la main — on y prend un viseur (stock sans fin), on l'y repose en le lâchant devant sa case.</summary>
    public class LockerHandTests : NetcodeIntegrationTest
    {
        public LockerHandTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        GameObject _templates, _floor;
        OpticLocker _locker, _other;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            m_PlayerPrefab.GetComponent<OpticDrops>().DroppedPrefab = DroppedOptic.Configure(CreateNetworkObjectPrefab("DroppedOptic"));
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnSetup()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _locker = OpticLocker.CreateForTests(new Vector3(1.2f, 0f, 0f), Quaternion.identity);
            _other = OpticLocker.CreateForTests(new Vector3(-1.5f, 0f, 0f), Quaternion.identity);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            if (_locker) Object.Destroy(_locker.gameObject);
            if (_other) Object.Destroy(_other.gameObject);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        RailMount Rail => PlayerObj.GetComponent<RailMount>();
        int OnGround => DroppedOptic.On(m_ServerNetworkManager).Count();

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Stand()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.LeftHand.position = new Vector3(-0.2f, 1.2f, 0.3f);
            Avatar.RightHand.position = new Vector3(0.2f, 1.2f, 0.3f);
            yield return Frames(2);
        }

        IEnumerator TakeAt(OpticLocker locker, Optic optic, HandSide hand)
        {
            Avatar.Hand(hand).position = locker.Slots[(int)optic - 1].position;
            yield return null;
            Hands.GripPressed(hand);
            yield return Frames(2);
        }

        /// <summary>Lâche ce que tient la main gauche ici, après avoir laissé retomber la vitesse mesurée de la main.</summary>
        IEnumerator ReleaseLeftAt(Vector3 at)
        {
            Avatar.LeftHand.position = at;
            yield return Frames(20);
            Hands.GripReleased(HandSide.Left);
            yield return Frames(5);
        }

        [UnityTest]
        public IEnumerator GripAtThermalSlot_CarriesThermal()
        {
            yield return Stand();
            yield return TakeAt(_locker, Optic.Thermal, HandSide.Left);
            Assert.AreEqual(Optic.Thermal, Rail.Carried(HandSide.Left));
            yield return TakeAt(_locker, Optic.Thermal, HandSide.Right);
            Assert.AreEqual(Optic.Thermal, Rail.Carried(HandSide.Right), "stock sans fin");
        }

        [UnityTest]
        public IEnumerator GripWithWeaponHand_TakesNothing()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Right));
            yield return Frames(2);
            yield return TakeAt(_locker, Optic.Holo, HandSide.Right);
            Assert.IsNull(Rail.Carried(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator ReleaseAtOwnSlot_Deleted()
        {
            yield return Stand();
            yield return TakeAt(_locker, Optic.NightVision, HandSide.Left);
            yield return ReleaseLeftAt(_other.Slots[(int)Optic.NightVision - 1].position + Vector3.up * 0.05f);
            Assert.IsNull(Rail.Carried(HandSide.Left));
            Assert.AreEqual(0, OnGround, "reposé dans un casier : rien ne tombe");
        }

        [UnityTest]
        public IEnumerator ReleaseAtOtherLocker_Drops()
        {
            yield return Stand();
            yield return TakeAt(_locker, Optic.Thermal, HandSide.Left);
            yield return ReleaseLeftAt(_other.Slots[(int)Optic.RedDot - 1].position);
            Assert.IsNull(Rail.Carried(HandSide.Left));
            yield return WaitForConditionOrTimeOut(() => DroppedOptic.On(m_ServerNetworkManager).Any(o => o.Type == Optic.Thermal));
            AssertOnTimeout("devant la case d'un autre viseur : il aurait dû tomber");
        }

        [UnityTest]
        public IEnumerator CarriedThenMounted_OnHeldWeapon()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames(2);
            var item = Loadout.Inventory.Sole.Value;
            OpticRules.Detach(Loadout.Inventory.Get(item));
            Loadout.Publish();
            yield return TakeAt(_locker, Optic.Scope4x, HandSide.Left);
            var view = PlayerObj.GetComponent<WeaponRig>().Current;
            var railDir = (view.RailEnd.position - view.RailStart.position).normalized;
            yield return ReleaseLeftAt(view.RailStart.position + railDir * 0.12f + view.transform.up * 0.02f);
            Assert.AreEqual(Optic.Scope4x, Loadout.Inventory.Get(item).Optic);
            Assert.AreEqual(0, OnGround);
        }

        [UnityTest]
        public IEnumerator Suppressor_ScrewsOnTheBarrel_ThenComesOff()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames(2);
            var item = Loadout.Inventory.Sole.Value;
            var optic = Loadout.Inventory.Get(item).Optic;
            yield return TakeAt(_locker, Optic.Suppressor, HandSide.Left);
            Assert.AreEqual(Optic.Suppressor, Rail.Carried(HandSide.Left));
            var view = PlayerObj.GetComponent<WeaponRig>().Current;
            Vector3 bare = view.BarrelEnd;
            yield return ReleaseLeftAt(view.transform.TransformPoint(bare) + Vector3.up * 0.02f);
            Assert.IsTrue(Loadout.Inventory.Get(item).Suppressed);
            Assert.AreEqual(optic, Loadout.Inventory.Get(item).Optic, "le viseur ne bouge pas");
            Assert.AreEqual(0, OnGround);
            Assert.IsTrue(view.Suppressor, "visible");
            Assert.AreEqual(bare, view.BarrelEnd);
            Assert.AreEqual(bare.z + view.Suppressor.TubeLength, view.Muzzle.localPosition.z, 1e-4f, "les balles partent de son bout");
            var tip = view.Suppressor.transform.position + view.transform.forward * view.Suppressor.TubeLength * 0.7f;
            Avatar.LeftHand.position = tip;
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);
            Assert.IsFalse(Loadout.Inventory.Get(item).Suppressed, "dévissé");
            Assert.AreEqual(Optic.Suppressor, Rail.Carried(HandSide.Left));
            Assert.IsFalse(view.Suppressor);
            Assert.AreEqual(bare.z, view.Muzzle.localPosition.z, 1e-4f);
        }

        /// <summary>Le laser se fixe sur le côté, allumé ; son point tombe où le canon pointe ; la main de soutien l'éteint à la gâchette ; il se retire à la main.</summary>
        [UnityTest]
        public IEnumerator Laser_GoesOnTheSide_PointsWhereTheBarrelPoints_TriggerSwitches_ComesOff()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames(2);
            var item = Loadout.Inventory.Sole.Value;
            var optic = Loadout.Inventory.Get(item).Optic;
            yield return TakeAt(_locker, Optic.Laser, HandSide.Left);
            var view = PlayerObj.GetComponent<WeaponRig>().Current;
            yield return ReleaseLeftAt(view.transform.TransformPoint(view.MountPose(Optic.Laser, 0f).position) + view.transform.right * 0.03f);
            var state = Loadout.Inventory.Get(item);
            Assert.AreEqual(Optic.Laser, state.Side);
            Assert.IsTrue(state.Lit, "allumé en le fixant");
            Assert.AreEqual(optic, state.Optic, "le viseur ne bouge pas");
            Assert.AreEqual(0, OnGround);
            _floor.SetActive(false); // main au repos : l'arme pique vers le sol
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = view.Muzzle.position + view.Muzzle.forward * 6f;
            wall.transform.rotation = view.Muzzle.rotation;
            wall.transform.localScale = new Vector3(4f, 4f, 0.2f);
            Physics.SyncTransforms();
            yield return Frames(3);
            var beam = view.Side.GetComponent<SideBeam>();
            Assert.IsTrue(beam.Lit && beam.Point.HasValue, "point sur le mur");
            var off = view.Muzzle.InverseTransformPoint(beam.Point.Value);
            Assert.AreEqual(5.9f, off.z, 0.05f, "sur le mur");
            Assert.Less(new Vector2(off.x, off.y).magnitude, 0.08f, "parallèle au canon");
            Object.Destroy(wall);
            _floor.SetActive(true);
            // Main de soutien sur le garde-main : la gâchette éteint.
            Avatar.LeftHand.position = view.BarrelPoint.position;
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(2);
            Assert.IsTrue(PlayerObj.GetComponent<SightTuning>().TriggerPressed(HandSide.Left));
            yield return Frames(2);
            Assert.IsFalse(state.Lit || beam.Lit, "éteint");
            Hands.GripReleased(HandSide.Left);
            yield return Frames(2);
            Avatar.LeftHand.position = view.Side.transform.position + view.transform.right * 0.02f;
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);
            Assert.AreEqual(Optic.None, state.Side, "retiré");
            Assert.AreEqual(Optic.Laser, Rail.Carried(HandSide.Left));
        }

        /// <summary>Une lampe braquée sur des yeux fait voir son porteur de plus loin ; éteinte ou tournée ailleurs, non.</summary>
        [UnityTest]
        public IEnumerator LitLamp_IsSeenFromFarther_OnlyWhenAimedAtYou()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames(2);
            var item = Loadout.Inventory.Sole.Value;
            Assert.IsTrue(OpticRules.TryAttach(Loadout.Inventory.Get(item), Optic.Flashlight, 0f));
            Loadout.Publish();
            yield return Frames(3);
            var me = PlayerObj.GetComponent<VRFPS.Combat.ICombatant>();
            Assert.IsNotNull(me);
            var muzzle = PlayerObj.GetComponent<WeaponRig>().Current.Muzzle;
            Assert.Greater(SideBeam.Seen(me, muzzle.position + muzzle.forward * 20f), 1f);
            Assert.AreEqual(1f, SideBeam.Seen(me, muzzle.position + muzzle.right * 20f));
            Assert.IsTrue(Loadout.SwitchSide(item));
            yield return Frames(2);
            Assert.AreEqual(1f, SideBeam.Seen(me, muzzle.position + muzzle.forward * 20f));
        }

        /// <summary>Une main libre prend un chargeur plein à son râtelier ; relâché devant, il y retourne.</summary>
        [UnityTest]
        public IEnumerator MagazineRack_GivesAFullOne_AndTakesItBack()
        {
            yield return Stand();
            var rack = MagazineRack.CreateForTests(new Vector3(0f, 0f, 2f), Quaternion.identity);
            var mags = PlayerObj.GetComponent<PlayerMagazines>();
            for (int i = 0; i < MagazineRack.Types.Length; i++)
            {
                Avatar.LeftHand.position = rack.Slots[i].position;
                yield return null;
                Hands.GripPressed(HandSide.Left);
                yield return Frames(3);
                var held = mags.Mirror.InHand(HandSide.Left);
                Assert.IsNotNull(held, MagazineRack.Types[i].ToString());
                Assert.AreEqual(MagazineRack.Types[i], held.Type);
                Assert.AreEqual(WeaponCatalog.MagazineCapacity(held.Type), held.Rounds);
                yield return ReleaseLeftAt(rack.Slots[i].position);
                Assert.IsNull(mags.Mirror.InHand(HandSide.Left));
                Assert.IsEmpty(DroppedMagazine.On(m_ServerNetworkManager), "rangé, pas tombé");
            }
            Object.Destroy(rack.gameObject);
        }

        [UnityTest]
        public IEnumerator OccupiedRail_NoGhost_ReleasedOptic_Drops()
        {
            yield return Stand();
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames(2);
            var item = Loadout.Inventory.Sole.Value;
            Assert.AreEqual(Optic.RedDot, Loadout.Inventory.Get(item).Optic);
            yield return TakeAt(_locker, Optic.Scope4x, HandSide.Left);
            var view = PlayerObj.GetComponent<WeaponRig>().Current;
            var railDir = (view.RailEnd.position - view.RailStart.position).normalized;
            Avatar.LeftHand.position = view.RailStart.position + railDir * 0.02f + view.transform.up * 0.02f;
            yield return Frames(3);
            Assert.IsFalse(Rail.GhostVisible(HandSide.Left), "rail déjà pris : pas d'accroche");
            yield return ReleaseLeftAt(Avatar.LeftHand.position);
            Assert.AreEqual(Optic.RedDot, Loadout.Inventory.Get(item).Optic, "le point rouge reste");
            yield return WaitForConditionOrTimeOut(() => OnGround == 1);
            AssertOnTimeout("la lunette aurait dû tomber");
        }
    }
}
