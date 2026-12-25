using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Grenades aux mains, comme au casque : prise au plastron, goupille, lancer ; et vues chez l'autre joueur.</summary>
    public class GrenadeHandTests : NetcodeIntegrationTest
    {
        public GrenadeHandTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

        protected override void OnServerAndClientsCreated()
        {
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        protected override IEnumerator OnTearDown()
        {
            foreach (var g in ThrownGrenade.All.ToArray()) Object.Destroy(g.gameObject);
            Object.Destroy(_templates);
            yield return null;
        }

        ulong Client => m_ClientNetworkManagers[0].LocalClientId;
        GameObject Own => m_PlayerNetworkObjects[Client][Client].gameObject;
        GameObject Seen => m_PlayerNetworkObjects[m_ServerNetworkManager.LocalClientId][Client].gameObject;

        IEnumerator Take(GrenadeKind kind, HandSide hand)
        {
            var avatar = Own.GetComponent<PlayerAvatar>();
            avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.identity);
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.5f, 1f, 0.3f), Quaternion.identity);
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.5f, 1f, 0.3f), Quaternion.identity);
            yield return null; yield return null; yield return null;
            var g = Own.GetComponent<PlayerGrenades>();
            avatar.Hand(hand).position = g.Place(kind).position;
            Own.GetComponent<VRFPS.Player.HandInteraction>().GripPressed(hand);
            yield return null;
            Assert.AreEqual(kind, g.InHand(hand));
        }

        [UnityTest]
        public IEnumerator WithItsPin_ItGoesBack_WithoutIt_ItFlies_ForEveryone()
        {
            var g = Own.GetComponent<PlayerGrenades>();
            var hands = Own.GetComponent<VRFPS.Player.HandInteraction>();
            yield return Take(GrenadeKind.Smoke, HandSide.Left);
            Assert.AreEqual(0, g.Left(GrenadeKind.Smoke));
            hands.GripReleased(HandSide.Left);
            yield return null;
            Assert.AreEqual(1, g.Left(GrenadeKind.Smoke), "goupille en place : elle revient");
            Assert.AreEqual(0, ThrownGrenade.All.Count);

            yield return Take(GrenadeKind.Frag, HandSide.Left);
            var avatar = Own.GetComponent<PlayerAvatar>();
            avatar.LeftHand.position = new Vector3(-0.15f, 1.35f, 0.4f);
            yield return null; yield return null;
            // L'autre main se ferme sur l'anneau.
            var frame = avatar.GripFrame(HandSide.Left);
            avatar.RightHand.position = frame.position + frame.rotation * GrenadeModel.Ring;
            hands.GripPressed(HandSide.Right);
            Assert.IsTrue(g.Armed(HandSide.Left), "goupille ôtée");
            Assert.IsFalse(g.Holds(HandSide.Right));
            yield return WaitForConditionOrTimeOut(() => Seen.GetComponent<PlayerGrenades>().Armed(HandSide.Left));
            AssertOnTimeout("vue dans sa main par l'autre");
            for (int i = 0; i < 6; i++) { avatar.LeftHand.position += new Vector3(0f, 0.02f, 0.06f); yield return null; }
            hands.GripReleased(HandSide.Left);
            // Une chez celui qui lance, une chez l'hôte (même programme ici).
            yield return WaitForConditionOrTimeOut(() => ThrownGrenade.All.Count == 2);
            AssertOnTimeout("elle vole chez les deux");
            float start = avatar.LeftHand.position.z;
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(ThrownGrenade.All.All(x => x.transform.position.z > start + 0.5f), "lancée devant");
        }
    }
}
