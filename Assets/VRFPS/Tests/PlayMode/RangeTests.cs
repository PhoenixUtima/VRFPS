using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Net;
using VRFPS.Core;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    public class RangeTests : NetcodeIntegrationTest
    {
        public RangeTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        GameObject _targetPrefab, _boardPrefab, _buttonPrefab, _cratePrefab;

        protected override void OnServerAndClientsCreated()
        {
            _targetPrefab = CreateNetworkObjectPrefab("Target");
            _targetPrefab.AddComponent<Target>();
            _boardPrefab = CreateNetworkObjectPrefab("Scoreboard");
            _boardPrefab.AddComponent<Scoreboard>();
            _buttonPrefab = CreateNetworkObjectPrefab("ResetButton");
            _buttonPrefab.AddComponent<ResetButton>();
            _cratePrefab = CreateNetworkObjectPrefab("AmmoCrate");
            _cratePrefab.AddComponent<AmmoCrate>();
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        /// <summary>Le joueur d'essai est à l'origine : la ligne du milieu.</summary>
        const int Mine = 2;
        Scoreboard Board() => SpawnObject(_boardPrefab, m_ServerNetworkManager).GetComponent<Scoreboard>();

        Target SpawnTarget(float distance)
        {
            var t = SpawnObject(_targetPrefab, m_ServerNetworkManager).GetComponent<Target>();
            t.Distance = distance;
            return t;
        }

        [UnityTest]
        public IEnumerator Hit_AddsDistancePoints()
        {
            var board = Board();
            var t = SpawnTarget(100f);
            yield return null;
            t.ApplyHit(30f, Vector3.zero, 0);
            Assert.AreEqual(5, board[Mine].Points);
            Assert.AreEqual(1, board[Mine].Hits);
            Assert.IsTrue(t.Down.Value);
        }

        [UnityTest]
        public IEnumerator Points_GoToTheLaneShotFrom()
        {
            var board = Board();
            var t = SpawnTarget(25f);
            t.transform.position = new Vector3(-3f, 0f, 25f); // cible de la ligne 2
            var avatar = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>();
            avatar.Head.position = new Vector3(6.4f, 1.6f, -1f); // ligne 5
            yield return null;
            board.AddShot(0);
            board.AddShot(0);
            t.ApplyHit(30f, Vector3.zero, 0);
            yield return null;
            Assert.AreEqual(2, board[4].Points);
            Assert.AreEqual(50, board[4].Accuracy);
            Assert.AreEqual(0, board[1].Points);
            board.ResetLane(1);
            Assert.AreEqual(2, board[4].Points, "chaque ligne sa remise à zéro");
            board.ResetLane(4);
            Assert.AreEqual(0, board[4].Points);
            Assert.AreEqual(2, board[4].Best, "le meilleur score reste");
            Assert.IsNull(board[4].Accuracy);
        }

        [UnityTest]
        public IEnumerator DownTarget_IgnoresHits()
        {
            var board = Board();
            var t = SpawnTarget(25f);
            yield return null;
            t.ApplyHit(30f, Vector3.zero, 0);
            t.ApplyHit(30f, Vector3.zero, 0);
            Assert.AreEqual(2, board[Mine].Points);
            Assert.AreEqual(1, board[Mine].Hits);
        }

        [UnityTest]
        public IEnumerator Target_RaisesAfter3s()
        {
            Board();
            var t = SpawnTarget(10f);
            yield return null;
            t.ApplyHit(30f, Vector3.zero, 0);
            yield return new WaitForSeconds(2.5f);
            Assert.IsTrue(t.Down.Value);
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(t.Down.Value);
        }

        [UnityTest]
        public IEnumerator Reset_ByHandPush_ClearsScoreAndRaises()
        {
            var board = Board();
            var t = SpawnTarget(50f);
            var button = SpawnObject(_buttonPrefab, m_ServerNetworkManager).GetComponent<ResetButton>();
            button.transform.position = new Vector3(5f, 1f, 5f);
            button.Lane = Mine;
            yield return null;
            t.ApplyHit(30f, Vector3.zero, 0);
            Assert.AreEqual(3, board[Mine].Points);

            var avatar = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>();
            avatar.RightHand.position = button.transform.position;
            yield return null; yield return null;
            Assert.AreEqual(0, board[Mine].Points);
            Assert.AreEqual(0, board[Mine].Hits);
            Assert.IsFalse(t.Down.Value);
        }

        [UnityTest]
        public IEnumerator Reset_FiresOncePerPush()
        {
            var board = Board();
            var button = SpawnObject(_buttonPrefab, m_ServerNetworkManager).GetComponent<ResetButton>();
            button.transform.position = new Vector3(5f, 1f, 5f);
            button.Lane = Mine;
            var avatar = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>();
            avatar.RightHand.position = button.transform.position;
            yield return null; yield return null;
            var t = SpawnTarget(10f);
            yield return null;
            t.ApplyHit(30f, Vector3.zero, 0); // main toujours sur le bouton : pas de nouvelle remise à zéro
            yield return null; yield return null;
            Assert.AreEqual(1, board[Mine].Points);
        }

        [UnityTest]
        public IEnumerator AmmoCrate_HandInside_RefillsEveryWeapon()
        {
            var crate = SpawnObject(_cratePrefab, m_ServerNetworkManager).GetComponent<AmmoCrate>();
            crate.transform.position = new Vector3(5f, 0.9f, 5f);
            var player = m_ServerNetworkManager.LocalClient.PlayerObject;
            var mags = player.GetComponent<PlayerMagazines>();
            var rifle = WeaponInventory.StarterItem(player.OwnerClientId, WeaponId.Rifle);
            var pistol = WeaponInventory.StarterItem(player.OwnerClientId, WeaponId.Pistol);
            mags.ServerForceState(rifle, 0, false);
            mags.ServerForceState(pistol, 2, true);
            var emptyRifle = new AmmoState(0, false, 90); // le miroir se reconstruit à l'image suivante
            yield return null; yield return null;
            Assert.AreEqual(emptyRifle, mags.View(rifle), "main loin du bac : rien");

            var avatarFar = player.GetComponent<PlayerAvatar>();
            avatarFar.LeftHand.position = crate.transform.position + new Vector3(0.3f, 0.05f, 0f);
            yield return null; yield return null;
            Assert.AreEqual(emptyRifle, mags.View(rifle), "main sur l'établi à côté du bac : rien");
            avatarFar.LeftHand.position = crate.transform.position + new Vector3(0f, -0.05f, 0f);
            yield return null; yield return null;
            Assert.AreEqual(emptyRifle, mags.View(rifle), "main sous l'établi : rien");

            var avatar = player.GetComponent<PlayerAvatar>();
            avatar.LeftHand.position = crate.transform.position + new Vector3(0.1f, 0.05f, 0f);
            yield return null; yield return null;
            Assert.AreEqual(new AmmoState(29, true, 90), mags.View(rifle));
            Assert.AreEqual(new AmmoState(14, true, 30), mags.View(pistol));
            Assert.AreEqual(1, crate.Refills);

            yield return null; yield return null;
            Assert.AreEqual(1, crate.Refills, "une fois par geste, pas à chaque image");
        }
    }
}
