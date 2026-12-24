using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player.Hands;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Armes de test complétées d'une zone de canon (capsule le long de +Z) pour coller la main de soutien.</summary>
    static class HandTestWeapons
    {
        public static readonly Vector3 ZoneCenter = new Vector3(0f, 0.05f, 0.3f);
        public const float ZoneRadius = 0.035f, ZoneHeight = 0.26f;

        public static GameObject Create(GameObject playerPrefab)
        {
            var templates = TestTemplates.Create(playerPrefab);
            foreach (var v in playerPrefab.GetComponent<WeaponRig>().Prefabs)
            {
                var go = new GameObject("BarrelZone");
                go.transform.SetParent(v.transform, false);
                go.transform.localPosition = ZoneCenter;
                var c = go.AddComponent<CapsuleCollider>();
                c.isTrigger = true;
                c.radius = ZoneRadius;
                c.height = ZoneHeight;
                c.direction = 2;
                v.BarrelZone = c;
            }
            return templates;
        }

        public static HandVisual Hand(GameObject player, HandSide side) =>
            player.GetComponentsInChildren<HandVisual>(true).Single(h => h.Side == side);

        /// <summary>Pose grip quand on vise droit devant : l'axe du poing est vertical, son haut vers l'arrière.</summary>
        public static readonly Quaternion AimingForward = Quaternion.LookRotation(Vector3.up, Vector3.back);
    }

    /// <summary>Mains gantées : présence, collage à l'arme (poignée, garde-main), sur l'hôte seul.</summary>
    public class HandTests : NetcodeIntegrationTest
    {
        public HandTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        GameObject Player => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;

        IEnumerator Hold(HandSide? grip, HandSide? barrel)
        {
            var l = Player.GetComponent<PlayerLoadout>();
            l.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            l.SetSoleGrip(new GripNet(grip, barrel));
            yield return new WaitForSeconds(0.25f); // transition 0,08 s largement passée
        }

        [UnityTest]
        public IEnumerator PlayerPrefab_HasTwoVisibleGlovedHands_WithoutColliders()
        {
            yield return null;
            var avatar = Player.GetComponent<PlayerAvatar>();
            var hands = Player.GetComponentsInChildren<HandVisual>(true);
            Assert.AreEqual(2, hands.Length);
            foreach (var side in new[] { HandSide.Left, HandSide.Right })
            {
                var h = HandTestWeapons.Hand(Player, side);
                Assert.AreSame(avatar.GripFrame(side), h.transform.parent, $"main {side} sous le repère de prise");
                Assert.IsTrue(h.gameObject.activeInHierarchy && h.Skin && h.Skin.enabled, $"main {side} visible");
                Assert.IsNotNull(h.Skin.sharedMesh, $"maillage {side}");
                Assert.IsNotNull(h.Skin.sharedMaterial, $"matériau {side}");
                int tris = h.Skin.sharedMesh.triangles.Length / 3;
                Assert.That(tris, Is.InRange(2000, 5000), $"triangles {side}");
                Assert.AreEqual(HandSkeleton.BoneCount, h.Skin.bones.Length);
                Assert.IsEmpty(h.GetComponentsInChildren<Collider>(true), $"aucun collider sur la main {side}");
            }
            Assert.IsNull(Player.transform.Find("LeftHand/Grip/LeftHandVisual")?.GetComponent<MeshFilter>(), "plus de cube");
        }

        [UnityTest]
        public IEnumerator FreeHand_FollowsControllerGripFrame()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.2f, 0.3f), HandTestWeapons.AimingForward);
            yield return new WaitForSeconds(0.1f);
            var h = HandTestWeapons.Hand(Player, HandSide.Right);
            Assert.AreEqual(HandPoseMode.Free, h.Mode);
            Assert.Less(Vector3.Distance(h.transform.position, avatar.RightGrip.position), 0.001f);
            Assert.Less(Quaternion.Angle(h.transform.rotation, avatar.RightGrip.rotation), 0.5f);
        }

        [UnityTest]
        public IEnumerator EachHandPosesOnItsWeapon()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.3f, 1.3f, 0.2f), HandTestWeapons.AimingForward);
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.3f, 1.3f, 0.2f), HandTestWeapons.AimingForward);
            var l = Player.GetComponent<PlayerLoadout>();
            Assert.IsTrue(l.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(l.Equip(WeaponId.Rifle, HandSide.Right));
            yield return new WaitForSeconds(0.25f);
            var rig = Player.GetComponent<WeaponRig>();
            var left = HandTestWeapons.Hand(Player, HandSide.Left);
            var right = HandTestWeapons.Hand(Player, HandSide.Right);
            Assert.AreEqual(HandPoseMode.Crosse, left.Mode);
            Assert.AreEqual(HandPoseMode.Crosse, right.Mode);
            Assert.Less(Vector3.Distance(left.transform.position, HandVisual.CrossePose(rig.ViewIn(HandSide.Left), HandSide.Left).position), 0.01f, "main gauche sur le pistolet");
            Assert.Less(Vector3.Distance(right.transform.position, HandVisual.CrossePose(rig.ViewIn(HandSide.Right), HandSide.Right).position), 0.01f, "main droite sur le fusil");
        }

        [UnityTest]
        public IEnumerator GripHand_StuckToWeaponGripPoint()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), HandTestWeapons.AimingForward);
            avatar.LeftHand.position = new Vector3(0f, 1.36f, 0.35f);
            yield return Hold(HandSide.Right, HandSide.Left); // à deux mains : l'arme ne suit plus exactement la manette
            var view = Player.GetComponent<WeaponRig>().Current;
            var h = HandTestWeapons.Hand(Player, HandSide.Right);
            Assert.AreEqual(HandPoseMode.Crosse, h.Mode);
            Assert.Less(Vector3.Distance(h.transform.position, HandVisual.CrossePose(view, HandSide.Right).position), 0.01f, "main collée au point de prise (calage de l'arme)");
            // Main inclinée comme la poignée, dans le plan de l'arme.
            Assert.Less(Vector3.Angle(h.transform.up, view.GripPoint.rotation * Quaternion.Euler(HandPoses.CrosseTiltDeg, 0f, 0f) * Vector3.up), 1f);
        }

        [UnityTest]
        public IEnumerator BarrelHand_SticksToBarrelZone_AlongBarrelAxis()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), HandTestWeapons.AimingForward);
            // Main de soutien un peu à côté du garde-main, poing à peu près dans l'axe du canon.
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.03f, 1.33f, 0.32f), Quaternion.Euler(5f, 10f, 60f));
            yield return Hold(HandSide.Right, HandSide.Left);
            var view = Player.GetComponent<WeaponRig>().Current;
            var h = HandTestWeapons.Hand(Player, HandSide.Left);
            Assert.AreEqual(HandPoseMode.Support, h.Mode);

            var zone = (CapsuleCollider)view.BarrelZone;
            Physics.SyncTransforms();
            Assert.Less(WeaponView.SurfaceDistance(zone, h.transform.position), 0.001f, "centre du poing dans la zone du canon");
            var axis = zone.transform.forward;
            Assert.Greater(Vector3.Dot(h.transform.forward, axis), 0.5f, "main dans le sens du canon, poignet derrière");
            Assert.Greater(Vector3.Dot(h.transform.right, zone.transform.right), 0.4f, "paume contre le flanc gauche");
            // Le point collé est le plus proche de la manette sur l'axe (à l'écart radial près).
            HandPoseSnap.CapsuleAxis(zone.center, zone.direction, zone.height, zone.radius, out var a, out var b);
            var expected = HandPoseSnap.ClosestOnSegment(zone.transform.TransformPoint(a), zone.transform.TransformPoint(b), avatar.LeftGrip.position);
            float alongAxis = Vector3.Dot(h.transform.position - expected, axis);
            Assert.Less(Mathf.Abs(alongAxis), 0.002f, "même position le long du canon que la manette");
        }

        [UnityTest]
        public IEnumerator FreeHoldHand_StaysOnController_NotStuck()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), HandTestWeapons.AimingForward);
            avatar.LeftHand.SetPositionAndRotation(new Vector3(0.02f, 1.32f, 0.6f), Quaternion.Euler(-10f, 20f, 70f));
            var l = Player.GetComponent<PlayerLoadout>();
            l.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            l.SetSoleGrip(new GripNet(HandSide.Right, null, HandSide.Left, new Pose(new Vector3(0f, -0.05f, -0.6f), Quaternion.identity)));
            yield return new WaitForSeconds(0.25f);
            var h = HandTestWeapons.Hand(Player, HandSide.Left);
            Assert.AreEqual(HandPoseMode.Free, h.Mode, "prise libre : main affichée sur la manette");
            Assert.Less(Vector3.Distance(h.transform.position, avatar.LeftGrip.position), 0.001f);
            Assert.AreEqual(HandPoseMode.Crosse, HandTestWeapons.Hand(Player, HandSide.Right).Mode);

            // Tenue seulement en prise libre : toujours sur la manette.
            l.SetSoleGrip(new GripNet(null, null, HandSide.Left, new Pose(new Vector3(0f, -0.05f, -0.6f), Quaternion.identity)));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(HandPoseMode.Free, h.Mode);
            Assert.Less(Vector3.Distance(h.transform.position, avatar.LeftGrip.position), 0.001f);
        }

        [UnityTest]
        public IEnumerator Release_BlendsBackToController()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), HandTestWeapons.AimingForward);
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.05f, 1.33f, 0.32f), Quaternion.Euler(5f, 10f, 60f));
            yield return Hold(HandSide.Right, HandSide.Left);
            Player.GetComponent<PlayerLoadout>().SetSoleGrip(new GripNet(HandSide.Right, null));
            yield return new WaitForSeconds(0.25f);
            var h = HandTestWeapons.Hand(Player, HandSide.Left);
            Assert.AreEqual(HandPoseMode.Free, h.Mode);
            Assert.Less(Vector3.Distance(h.transform.position, avatar.LeftGrip.position), 0.001f);
        }

        [UnityTest]
        public IEnumerator Fingers_FollowLocalFlex_Smoothly()
        {
            var sync = Player.GetComponent<HandPoseSync>();
            var h = HandTestWeapons.Hand(Player, HandSide.Right);
            var indexPip = h.Bones[HandSkeleton.FingerBone(0, 1)];
            var middlePip = h.Bones[HandSkeleton.FingerBone(1, 1)];
            yield return null;
            var restIndex = indexPip.localRotation;
            var restMiddle = middlePip.localRotation;
            sync.SetLocal(HandSide.Right, new HandFlex(0f, 1f, 0f)); // gâchette seule
            yield return null;
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(h.Flex.Index, 0.95f);
            Assert.Greater(Quaternion.Angle(restIndex, indexPip.localRotation), 30f, "l'index se plie");
            Assert.Less(Quaternion.Angle(restMiddle, middlePip.localRotation), 0.5f, "le majeur ne bouge pas");
        }
    }

    /// <summary>Un client voit les doigts et la prise de l'hôte.</summary>
    public class HandNetworkTests : NetcodeIntegrationTest
    {
        public HandNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        GameObject HostPlayerOnHost => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        GameObject HostPlayerOnClient => m_PlayerNetworkObjects[m_ClientNetworkManagers[0].LocalClientId][HostId].gameObject;

        [UnityTest]
        public IEnumerator Client_SeesHostFingerFlex()
        {
            var host = HostPlayerOnHost;
            var flex = new HandFlex(0.2f, 0.9f, 0.7f);
            host.GetComponent<HandPoseSync>().SetLocal(HandSide.Right, flex);
            host.GetComponent<HandPoseSync>().SetLocal(HandSide.Left, new HandFlex(1f, 0f, 0.4f));

            var seenSync = HostPlayerOnClient.GetComponent<HandPoseSync>();
            yield return WaitForConditionOrTimeOut(() =>
                Mathf.Abs(seenSync.Get(HandSide.Right).Index - flex.Index) < 0.01f
                && Mathf.Abs(seenSync.Get(HandSide.Left).Thumb - 1f) < 0.01f);
            AssertOnTimeout("le client ne reçoit pas la flexion de l'hôte");
            var seen = seenSync.Get(HandSide.Right);
            Assert.AreEqual(flex.Thumb, seen.Thumb, 1f / 255f);
            Assert.AreEqual(flex.Grip, seen.Grip, 1f / 255f);

            // Les doigts de la main vue par le client se posent comme chez l'hôte.
            yield return new WaitForSeconds(0.4f);
            var mine = HandTestWeapons.Hand(host, HandSide.Right);
            var theirs = HandTestWeapons.Hand(HostPlayerOnClient, HandSide.Right);
            foreach (int bone in new[] { HandSkeleton.FingerBone(0, 1), HandSkeleton.FingerBone(1, 0), HandSkeleton.ThumbCmc })
                Assert.Less(Quaternion.Angle(mine.Bones[bone].localRotation, theirs.Bones[bone].localRotation), 1.5f, $"os {bone}");
        }

        [UnityTest]
        public IEnumerator Client_SeesHostHandStuckToWeapon()
        {
            var host = HostPlayerOnHost;
            var avatar = host.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.3f, 1.3f, 0.4f), HandTestWeapons.AimingForward);
            Assert.IsTrue(host.GetComponent<PlayerLoadout>().Equip(WeaponId.Rifle, HandSide.Right));

            var seen = HostPlayerOnClient;
            yield return WaitForConditionOrTimeOut(() =>
                seen.GetComponent<WeaponRig>().Current && HandTestWeapons.Hand(seen, HandSide.Right).Mode == HandPoseMode.Crosse);
            AssertOnTimeout("le client ne voit pas la main de l'hôte sur la poignée");
            yield return new WaitForSeconds(0.25f);
            var view = seen.GetComponent<WeaponRig>().Current;
            Assert.Less(Vector3.Distance(HandTestWeapons.Hand(seen, HandSide.Right).transform.position, view.GripPoint.position), 0.01f);
        }
    }
}
