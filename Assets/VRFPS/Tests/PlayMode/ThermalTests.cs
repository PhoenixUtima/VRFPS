using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Sights;

namespace VRFPS.Tests
{
    /// <summary>Thermique hors réseau : sources de chaleur, mode de la caméra de lunette, vrai rendu de la chaleur.</summary>
    public class ThermalTests
    {
        static readonly int HeatId = Shader.PropertyToID("_Heat");
        GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("ThermalRoot");

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_root);
            if (ScopeCamera.HasLocal) Object.Destroy(ScopeCamera.Local.gameObject);
        }

        GameObject Cube(string name, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = pos;
            return go;
        }

        static float HeatOf(Renderer r)
        {
            var b = new MaterialPropertyBlock();
            r.GetPropertyBlock(b);
            return b.GetFloat(HeatId);
        }

        [UnityTest]
        public IEnumerator HeatSource_SetsHeat_OnItsRenderers_AndFollowsChanges()
        {
            var hot = Cube("Hot", Vector3.zero);
            var child = Cube("Child", Vector3.up);
            child.transform.SetParent(hot.transform, true);
            var hs = hot.AddComponent<HeatSource>();
            hs.Heat = 0.6f;
            yield return null;
            Assert.AreEqual(0.6f, HeatOf(hot.GetComponent<Renderer>()), 1e-4f);
            Assert.AreEqual(0.6f, HeatOf(child.GetComponent<Renderer>()), 1e-4f);
            hs.Heat = 0.9f;
            yield return null;
            Assert.AreEqual(0.9f, HeatOf(child.GetComponent<Renderer>()), 1e-4f);
        }

        [UnityTest]
        public IEnumerator HeatSource_KeepsOtherBlockProperties()
        {
            var cube = Cube("Lens", Vector3.zero);
            var r = cube.GetComponent<Renderer>();
            var b = new MaterialPropertyBlock();
            b.SetFloat("_Active", 1f);
            r.SetPropertyBlock(b);
            cube.AddComponent<HeatSource>().Heat = 1f;
            yield return null;
            r.GetPropertyBlock(b);
            Assert.AreEqual(1f, b.GetFloat("_Active"));
            Assert.AreEqual(1f, b.GetFloat(HeatId));
        }

        [UnityTest]
        public IEnumerator Thermal_UsesTheHeatRenderer_AColdBackground_ThenBack()
        {
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(_root.transform, false);
            ScopeCamera.ApplyMode(cam, Optic.Thermal);
            Assert.AreEqual(ScopeCamera.ThermalRenderer, ScopeCamera.RendererIndexOf(cam));
            Assert.AreEqual(CameraClearFlags.SolidColor, cam.clearFlags);
            Assert.Less(cam.backgroundColor.r, 0.1f, "fond froid");
            ScopeCamera.ApplyMode(cam, Optic.Scope4x);
            Assert.AreEqual(-1, ScopeCamera.RendererIndexOf(cam), "renderer par défaut");
            Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Thermal_RealRender_HotIsBrighterThanCold()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Pas de GPU (batch -nographics) : rendu thermique non vérifiable.");
            _root.transform.position = new Vector3(0f, -500f, 0f);
            var hot = Cube("Hot", new Vector3(-0.6f, 0f, 3f));
            Cube("Cold", new Vector3(0.6f, 0f, 3f));
            hot.AddComponent<HeatSource>().Heat = 1f;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(_root.transform, false);
            cam.fieldOfView = 40f;
            cam.enabled = false;
            ScopeCamera.ApplyMode(cam, Optic.Thermal);
            var rt = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            yield return null;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            var p = cam.WorldToViewportPoint(hot.transform.position);
            float hotV = tex.GetPixelBilinear(p.x, p.y).r;
            p = cam.WorldToViewportPoint(_root.transform.Find("Cold").position);
            float coldV = tex.GetPixelBilinear(p.x, p.y).r;
            float bg = tex.GetPixelBilinear(0.5f, 0.95f).r;
            cam.targetTexture = null;
            Object.Destroy(rt);
            Object.Destroy(tex);
            Assert.Greater(hotV, 0.8f, "cube chaud");
            Assert.Greater(hotV, coldV + 0.3f, $"chaud {hotV} / froid {coldV}");
            Assert.LessOrEqual(bg, coldV, $"fond {bg} / froid {coldV}");
        }
    }
}
