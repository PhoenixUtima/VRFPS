using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.UI;

namespace VRFPS.Tests
{
    public class RangeChallengeTests : NetcodeIntegrationTest
    {
        /// <summary>Le joueur d'essai est à l'origine : la ligne du milieu.</summary>
        const int Mine = 2;

        public RangeChallengeTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        GameObject _boardPrefab, _targetPrefab;
        readonly List<ChallengeCue> _cues = new List<ChallengeCue>();
        void Hear(int lane, ChallengeCue cue) { if (lane == Mine) _cues.Add(cue); }

        protected override void OnServerAndClientsCreated()
        {
            _boardPrefab = CreateNetworkObjectPrefab("Scoreboard");
            _boardPrefab.AddComponent<Scoreboard>();
            _boardPrefab.AddComponent<RangeChallenge>();
            _targetPrefab = CreateNetworkObjectPrefab("Target");
            _targetPrefab.AddComponent<Target>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        [UnityTest]
        public IEnumerator Press_CountsDown_ThenCountsMyHits_UntilIStopIt()
        {
            _cues.Clear();
            RangeChallenge.AnyCue += Hear;
            LaneTablet tablet = null;
            try
            {
                var board = SpawnObject(_boardPrefab, m_ServerNetworkManager).GetComponent<Scoreboard>();
                var challenge = board.GetComponent<RangeChallenge>();
                var target = SpawnObject(_targetPrefab, m_ServerNetworkManager).GetComponent<Target>();
                target.Distance = 100f;
                tablet = new GameObject("Tablette").AddComponent<LaneTablet>();
                tablet.Lane = Mine;
                tablet.Panel = new Material(Shader.Find("VRFPS/Panel"));
                tablet.Body = new GameObject("Corps");
                tablet.Body.transform.SetParent(tablet.transform, false);
                yield return null;
                board.AddShot(0); // avant le défi : ne compte pas
                yield return new WaitForSeconds(0.2f);
                Assert.IsNotNull(tablet.Challenge, "bouton du défi");
                Assert.AreEqual("LIGNE 3", tablet.Title);

                tablet.Challenge.Pressed();
                yield return null;
                Assert.AreEqual("QUEL NIVEAU ?", tablet.Title);
                Assert.IsFalse(tablet.Challenge.gameObject.activeSelf);
                tablet.Levels[(int)ChallengeLevel.Hard].Pressed();
                yield return new WaitForSeconds(0.3f);
                Assert.IsTrue(tablet.Challenge.gameObject.activeSelf);
                Assert.AreEqual(ChallengeLevel.Hard, challenge[Mine].Level);
                Assert.AreEqual(ChallengePhase.Ready, ChallengeRules.Phase(challenge[Mine].Start, challenge.Now));
                Assert.AreEqual("3", tablet.Points);
                yield return new WaitForSeconds(3f);
                Assert.AreEqual(ChallengePhase.Run, ChallengeRules.Phase(challenge[Mine].Start, challenge.Now));
                CollectionAssert.Contains(_cues, ChallengeCue.Go);

                board.AddShot(0);
                target.ApplyHit(30f, Vector3.zero, 0);
                board.AddShot(0);
                yield return new WaitForSeconds(0.2f);
                var v = challenge[Mine];
                Assert.AreEqual((4, 1, 2), (v.Points, v.Hits, v.Shots), "une touche à 100 m, un raté");
                Assert.AreEqual("4", tablet.Points);
                Assert.AreEqual(0, challenge[1].Points, "les autres lignes n'ont pas de défi");

                tablet.Challenge.Pressed();
                yield return new WaitForSeconds(0.2f);
                Assert.AreEqual(0, challenge[Mine].Start, "arrêté");
                Assert.AreEqual("LIGNE 3", tablet.Title);
                Assert.AreEqual(3, board[Mine].Shots, "le compte de la ligne continue, lui");
            }
            finally
            {
                RangeChallenge.AnyCue -= Hear;
                if (tablet) Object.Destroy(tablet.gameObject);
            }
        }
    }
}
