using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Effets en jeu (sans réseau) : éclair, douilles, impacts, marques, pools.</summary>
    public class FxTests
    {
        readonly List<GameObject> _spawned = new List<GameObject>();
        FxManager Fx => FxManager.Instance;

        [SetUp]
        public void SetUp()
        {
            Assert.IsNotNull(FxManager.Ensure(), "le gestionnaire d'effets se crée en jeu");
            Assert.IsNotNull(Fx.Library, "FxLibrary chargée depuis Resources (lancer SceneBuilder.BuildAll)");
            Fx.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            if (Fx) Fx.ClearAll();
            foreach (var go in _spawned) if (go) Object.Destroy(go);
            _spawned.Clear();
        }

        GameObject Track(GameObject go) { _spawned.Add(go); return go; }

        WeaponView View(WeaponId id, Vector3 pos)
        {
            var go = Track(new GameObject("TestWeapon_" + id));
            go.transform.position = pos;
            var v = go.AddComponent<WeaponView>();
            v.Id = id;
            v.Muzzle = new GameObject("Muzzle").transform;
            v.Muzzle.SetParent(go.transform, false);
            v.Muzzle.localPosition = new Vector3(0f, 0.07f, 0.6f);
            return v;
        }

        BoxCollider Ground()
        {
            var go = Track(new GameObject("TestGround"));
            go.transform.position = new Vector3(0f, -0.05f, 0f);
            go.transform.localScale = new Vector3(20f, 0.1f, 20f);
            var c = go.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            return c;
        }

        /// <summary>Cible : racine, pivot (échelle 1) en haut du poteau, plaque étirée de 3 cm d'épaisseur.</summary>
        (Transform pivot, BoxCollider plate) SteelTarget(Vector3 foot)
        {
            var root = Track(new GameObject("TestTarget"));
            root.transform.position = foot;
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 1f, 0f);
            var plate = new GameObject("Plate");
            plate.transform.SetParent(pivot, false);
            plate.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            plate.transform.localScale = new Vector3(0.6f, 0.8f, 0.03f);
            var box = plate.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            return (pivot, box);
        }

        static ImpactInfo SteelHit(WeaponId id, Vector3 foot) =>
            new ImpactInfo(id, foot + new Vector3(0.05f, 1.45f, -0.015f), Vector3.back, ImpactSurface.Steel, new Vector3(0f, 1.4f, 0f));

        // ---------- Tir ----------

        [UnityTest]
        public IEnumerator Shot_FlashFollowsMuzzle_ThenStaysInWorld_AndEnds()
        {
            var view = View(WeaponId.Rifle, new Vector3(0f, 1.3f, 0f));
            Fx.Shot(view, WeaponId.Rifle, Vector3.zero, Vector3.forward);

            Assert.AreEqual(1, Fx.ActiveFlashes(WeaponId.Rifle));
            var flash = Fx.LastFlash;
            Assert.AreSame(view.Muzzle, flash.transform.parent, "l'éclair suit l'arme au départ");
            Assert.IsTrue(flash.Light && flash.Light.enabled, "lumière de bouche allumée");
            Assert.AreEqual(LightShadows.None, flash.Light.shadows, "lumière d'effet sans ombres");
            Assert.IsTrue(flash.Cone.enabled, "pétales visibles");
            Assert.Greater(Fx.SmokeSystem.particleCount, 0, "fumée émise");

            float t0 = Time.time;
            while (Time.time - t0 < FxRules.FlashFollowSeconds + 0.02f) yield return null;
            Assert.AreNotSame(view.Muzzle, flash.transform.parent, "puis reste dans le monde");
            Assert.IsFalse(flash.Light.enabled, $"lumière éteinte après {FxRules.LightSeconds * 1000f:0} ms");

            while (Time.time - t0 < FxRules.FlashSeconds + 0.05f) yield return null;
            Assert.AreEqual(0, Fx.ActiveFlashes(WeaponId.Rifle), "éclair rendu au pool");
        }

        /// <summary>Chaque arme du catalogue a son éclair (la mitraillette n'en avait pas : chaque tir levait une exception).</summary>
        [UnityTest]
        public IEnumerator Shot_EveryWeapon_Flashes([ValueSource(nameof(AllWeapons))] WeaponId id)
        {
            Fx.Shot(null, id, new Vector3(0f, 1.3f, 0f), Vector3.forward);
            yield return null;
            Assert.AreEqual(1, Fx.ActiveFlashes(id));
        }

        static System.Collections.Generic.IEnumerable<WeaponId> AllWeapons() { foreach (var s in WeaponCatalog.All) yield return s.Id; }

        [UnityTest]
        public IEnumerator Shot_EjectsCasing_RightAndUp_FromPort()
        {
            var view = View(WeaponId.Pistol, new Vector3(0f, 1.3f, 0f));
            view.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            Fx.Shot(view, WeaponId.Pistol, Vector3.zero, Vector3.forward);

            Assert.AreEqual(1, Fx.ActiveCasings);
            var c = Fx.LastCasing;
            var port = view.transform.TransformPoint(FxRules.Ejection(WeaponId.Pistol).Port);
            Assert.Less(Vector3.Distance(c.transform.position, port), 0.01f, "part de la fenêtre d'éjection");
            Assert.Greater(Vector3.Dot(c.Body.linearVelocity, view.transform.right), 0.5f, "vers la droite de l'arme");
            Assert.Greater(c.Body.linearVelocity.y, 0.2f, "vers le haut");
            Assert.Greater(c.Body.angularVelocity.magnitude, 5f, "culbute");
            Assert.AreEqual(Fx.Library.CasingMeshes[(int)CasingKind.Pistol], c.Filter.sharedMesh, "douille de 9 mm");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Shotgun_EjectsRedShellWithBrassBase()
        {
            var view = View(WeaponId.Shotgun, new Vector3(0f, 1.3f, 0f));
            var before = Fx.LastCasing;
            Fx.Shot(view, WeaponId.Shotgun, Vector3.zero, Vector3.forward);
            Assert.AreSame(before, Fx.LastCasing, "douille gardée en chambre au tir (E8)");
            Fx.EjectSpent(view, WeaponId.Shotgun); // au pompage
            var c = Fx.LastCasing;
            Assert.AreEqual(Fx.Library.CasingMeshes[(int)CasingKind.Shell], c.Filter.sharedMesh);
            Assert.AreEqual(2, c.Renderer.sharedMaterials.Length, "tube plastique + culot laiton");
            Assert.AreSame(Fx.Library.ShellPlastic, c.Renderer.sharedMaterials[0]);
            Assert.AreSame(Fx.Library.Brass, c.Renderer.sharedMaterials[1]);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Casing_BouncesOnGround_RaisesFewBounceEvents()
        {
            Ground();
            var view = View(WeaponId.Rifle, new Vector3(0f, 1f, 0f));
            int events = 0;
            var where = Vector3.zero;
            System.Action<Vector3, WeaponId> onBounce = (p, id) => { events++; where = p; Assert.AreEqual(WeaponId.Rifle, id); };
            Casing.CasingBounced += onBounce;
            try
            {
                Fx.Shot(view, WeaponId.Rifle, Vector3.zero, Vector3.forward);
                float t0 = Time.time;
                while (events == 0 && Time.time - t0 < 3f) yield return null;
                Assert.Greater(events, 0, "la douille rebondit sur le sol");
                Assert.Less(Mathf.Abs(where.y), 0.05f, "contact au niveau du sol");
                while (Time.time - t0 < 4f) yield return null;
                Assert.LessOrEqual(events, FxRules.MaxBounceEvents, "seulement les premiers rebonds");
                Assert.Greater(Fx.LastCasing.transform.position.y, -0.02f, "la douille reste sur le sol");
            }
            finally { Casing.CasingBounced -= onBounce; }
        }

        [UnityTest]
        public IEnumerator Casings_PoolIsCapped()
        {
            var view = View(WeaponId.Rifle, new Vector3(0f, 1.3f, 0f));
            for (int i = 0; i < FxRules.MaxCasings + 30; i++) Fx.Shot(view, WeaponId.Rifle, Vector3.zero, Vector3.forward);
            yield return null;
            Assert.AreEqual(FxRules.MaxCasings, Fx.ActiveCasings);
            Assert.LessOrEqual(Object.FindObjectsByType<Casing>(FindObjectsInactive.Include).Length, FxRules.MaxCasings);
            Assert.LessOrEqual(Fx.ActiveFlashes(WeaponId.Rifle), FxRules.FlashesPerWeapon);
            Assert.LessOrEqual(Fx.SmokeSystem.particleCount, Fx.SmokeSystem.main.maxParticles);
        }

        // ---------- Douilles attrapées ----------

        Casing EjectAt(WeaponId id, Vector3 where)
        {
            var view = View(id, new Vector3(0f, 1.3f, 0f));
            Fx.Shot(view, id, Vector3.zero, Vector3.forward);
            var c = Fx.LastCasing;
            c.Body.isKinematic = true;
            c.transform.position = c.Body.position = where;
            Physics.SyncTransforms();
            return c;
        }

        [UnityTest]
        public IEnumerator GrabCasing_TakesTheNearestWithinReach_RefusesBeyond()
        {
            var far = EjectAt(WeaponId.Pistol, new Vector3(0.5f, 1f, 0.06f));
            var near = EjectAt(WeaponId.Pistol, new Vector3(0.5f, 1f, 0.03f));
            var palm = new Vector3(0.5f, 1f, 0f);
            Assert.IsNull(Fx.GrabCasing(palm + Vector3.up * 0.2f, FxRules.CasingGrabReach), "hors de portée");
            var got = Fx.GrabCasing(palm, FxRules.CasingGrabReach);
            Assert.AreSame(near, got, "la plus proche");
            Assert.IsTrue(got.Held);
            Assert.IsTrue(got.Body.isKinematic, "tenue : ne tombe pas");
            Assert.IsFalse(got.Collider.enabled, "tenue : ne pousse rien");
            Assert.AreSame(far, Fx.GrabCasing(palm, FxRules.CasingGrabReach), "une douille tenue ne se reprend pas");
            Assert.IsNull(Fx.GrabCasing(palm, FxRules.CasingGrabReach));
            yield return null;
        }

        [UnityTest]
        public IEnumerator HeldCasing_DoesNotExpire_NorGetRecycled_WhenThePoolOverflows()
        {
            var held = EjectAt(WeaponId.Rifle, new Vector3(0f, 1f, 0f));
            Assert.AreSame(held, Fx.GrabCasing(new Vector3(0f, 1f, 0.02f), FxRules.CasingGrabReach));
            held.Born = Time.time - FxRules.CasingLife - 5f;
            yield return null;
            Assert.IsTrue(held.gameObject.activeSelf, "tenue : n'expire pas");
            var view = View(WeaponId.Rifle, new Vector3(0f, 1.3f, 0f));
            for (int i = 0; i < FxRules.MaxCasings + 10; i++) Fx.Shot(view, WeaponId.Rifle, Vector3.zero, Vector3.forward);
            Assert.IsTrue(held.Held && held.gameObject.activeSelf, "jamais recyclée tant qu'on la tient");
            Assert.AreEqual(FxRules.MaxCasings, Fx.ActiveCasings);
        }

        [UnityTest]
        public IEnumerator ThrowCasing_LeavesWithTheGivenMotion_ThenLivesAgainAndBounces()
        {
            Ground();
            var c = EjectAt(WeaponId.Pistol, new Vector3(0f, 1f, 0f));
            Fx.GrabCasing(new Vector3(0f, 1f, 0.02f), FxRules.CasingGrabReach);
            int events = 0;
            System.Action<Vector3, WeaponId> onBounce = (p, id) => events++;
            Casing.CasingBounced += onBounce;
            try
            {
                var pose = new Pose(new Vector3(0.2f, 1.1f, 0.1f), Quaternion.Euler(0f, 40f, 0f));
                Fx.ThrowCasing(c, pose, new Vector3(1f, 1.5f, 0f), new Vector3(0f, 8f, 0f), null);
                Assert.IsFalse(c.Held);
                Assert.IsFalse(c.Body.isKinematic);
                Assert.IsTrue(c.Collider.enabled);
                Assert.Less(Vector3.Distance(pose.position, c.transform.position), 1e-4f);
                Assert.Less(Vector3.Distance(new Vector3(1f, 1.5f, 0f), c.Body.linearVelocity), 1e-3f);
                Assert.AreEqual(Time.time, c.Born, 1e-4f, "45 s à partir du lâcher");
                float t0 = Time.time;
                while (events == 0 && Time.time - t0 < 3f) yield return null;
                Assert.Greater(events, 0, "elle tinte en touchant le sol");
            }
            finally { Casing.CasingBounced -= onBounce; }
        }

        [UnityTest]
        public IEnumerator ShowHeldCasing_HasTheWeaponModel_AndDropFallsFreely()
        {
            var c = Fx.ShowHeldCasing(WeaponId.Shotgun);
            Assert.IsNotNull(c);
            Assert.IsTrue(c.Held && c.Body.isKinematic && c.gameObject.activeSelf);
            Assert.AreEqual(Fx.Library.CasingMeshes[(int)CasingKind.Shell], c.Filter.sharedMesh);
            Assert.AreEqual(WeaponId.Shotgun, c.Weapon);
            c.transform.position = new Vector3(0f, 2f, 0f);
            Fx.DropCasing(c);
            Assert.IsFalse(c.Held);
            Assert.IsFalse(c.Body.isKinematic);
            Assert.Less(c.Body.linearVelocity.magnitude, 1e-4f, "lâchée sans élan");
            yield return null;
        }

        // ---------- Impacts ----------

        [UnityTest]
        public IEnumerator SteelImpact_SparksGlowChips_AndDarkMarkOnPlate()
        {
            var foot = new Vector3(0f, 0f, 10f);
            var (pivot, plate) = SteelTarget(foot);
            Fx.Impact(SteelHit(WeaponId.Rifle, foot));
            yield return null;

            Assert.Greater(Fx.SparksSystem.particleCount, 0, "étincelles");
            Assert.Greater(Fx.ChipsSystem.particleCount, 0, "éclats de peinture");
            Assert.AreEqual(1, Fx.ActiveMarks);
            var mark = Fx.LastMark;
            Assert.AreEqual("Impact", mark.name);
            Assert.IsTrue(mark.gameObject.activeInHierarchy);
            Assert.AreSame(pivot, mark.transform.parent, "enfant de l'objet touché (pivot non étiré)");
            Assert.AreSame(Fx.Library.SteelMark, mark.Renderer.sharedMaterial);
            float face = plate.bounds.min.z;
            Assert.Less(mark.transform.position.z, face, "devant la plaque");
            Assert.Greater(mark.transform.position.z, face - 0.01f, "collée à la plaque");
            Assert.Greater(Vector3.Dot(mark.transform.forward, Vector3.forward), 0.99f, "face visible vers le tireur");
            Assert.AreEqual(0.024f, mark.transform.lossyScale.x, 0.006f, "taille d'un impact de 5,56");
        }

        [UnityTest]
        public IEnumerator Mark_FollowsTargetWhenItFalls()
        {
            var foot = new Vector3(0f, 0f, 10f);
            var (pivot, _) = SteelTarget(foot);
            Fx.Impact(SteelHit(WeaponId.Sniper, foot));
            var mark = Fx.LastMark.transform;
            var before = mark.position;
            var local = pivot.InverseTransformPoint(before);

            for (int i = 0; i < 10; i++)
            {
                pivot.localRotation = Quaternion.Euler(-8.5f * (i + 1), 0f, 0f);
                yield return null;
            }
            Assert.Greater(Vector3.Distance(before, mark.position), 0.2f, "la marque a bougé avec la plaque");
            Assert.Less(Vector3.Distance(local, pivot.InverseTransformPoint(mark.position)), 1e-3f, "même place sur la plaque");
            Assert.Less(Vector3.Angle(mark.forward, pivot.forward), 1f, "toujours à plat sur la plaque");
        }

        [UnityTest]
        public IEnumerator GroundImpact_DustClods_AndMarkInWorld()
        {
            Ground();
            var point = new Vector3(1f, 0f, 8f);
            Fx.Impact(new ImpactInfo(WeaponId.Rifle, point, Vector3.up, ImpactSurface.Ground, new Vector3(0f, 1.4f, 0f)));
            yield return null;
            Assert.Greater(Fx.DustSystem.particleCount, 0, "poussière");
            Assert.Greater(Fx.ClodsSystem.particleCount, 0, "mottes");
            Assert.AreEqual(0, Fx.SparksSystem.particleCount, "pas d'étincelles dans la terre");
            var mark = Fx.LastMark;
            Assert.AreSame(Fx.Library.GroundMark, mark.Renderer.sharedMaterial);
            Assert.AreSame(Fx.transform, mark.transform.parent, "sol étiré : la marque reste dans le monde");
            Assert.Less(Vector3.Distance(point, mark.transform.position), 0.02f);
            Assert.Greater(Vector3.Dot(mark.transform.forward, Vector3.down), 0.99f, "à plat sur le sol");
        }

        [UnityTest]
        public IEnumerator ShotgunImpacts_AreSeveralSmallMarks()
        {
            var foot = new Vector3(0f, 0f, 10f);
            SteelTarget(foot);
            for (int i = 0; i < 8; i++)
            {
                var info = SteelHit(WeaponId.Shotgun, foot);
                Fx.Impact(new ImpactInfo(info.Weapon, info.Point + new Vector3(0.02f * i - 0.08f, 0.01f * i, 0f), info.Normal, info.Surface, info.Origin));
            }
            yield return null;
            Assert.AreEqual(8, Fx.ActiveMarks);
            Assert.Less(Fx.LastMark.transform.lossyScale.x, 0.015f, "petits impacts de plombs");
        }

        [UnityTest]
        public IEnumerator Marks_FadeOut_ThenReturnToPool()
        {
            var foot = new Vector3(0f, 0f, 10f);
            SteelTarget(foot);
            Fx.Impact(SteelHit(WeaponId.Rifle, foot));
            var mark = Fx.LastMark;
            Assert.That(mark.Life, Is.InRange(8f, 10f));
            var mpb = new MaterialPropertyBlock();

            mark.Born = Time.time - mark.Life * 0.9f; // presque effacée
            yield return null;
            mark.Renderer.GetPropertyBlock(mpb);
            Assert.Less(mpb.GetColor("_BaseColor").a, 0.2f, "s'efface");
            Assert.IsTrue(mark.gameObject.activeSelf);

            mark.Born = Time.time - mark.Life - 0.1f;
            yield return null;
            Assert.IsFalse(mark.gameObject.activeSelf, "disparue");
            Assert.AreEqual(0, Fx.ActiveMarks, "rendue au pool");
        }

        [UnityTest]
        public IEnumerator Marks_PoolIsCapped()
        {
            var foot = new Vector3(0f, 0f, 10f);
            SteelTarget(foot);
            for (int i = 0; i < 80; i++) Fx.Impact(SteelHit(WeaponId.Pistol, foot));
            yield return null;
            Assert.AreEqual(FxRules.MaxMarks, Fx.ActiveMarks);
            Assert.LessOrEqual(Fx.SparksSystem.particleCount, Fx.SparksSystem.main.maxParticles);
        }

        [UnityTest]
        public IEnumerator Marks_DestroyedWithTheirTarget_AreReplaced()
        {
            var foot = new Vector3(0f, 0f, 10f);
            var (pivot, _) = SteelTarget(foot);
            Fx.Impact(SteelHit(WeaponId.Rifle, foot));
            Object.Destroy(pivot.parent.gameObject);
            yield return null;
            var (pivot2, _) = SteelTarget(foot);
            Fx.Impact(SteelHit(WeaponId.Rifle, foot));
            Assert.IsTrue(Fx.LastMark, "une nouvelle marque malgré la marque détruite avec sa cible");
            Assert.AreSame(pivot2, Fx.LastMark.transform.parent);
            Assert.AreEqual(1, Fx.ActiveMarks);
        }

        // ---------- Cibles ----------

        [UnityTest]
        public IEnumerator TargetDown_PuffsDustAtFoot_TargetUp_SmallerCloud()
        {
            var foot = new Vector3(3f, 0f, 25f);
            Fx.TargetDust(foot, true);
            int down = Fx.DustSystem.particleCount;
            Assert.Greater(down, 0);
            Fx.ClearAll();
            Fx.TargetDust(foot, false);
            int up = Fx.DustSystem.particleCount;
            Assert.Greater(up, 0);
            Assert.Less(up, down, "petit nuage à la remontée");
            var parts = new ParticleSystem.Particle[up];
            Fx.DustSystem.GetParticles(parts);
            foreach (var p in parts) Assert.Less(Vector3.Distance(new Vector3(p.position.x, 0f, p.position.z), foot), 0.5f, "au pied de la cible");
            yield return null;
        }
    }
}
