using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Un hôte, un invité : l'invité voit le même bot, la même arme, la même chute, sans rien décider.</summary>
    public class BotNetworkTests : NetcodeIntegrationTest
    {
        public BotNetworkTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 1;

        GameObject _prefab;

        protected override void OnServerAndClientsCreated()
        {
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Bot.prefab");
            foreach (var m in m_NetworkManagers) m.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = _prefab });
            TestNetwork.UseFreePort(m_NetworkManagers);
            base.OnServerAndClientsCreated();
        }

        Bot OnClient() => Object.FindObjectsByType<Bot>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.IsSpawned && b.NetworkManager == m_ClientNetworkManagers[0]);

        [UnityTest]
        public IEnumerator Guest_SeesTheSameBot()
        {
            var go = Object.Instantiate(_prefab);
            var host = go.GetComponent<Bot>();
            host.Blind = true;
            m_ServerNetworkManager.SetSingleton(); // celui qui fait apparaître le bot
            host.ServerSetup(3);
            host.NetworkObject.Spawn();
            yield return WaitForConditionOrTimeOut(() => OnClient());
            AssertOnTimeout("le bot n'arrive pas chez l'invité");
            var guest = OnClient();
            yield return null;
            Assert.AreEqual(WeaponId.Shotgun, host.Weapon);
            Assert.AreEqual(host.Weapon, guest.Weapon);
            Assert.IsTrue(guest.Gun);
            Assert.IsFalse(Ballistics.Combatants.Contains(guest), "seul l'hôte compte les coups");
            host.ServerHit(500f, Vector3.zero);
            yield return WaitForConditionOrTimeOut(() => guest.Down);
            AssertOnTimeout("l'invité ne le voit pas tomber");
            Assert.IsFalse(guest.Visual.gameObject.activeSelf, "le bot debout a disparu");
            Assert.IsTrue(guest.Fallen, "son corps tombe chez l'invité aussi");
            host.NetworkObject.Despawn();
        }
    }
}
