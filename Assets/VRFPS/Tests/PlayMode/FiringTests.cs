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
    public class FakeShootable : MonoBehaviour, IShootable
    {
        public int Hits;
        public float LastDamage;
        public void ApplyHit(float damage, Vector3 point, ulong shooter) { Hits++; LastDamage = damage; }
    }

    public class FiringTests : NetcodeIntegrationTest
    {
        public FiringTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        static readonly Vector3 Origin = new Vector3(0f, 1.5f, 0f);

        PlayerLoadout Loadout => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerLoadout>();
        WeaponFiring Firing => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<WeaponFiring>();

        static FakeShootable Target(Vector3 size)
        {
            var go = new GameObject("FakeTarget");
            go.transform.position = Origin + Vector3.forward * 10f;
            go.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
            return go.AddComponent<FakeShootable>();
        }

        IEnumerator Equip(WeaponId id)
        {
            Loadout.Loadout.Value = LoadoutNet.Default.WithInHand(id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Fire_HitsShootable()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Rifle);
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(1, t.Hits);
            Assert.AreEqual(30f, t.LastDamage);
            Assert.AreEqual(29, Loadout.Ammo.Value.Get(WeaponId.Rifle).Magazine);
            Object.Destroy(t.gameObject);
        }

        [UnityTest]
        public IEnumerator Server_RejectsTooFastFire()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Sniper);
            Firing.RequestFire(WeaponId.Sniper, Origin, Vector3.forward);
            Firing.RequestFire(WeaponId.Sniper, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(1, t.Hits);
            Object.Destroy(t.gameObject);
        }

        [UnityTest]
        public IEnumerator Server_RejectsFireWithoutAmmo()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Rifle);
            Loadout.Ammo.Value = Loadout.Ammo.Value.With(WeaponId.Rifle, new AmmoState(0, 90));
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(0, t.Hits);
            Object.Destroy(t.gameObject);
        }

        [UnityTest]
        public IEnumerator Server_RejectsWeaponNotInHand()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Pistol);
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(0, t.Hits);
            Object.Destroy(t.gameObject);
        }

        [UnityTest]
        public IEnumerator Shotgun_Fires8Pellets()
        {
            var t = Target(new Vector3(4f, 4f, 0.2f));
            yield return Equip(WeaponId.Shotgun);
            Firing.RequestFire(WeaponId.Shotgun, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(8, t.Hits);
            Assert.AreEqual(12f, t.LastDamage);
            Object.Destroy(t.gameObject);
        }

        [UnityTest]
        public IEnumerator Server_Reload_RefillsAfterDelay()
        {
            yield return Equip(WeaponId.Pistol);
            Loadout.Ammo.Value = Loadout.Ammo.Value.With(WeaponId.Pistol, new AmmoState(2, 45));
            Firing.RequestReload(WeaponId.Pistol);
            yield return null;
            Assert.AreEqual(2, Loadout.Ammo.Value.Get(WeaponId.Pistol).Magazine);
            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(15, Loadout.Ammo.Value.Get(WeaponId.Pistol).Magazine);
            Assert.AreEqual(32, Loadout.Ammo.Value.Get(WeaponId.Pistol).Reserve);
        }

        [UnityTest]
        public IEnumerator Server_SwitchWeapon_CancelsReload_KeepsAmmo()
        {
            yield return Equip(WeaponId.Pistol);
            Loadout.Ammo.Value = Loadout.Ammo.Value.With(WeaponId.Pistol, new AmmoState(2, 45));
            Firing.RequestReload(WeaponId.Pistol);
            yield return null;
            yield return Equip(WeaponId.Rifle);
            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(2, Loadout.Ammo.Value.Get(WeaponId.Pistol).Magazine);
            Assert.AreEqual(45, Loadout.Ammo.Value.Get(WeaponId.Pistol).Reserve);
        }
    }
}
