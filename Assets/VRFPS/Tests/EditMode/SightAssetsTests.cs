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
        public void Shader_CompilesWithoutError(string name)
        {
            var s = Shader.Find(name);
            Assert.IsNotNull(s, name);
            Assert.IsFalse(ShaderUtil.ShaderHasError(s), name);
            Assert.IsTrue(s.isSupported, name);
        }

        [Test]
        public void PlayerPanels_AndGhost_UseHoloMaterial()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var w = player.GetComponent<VRFPS.UI.WeaponInventoryPanel>();
            var o = player.GetComponent<VRFPS.UI.OpticInventoryPanel>();
            var r = player.GetComponent<RailMount>();
            Assert.IsTrue(w && o && r && player.GetComponent<VRFPS.Player.HandInteraction>());
            foreach (var m in new[] { w.HoloMaterial, o.HoloMaterial, r.GhostMaterial })
                Assert.AreEqual("VRFPS/Holo", m ? m.shader.name : null);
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
