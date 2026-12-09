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
    /// <summary>Prise de l'arme n'importe où : là où on l'attrape, sauf la poignée (qui se cale) et le canon.</summary>
    public class FreeGripTests : NetcodeIntegrationTest
    {
        public FreeGripTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;

        /// <summary>Point de l'arme de test hors poignée et hors zone du canon : le canon, près de la bouche.</summary>
        static readonly Vector3 NearMuzzle = new Vector3(0f, 0.07f, 0.65f);
        /// <summary>Juste devant la poignée, plus près que l'écart minimal des mains (repère arme).</summary>
        static readonly Vector3 NextToGrip = new Vector3(0f, -0.02f, 0.02f);

        GameObject _templates, _floor;

        /// <summary>
        /// Tolérance d'angle : 0,5° plus le balancement de RecoilSway (bruit de Perlin sur Time.time, deux axes, jusqu'à
        /// 0,8° par axe pour une arme longue à une main). Le balancement dépend de l'heure à laquelle le test tourne,
        /// pas de la prise : sans cette marge, ces tests échouent selon les tests lancés avant eux.
        /// </summary>
        static readonly float MaxDeg = 0.5f + RecoilSway.SwayOneHandLongDeg * 1.5f;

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
            _floor.name = "Floor";
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_floor);
            yield return null;
        }

        GameObject PlayerObj => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        PlayerLoadout Loadout => PlayerObj.GetComponent<PlayerLoadout>();
        PlayerAvatar Avatar => PlayerObj.GetComponent<PlayerAvatar>();
        HandInteraction Hands => PlayerObj.GetComponent<HandInteraction>();
        WeaponRig Rig => PlayerObj.GetComponent<WeaponRig>();

        static readonly Quaternion AimingForward = Quaternion.LookRotation(Vector3.up, Vector3.back);

        IEnumerator Frames(int n = 2)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>Fusil dans la main droite, visée droit devant ; main gauche loin de l'arme.</summary>
        IEnumerator HoldRifleRight()
        {
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.3f, 0.2f), AimingForward);
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.4f, 1.0f, 0.1f), Quaternion.Euler(10f, 30f, 80f));
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames();
        }

        static void AssertNoZone(WeaponView view, Vector3 palm)
        {
            Physics.SyncTransforms();
            Assert.Greater(WeaponView.SurfaceDistance(view.GripZone, palm), GripModel.ContactTolerance, "hors poignée");
            Assert.Greater(WeaponView.SurfaceDistance(view.BarrelZone, palm), GripModel.ContactTolerance, "hors zone du canon");
        }

        static void AssertSamePose(Pose expected, Transform actual, float maxDist, float maxDeg, string msg)
        {
            Assert.Less(Vector3.Distance(expected.position, actual.position), maxDist, msg + " (position)");
            Assert.Less(Quaternion.Angle(expected.rotation, actual.rotation), maxDeg, msg + " (rotation)");
        }

        static Pose PoseOf(Transform t) => new Pose(t.position, t.rotation);

        /// <summary>Main gauche posée sur le canon hors zone, gâchette latérale : prise libre.</summary>
        IEnumerator GrabNearMuzzleLeft()
        {
            var view = Rig.Current;
            var palm = view.transform.TransformPoint(NearMuzzle);
            AssertNoZone(view, palm);
            Avatar.LeftHand.SetPositionAndRotation(palm, Quaternion.Euler(-20f, 15f, 70f));
            yield return Frames();
            Hands.GripPressed(HandSide.Left);
            yield return Frames();
        }

        [UnityTest]
        public IEnumerator HeldWeapon_GrabbedElsewhere_FreeHold_NoJump()
        {
            yield return HoldRifleRight();
            var before = PoseOf(Rig.Current.transform);
            yield return GrabNearMuzzleLeft();

            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand, "prise libre");
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().GripHand, "la poignée reste tenue");
            var net = Loadout.SoleGrip();
            Assert.AreEqual(HandSide.Left, net.FreeHand, "publiée");
            Assert.IsTrue(net.Anchor.HasValue, "ancre publiée");
            AssertSamePose(before, Rig.Current.transform, 0.005f, 1f, "l'arme ne saute pas");
        }

        [UnityTest]
        public IEnumerator GripPlusFreeHand_AimsThroughTheAnchorPoint()
        {
            yield return HoldRifleRight();
            yield return GrabNearMuzzleLeft();
            var view = Rig.Current;
            var p = GripModel.HandPointInWeapon(Loadout.SoleGrip().Anchor.Value);

            // La main de soutien monte de 10 cm : le canon la suit (visée à deux mains).
            Avatar.LeftHand.position += new Vector3(0f, 0.1f, 0f);
            yield return Frames();
            var grip = Avatar.GripFrame(HandSide.Right).position;
            var support = Avatar.GripFrame(HandSide.Left).position;
            var weaponDir = view.transform.TransformPoint(p) - view.GripPoint.position;
            Assert.Less(Vector3.Angle(weaponDir, support - grip), 0.5f, "le point d'ancrage est dans l'axe poignée → main de soutien");
            Assert.Less(Vector3.Distance(view.GripPoint.position, grip), 0.005f, "la poignée reste dans la main");
        }

        [UnityTest]
        public IEnumerator FreeHandAnchoredTooCloseToGrip_NoTwoHandAim()
        {
            // Point d'ancrage à 3 cm de la poignée (repère arme) : moins que l'écart minimal des mains.
            yield return HoldRifleRight();
            var anchor = new Pose(-NextToGrip, Quaternion.identity);
            Assert.Less(GripModel.HandPointInWeapon(anchor).magnitude, TwoHandAim.MinHandSpacing);
            Loadout.SetSoleGrip(new GripNet(HandSide.Right, null, HandSide.Left, anchor));
            Avatar.LeftHand.position = new Vector3(0.1f, 1.5f, 0.6f);
            yield return Frames();
            var view = Rig.Current;
            Assert.Less(Quaternion.Angle(view.transform.rotation, Avatar.GripFrame(HandSide.Right).rotation), MaxDeg,
                "l'arme suit seulement la main de la poignée");
        }

        [UnityTest]
        public IEnumerator GripReleased_FreeHandKeepsWeaponWhereItIs_AndCannotFire()
        {
            yield return HoldRifleRight();
            yield return GrabNearMuzzleLeft();
            var before = PoseOf(Rig.Current.transform);
            Hands.GripReleased(HandSide.Right);
            yield return Frames();

            Assert.IsNull(Loadout.HeldGrip().GripHand);
            Assert.IsNull(Loadout.HeldGrip().FiringHand, "pas de tir sans la poignée");
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand);
            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.SoleModel, "toujours en main");
            AssertSamePose(before, Rig.Current.transform, 0.002f, MaxDeg, "aucun saut");

            // Ensuite l'arme suit rigidement la main qui la tient.
            var leftBefore = PoseOf(Avatar.GripFrame(HandSide.Left));
            var anchor = GripModel.AnchorFrom(leftBefore, PoseOf(Rig.Current.transform));
            Avatar.LeftHand.SetPositionAndRotation(Avatar.LeftHand.position + new Vector3(0.05f, 0.1f, -0.05f),
                Quaternion.Euler(0f, 40f, 0f) * Avatar.LeftHand.rotation);
            yield return Frames();
            var expected = GripModel.Carry(PoseOf(Avatar.GripFrame(HandSide.Left)), anchor);
            AssertSamePose(expected, Rig.Current.transform, 0.002f, MaxDeg, "portée par la main libre");
        }

        [UnityTest]
        public IEnumerator FreeHold_OtherHandTakesGrip_GripSnapsIntoHand()
        {
            yield return HoldRifleRight();
            yield return GrabNearMuzzleLeft();
            Hands.GripReleased(HandSide.Right);
            yield return Frames();

            var view = Rig.Current;
            Avatar.RightHand.position = view.GripPoint.position + new Vector3(0.01f, 0f, 0f);
            yield return Frames();
            Hands.GripPressed(HandSide.Right);
            yield return Frames();
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().GripHand, "la poignée se cale");
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand, "la main libre devient soutien");
            Assert.Less(Vector3.Distance(view.GripPoint.position, Avatar.GripFrame(HandSide.Right).position), 0.002f);
        }

        [UnityTest]
        public IEnumerator BarrelHand_GripReleased_WeaponStays_NoJump()
        {
            yield return HoldRifleRight();
            var view = Rig.Current;
            Avatar.LeftHand.position = view.BarrelZone.transform.position + new Vector3(-0.01f, 0f, 0f);
            yield return Frames();
            Hands.GripPressed(HandSide.Left);
            yield return Frames();
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().BarrelHand);
            var before = PoseOf(view.transform);
            Hands.GripReleased(HandSide.Right);
            yield return Frames();
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().BarrelHand, "toujours tenue par le canon");
            Assert.IsTrue(Loadout.SoleGrip().Anchor.HasValue, "ancre prise sur la pose actuelle");
            AssertSamePose(before, view.transform, 0.002f, MaxDeg, "l'arme reste où elle est");
        }

        /// <summary>
        /// « Crosse » : le fusil de test n'en a pas (son corps commence à la poignée) ; point du rail entre la poignée et
        /// le garde-main, hors des deux zones — même règle (prise libre derrière le canon).
        /// </summary>
        static readonly Vector3 Stock = new Vector3(0f, 0.07f, 0.1f);

        [UnityTest]
        public IEnumerator StockHeld_OtherHandTakesBarrel_AimsAlongHands_NoJump()
        {
            // Choix utilisateur 2026-12-09 : tenue par la crosse, l'autre main peut prendre le canon.
            yield return HoldRifleRight();
            var view = Rig.Current;
            var stockPalm = view.transform.TransformPoint(Stock);
            AssertNoZone(view, stockPalm);
            Avatar.LeftHand.SetPositionAndRotation(stockPalm, Quaternion.Euler(0f, 10f, 80f));
            yield return Frames();
            Hands.GripPressed(HandSide.Left);
            yield return Frames();
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand, "crosse tenue (prise libre)");
            Hands.GripReleased(HandSide.Right);
            yield return Frames();

            var before = PoseOf(view.transform);
            var barrelPoint = view.BarrelPoint.position;
            Physics.SyncTransforms();
            Assert.LessOrEqual(WeaponView.SurfaceDistance(view.BarrelZone, barrelPoint), GripModel.ContactTolerance);
            Avatar.RightHand.position = barrelPoint;
            yield return Frames();
            Hands.GripPressed(HandSide.Right);
            yield return Frames();
            Assert.AreEqual(HandSide.Right, Loadout.HeldGrip().BarrelHand, "canon pris par l'autre main");
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand, "la crosse reste tenue");
            Assert.AreEqual(HandSide.Right, Loadout.SoleGrip().BarrelHand, "publié : canon");
            Assert.AreEqual(HandSide.Left, Loadout.SoleGrip().FreeHand, "publié : crosse");
            AssertSamePose(before, view.transform, 0.005f, 1.5f, "aucun saut à la prise du canon");

            // La main du canon monte de 10 cm : l'arme vise dans l'axe crosse → canon, la crosse reste dans la main.
            var p = GripModel.HandPointInWeapon(Loadout.SoleGrip().Anchor.Value);
            var barrelLocal = view.transform.InverseTransformPoint(view.BarrelPoint.position);
            Avatar.RightHand.position += new Vector3(0f, 0.1f, 0f);
            yield return Frames();
            var stockHand = Avatar.GripFrame(HandSide.Left).position;
            var weaponDir = view.transform.TransformPoint(barrelLocal) - view.transform.TransformPoint(p);
            Assert.Less(Vector3.Angle(weaponDir, Avatar.RightHand.position - stockHand), 0.5f, "l'arme suit la main du canon");
            Assert.Less(Vector3.Distance(view.transform.TransformPoint(p), stockHand), 0.005f, "la crosse reste dans la main");

            var held = PoseOf(view.transform);
            Hands.GripReleased(HandSide.Right);
            yield return Frames();
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand);
            Assert.IsNull(Loadout.HeldGrip().BarrelHand);
            AssertSamePose(held, view.transform, 0.005f, MaxDeg, "le canon lâché : l'arme reste où elle est");
        }

        static DroppedWeapon FindDropped(WeaponId id)
        {
            foreach (var w in DroppedWeapon.All) if (w && w.Id == id) return w;
            return null;
        }

        [UnityTest]
        public IEnumerator PickUpFromGround_Elsewhere_HeldWhereGrabbed()
        {
            yield return HoldRifleRight();
            Hands.GripReleased(HandSide.Right);
            yield return new WaitForSeconds(1.5f);
            var dropped = FindDropped(WeaponId.Rifle);
            Assert.IsNotNull(dropped);
            var groundPose = PoseOf(dropped.View.transform);
            var palm = dropped.View.transform.TransformPoint(NearMuzzle);
            AssertNoZone(dropped.View, palm);

            Avatar.LeftHand.SetPositionAndRotation(palm, Quaternion.Euler(30f, -20f, 10f));
            yield return null;
            Hands.GripPressed(HandSide.Left);
            yield return Frames(3);

            Assert.AreEqual(WeaponId.Rifle, Loadout.Inventory.SoleModel);
            Assert.AreEqual(HandSide.Left, Loadout.HeldGrip().FreeHand, "prise libre, pas forcée sur la poignée");
            Assert.IsNull(Loadout.HeldGrip().GripHand);
            Assert.IsNotNull(Rig.Current);
            AssertSamePose(groundPose, Rig.Current.transform, 0.01f, 1f, "l'arme reste là où elle a été attrapée");
        }

        [UnityTest]
        public IEnumerator FreeHeld_ReleasedInAir_Drops()
        {
            yield return HoldRifleRight();
            yield return GrabNearMuzzleLeft();
            Hands.GripReleased(HandSide.Right);
            yield return Frames();
            Hands.GripReleased(HandSide.Left);
            yield return Frames();
            Assert.IsNull(Loadout.Inventory.Sole);
            Assert.IsNull(Loadout.Loadout.Value.FindModel(WeaponId.Rifle), "au sol : sortie de l'état partagé");
            Assert.IsFalse(Loadout.SoleGrip().IsHeld);
        }
    }
}
