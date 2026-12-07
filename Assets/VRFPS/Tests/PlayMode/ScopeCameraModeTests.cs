using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Sights;

namespace VRFPS.Tests
{
    /// <summary>Caméra de lunette selon le type : texture HDR (vision nocturne), renderer de chaleur (thermique).</summary>
    public class ScopeCameraModeTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("ScopeTemplates");

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
            if (ScopeCamera.HasLocal) Object.Destroy(ScopeCamera.Local.gameObject);
        }

        OpticView Scope(Optic type)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(_root.transform, false);
            var v = go.AddComponent<OpticView>();
            v.Type = type;
            v.LensCenter = new GameObject("Lens").transform;
            v.LensCenter.SetParent(go.transform, false);
            v.LensRadius = 0.018f;
            return v;
        }

        [UnityTest]
        public IEnumerator NightVision_UsesAnHdrTexture_WithMips_ThenBackToLdr()
        {
            var sc = ScopeCamera.Local;
            sc.Bind(Scope(Optic.NightVision));
            yield return null;
            var rt = sc.Camera.targetTexture;
            Assert.AreEqual(RenderTextureFormat.ARGBHalf, rt.format);
            Assert.IsTrue(rt.useMipMap, "gain automatique et halo : mipmaps");
            Assert.IsTrue(rt.autoGenerateMips);

            sc.Bind(Scope(Optic.Scope4x));
            yield return null;
            rt = sc.Camera.targetTexture;
            Assert.AreEqual(RenderTextureFormat.ARGB32, rt.format);
            Assert.IsFalse(rt.useMipMap);
        }
    }
}
