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
        GameObject _templates;

        protected override void OnCreatePlayerPrefab()
        {
            PlayerPrefabFactory.Populate(m_PlayerPrefab);
            _templates = TestTemplates.Create(m_PlayerPrefab);
        }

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
            if (_templates) Object.Destroy(_templates);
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
            Assert.IsTrue(Loadout.Equip(id, HandSide.Right));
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

        // Cadence contrôlée par l'hôte : armes à réarmement automatique (pistolet, 0,15 s). Les armes manœuvrées à la
        // main n'ont plus de cadence imposée (la manœuvre la fait) : voir FireControlTests.ManualAction_NoDelayOnceRechambered.
        [UnityTest]
        public IEnumerator Server_RejectsTooFastFire()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Pistol);
            Firing.RequestFire(WeaponId.Pistol, Origin, Vector3.forward);
            Firing.RequestFire(WeaponId.Pistol, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(1, t.Hits);
        }

        /// <summary>Gigue réseau : un tir légitime arrive à 0,6 × l'intervalle du précédent.</summary>
        [UnityTest]
        public IEnumerator Server_AcceptsJitteredShot()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Pistol); // intervalle 0,15 s
            Firing.RequestFire(WeaponId.Pistol, Origin, Vector3.forward);
            yield return new WaitForSeconds(0.09f);
            Firing.RequestFire(WeaponId.Pistol, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(2, t.Hits);
        }

        /// <summary>Tirer durablement trop vite reste plafonné (moyenne sur deux intervalles).</summary>
        [UnityTest]
        public IEnumerator Server_CapsSustainedOverRate()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return Equip(WeaponId.Pistol);
            for (int i = 0; i < 3; i++)
            {
                Firing.RequestFire(WeaponId.Pistol, Origin, Vector3.forward);
                yield return new WaitForSeconds(0.08f);
            }
            yield return null;
            Assert.AreEqual(2, t.Hits, "le 3e tir, ~0,16 s après le 1er, dépasse la cadence moyenne (0,24 s pour deux)");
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
            Firing.RequestFire(Loadout.Loadout.Value.Sole.Value, Origin, Vector3.forward);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(28, Mags.View(Item(WeaponId.Rifle)).Magazine);
        }

        // --- Une arme dans chaque main ---

        IEnumerator EquipBoth()
        {
            Assert.IsTrue(Loadout.Equip(WeaponId.Pistol, HandSide.Left));
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            yield return null; yield return null;
        }

        int Rounds(WeaponId model) => Mags.View(Item(model)).Magazine;

        [UnityTest]
        public IEnumerator TwoWeapons_EachTriggerFiresItsWeapon()
        {
            yield return EquipBoth();
            int pistol = Rounds(WeaponId.Pistol), rifle = Rounds(WeaponId.Rifle);
            Firing.OwnerTick(h => h == HandSide.Left, Time.time);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(pistol - 1, Rounds(WeaponId.Pistol), "gâchette gauche : le pistolet tire");
            Assert.AreEqual(rifle, Rounds(WeaponId.Rifle), "le fusil ne bouge pas");
            Firing.OwnerTick(_ => false, Time.time);
            Firing.OwnerTick(h => h == HandSide.Right, Time.time + 1f);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(rifle - 1, Rounds(WeaponId.Rifle), "gâchette droite : le fusil tire");
            Assert.AreEqual(pistol - 1, Rounds(WeaponId.Pistol));
        }

        WeaponRig Rig => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<WeaponRig>();

        [UnityTest]
        public IEnumerator TwoWeapons_LeftShot_SlideRecoils_EffectsOnPistol()
        {
            yield return EquipBoth();
            var pistol = Rig.ViewOf(Item(WeaponId.Pistol));
            var rifle = Rig.ViewOf(Item(WeaponId.Rifle));
            Assert.AreSame(pistol, Firing.ViewFor(WeaponId.Pistol, pistol.Muzzle.position), "effets : vue du pistolet");
            Assert.AreSame(rifle, Firing.ViewFor(WeaponId.Rifle, rifle.Muzzle.position), "effets : vue du fusil");
            Assert.IsNull(Firing.ViewFor(WeaponId.Sniper, rifle.Muzzle.position), "non tenue");
            Firing.OwnerTick(h => h == HandSide.Left, Time.time);
            yield return null;
            Assert.Greater(pistol.ActionMoving.localPosition.magnitude, 0.005f, "glissière du pistolet en recul");
        }

        [UnityTest]
        public IEnumerator TwoCopiesSameModel_ShotRecoilsOnlyTheFiringCopy()
        {
            Assert.IsTrue(Loadout.Equip(WeaponId.Rifle, HandSide.Right));
            Assert.IsTrue(Loadout.TakeFromRack(WeaponId.Rifle, HandSide.Left), "second fusil au râtelier");
            yield return null; yield return null;
            var right = Rig.ViewOf(Loadout.Loadout.Value.InHand(HandSide.Right).Value);
            var left = Rig.ViewOf(Loadout.Loadout.Value.InHand(HandSide.Left).Value);
            Assert.AreNotSame(right, left);
            var anim = m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<ActionAnimator>();
            Firing.OwnerTick(h => h == HandSide.Right, Time.time);
            Assert.Greater(anim.TravelOf(right), 0.005f, "le fusil qui tire recule");
            Assert.AreEqual(0f, anim.TravelOf(left), 1e-5f, "l'autre fusil du même modèle ne bouge pas");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Server_AcceptsBothHeldItems()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return EquipBoth();
            int pistol = Rounds(WeaponId.Pistol), rifle = Rounds(WeaponId.Rifle);
            Firing.RequestFire(Item(WeaponId.Pistol), Origin, Vector3.forward);
            Firing.RequestFire(Item(WeaponId.Rifle), Origin, Vector3.forward);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(2, t.Hits);
            Assert.AreEqual(pistol - 1, Rounds(WeaponId.Pistol));
            Assert.AreEqual(rifle - 1, Rounds(WeaponId.Rifle));
        }

        [UnityTest]
        public IEnumerator Server_RefusesHolsteredItem_WithTwoHands()
        {
            var t = Target(new Vector3(1f, 1f, 0.2f));
            yield return EquipBoth();
            int sniper = Rounds(WeaponId.Sniper);
            Firing.RequestFire(Item(WeaponId.Sniper), Origin, Vector3.forward);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(0, t.Hits);
            Assert.AreEqual(sniper, Rounds(WeaponId.Sniper), "dans le dos : refusé");
        }

        [UnityTest]
        public IEnumerator Mode_TwoWeapons_AForRight_XForLeft()
        {
            yield return EquipBoth();
            var pistol = Loadout.Inventory.Get(Item(WeaponId.Pistol));
            var rifle = Loadout.Inventory.Get(Item(WeaponId.Rifle));
            var p0 = pistol.Mode;
            var r0 = rifle.Mode;
            Assert.IsNotNull(Firing.OwnerCycleMode(HandSide.Right), "A : arme de droite");
            Assert.AreNotEqual(r0, rifle.Mode);
            Assert.AreEqual(p0, pistol.Mode, "le pistolet ne change pas");
            Assert.IsNotNull(Firing.OwnerCycleMode(HandSide.Left), "X : arme de gauche");
            Assert.AreNotEqual(p0, pistol.Mode);
            Assert.AreEqual(rifle.Mode, Loadout.Loadout.Value.Get(rifle.Item).Mode, "publié");
        }

        [UnityTest]
        public IEnumerator Mode_OneWeapon_OnlyGripHandButton()
        {
            yield return Equip(WeaponId.Rifle);
            var rifle = Loadout.Inventory.Get(Item(WeaponId.Rifle));
            var m = rifle.Mode;
            Assert.IsNull(Firing.OwnerCycleMode(HandSide.Left), "poignée droite : X ne fait rien");
            Assert.AreEqual(m, rifle.Mode);
            Assert.IsNotNull(Firing.OwnerCycleMode(HandSide.Right));
            Loadout.Stow(rifle.Item);
            Assert.IsTrue(Loadout.Equip(rifle.Item, HandSide.Left));
            yield return null;
            m = rifle.Mode;
            Assert.IsNull(Firing.OwnerCycleMode(HandSide.Right), "poignée gauche : A ne fait rien");
            Assert.AreEqual(m, rifle.Mode);
            Assert.IsNotNull(Firing.OwnerCycleMode(HandSide.Left));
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

        // E8 : B ne recharge plus rien ; le fusil à pompe se pompe après chaque tir.

        [UnityTest]
        public IEnumerator Server_Shotgun_SecondShotRefusedUntilPumped()
        {
            var t = Target(new Vector3(4f, 4f, 0.2f));
            yield return Equip(WeaponId.Shotgun);
            var s = Item(WeaponId.Shotgun);
            Firing.RequestFire(WeaponId.Shotgun, Origin, Vector3.forward);
            yield return new WaitForSeconds(1.2f); // au-delà de l'intervalle de tir
            Assert.IsTrue(Mags.Mirror.Chamber(s).Spent, "douille gardée en chambre");
            Firing.RequestFire(WeaponId.Shotgun, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(8, t.Hits, "second tir sans pomper refusé");
            Assert.IsTrue(Mags.ServerRack(s));
            yield return null;
            Assert.IsTrue(Mags.Mirror.Chamber(s).Chambered);
            Assert.AreEqual(6, Mags.Mirror.Chamber(s).TubeRounds);
            Firing.RequestFire(WeaponId.Shotgun, Origin, Vector3.forward);
            yield return null; yield return null;
            Assert.AreEqual(16, t.Hits, "tir après la pompe");
        }
    }
}
