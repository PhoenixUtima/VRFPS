using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Taille du joueur (étape 3b, tâche C) : mesurée une fois chez le propriétaire (<see cref="BodyHeight"/>), lue par
    /// les étuis et le corps, partagée pour que les autres voient l'avatar à la bonne échelle ; « Recalibrer la taille ».
    /// </summary>
    public class BodyHeightTests : NetcodeIntegrationTest
    {
        public BodyHeightTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;
        GameObject _templates, _floor;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = HandTestWeapons.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            foreach (var m in Object.FindObjectsByType<MenuTablet>(FindObjectsInactive.Include)) Object.Destroy(m.gameObject);
            Object.Destroy(_templates);
            if (_floor) Object.Destroy(_floor);
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostOnHost => m_PlayerNetworkObjects[HostId][HostId].gameObject;
        GameObject HostOnClient => m_PlayerNetworkObjects[ClientId][HostId].gameObject;

        /// <summary>Le rig XR de l'hôte a son origine au sol (y 0) ; tête de l'hôte à <paramref name="eye"/>.</summary>
        void HostStands(float eye)
        {
            if (!_floor) _floor = new GameObject("XR Origin (test)");
            HostOnHost.GetComponent<BodyHeight>().Origin = _floor.transform;
            var a = HostOnHost.GetComponent<PlayerAvatar>();
            var head = new Vector3(0f, eye, 0f);
            a.Head.SetPositionAndRotation(head, Quaternion.identity);
            a.LeftHand.SetPositionAndRotation(head + new Vector3(-0.2f, -0.45f, 0.3f), HandTestWeapons.AimingForward);
            a.RightHand.SetPositionAndRotation(head + new Vector3(0.2f, -0.45f, 0.3f), HandTestWeapons.AimingForward);
        }

        [UnityTest]
        public IEnumerator OneMeasure_ReadByHolstersAndBody()
        {
            HostStands(1.80f);
            yield return null; yield return null;
            var height = HostOnHost.GetComponent<BodyHeight>();
            var holsters = HostOnHost.GetComponent<HolsterRig>();
            var body = HostOnHost.GetComponent<PlayerBody>();
            Assert.AreEqual(1.80f, height.StandingHeight, 0.001f, "hauteur debout mesurée");
            Assert.AreEqual(height.StandingHeight, holsters.StandingHeight, 1e-5f, "les étuis lisent la même mesure");
            Assert.AreEqual(height.EyeHeight, holsters.EyeHeight, 1e-5f);
            Assert.AreEqual(1f, holsters.StandRatio, 0.01f, "debout");
            Assert.AreEqual(1.80f / BodyDims.ReferenceEye, body.Dims.Factor, 0.001f, "le corps aussi");
            HostStands(1.20f); // accroupi
            yield return null; yield return null;
            Assert.AreEqual(1.80f, height.StandingHeight, 0.001f, "la hauteur debout reste");
            Assert.AreEqual(1.20f / 1.80f, holsters.StandRatio, 0.015f, "accroupi, vu par les étuis");
        }

        [UnityTest]
        public IEnumerator Recalibrate_FromTheMenu_ChangesTheScale()
        {
            HostStands(1.85f); // casque levé un instant : la mesure garde le plus haut
            yield return null; yield return null;
            HostStands(1.62f);
            yield return null; yield return null;
            var height = HostOnHost.GetComponent<BodyHeight>();
            var body = HostOnHost.GetComponent<PlayerBody>();
            Assert.AreEqual(1.85f, height.StandingHeight, 0.001f);
            Assert.Less(height.StandRatio, 0.9f, "vu comme accroupi alors qu'il est debout");
            float torso = body.Segment(PlayerBody.Part.Torso).localScale.x;

            var hands = HostOnHost.GetComponent<MenuHands>();
            hands.Toggle();
            yield return null;
            var tablet = hands.Tablet;
            Assert.IsTrue(tablet.TryPressAt(tablet.ButtonCenter(new TabletButton(TabletButtonKind.Tab, (int)MenuPage.Joueur))));
            Assert.IsTrue(tablet.TryPressAt(tablet.ButtonCenter(new TabletButton(TabletButtonKind.Recalibrate, 0))), "bouton « Recalibrer la taille »");
            yield return null; yield return null;
            Assert.AreEqual(1.62f, height.StandingHeight, 0.001f, "hauteur debout = hauteur actuelle");
            Assert.AreEqual(1f, height.StandRatio, 0.015f, "debout");
            Assert.AreEqual(1.62f / BodyDims.ReferenceEye, body.Dims.Factor, 0.001f, "échelle du corps changée");
            Assert.Less(body.Segment(PlayerBody.Part.Torso).localScale.x, torso - 0.1f, "torse plus petit");
        }

        [UnityTest]
        public IEnumerator RemoteClient_SeesTheOwnersStandingHeight()
        {
            // Un sol, comme en jeu : sans lui, le corps se croit en l'air et replie les jambes.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(60f, 0.1f, 60f);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            Physics.SyncTransforms();
            HostStands(1.82f);
            var remote = HostOnClient;
            var height = remote.GetComponent<BodyHeight>();
            var body = remote.GetComponent<PlayerBody>();
            var head = remote.GetComponent<PlayerAvatar>().Head;
            yield return WaitForConditionOrTimeOut(() => Mathf.Abs(height.StandingHeight - 1.82f) < 0.01f && body.Built
                && Mathf.Abs(body.Dims.Factor - 1.82f / BodyDims.ReferenceEye) < 0.01f && Mathf.Abs(head.position.y - 1.82f) < 0.005f);
            AssertOnTimeout($"taille de l'hôte vue par le client : {height.StandingHeight}, échelle {body.Dims.Factor}");
            yield return null; yield return null;
            Assert.IsFalse(height.IsOwner);
            Assert.AreEqual(1.82f / BodyDims.ReferenceEye, body.Segment(PlayerBody.Part.Pelvis).localScale.x, 0.01f, "bassin à l'échelle");
            Assert.Less(body.Segment(PlayerBody.Part.BootL).position.y, 0.15f, "bottes au sol");
            Assert.Greater(body.Segment(PlayerBody.Part.BootL).position.y, 0.0f);
            Object.Destroy(floor);
        }
    }
}
