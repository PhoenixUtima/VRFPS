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
    /// <summary>Bandage et plaque aux mains, comme au casque : pris à la hanche, tenus en place ; et vus chez l'autre joueur.</summary>
    public class CareHandTests : NetcodeIntegrationTest
    {
        public CareHandTests() : base(HostOrServer.Host) { }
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
            VRFPS.Session.SessionSettings.Match = MatchSetup.Range;
            Object.Destroy(_templates);
            yield return null;
        }

        ulong Client => m_ClientNetworkManagers[0].LocalClientId;
        GameObject Own => m_PlayerNetworkObjects[Client][Client].gameObject;
        GameObject Seen => m_PlayerNetworkObjects[m_ServerNetworkManager.LocalClientId][Client].gameObject;

        [UnityTest]
        public IEnumerator Hands_PoseABandage_ThenAPlate()
        {
            var avatar = Own.GetComponent<PlayerAvatar>();
            var hands = Own.GetComponent<VRFPS.Player.HandInteraction>();
            var care = Own.GetComponent<PlayerCare>();
            var host = Seen.GetComponent<PlayerHealth>();
            avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.identity);
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.5f, 1f, 0.3f), Quaternion.identity);
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.3f, 0.4f), Quaternion.identity);
            VRFPS.Session.SessionSettings.Match = MatchSetup.Range.With(Opposition.PlayersOnly);
            yield return null; yield return null; yield return null;
            host.ServerHit(50f, Vector3.forward * 5f);
            yield return WaitForConditionOrTimeOut(() => Own.GetComponent<PlayerHealth>().Health < 51f);
            AssertOnTimeout("blessé");
            avatar.LeftHand.position = care.Place(CareKind.Bandage).position;
            hands.GripPressed(HandSide.Left);
            Assert.AreEqual(CareKind.Bandage, care.InHand(HandSide.Left));
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, care.Share, "pas encore en place");
            Assert.AreEqual(CareKind.Bandage, Seen.GetComponent<PlayerCare>().InHand(HandSide.Left), "vu par l'autre");
            avatar.LeftHand.position = care.Target(CareKind.Bandage, HandSide.Left);
            yield return new WaitForSeconds(1f);
            Assert.That(care.Share, Is.InRange(0.2f, 0.5f));
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(Vitality.Max, Own.GetComponent<PlayerHealth>().Health);
            Assert.IsFalse(care.Holds(HandSide.Left));
            hands.GripReleased(HandSide.Left);

            Seen.GetComponent<PlayerCare>().ServerGive(CareKind.Plate);
            yield return WaitForConditionOrTimeOut(() => care.Left(CareKind.Plate) == 1);
            AssertOnTimeout("plaque reçue");
            avatar.LeftHand.position = care.Place(CareKind.Plate).position;
            hands.GripPressed(HandSide.Left);
            Assert.AreEqual(CareKind.Plate, care.InHand(HandSide.Left));
            avatar.LeftHand.position = care.Target(CareKind.Plate, HandSide.Left);
            yield return WaitForConditionOrTimeOut(() => Own.GetComponent<PlayerHealth>().Armor >= Vitality.PlateArmor);
            AssertOnTimeout("plaque posée");
        }
    }
}
