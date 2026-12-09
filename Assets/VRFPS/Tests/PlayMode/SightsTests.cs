using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    public class SightsTests : NetcodeIntegrationTest
    {
        public SightsTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
        protected override void OnServerAndClientsCreated() => TestNetwork.UseFreePort(m_NetworkManagers);
        protected override void OnCreatePlayerPrefab() => PlayerPrefabFactory.Populate(m_PlayerPrefab);

        GameObject _templates;
        Camera _eye;

        PlayerLoadout Loadout => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerLoadout>();
        WeaponRig Rig => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<WeaponRig>();

        protected override IEnumerator OnSetup()
        {
            _templates = new GameObject("Templates");
            _templates.transform.position = new Vector3(0f, -100f, 0f);
            _eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
            yield return null;
        }

        protected override IEnumerator OnTearDown()
        {
            Object.Destroy(_templates);
            Object.Destroy(_eye.gameObject);
            yield return null;
        }

        static Transform Child(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        WeaponView WeaponTemplate(WeaponId id)
        {
            var go = new GameObject(id.ToString());
            go.transform.SetParent(_templates.transform, false);
            var v = go.AddComponent<WeaponView>();
            v.Id = id;
            v.GripPoint = Child(go.transform, "Grip", Vector3.zero);
            v.BarrelPoint = Child(go.transform, "Barrel", new Vector3(0f, 0.05f, 0.3f));
            v.Muzzle = Child(go.transform, "Muzzle", new Vector3(0f, 0.06f, 0.8f));
            v.RailStart = Child(go.transform, "RailStart", new Vector3(0f, 0.08f, -0.06f));
            v.RailEnd = Child(go.transform, "RailEnd", new Vector3(0f, 0.08f, 0.14f));
            v.IronSights = Child(go.transform, "Irons", Vector3.zero).gameObject;
            return v;
        }

        OpticView OpticTemplate(Optic type)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(_templates.transform, false);
            var o = go.AddComponent<OpticView>();
            o.Type = type;
            o.LensCenter = Child(go.transform, "Lens", new Vector3(0f, 0.04f, -0.1f));
            o.LensRadius = 0.018f;
            return o;
        }

        // --- Deux armes ---

        PlayerAvatar Avatar => m_ServerNetworkManager.LocalClient.PlayerObject.GetComponent<PlayerAvatar>();
        OpticMount Mount => Rig.GetComponent<OpticMount>();
        static ItemId Starter(WeaponId m) => WeaponInventory.StarterItem(0, m);

        static LoadoutNet WithOptic(LoadoutNet n, WeaponId m, Optic o) =>
            n.With(m, new WeaponSlotNet(o, WeaponCatalog.Get(m).RailDefault, FireMode.Semi));

        /// <summary>Précision (lunette ×8) en main gauche, fusil d'assaut (optique donnée) en main droite, mains écartées.</summary>
        IEnumerator HoldBoth(Optic rifleOptic)
        {
            yield return Equip(WeaponId.Rifle); // gabarits
            Avatar.LeftHand.SetPositionAndRotation(new Vector3(-0.2f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.RightHand.SetPositionAndRotation(new Vector3(0.2f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.Euler(-80f, 0f, 0f));
            var n = WithOptic(WithOptic(LoadoutNet.Default, WeaponId.Sniper, Optic.Scope8x), WeaponId.Rifle, rifleOptic);
            Loadout.Loadout.Value = n.WithHand(Starter(WeaponId.Sniper), HandSide.Left).WithHand(Starter(WeaponId.Rifle), HandSide.Right);
            Loadout.Hands.Value = HandsNet.None.With(HandSide.Left, new GripNet(HandSide.Left, null))
                .With(HandSide.Right, new GripNet(HandSide.Right, null));
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>Œil directeur à 0,2 m derrière le viseur de cette arme, dans son axe.</summary>
        IEnumerator Shoulder(ItemId item)
        {
            Assert.IsTrue(Rig.SightLine(Rig.ViewOf(item), out var p, out var f));
            var rot = Quaternion.LookRotation(f, Rig.ViewOf(item).transform.up);
            Avatar.Head.SetPositionAndRotation(p - f * 0.2f - rot * Vector3.right * HudEye.HalfIpd, rot);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator TwoWeapons_EachShowsItsOptic()
        {
            yield return HoldBoth(Optic.RedDot);
            Assert.AreEqual(2, Rig.Views.Count);
            Assert.AreEqual(2, Mount.Held.Count);
            var sniper = Mount.OpticOn(Starter(WeaponId.Sniper));
            var rifle = Mount.OpticOn(Starter(WeaponId.Rifle));
            Assert.AreEqual(Optic.Scope8x, sniper.Type);
            Assert.AreEqual(Optic.RedDot, rifle.Type);
            Assert.AreSame(Rig.ViewOf(Starter(WeaponId.Sniper)), sniper.GetComponentInParent<WeaponView>());
            Assert.AreSame(Rig.ViewOf(Starter(WeaponId.Rifle)), rifle.GetComponentInParent<WeaponView>());
            foreach (var v in Rig.Views) Assert.IsFalse(v.IronSights.activeSelf, $"{v.Id} : mire rabattue");
            Assert.IsNull(Mount.OpticOn(Starter(WeaponId.Pistol)), "non tenue");
        }

        [UnityTest]
        public IEnumerator Scope_FollowsAimedWeapon()
        {
            yield return HoldBoth(Optic.Scope4x);
            yield return Shoulder(Starter(WeaponId.Sniper));
            Assert.AreEqual(Starter(WeaponId.Sniper), Rig.Aimed);
            Assert.AreSame(Mount.OpticOn(Starter(WeaponId.Sniper)), ScopeCamera.Local.Bound, "précision épaulé");
            yield return Shoulder(Starter(WeaponId.Rifle));
            Assert.AreEqual(Starter(WeaponId.Rifle), Rig.Aimed);
            Assert.AreSame(Mount.OpticOn(Starter(WeaponId.Rifle)), ScopeCamera.Local.Bound, "fusil à lunette ×4 épaulé");
            Avatar.Head.SetPositionAndRotation(new Vector3(0f, 1.65f, 0f), Quaternion.Euler(-80f, 0f, 0f));
            yield return null; yield return null;
            Assert.IsNull(Rig.Aimed);
            Assert.AreSame(Mount.OpticOn(Starter(WeaponId.Rifle)), ScopeCamera.Local.Bound, "personne n'épaule : la dernière");
        }

        /// <summary>Retour casque (2026-12-10) : deux armes épaulées à la fois → la main forte l'emporte.</summary>
        [UnityTest]
        public IEnumerator BothAimed_StrongHandWins()
        {
            yield return HoldBoth(Optic.RedDot);
            var holsters = Rig.GetComponent<HolsterRig>();
            holsters.SetLeftHanded(false);
            var pose = new Pose(new Vector3(0.1f, 1.35f, 0.25f), Quaternion.identity);
            Avatar.LeftHand.SetPositionAndRotation(pose.position, pose.rotation); // armes superposées
            Avatar.RightHand.SetPositionAndRotation(pose.position, pose.rotation);
            yield return null; yield return null;
            yield return Shoulder(Starter(WeaponId.Rifle));
            var head = new Pose(Avatar.Head.position, Avatar.Head.rotation);
            var eye = HudEye.Position(head);
            foreach (var v in Rig.Views)
            {
                Assert.IsTrue(Rig.SightLine(v, out var p, out var f));
                Assert.IsTrue(AimDetect.Aiming(eye, head.rotation * Vector3.forward, p, f), $"{v.Id} épaulée aussi");
            }
            Assert.AreEqual(Starter(WeaponId.Rifle), Rig.Aimed, "droitier : l'arme de la main droite");
            holsters.SetLeftHanded(true);
            Assert.AreEqual(Starter(WeaponId.Sniper), Rig.Aimed, "gaucher : l'arme de la main gauche");
            holsters.SetLeftHanded(false);
        }

        IEnumerator Equip(WeaponId id, LoadoutNet? loadout = null)
        {
            var rig = Rig;
            for (int i = 0; i < 4; i++) rig.Prefabs[i] = WeaponTemplate((WeaponId)i);
            var mount = rig.GetComponent<OpticMount>();
            mount.Prefabs = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];
            foreach (Optic o in System.Enum.GetValues(typeof(Optic)))
                if (o != Optic.None) mount.Prefabs[(int)o] = OpticTemplate(o);
            Loadout.SetSoleGrip(new GripNet(HandSide.Right, null));
            Loadout.Loadout.Value = (loadout ?? LoadoutNet.Default).WithInHand(id);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator DefaultOptic_IsMountedOnRail_AndIronSightsFold()
        {
            yield return Equip(WeaponId.Rifle);
            var view = Rig.Current;
            var optic = view.GetComponentInChildren<OpticView>();
            Assert.IsNotNull(optic);
            Assert.AreEqual(Optic.RedDot, optic.Type);
            var expected = view.RailStart.localPosition + Vector3.forward * WeaponCatalog.Get(WeaponId.Rifle).RailDefault;
            Assert.That(Vector3.Distance(expected, optic.transform.localPosition), Is.LessThan(1e-4f));
            Assert.IsFalse(view.IronSights.activeSelf);
        }

        [UnityTest]
        public IEnumerator RigView_CarriesInHandItem()
        {
            yield return Equip(WeaponId.Rifle);
            Assert.AreEqual(WeaponInventory.StarterItem(0, WeaponId.Rifle), Rig.Current.Item);
            Assert.AreEqual(Loadout.Loadout.Value.Sole, Rig.Current.Item);
        }

        [UnityTest]
        public IEnumerator NoOptic_ShowsIronSights()
        {
            var bare = LoadoutNet.Default.With(WeaponId.Rifle, new WeaponSlotNet(Optic.None, 0.05f, FireMode.Semi));
            yield return Equip(WeaponId.Rifle, bare);
            Assert.IsNull(Rig.Current.GetComponentInChildren<OpticView>());
            Assert.IsTrue(Rig.Current.IronSights.activeSelf);
        }

        [UnityTest]
        public IEnumerator OpticChange_ReplacesMountedOptic()
        {
            yield return Equip(WeaponId.Rifle);
            Loadout.Loadout.Value = Loadout.Loadout.Value.With(WeaponId.Rifle, new WeaponSlotNet(Optic.Scope4x, 0.1f, FireMode.Semi));
            yield return null; yield return null;
            var optics = Rig.Current.GetComponentsInChildren<OpticView>();
            Assert.AreEqual(1, optics.Length);
            Assert.AreEqual(Optic.Scope4x, optics[0].Type);
        }

        [UnityTest]
        public IEnumerator ScopeCamera_RendersOnlyWhenEyeClose()
        {
            yield return Equip(WeaponId.Sniper);
            var scope = Rig.Current.GetComponentInChildren<OpticView>();
            Assert.AreEqual(Optic.Scope8x, scope.Type);
            var lens = scope.LensCenter;
            _eye.transform.SetPositionAndRotation(lens.position - lens.forward * 0.08f, lens.rotation);
            yield return null; yield return null;

            var sc = ScopeCamera.Local;
            Assert.AreSame(scope, sc.Bound);
            Assert.IsTrue(sc.Camera.enabled);
            Assert.AreEqual(1024, sc.Camera.targetTexture.width);
            Assert.AreEqual(ScopeOptics.FixedFovDeg(0.018f, 8f), sc.Camera.fieldOfView, 0.05f);

            // Image fixe : même champ quand l'œil s'éloigne ou se décale.
            _eye.transform.position = lens.position - lens.forward * 0.18f + lens.right * 0.02f;
            yield return null; yield return null;
            Assert.IsTrue(sc.Camera.enabled);
            Assert.AreEqual(ScopeOptics.FixedFovDeg(0.018f, 8f), sc.Camera.fieldOfView, 0.05f);

            _eye.transform.position = lens.position - lens.forward * 0.5f;
            yield return null; yield return null;
            Assert.IsFalse(sc.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator ScopeCamera_EyeBesideTheScope_DoesNotRender()
        {
            yield return Equip(WeaponId.Sniper);
            var scope = Rig.Current.GetComponentInChildren<OpticView>();
            var lens = scope.LensCenter;
            // Arme tenue verticale près du visage : l'œil sur le côté, dans le demi-espace mais hors de l'axe.
            _eye.transform.position = lens.position - lens.forward * 0.02f + lens.right * 0.15f;
            yield return null; yield return null;
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled, "côté oculaire");
            // Épaulé mais tête décalée : dans le cône, mais aucun œil ne voit l'image (masque) → pas de rendu.
            _eye.transform.position = lens.position - lens.forward * 0.15f + lens.right * 0.08f;
            yield return null; yield return null;
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled, "décalé de 8 cm");
        }

        [UnityTest]
        public IEnumerator ScopeCamera_LookingIntoTheObjective_RendersNothing()
        {
            yield return Equip(WeaponId.Sniper);
            var lens = Rig.Current.GetComponentInChildren<OpticView>().LensCenter;
            // Arme tenue à l'envers, œil devant l'objectif : plus de dézoom (choix de l'utilisateur).
            _eye.transform.SetPositionAndRotation(lens.position + lens.forward * 0.4f, Quaternion.LookRotation(-lens.forward, Vector3.up));
            yield return null; yield return null;
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator ScopeCamera_Unbinds_WhenNoScopeInHand()
        {
            yield return Equip(WeaponId.Sniper);
            Assert.IsNotNull(ScopeCamera.Local.Bound);
            Loadout.Loadout.Value = Loadout.Loadout.Value.WithInHand(WeaponId.Pistol);
            yield return null; yield return null;
            Assert.IsNull(ScopeCamera.Local.Bound);
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled);
        }
    }
}
