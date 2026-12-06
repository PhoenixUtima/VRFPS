using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Captures d'écran de contrôle (armes, viseurs, stand), écrites dans .superpowers/shots/.
    /// Batch, avec carte graphique (sans -nographics) :
    ///   -executeMethod VRFPS.EditorTools.VisualPreview.CaptureAll
    /// </summary>
    public static class VisualPreview
    {
        const string OutDir = ".superpowers/shots";

        public static void CaptureAll()
        {
            CaptureArmory();
            CaptureRange();
        }

        /// <summary>Chaque arme et chaque viseur, de profil et de trois quarts, sur fond neutre.</summary>
        public static void CaptureArmory()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.9f, 0.78f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(35f, -120f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.6f;
            fill.color = new Color(0.75f, 0.82f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, 60f, 0f);
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));

            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.85f;
                Shoot(cam, b.center + new Vector3(dist, 0f, 0f), b.center, $"weapon_{name}_side", 30f);
                Shoot(cam, b.center + new Vector3(-0.55f, 0.35f, -0.6f).normalized * dist * 0.6f, b.center + new Vector3(0f, 0f, b.extents.z * 0.3f), $"weapon_{name}_3q", 30f);
                Object.DestroyImmediate(go);
            }
            // Étui de cuisse, vide puis avec le pistolet (même repère).
            var holsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/ThighHolster.prefab");
            var pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/Pistol.prefab");
            if (holsterPrefab)
            {
                var h = (GameObject)PrefabUtility.InstantiatePrefab(holsterPrefab);
                var b = Bounds(h);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.9f;
                Shoot(cam, b.center + new Vector3(0.6f, 0.35f, -0.5f).normalized * dist, b.center, "holster_empty_3q", 30f);
                if (pistolPrefab)
                {
                    var p = (GameObject)PrefabUtility.InstantiatePrefab(pistolPrefab);
                    var both = Bounds(h); both.Encapsulate(Bounds(p));
                    dist = both.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.9f;
                    Shoot(cam, both.center + new Vector3(dist, 0f, 0f), both.center, "holster_pistol_side", 30f);
                    Shoot(cam, both.center + new Vector3(0.6f, 0.35f, -0.5f).normalized * dist, both.center, "holster_pistol_3q", 30f);
                    Shoot(cam, both.center + new Vector3(-0.7f, 0.3f, 0.3f).normalized * dist, both.center, "holster_pistol_leg_side", 30f);
                    Object.DestroyImmediate(p);
                }
                Object.DestroyImmediate(h);
            }
            foreach (var name in new[] { "RedDot", "Holo", "Scope4x", "Scope8x" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad);
                Shoot(cam, b.center + new Vector3(0.6f, 0.45f, -0.65f).normalized * dist, b.center, $"optic_{name}_3q", 30f);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures armes OK");
        }

        /// <summary>Le stand vu depuis le pas de tir, puis de plus haut.</summary>
        public static void CaptureRange()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var cam = MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), "warmup", 90f, 64, 64); // premier rendu incomplet
            File.Delete($"{OutDir}/warmup.png");
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), "range_firingline", 90f, 1600, 1000);
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(-6f, 1.0f, 8f), "range_left", 90f, 1600, 1000);
            Shoot(cam, new Vector3(-1.2f, 1.5f, -1.5f), new Vector3(0.5f, 0.9f, 0.6f), "range_bench", 70f, 1600, 1000);
            Shoot(cam, new Vector3(8f, 3.5f, -9f), new Vector3(0f, 1f, 6f), "range_canopy", 75f, 1600, 1000);
            Shoot(cam, new Vector3(0f, 1.6f, 40f), new Vector3(3f, 1.0f, 100f), "range_downrange", 75f, 1600, 1000);
            Shoot(cam, new Vector3(30f, 30f, -30f), new Vector3(0f, 0f, 80f), "range_aerial", 70f, 1600, 1000);
            Debug.Log("[VRFPS] captures stand OK");
            ReportBudget();
        }

        /// <summary>Budget de la scène ouverte : triangles affichés (hors textes) et matériaux distincts.</summary>
        public static void ReportBudget()
        {
            long tris = 0;
            var mats = new System.Collections.Generic.HashSet<Material>();
            foreach (var mf in Object.FindObjectsByType<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mf.sharedMesh || !mr || mf.GetComponent<TMPro.TMP_Text>()) continue;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3;
                foreach (var m in mr.sharedMaterials) if (m) mats.Add(m);
            }
            Debug.Log($"[VRFPS] budget scène : {tris} triangles, {mats.Count} matériaux");
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                long t = 0;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) t += mf.sharedMesh.GetIndexCount(s) / 3;
                Debug.Log($"[VRFPS] budget {name} : {t} triangles");
            }
        }

        static Camera MakeCamera(Color bg)
        {
            var cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.1f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void Shoot(Camera cam, Vector3 from, Vector3 at, string file, float fov, int w = 1400, int h = 900)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Directory.CreateDirectory(OutDir);
            File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
