using System.Collections;
using NUnit.Framework;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    public class SightsTests : NetcodeIntegrationTest
    {
        public SightsTests() : base(HostOrServer.Host) { }
        protected override int NumberOfClients => 0;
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
            if (o.IsScope)
            {
                o.FrontLensCenter = Child(go.transform, "FrontLens", new Vector3(0f, 0.04f, 0.25f));
                o.FrontLens = o.FrontLensCenter.gameObject.AddComponent<MeshRenderer>();
            }
            return o;
        }

        IEnumerator Equip(WeaponId id, LoadoutNet? loadout = null)
        {
            var rig = Rig;
            for (int i = 0; i < 4; i++) rig.Prefabs[i] = WeaponTemplate((WeaponId)i);
            var mount = rig.GetComponent<OpticMount>();
            mount.Prefabs = new OpticView[5];
            foreach (Optic o in System.Enum.GetValues(typeof(Optic)))
                if (o != Optic.None) mount.Prefabs[(int)o] = OpticTemplate(o);
            Loadout.Grip.Value = new GripNet(HandSide.Right, null);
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
            Assert.IsFalse(sc.Reversed);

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
            _eye.transform.position = scope.FrontLensCenter.position + lens.forward * 0.02f + lens.right * 0.15f;
            yield return null; yield return null;
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled, "côté objectif");
            // Épaulé mais tête décalée : dans le cône, mais aucun œil ne voit l'image (masque) → pas de rendu.
            _eye.transform.position = lens.position - lens.forward * 0.15f + lens.right * 0.08f;
            yield return null; yield return null;
            Assert.IsFalse(ScopeCamera.Local.Camera.enabled, "décalé de 8 cm");
        }

        [UnityTest]
        public IEnumerator ScopeCamera_LookingIntoTheObjective_Dezooms()
        {
            yield return Equip(WeaponId.Sniper);
            var scope = Rig.Current.GetComponentInChildren<OpticView>();
            Assert.IsNotNull(scope.FrontLens, "lentille d'objectif");
            var front = scope.FrontLensCenter;
            _eye.transform.SetPositionAndRotation(front.position + scope.LensCenter.forward * 0.1f,
                Quaternion.LookRotation(-scope.LensCenter.forward, Vector3.up));
            yield return null; yield return null;

            var sc = ScopeCamera.Local;
            Assert.IsTrue(sc.Camera.enabled);
            Assert.IsTrue(sc.Reversed);
            Assert.AreEqual(ScopeOptics.ReversedFovDeg(0.018f, 8f), sc.Camera.fieldOfView, 0.05f);
            Assert.Greater(Vector3.Dot(sc.transform.forward, -scope.LensCenter.forward), 0.99f, "filme vers l'arrière de la lunette");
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
