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
        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        static readonly Vector3 Origin = new Vector3(0f, 1.5f, 0f);

        PlayerLoadout Loadout => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerLoadout>();
        PlayerMagazines Mags => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerMagazines>();
        ItemId Item(WeaponId model) => Loadout.Inventory.FindModel(model).Value;
        WeaponFiring Firing => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<WeaponFiring>();

        readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        protected override IEnumerator OnTearDown()
        {
            foreach (var go in _spawned) if (go) Object.Destroy(go);
            _spawned.Clear();
            yield return null;
        }

        FakeShootable Target(Vector3 size)
        {
            var go = new GameObject("FakeTarget");
            _spawned.Add(go);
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
            Assert.AreEqual(new AmmoState(28, true, 90), Mags.View(Item(WeaponId.Rifle)));
        }

        /// <summary>Les effets reçoivent le tir et l'impact (point, normale, surface acier pour une cible).</summary>
        [UnityTest]
        public IEnumerator Shot_RaisesShotAndImpactEvents()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Rifle);
            int shots = 0; ImpactInfo? impact = null;
            System.Action<WeaponFiring, WeaponId, Vector3, Vector3> onShot = (f, id, p, d) => shots++;
            System.Action<WeaponFiring, ImpactInfo> onImpact = (f, i) => impact = i;
            WeaponFiring.AnyImpact += onImpact;
            try
            {
                Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
                yield return null; yield return null;
            }
            finally { WeaponFiring.AnyImpact -= onImpact; }
            Assert.IsTrue(impact.HasValue);
            Assert.AreEqual(ImpactSurface.Steel, impact.Value.Surface);
            Assert.Less(Vector3.Angle(impact.Value.Normal, Vector3.back), 1f);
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
        }

        /// <summary>Gigue réseau : un tir légitime arrive à 0,6 × l'intervalle du précédent.</summary>
        [UnityTest]
        public IEnumerator Server_AcceptsJitteredShot()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Sniper); // intervalle 1,5 s
            Firing.RequestFire(WeaponId.Sniper, Origin, Vector3.forward);
            yield return new WaitForSeconds(0.9f);
            Firing.RequestFire(WeaponId.Sniper, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(2, t.Hits);
        }

        /// <summary>Tirer durablement trop vite reste plafonné (moyenne sur deux intervalles).</summary>
        [UnityTest]
        public IEnumerator Server_CapsSustainedOverRate()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Sniper);
            for (int i = 0; i < 3; i++)
            {
                Firing.RequestFire(WeaponId.Sniper, Origin, Vector3.forward);
                yield return new WaitForSeconds(0.9f);
            }
            Assert.AreEqual(2, t.Hits, "le 3e tir, 1,8 s après le 1er, dépasse la cadence moyenne");
        }

        /// <summary>Tir refusé par l'hôte : le compteur prédit du tireur se recale sur la valeur de l'hôte.</summary>
        [UnityTest]
        public IEnumerator RejectedShot_ResyncsOwnerMirror()
        {
            yield return Equip(WeaponId.Pistol);
            Mags.Mirror.ForceState(Item(WeaponId.Rifle), 10, true);       // prédiction locale décalée
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);  // refusé : pas en main
            yield return null; yield return null;
            Assert.AreEqual(29, Mags.View(Item(WeaponId.Rifle)).Magazine);
            Assert.AreEqual(29, Loadout.Inventory.Get(WeaponId.Rifle).Ammo.Magazine, "inventaire recopié du miroir");
        }

        [UnityTest]
        public IEnumerator Server_RejectsFireWithoutAmmo()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Rifle);
            Mags.ServerForceState(Item(WeaponId.Rifle), 0, false);
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(0, t.Hits);
        }

        /// <summary>Arme en SÉCU (mode publié par le propriétaire) : l'hôte refuse le tir, sans décompter de balle.</summary>
        [UnityTest]
        public IEnumerator Server_RejectsFireInSafe()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            var l = LoadoutNet.Default.WithInHand(WeaponId.Rifle);
            var slot = l.Get(WeaponId.Rifle);
            Loadout.Loadout.Value = l.With(WeaponId.Rifle, new WeaponSlotNet(slot.Optic, slot.RailPos, FireMode.Safe));
            yield return null;
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(0, t.Hits);
            Assert.AreEqual(29, Mags.View(Item(WeaponId.Rifle)).Magazine);
        }

        [UnityTest]
        public IEnumerator Server_RejectsWeaponNotInHand()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Pistol);
            Firing.RequestFire(WeaponId.Rifle, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(0, t.Hits);
        }

        [UnityTest]
        public IEnumerator Fire_UnknownItem_Refused()
        {
            yield return Equip(WeaponId.Rifle);
            Firing.RequestFire(ItemId.Make(0, ItemCreator.Owner, 99), Origin, Vector3.forward);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(29, Mags.View(Item(WeaponId.Rifle)).Magazine);
        }

        [UnityTest]
        public IEnumerator Fire_ByItem_ConsumesModelAmmo()
        {
            yield return Equip(WeaponId.Rifle);
            Firing.RequestFire(Loadout.Loadout.Value.InHandItem.Value, Origin, Vector3.forward);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(28, Mags.View(Item(WeaponId.Rifle)).Magazine);
        }

        [UnityTest]
        public IEnumerator Control_IsPerItem()
        {
            yield return Equip(WeaponId.Rifle);
            var r = Loadout.Item(WeaponId.Rifle);
            var p = Loadout.Item(WeaponId.Pistol);
            Assert.AreSame(Firing.Control(r), Firing.Control(r));
            Assert.AreNotSame(Firing.Control(r), Firing.Control(p));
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
        }

        // B ne recharge plus que le fusil à pompe (E4 : les chargeurs se changent à la main).

        [UnityTest]
        public IEnumerator Server_ShotgunReload_LoadsShellsAfterDelay()
        {
            yield return Equip(WeaponId.Shotgun);
            var s = Item(WeaponId.Shotgun);
            Mags.ServerForceState(s, 2, true);
            Firing.RequestReload(WeaponId.Shotgun);
            yield return null;
            Assert.AreEqual(2, Mags.Mirror.Chamber(s).TubeRounds);
            yield return new WaitForSeconds(3.2f);
            Assert.AreEqual(7, Mags.Mirror.Chamber(s).TubeRounds);
            Assert.AreEqual(8 - 5, Mags.Mirror.ChestShells);
        }

        [UnityTest]
        public IEnumerator Server_EmptyShotgunReload_Rechambers()
        {
            yield return Equip(WeaponId.Shotgun);
            var s = Item(WeaponId.Shotgun);
            Mags.ServerForceState(s, 0, false);
            Firing.RequestReload(WeaponId.Shotgun);
            yield return new WaitForSeconds(3.2f);
            Assert.IsTrue(Mags.Mirror.Chamber(s).Chambered);
            Assert.AreEqual(6, Mags.Mirror.Chamber(s).TubeRounds);
        }

        [UnityTest]
        public IEnumerator Server_PistolReload_DoesNothing_MagsByHand()
        {
            yield return Equip(WeaponId.Pistol);
            Mags.ServerForceState(Item(WeaponId.Pistol), 2, true);
            Firing.RequestReload(WeaponId.Pistol);
            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(new AmmoState(2, true, 30), Mags.View(Item(WeaponId.Pistol)));
        }

        [UnityTest]
        public IEnumerator Server_SwitchWeapon_CancelsReload_KeepsAmmo()
        {
            yield return Equip(WeaponId.Shotgun);
            var s = Item(WeaponId.Shotgun);
            Mags.ServerForceState(s, 2, true);
            Firing.RequestReload(WeaponId.Shotgun);
            yield return null;
            yield return Equip(WeaponId.Rifle);
            yield return new WaitForSeconds(3.2f);
            Assert.AreEqual(2, Mags.Mirror.Chamber(s).TubeRounds);
        }
    }
}
