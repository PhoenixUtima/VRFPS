using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;

namespace VRFPS.Tests
{
    public class SightAssetsTests
    {
        [TestCase("VRFPS/ReflexSight")]
        [TestCase("VRFPS/ScopeLens")]
        [TestCase("VRFPS/Holo")]
        [TestCase("VRFPS/HoloDisc")]
        public void Shader_CompilesWithoutError(string name)
        {
            var s = Shader.Find(name);
            Assert.IsNotNull(s, name);
            Assert.IsFalse(ShaderUtil.ShaderHasError(s), name);
            Assert.IsTrue(s.isSupported, name);
        }

        [Test]
        public void PlayerGhost_UsesHoloMaterial_NoOpticWheel()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var r = player.GetComponent<RailMount>();
            Assert.IsTrue(r && player.GetComponent<VRFPS.Player.HandInteraction>());
            Assert.IsFalse(System.Array.Exists(player.GetComponents<MonoBehaviour>(), b => b && b.GetType().Name == "OpticWheel"), "menu Y retiré");
            Assert.AreEqual("VRFPS/Holo", r.GhostMaterial ? r.GhostMaterial.shader.name : null);
        }

        [Test]
        public void PlayerDropsOptics_PrefabRegistered()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var drops = player.GetComponent<OpticDrops>();
            Assert.IsTrue(drops && drops.DroppedPrefab, "OpticDrops relié au prefab du viseur au sol");
            var list = AssetDatabase.LoadAssetAtPath<Unity.Netcode.NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            Assert.IsTrue(list.PrefabList.Any(p => p.Prefab == drops.DroppedPrefab.gameObject), "viseur au sol enregistré dans le réseau");
        }

        [TestCase("Scope4x")]
        [TestCase("Scope8x")]
        public void Scopes_HaveNoImageOnTheObjective(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab");
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("FrontLens"), "dézoom par l'objectif retiré (choix de l'utilisateur)");
        }

        [TestCase("Scope4x")]
        [TestCase("Scope8x")]
        public void ScopeLens_HasAnEyeMask_ForTheOtherEye(string name)
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab").GetComponent<OpticView>();
            var mat = v.Lens.sharedMaterial;
            Assert.IsTrue(mat.HasProperty("_EyeMaskRadius"));
            Assert.That(mat.GetFloat("_EyeMaskRadius"), Is.InRange(0.015f, 0.03f), "assez large pour viser facilement, l'autre œil (≈3 cm) ne voit pas l'image");
        }

        [Test]
        public void Player_WearsAThighHolster_WithAModel()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var h = player.GetComponent<VRFPS.Weapons.HolsterRig>();
            Assert.IsTrue(h && h.ThighHolster, "étui de cuisse assigné");
            Assert.IsNotEmpty(h.ThighHolster.GetComponentsInChildren<MeshRenderer>(), "avec un modèle visible");
            Assert.IsEmpty(h.ThighHolster.GetComponentsInChildren<Collider>(), "sans collider (ne gêne ni la main ni les tirs)");
        }

        [Test]
        public void ScopeTextureSize_PerMagnification()
        {
            Assert.AreEqual(1024, ScopeCamera.TextureSize(Optic.Scope8x));
            Assert.AreEqual(768, ScopeCamera.TextureSize(Optic.Scope4x));
        }

        [Test]
        public void PlayerMount_HasOneOpticPrefabPerType()
        {
            var mount = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<OpticMount>();
            Assert.IsNotNull(mount);
            Assert.AreEqual(System.Enum.GetValues(typeof(Optic)).Length, mount.Prefabs.Length);
            Assert.IsNull(mount.Prefabs[(int)Optic.None]);
            foreach (Optic o in new[] { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x, Optic.NightVision, Optic.Thermal })
            {
                var v = mount.Prefabs[(int)o];
                Assert.IsNotNull(v, o.ToString());
                Assert.AreEqual(o, v.Type);
                Assert.IsNotNull(v.LensCenter, o.ToString());
                Assert.Greater(v.LensRadius, 0f, o.ToString());
                Assert.IsNotNull(v.Lens, o.ToString());
                var expected = ScopeOptics.IsScope(o) ? "VRFPS/ScopeLens" : "VRFPS/ReflexSight";
                Assert.AreEqual(expected, v.Lens.sharedMaterial.shader.name, o.ToString());
                Assert.IsFalse(v.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger), o.ToString());
            }
        }
            [Test]
        public void ScopeLensShader_HasNightVisionAndThermalModes()
        {
            var s = Shader.Find("VRFPS/ScopeLens");
            foreach (var prop in new[] { "_Mode", "_Palette", "_GainMax", "_GrainAmount" })
                Assert.GreaterOrEqual(s.FindPropertyIndex(prop), 0, prop);
        }

        /// <summary>Un millième vaut 1 m à 1000 m : le champ de la caméra et les graduations doivent dire la même chose.</summary>
        [TestCase(Optic.Scope4x)]
        [TestCase(Optic.Scope8x)]
        public void ScopeMarks_MatchTheCameraField(Optic o)
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{o}.prefab").GetComponent<OpticView>();
            float mag = ScopeOptics.Magnification(o);
            float half = Mathf.Tan(ScopeOptics.FixedFovDeg(v.LensRadius, mag) * 0.5f * Mathf.Deg2Rad);
            Assert.AreEqual(0.001f / half, ScopeOptics.MilInLens(v.LensRadius, mag), 1e-5f);
            Assert.AreEqual(o == Optic.Scope8x ? 1f : 0f, v.Lens.sharedMaterial.GetFloat("_ReticleStyle"));
        }

        /// <summary>Le boîtier du viseur holographique reste sous sa vitre.</summary>
        [Test]
        public void Holo_BoxStaysBelowTheWindow()
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Optics/Holo.prefab").GetComponent<OpticView>();
            float bottom = v.LensCenter.localPosition.y - 0.013f;
            foreach (var f in v.GetComponentsInChildren<MeshFilter>())
                if (f.name == "Body")
                    foreach (var p in f.sharedMesh.vertices)
                        if (p.z < -0.008f && Mathf.Abs(p.x) < 0.016f) Assert.Less(p.y, bottom + 0.002f);
        }

        [TestCase(Optic.NightVision)]
        [TestCase(Optic.Thermal)]
        public void DigitalScopes_HaveTheirLensMode_AndAButton(Optic o)
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{o}.prefab").GetComponent<OpticView>();
            Assert.AreEqual(o, v.Type);
            Assert.IsTrue(v.IsScope);
            Assert.AreEqual(ScopeOptics.LensMode(o), Mathf.RoundToInt(v.Lens.sharedMaterial.GetFloat("_Mode")));
            Assert.Greater(v.TubeLength, 0.05f, "la caméra ne doit pas filmer l'intérieur du boîtier");
            Assert.IsNotNull(v.Button, "bouton palette / phosphore");
            Assert.Less(v.Button.localPosition.magnitude, 0.25f);
            Assert.AreNotSame(v.Lens.sharedMaterial,
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Optics/Scope4x.prefab").GetComponent<OpticView>().Lens.sharedMaterial);
        }

        [Test]
        public void ReflexShader_HasReticleSettings()
        {
            var s = Shader.Find("VRFPS/ReflexSight");
            foreach (var prop in new[] { "_ReticleType", "_ReticleColor", "_RingRadiusDeg", "_DotRadiusDeg" })
                Assert.GreaterOrEqual(s.FindPropertyIndex(prop), 0, prop);
        }

        [TestCase(Optic.RedDot)]
        [TestCase(Optic.Holo)]
        public void ReflexPrefabs_HaveAButton_AndTheDefaultReticle(Optic o)
        {
            var mount = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<OpticMount>();
            var v = mount.Prefabs[(int)o];
            Assert.IsNotNull(v.Button, "repère du bouton");
            Assert.Less(v.Button.localPosition.magnitude, 0.08f, "sur le boîtier du viseur");
            var d = SightReticles.Default(o);
            var mat = v.Lens.sharedMaterial;
            Assert.AreEqual((float)(int)d.Reticle, mat.GetFloat("_ReticleType"), 1e-4f);
            Assert.AreEqual(SightReticles.RingRadiusDeg(d.Reticle), mat.GetFloat("_RingRadiusDeg"), 1e-4f);
        }

        [Test]
        public void Player_HasSightTuning()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            Assert.IsNotNull(player.GetComponent<SightTuning>());
        }
    }
}
