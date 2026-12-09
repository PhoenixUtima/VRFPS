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
    /// <summary>Orientation de l'arme par rapport à la pose « grip » OpenXR de la manette.</summary>
    public class WeaponPoseTests : NetcodeIntegrationTest
    {
        public WeaponPoseTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        GameObject _templates;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            yield return null;
        }

        GameObject Player => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;

        /// <summary>Pose grip quand on vise droit devant : l'axe du poing (avant de la pose) est vertical, son haut vers l'arrière.</summary>
        static readonly Quaternion AimingForward = Quaternion.LookRotation(Vector3.up, Vector3.back);

        IEnumerator Hold(HandSide? grip, HandSide? barrel)
        {
            var l = Player.GetComponent<PlayerLoadout>();
            l.Loadout.Value = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            l.SetSoleGrip(new GripNet(grip, barrel));
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator OneHand_ControllerAimingForward_WeaponPointsForward()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), AimingForward);
            yield return Hold(HandSide.Right, null);
            var view = Player.GetComponent<WeaponRig>().Current;
            var muzzleDir = (view.Muzzle.position - view.GripPoint.position).normalized;
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(muzzleDir, Vector3.right), Vector3.forward), 20f,
                $"canon {muzzleDir}");
            Assert.Greater(Vector3.Dot(view.transform.up, Vector3.up), 0.8f, "l'arme doit être à l'endroit");
        }

        [UnityTest]
        public IEnumerator TwoHands_WeaponUpright()
        {
            var avatar = Player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(new Vector3(0f, 1.3f, 0f), AimingForward);
            avatar.LeftHand.position = new Vector3(0f, 1.36f, 0.35f);
            yield return Hold(HandSide.Right, HandSide.Left);
            var view = Player.GetComponent<WeaponRig>().Current;
            Assert.Greater(Vector3.Dot(view.transform.up, Vector3.up), 0.8f, "l'arme doit être à l'endroit");
        }
    }
}
