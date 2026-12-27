using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Sights;

namespace VRFPS.Tests
{
    /// <summary>Hors réseau : la trace éclaircit vraiment l'image thermique, et elle seule ; le télémètre lit la bonne distance.</summary>
    public class HeatTracesTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp() => (_root = new GameObject("Traces")).transform.position = new Vector3(0f, -500f, 0f);

        [TearDown]
        public void TearDown()
        {
            HeatTraces.Ensure().Marks.Clear();
            Object.Destroy(_root);
        }

        static float Middle(Camera cam)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = cam.targetTexture;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            float v = tex.GetPixel(32, 32).r;
            Object.Destroy(tex);
            return v;
        }

        [UnityTest]
        public IEnumerator Impact_WarmsTheThermalImage_NotTheOther()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Pas de GPU : rendu non vérifiable.");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(_root.transform, false);
            wall.transform.localPosition = new Vector3(0f, 0f, 2.5f); // sa face est à 2 m
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(_root.transform, false);
            cam.fieldOfView = 6f;
            cam.enabled = false;
            cam.targetTexture = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32);
            var marks = HeatTraces.Ensure().Marks;
            marks.Clear();
            yield return null;
            ScopeCamera.ApplyMode(cam, Optic.Thermal);
            float cold = Middle(cam);
            ScopeCamera.ApplyMode(cam, Optic.Scope4x);
            float seen = Middle(cam);

            marks.Impact(_root.transform.position + Vector3.forward * 2f, Vector3.back, Time.time, false);
            ScopeCamera.ApplyMode(cam, Optic.Thermal);
            Assert.Greater(Middle(cam), cold + 0.2f, "impact chaud");
            ScopeCamera.ApplyMode(cam, Optic.Scope4x);
            Assert.AreEqual(seen, Middle(cam), 0.02f, "invisible dans une autre lunette");
            var rt = cam.targetTexture;
            cam.targetTexture = null;
            Object.Destroy(rt);
        }

        [UnityTest]
        public IEnumerator Info_MeasuresWhatIsAhead()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(_root.transform, false);
            wall.transform.localPosition = new Vector3(0f, 0f, 30.5f);
            Physics.SyncTransforms();
            var info = new ThermalInfo();
            info.Tick(_root.transform, 0f, 3f);
            Assert.AreEqual(30, info.Meters);
            Assert.IsNotNull(info.Texture);
            _root.transform.rotation = Quaternion.Euler(-80f, 0f, 0f);
            wall.SetActive(false);
            Physics.SyncTransforms();
            yield return new WaitForSecondsRealtime(0.3f);
            info.Tick(_root.transform, 0f, 3f);
            Assert.IsNull(info.Meters, "le ciel");
            info.Drop();
        }
    }
}
