using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    public class SessionTests : NetcodeIntegrationTest
    {
        public SessionTests() : base(HostOrServer.Host) { }

        protected override int NumberOfClients => 0;

        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnNewClientCreated(NetworkManager networkManager)
        {
            TestNetwork.Follow(m_ServerNetworkManager, networkManager);
            base.OnNewClientCreated(networkManager);
        }
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        [UnityTest]
        public IEnumerator Host_SpawnsOnePlayer()
        {
            yield return null;
            var avatar = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>();
            Assert.IsNotNull(avatar);
            Assert.IsTrue(avatar.IsOwner);
            Assert.AreEqual(1, Object.FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None).Count(a => a.IsSpawned));
            Assert.IsNotNull(avatar.Hand(HandSide.Left));
            Assert.IsNotNull(avatar.Head);
        }

        [UnityTest]
        public IEnumerator LateJoiner_SeesLoadoutAndGrip()
        {
            var hostLoadout = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerLoadout>();
            var loadout = LoadoutNet.Default.WithInHand(WeaponId.Rifle)
                .With(WeaponId.Rifle, new WeaponSlotNet(Optic.Scope4x, 0.12f, FireMode.Auto));
            hostLoadout.Loadout.Value = loadout;
            hostLoadout.Grip.Value = new GripNet(HandSide.Right, HandSide.Left);
            yield return null;

            yield return CreateAndStartNewClient();
            var client = m_ClientNetworkManagers.Last();

            PlayerLoadout remote = null;
            yield return WaitForConditionOrTimeOut(() =>
            {
                var obj = client.SpawnManager.SpawnedObjectsList.FirstOrDefault(o =>
                    o.IsPlayerObject && o.OwnerClientId == NetworkManager.ServerClientId);
                remote = obj ? obj.GetComponent<PlayerLoadout>() : null;
                return remote != null && remote.Loadout.Value.Equals(loadout);
            });
            AssertOnTimeout("Le joueur arrivé en cours de partie n'a pas reçu l'état de l'hôte");

            Assert.AreEqual(WeaponId.Rifle, remote.Loadout.Value.InHandWeapon);
            var slot = remote.Loadout.Value.Get(WeaponId.Rifle);
            Assert.AreEqual(Optic.Scope4x, slot.Optic);
            Assert.AreEqual(0.12f, slot.RailPos, 1e-4f);
            Assert.AreEqual(HandSide.Right, remote.Grip.Value.GripHand);
            Assert.AreEqual(HandSide.Left, remote.Grip.Value.BarrelHand);
        }
    }
}
