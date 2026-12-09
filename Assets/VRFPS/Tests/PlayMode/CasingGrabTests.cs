using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Douilles attrapées à la gâchette latérale : vues par tous tant qu'on les tient, puis lâchées avec élan.</summary>
    public class CasingGrabTests : NetcodeIntegrationTest
    {
        public CasingGrabTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _templates;
        readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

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
            if (FxManager.Instance) FxManager.Instance.ClearAll();
            Object.Destroy(_templates);
            foreach (var go in _spawned) if (go) Object.Destroy(go);
            _spawned.Clear();
            yield return null;
        }

        ulong HostId => m_ServerNetworkManager.LocalClientId;
        ulong ClientId => m_ClientNetworkManagers[0].LocalClientId;
        GameObject HostPlayer => m_ServerNetworkManager.LocalClient.PlayerObject.gameObject;
        /// <summary>Le joueur de l'hôte, vu par le client.</summary>
        GameObject HostPlayerOnClient => m_PlayerNetworkObjects[ClientId][HostId].gameObject;
        GameObject ClientPlayer => m_PlayerNetworkObjects[ClientId][ClientId].gameObject;
        GameObject ClientPlayerOnHost => m_PlayerNetworkObjects[HostId][ClientId].gameObject;

        static IEnumerator Frames(int n = 3)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator Until(System.Func<bool> ok, float timeout = 2f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!ok() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
        }

        /// <summary>Douille éjectée puis posée (immobile) à cet endroit.</summary>
        Casing CasingAt(WeaponId id, Vector3 where)
        {
            var go = new GameObject("TestWeapon");
            _spawned.Add(go);
            go.transform.position = new Vector3(5f, 1.3f, 5f);
            var view = go.AddComponent<WeaponView>();
            view.Id = id;
            var fx = FxManager.Ensure();
            fx.Shot(view, id, Vector3.zero, Vector3.forward);
            if (!FxRules.EjectsOnShot(id)) fx.EjectSpent(view, id); // fusil à pompe : douille éjectée au pompage (E8)
            var c = FxManager.Instance.LastCasing;
            c.Body.isKinematic = true;
            c.transform.position = c.Body.position = where;
            Physics.SyncTransforms();
            return c;
        }

        /// <summary>Main droite du joueur à cet endroit, douille du fusil juste à côté, gâchette latérale.</summary>
        IEnumerator GrabRight(GameObject player, Vector3 at, WeaponId id = WeaponId.Rifle)
        {
            var avatar = player.GetComponent<PlayerAvatar>();
            avatar.RightHand.SetPositionAndRotation(at, Quaternion.Euler(0f, 20f, 0f));
            CasingAt(id, at + new Vector3(0.02f, 0.01f, 0.03f));
            yield return Frames();
            player.GetComponent<HandInteraction>().GripPressed(HandSide.Right);
            yield return Frames();
        }

        static Vector3 HeldSpot(GameObject player, HandSide side) =>
            player.GetComponent<PlayerAvatar>().GripFrame(side).TransformPoint(FxRules.HeldCasingPose.position);

        [UnityTest]
        public IEnumerator HostGrabs_ClientSeesTheCasingInTheHostsHand()
        {
            yield return GrabRight(HostPlayer, new Vector3(0.3f, 1.2f, 0.4f), WeaponId.Shotgun);
            var mine = HostPlayer.GetComponent<CasingHands>().Shown(HandSide.Right);
            Assert.IsNotNull(mine, "l'hôte tient la douille");
            Assert.IsTrue(mine.Held);
            Assert.Less(Vector3.Distance(mine.transform.position, HeldSpot(HostPlayer, HandSide.Right)), 0.001f, "dans la main");

            var remote = HostPlayerOnClient.GetComponent<CasingHands>();
            yield return Until(() => remote.Shown(HandSide.Right));
            var shown = remote.Shown(HandSide.Right);
            Assert.IsNotNull(shown, "le client voit une douille dans la main de l'hôte");
            Assert.AreNotSame(mine, shown, "c'est sa propre douille d'affichage");
            Assert.AreEqual(FxManager.Instance.Library.CasingMeshes[(int)CasingKind.Shell], shown.Filter.sharedMesh, "cartouche de fusil à pompe");
            yield return new WaitForSeconds(1f); // la main de l'hôte a fini de s'interpoler chez le client
            Assert.Less(Vector3.Distance(shown.transform.position, HeldSpot(HostPlayerOnClient, HandSide.Right)), 0.001f,
                "elle suit la main de l'hôte chez le client");
            Assert.IsNull(remote.Shown(HandSide.Left));
        }

        [UnityTest]
        public IEnumerator HostThrows_ClientSeesItLeaveWithTheSameMotion()
        {
            var start = new Vector3(0.3f, 1.2f, 0.4f);
            yield return GrabRight(HostPlayer, start);
            var remote = HostPlayerOnClient.GetComponent<CasingHands>();
            yield return Until(() => remote.Shown(HandSide.Right));
            var shown = remote.Shown(HandSide.Right);
            Assert.IsNotNull(shown);

            // La main part vers l'avant (+Z) à 2 m/s, puis on lâche.
            var hand = HostPlayer.GetComponent<PlayerAvatar>().RightHand;
            float t0 = Time.time;
            while (Time.time - t0 < 0.3f)
            {
                hand.position += Vector3.forward * (2f * Time.deltaTime);
                yield return null;
            }
            var mine = HostPlayer.GetComponent<CasingHands>().Shown(HandSide.Right);
            HostPlayer.GetComponent<HandInteraction>().GripReleased(HandSide.Right);
            Assert.IsNull(HostPlayer.GetComponent<CasingHands>().Shown(HandSide.Right));
            Assert.IsFalse(mine.Held);
            Assert.Greater(mine.Body.linearVelocity.z, 1f, "chez l'hôte : part avec la main");

            yield return Until(() => !remote.Shown(HandSide.Right));
            Assert.IsNull(remote.Shown(HandSide.Right), "le client ne la voit plus dans la main");
            Assert.IsFalse(shown.Held, "chez le client : redevenue une douille libre");
            Assert.IsFalse(shown.Body.isKinematic);
            Assert.Greater(shown.Body.linearVelocity.z, 1f, "chez le client : même élan");
        }

        [UnityTest]
        public IEnumerator ClientLeavesHoldingACasing_HostKeepsNothingFrozen()
        {
            yield return GrabRight(ClientPlayer, new Vector3(-0.3f, 1.2f, 0.4f));
            Assert.IsNotNull(ClientPlayer.GetComponent<CasingHands>().Shown(HandSide.Right), "le client tient la douille");
            var onHost = ClientPlayerOnHost.GetComponent<CasingHands>();
            yield return Until(() => onHost.Shown(HandSide.Right));
            var shown = onHost.Shown(HandSide.Right);
            Assert.IsNotNull(shown, "l'hôte la voit");

            NetcodeIntegrationTestHelpers.StopOneClient(m_ClientNetworkManagers[0]);
            yield return Until(() => !shown.Held);
            Assert.IsFalse(shown.Held, "plus tenue par personne");
            Assert.IsFalse(shown.Body.isKinematic, "elle tombe au lieu de flotter");
        }

        [UnityTest]
        public IEnumerator WeaponInHand_StaysFirst_OverACasingAtTheSameSpot()
        {
            var avatar = HostPlayer.GetComponent<PlayerAvatar>();
            var loadout = HostPlayer.GetComponent<PlayerLoadout>();
            var casings = HostPlayer.GetComponent<CasingHands>();
            avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.3f, 0.2f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.4f, 1.0f, 0.1f), Quaternion.Euler(10f, 30f, 80f));
            Assert.IsTrue(loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return Frames();

            // Main gauche sur le canon, une douille juste là : c'est l'arme qu'elle prend.
            var view = HostPlayer.GetComponent<WeaponRig>().Current;
            var palm = view.transform.TransformPoint(new Vector3(0f, 0.07f, 0.65f));
            avatar.LeftHand.SetPositionAndRotation(palm, Quaternion.Euler(-20f, 15f, 70f));
            CasingAt(WeaponId.Pistol, palm + new Vector3(0.01f, 0f, 0f));
            yield return Frames();
            HostPlayer.GetComponent<HandInteraction>().GripPressed(HandSide.Left);
            yield return Frames();
            Assert.IsNull(casings.Shown(HandSide.Left), "l'arme passe avant la douille");
            Assert.IsTrue(loadout.Hands.Value.Holds(HandSide.Left), "la main gauche tient l'arme");
        }
    }
}
