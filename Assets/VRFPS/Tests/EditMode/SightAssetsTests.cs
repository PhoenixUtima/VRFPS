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
        public void PlayerWheels_AndGhost_UseHoloMaterials()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var w = player.GetComponent<VRFPS.UI.WeaponWheel>();
            var o = player.GetComponent<VRFPS.UI.OpticWheel>();
            var r = player.GetComponent<RailMount>();
            Assert.IsTrue(w && o && r && player.GetComponent<VRFPS.Player.HandInteraction>());
            foreach (var m in new[] { w.DiscMaterial, o.DiscMaterial })
                Assert.AreEqual("VRFPS/HoloDisc", m ? m.shader.name : null);
            Assert.AreEqual("VRFPS/Holo", r.GhostMaterial ? r.GhostMaterial.shader.name : null);
        }

        [TestCase("Scope4x")]
        [TestCase("Scope8x")]
        public void Scopes_HaveAFrontLens_FacingForward(string name)
        {
            var v = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab").GetComponent<OpticView>();
            Assert.IsTrue(v.FrontLens && v.FrontLensCenter, "lentille d'objectif");
            Assert.Greater(v.FrontLensCenter.position.z, v.LensCenter.position.z + 0.15f, "à l'avant du tube");
            Assert.Less(Vector3.Dot(v.FrontLens.transform.forward, Vector3.forward), -0.99f, "quad visible depuis l'avant");
        }

        [TestCase("Scope4x")]
        [TestCase("Scope8x")]
        public void Scopes_FrontLens_IsNotHiddenByTheBody(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab");
            var go = (GameObject)Object.Instantiate(prefab, new Vector3(0f, 50f, 0f), Quaternion.identity);
            try
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.name != "FrontLens" && mf.name != "Lens") mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Physics.SyncTransforms();
                var v = go.GetComponent<OpticView>();
                var target = v.FrontLensCenter.position;
                var from = target + Vector3.forward * 0.3f;
                bool blocked = Physics.Raycast(from, Vector3.back, out var hit, 0.3f - 0.0005f);
                Assert.IsFalse(blocked, blocked ? $"masquée par {hit.collider.name} à {hit.distance:0.0000} m" : "");
            }
            finally { Object.DestroyImmediate(go); }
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
            Assert.AreEqual(5, mount.Prefabs.Length);
            Assert.IsNull(mount.Prefabs[(int)Optic.None]);
            foreach (Optic o in new[] { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x })
            {
                var v = mount.Prefabs[(int)o];
                Assert.IsNotNull(v, o.ToString());
                Assert.AreEqual(o, v.Type);
                Assert.IsNotNull(v.LensCenter, o.ToString());
                Assert.Greater(v.LensRadius, 0f, o.ToString());
                Assert.IsNotNull(v.Lens, o.ToString());
                var expected = o == Optic.Scope4x || o == Optic.Scope8x ? "VRFPS/ScopeLens" : "VRFPS/ReflexSight";
                Assert.AreEqual(expected, v.Lens.sharedMaterial.shader.name, o.ToString());
                Assert.IsFalse(v.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger), o.ToString());
            }
        }
    }
}
