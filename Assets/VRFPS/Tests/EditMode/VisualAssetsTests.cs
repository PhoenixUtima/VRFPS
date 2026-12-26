using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Qualité visuelle des contenus générés (SceneBuilder.BuildAll) : armes, textures, scène.</summary>
    public class VisualAssetsTests
    {
        const string TexDir = "Assets/VRFPS/Textures";
        const string ScenePath = "Assets/VRFPS/Scenes/Range.unity";

        static readonly string[] Sets =
        {
            "Gravel", "Dirt", "GrassDry", "Concrete", "Wood", "Bark", "Foliage", "PaintedSteel", "Burlap",
            "Anodized", "GunWorn", "Polymer", "BarrelSteel", "Rubber",
        };

        static WeaponView[] Weapons() =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").GetComponent<WeaponRig>().Prefabs;

        static int Triangles(Mesh m)
        {
            long n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += (m.lodCount > 1 ? m.GetLod(s, 0).indexCount : m.GetIndexCount(s)) / 3;
            return (int)n;
        }

        // ---------- Armes ----------

        [Test]
        public void PlayerHead_HasNoPlaceholderCube()
        {
            var head = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab").transform.Find("Head");
            Assert.IsEmpty(head.GetComponentsInChildren<Renderer>(true), "la tête vient de PlayerBody (cagoule et casque)");
        }

        [Test]
        public void Weapons_HaveDetailedMeshes_InTriangleBudget()
        {
            foreach (var v in Weapons())
            {
                int tris = v.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh).Sum(f => Triangles(f.sharedMesh));
                Assert.That(tris, Is.InRange(3000, 36000), $"{v.name} : {tris} triangles");
                // La mire du pistolet est portée par la glissière (elle recule avec elle).
                Assert.IsTrue(v.IronSights && v.IronSights.name == "IronSights" && v.IronSights.transform.IsChildOf(v.transform), $"{v.name} : IronSights");
                foreach (var f in v.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh && (!v.MuzzleFlash || !f.transform.IsChildOf(v.MuzzleFlash.transform)))
                        StringAssert.StartsWith("Assets/VRFPS/Meshes/", AssetDatabase.GetAssetPath(f.sharedMesh), $"{v.name}/{f.name}");
            }
        }

        [Test]
        public void Weapons_UseTexturedMaterials_ExceptMuzzleFlash()
        {
            foreach (var v in Weapons())
            foreach (var r in v.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (v.MuzzleFlash && r.transform.IsChildOf(v.MuzzleFlash.transform)) continue;
                if (v.MagWellGlow && r.transform.IsChildOf(v.MagWellGlow.transform)) continue; // surbrillance Holo
                var mf = r.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh && mf.sharedMesh.name.StartsWith("Round_")) continue; // munition (E11), matériaux unis
                if (r.GetComponent<MagazineWindow>()) continue; // bande transparente des chargeurs : dessinée par son shader
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, $"{v.name}/{r.name}");
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), $"{v.name}/{r.name}/{m.name} : couleur");
                    Assert.IsNotNull(m.GetTexture("_BumpMap"), $"{v.name}/{r.name}/{m.name} : normal map");
                    Assert.IsTrue(m.enableInstancing, $"{m.name} : instanciation GPU");
                }
            }
        }

        [Test]
        public void Weapons_GripZone_CoversTheRakedGrip_AndNoSolidCollider()
        {
            foreach (var v in Weapons())
            {
                Assert.IsFalse(v.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger), v.name);
                // Poignée inclinée vers l'arrière (15 à 18°) : la zone de prise suit l'inclinaison.
                float rake = Mathf.DeltaAngle(0f, v.GripZone.transform.localEulerAngles.x);
                Assert.That(rake, Is.InRange(14f, 19f), v.name);
                Assert.Less(Vector3.Distance(v.GripZone.transform.position, v.GripPoint.position), 0.05f, v.name);
            }
        }

        // ---------- Textures ----------

        [Test]
        public void Textures_ExistWithImportSettings()
        {
            foreach (var set in Sets)
            {
                string albedo = set == "PaintedSteel" ? $"{TexDir}/{set}White_A.png" : $"{TexDir}/{set}_A.png";
                var a = (TextureImporter)AssetImporter.GetAtPath(albedo);
                var n = (TextureImporter)AssetImporter.GetAtPath($"{TexDir}/{set}_N.png");
                var m = (TextureImporter)AssetImporter.GetAtPath($"{TexDir}/{set}_M.png");
                Assert.IsNotNull(a, albedo);
                Assert.IsNotNull(n, set + " normal");
                Assert.IsNotNull(m, set + " masque");
                Assert.IsTrue(a.sRGBTexture, set + " : couleur en sRGB");
                Assert.AreEqual(TextureImporterType.NormalMap, n.textureType, set);
                Assert.IsFalse(m.sRGBTexture, set + " : masque linéaire");
                foreach (var t in new[] { a, n, m })
                {
                    Assert.IsTrue(t.mipmapEnabled, t.assetPath);
                    Assert.GreaterOrEqual(t.anisoLevel, 4, t.assetPath);
                    Assert.GreaterOrEqual(t.maxTextureSize, 512, t.assetPath);
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
                Assert.That(tex.width, Is.InRange(256, 1024), albedo);
            }
        }

        // ---------- Scène ----------

        Scene _scene;

        [OneTimeSetUp]
        public void OpenScene() => _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [OneTimeTearDown]
        public void CloseScene()
        {
            if (_scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(_scene, true);
        }

        T[] InScene<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void Scene_HasPhotographedSky_AndLinearFog()
        {
            var text = System.IO.File.ReadAllText(ScenePath);
            var sky = Regex.Match(text, @"m_SkyboxMaterial: \{fileID: \d+, guid: (\w+)");
            Assert.IsTrue(sky.Success, "ciel");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(sky.Groups[1].Value));
            Assert.AreEqual("VRFPS/SkyPhoto", mat.shader.name);
            StringAssert.Contains("m_Fog: 1", text);
            StringAssert.Contains("m_FogMode: 1", text); // linéaire
        }

        [Test]
        public void Scene_HasSingleShadowedSun_LowAndWarm()
        {
            var shadowed = InScene<Light>().Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.AreEqual(1, shadowed.Length, "une seule lumière ombrée");
            var sun = shadowed[0];
            Assert.AreEqual(LightType.Directional, sun.type);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            float elevation = Mathf.DeltaAngle(0f, sun.transform.eulerAngles.x);
            Assert.That(elevation, Is.InRange(8f, 30f), "soleil bas de fin d'après-midi");
            Assert.Greater(sun.color.r, sun.color.b, "lumière chaude");
            Assert.AreEqual(1, InScene<ReflectionProbe>().Length, "sonde de reflets");
        }

        [Test]
        public void Scene_HasGlobalVolume_WithAcesTonemapping_AndNoForbiddenEffects()
        {
            var volumes = InScene<Behaviour>().Where(b => b.GetType().Name == "Volume").ToArray();
            Assert.AreEqual(1, volumes.Length, "volume global");
            var so = new SerializedObject(volumes[0]);
            Assert.IsTrue(so.FindProperty("m_IsGlobal").boolValue, "global");
            var profile = so.FindProperty("sharedProfile").objectReferenceValue;
            Assert.IsNotNull(profile);
            StringAssert.StartsWith("Assets/VRFPS/Settings/", AssetDatabase.GetAssetPath(profile));
            var parts = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(profile)).Where(o => o && o != profile).ToArray();
            var tone = parts.FirstOrDefault(o => o.GetType().Name == "Tonemapping");
            Assert.IsNotNull(tone, "tonemapping");
            Assert.AreEqual(2, new SerializedObject(tone).FindProperty("mode.m_Value").intValue, "ACES");
            var bloom = parts.FirstOrDefault(o => o.GetType().Name == "Bloom");
            Assert.IsNotNull(bloom, "bloom");
            Assert.That(new SerializedObject(bloom).FindProperty("threshold.m_Value").floatValue, Is.InRange(1f, 1.3f));
            foreach (var banned in new[] { "Vignette", "MotionBlur", "ChromaticAberration" })
                Assert.IsFalse(parts.Any(o => o.GetType().Name == banned), banned);
        }

        [Test]
        public void Scene_HeadsetCamera_RendersPostProcessing()
        {
            var cam = InScene<Camera>().Single(c => c.CompareTag("MainCamera"));
            var data = cam.GetComponents<MonoBehaviour>().FirstOrDefault(b => b.GetType().Name == "UniversalAdditionalCameraData");
            Assert.IsNotNull(data);
            Assert.IsTrue(new SerializedObject(data).FindProperty("m_RenderPostProcessing").boolValue);
            var renderer = AssetDatabase.LoadMainAssetAtPath("Assets/VRFPS/Settings/URP_Renderer.asset");
            Assert.IsNotNull(new SerializedObject(renderer).FindProperty("postProcessData").objectReferenceValue,
                "post-traitement actif dans le renderer");
        }

        [Test]
        public void Scene_UnderTriangleBudget_WithStaticScenery()
        {
            long tris = InScene<MeshFilter>().Where(f => f.sharedMesh && !f.GetComponent<TMPro.TMP_Text>())
                .Sum(f => (long)Triangles(f.sharedMesh));
            Assert.Less(tris, 600000, $"{tris} triangles"); // de près ; plus loin, le jeu dessine les versions allégées (Mesh LOD)
            var decor = _scene.GetRootGameObjects().Single(g => g.name == "Decor");
            foreach (var r in decor.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMPro.TMP_Text>()) continue;
                Assert.IsTrue(GameObjectUtility.GetStaticEditorFlags(r.gameObject).HasFlag(StaticEditorFlags.BatchingStatic), r.name);
                foreach (var m in r.sharedMaterials) Assert.IsTrue(m && m.enableInstancing, r.name);
            }
            foreach (var name in new[] { "Berms", "Canopy", "Gravel", "Trees", "Hills", "Sandbags" })
                Assert.IsTrue(decor.GetComponentsInChildren<Transform>(true).Any(t => t.name == name || t.name == name + "0"), name);
        }

        [Test]
        public void Scene_LinesOfSight_FromEachLaneToItsTarget_AreClear()
        {
            Physics.SyncTransforms();
            foreach (var target in InScene<Target>())
            {
                var plate = target.GetComponentsInChildren<BoxCollider>(true).Single();
                var aim = plate.bounds.center;
                foreach (var eye in new[] { new Vector3(target.transform.position.x, 1.45f, -0.6f), new Vector3(0f, 1.7f, -0.6f) })
                {
                    if (Mathf.Abs(eye.x - aim.x) > 4.5f) continue; // tir croisé d'un couloir lointain : hors sujet
                    var dir = aim - eye;
                    foreach (var hit in Physics.RaycastAll(eye, dir.normalized, dir.magnitude - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                        Assert.IsTrue(hit.collider.GetComponentInParent<Target>(), $"{target.name} : {hit.collider.name} sur la ligne de visée");
                    // Contrôle du test lui-même : prolongé, le rayon touche bien une plaque (une cible mobile
                    // peut masquer celle du couloir central).
                    Assert.IsTrue(Physics.Raycast(eye, dir.normalized, out var onPlate, dir.magnitude + 0.5f, ~0, QueryTriggerInteraction.Ignore), target.name);
                    Assert.IsTrue(onPlate.collider.GetComponentInParent<Target>(), target.name);
                }
            }
        }

        const float PadTop = 0.015f; // RangeDecor.PadTop (assemblage éditeur non référencé par les tests)

        [Test]
        public void Scene_FiringPad_HasACollider_AtItsVisibleTop()
        {
            // Sinon les douilles s'arrêtent sur le sol (y = 0) et disparaissent sous la dalle.
            Physics.SyncTransforms();
            foreach (var x in new[] { -3f, 0.8f, 4.5f })
            {
                var hits = Physics.RaycastAll(new Vector3(x, 1f, -0.9f), Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => !(h.collider is CharacterController)).OrderBy(h => h.distance).ToArray();
                Assert.IsNotEmpty(hits, $"x = {x}");
                Assert.AreEqual(PadTop, hits[0].point.y, 0.003f, hits[0].collider.name);
            }
        }
    }
}
