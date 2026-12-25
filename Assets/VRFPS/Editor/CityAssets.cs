using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Urban;
using Debug = UnityEngine.Debug;

namespace VRFPS.EditorTools
{
    /// <summary>Matériaux et arbres de la ville, son objet dans la scène de jeu, et ses captures de contrôle.</summary>
    public static class CityAssets
    {
        static Color Bright(float r, float g, float b) => new Color(r, g, b);

        /// <summary>Un matériau par <see cref="CityMat"/>, dans l'ordre.</summary>
        static Material[] PieceMaterials()
        {
            Material Of(CityMat m)
            {
                switch (m)
                {
                    case CityMat.PlasterCream: return Materials.Textured("CityCream", "Plaster", 4f, Bright(0.70f, 0.66f, 0.56f), normalScale: 0.3f);
                    case CityMat.PlasterOchre: return Materials.Textured("CityOchre", "PlasterWorn", 4f, Bright(0.64f, 0.53f, 0.40f), normalScale: 0.3f);
                    case CityMat.PlasterGrey: return Materials.Textured("CityGrey", "PlasterWorn", 4f, Bright(0.52f, 0.54f, 0.56f), normalScale: 0.25f);
                    case CityMat.Brick: return Materials.Textured("CityBrick", "Brick", 1.25f, Bright(0.72f, 0.73f, 0.74f));
                    case CityMat.Concrete: return Materials.Concrete;
                    case CityMat.Roof: return Materials.Textured("CityRoof", "Tiles", 2f, Bright(0.72f, 0.68f, 0.66f));
                    case CityMat.Wood: return Materials.Wood;
                    case CityMat.MetalGreen: return Materials.SteelGreen;
                    case CityMat.MetalRust: return Materials.Textured("CityRust", "PaintedSteel", 1.5f, Bright(0.42f, 0.24f, 0.17f), "White");
                    case CityMat.MetalWhite: return Materials.Textured("CityMetal", "PaintedSteel", 1.5f, Bright(0.5f, 0.55f, 0.6f), "White");
                    case CityMat.Rubble: return Materials.Gravel;
                    case CityMat.Sandbag: return Materials.Sandbag;
                    case CityMat.Hay: return Materials.Textured("CityHay", "Burlap", 0.8f, Bright(0.72f, 0.6f, 0.34f));
                    case CityMat.Trim: return Materials.Textured("CityTrim", "Plaster", 3f, Bright(0.86f, 0.84f, 0.78f), normalScale: 0.25f);
                    case CityMat.PaintBlue: return Materials.Textured("CityBlue", "PaintedSteel", 1.5f, Bright(0.2f, 0.33f, 0.45f), "White");
                    case CityMat.PaintGreen: return Materials.Textured("CityGreen", "PaintedSteel", 1.5f, Bright(0.24f, 0.36f, 0.26f), "White");
                    case CityMat.PaintRed: return Materials.Textured("CityRed", "PaintedSteel", 1.5f, Bright(0.5f, 0.14f, 0.11f), "White");
                    case CityMat.PaintWhite: return Materials.Textured("CityWhite", "PaintedSteel", 1.5f, Bright(0.9f, 0.89f, 0.85f), "White");
                    case CityMat.Zinc: return Materials.Textured("CityZinc", "PaintedSteel", 1.5f, Bright(0.5f, 0.52f, 0.54f), "White");
                    case CityMat.Dark: return Materials.Textured("CityDark", "Rubber", 0.6f, Bright(0.75f, 0.75f, 0.78f));
                    case CityMat.Glass: return ClearGlass();
                    case CityMat.CarGlass: return Materials.Get("CityCarGlass", new Color(0.10f, 0.13f, 0.15f), smoothness: 0.93f);
                    case CityMat.Paper: return Materials.Textured("CityPaper", "Plaster", 3f, Bright(0.62f, 0.68f, 0.6f), normalScale: 0.25f);
                    case CityMat.PlasterRose: return Materials.Textured("CityRose", "Plaster", 3f, Bright(0.76f, 0.6f, 0.54f), normalScale: 0.25f);
                    case CityMat.Planks: return Materials.Textured("CityPlanks", "Wood", 1.2f, Bright(0.95f, 0.78f, 0.62f));
                    case CityMat.Tiling: return Materials.Textured("CityTiling", "FloorTile", 1.6f, Bright(0.85f, 0.83f, 0.8f));
                    case CityMat.Rug: return Materials.Textured("CityRug", "Burlap", 0.5f, Bright(0.85f, 0.42f, 0.34f));
                    case CityMat.Grime:
                        var grime = Materials.WithShader("CityGrime", "VRFPS/Grime");
                        grime.SetTexture("_MainTex", ProceduralTextures.Albedo("Grime"));
                        return grime;
                    default: return Materials.Bark;
                }
            }
            var all = new List<Material>();
            foreach (CityMat m in System.Enum.GetValues(typeof(CityMat))) all.Add(Of(m));
            foreach (var m in new[] { CityMat.PlasterCream, CityMat.PlasterOchre, CityMat.PlasterGrey, CityMat.Brick, CityMat.Roof }) Weather(all[(int)m], 11f);
            // Matières des portes et fenêtres : dessinées par lots.
            foreach (var m in new[] { CityMat.Wood, CityMat.MetalGreen, CityMat.PaintBlue, CityMat.PaintGreen, CityMat.PaintRed, CityMat.PaintWhite, CityMat.Zinc, CityMat.Dark, CityMat.Glass })
            {
                all[(int)m].enableInstancing = true;
                EditorUtility.SetDirty(all[(int)m]);
            }
            return all.ToArray();
        }

        /// <summary>Grandes taches d'usure par-dessus la texture, à une autre échelle : l'œil ne voit plus le motif se répéter.</summary>
        static Material Weather(Material m, float metres, float force = 0.8f)
        {
            m.SetTexture("_DetailAlbedoMap", ProceduralTextures.Albedo("Weather"));
            m.SetFloat("_DetailAlbedoMapScale", force);
            // Échelle relative à celle de la texture de base.
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one / (metres * m.GetTextureScale("_BaseMap").x));
            m.EnableKeyword("_DETAIL_SCALED"); // force réglable
            m.DisableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ClearGlass() => ClearGlass("CityGlass", new Color(0.55f, 0.68f, 0.7f, 0.22f));

        /// <summary>Vitre de voiture : un peu plus teintée, on voit quand même les sièges et ce qui est posé dessus.</summary>
        internal static Material CarGlass() => ClearGlass("CarGlassClear", new Color(0.16f, 0.2f, 0.21f, 0.34f));

        static Material ClearGlass(string name, Color color)
        {
            var m = Materials.Textured(name, "PaintedSteel", 1f, color, "White");
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_MainTex", null);
            m.SetTexture("_BumpMap", null);
            m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_NORMALMAP");
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.DisableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Objet réseau « Ville » de la scène de jeu : vide tant qu'aucune partie ne la demande.</summary>
        public static City Place()
        {
            var go = new GameObject("City");
            go.AddComponent<NetworkObject>();
            var city = go.AddComponent<City>();
            go.AddComponent<CityOpenings>();
            SkyMeshes.Fill(go.AddComponent<CitySky>());
            city.Materials = PieceMaterials();
            city.GroundMaterials = new[] { Weather(Materials.Textured("CityGrass", "GrassDry", 6.5f, Bright(0.74f, 0.8f, 0.66f), normalScale: 0.5f), 61f, 0.5f), Weather(Materials.Textured("CityRoad", "Asphalt", 4f, Color.white), 27f), Materials.Concrete, Materials.Dirt, TreeAssets.LeafMaterial("Grass"), Weather(Materials.Textured("CityRock", "Rock", 7f, Bright(0.62f, 0.6f, 0.57f)), 47f, 0.5f) };
            city.Trees = TreeAssets.All();
            CarMeshes.Fill(city);
            return city;
        }

        // ---------- Captures ----------

        /// <summary>Arbres côte à côte, puis quatre villes : vue du ciel, vue oblique et à hauteur d'homme. Écrit dans .superpowers/shots.</summary>
        /// <summary>La même rue aux six heures du jour, dans la vraie scène de jeu.</summary>
        public static void CaptureHours()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == "Decor" || root.name == "Range" || root.name == "AmbientDust") root.SetActive(false);
            var city = Object.FindAnyObjectByType<City>();
            var plan = new CityPlan(4 + (int)CityStyle.Dense, CityStyle.Dense);
            city.BuildNow(plan);
            var time = Object.FindAnyObjectByType<VRFPS.Range.TimeOfDay>();
            time.Floodlights = null;
            var cam = VisualPreview.MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var from = City.Center + new Vector3(4f, plan.Terrain.Height(4f, -70f) + 9f, -70f);
            VisualPreview.Shoot(cam, from, from + Vector3.forward, "warmup", 60f, 64, 64);
            foreach (VRFPS.Core.DayPreset hour in System.Enum.GetValues(typeof(VRFPS.Core.DayPreset)))
            {
                time.Apply(hour);
                VisualPreview.Shoot(cam, from, City.Center + new Vector3(10f, 6f, 0f), "hour_" + hour, 75f, 1600, 900);
            }
        }

        /// <summary>La montagne vue du bourg, depuis la route, le sentier et le sommet, dans la vraie scène de jeu.</summary>
        public static void CaptureMountain()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == "Decor" || root.name == "Range" || root.name == "AmbientDust") root.SetActive(false);
            var city = Object.FindAnyObjectByType<City>();
            var plan = new CityPlan(23757, CityStyle.Town, true);
            city.BuildNow(plan);
            var cam = VisualPreview.MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var m = plan.Terrain.Mountain;
            Vector3 On(Vector2 p, float up) => City.Center + new Vector3(p.x, plan.Terrain.Height(p) + up, p.y);
            VisualPreview.Shoot(cam, City.Center + Vector3.up * 9f, City.Center + Vector3.forward, "warmup", 60f, 64, 64);
            File.Delete(".superpowers/shots/warmup.png");
            VisualPreview.Shoot(cam, City.Center + new Vector3(-m.Center.x * 2f, 70f, -m.Center.y * 2f), On(m.Center, -25f), "mont_vue", 60f, 1600, 900);
            VisualPreview.Shoot(cam, On(-m.Center * 0.35f, 1.7f), On(m.Center, -20f), "mont_ville", 70f, 1600, 900);
            VisualPreview.Shoot(cam, On(m.Road(0.35f), 1.7f), On(m.Road(0.45f), 1.5f), "mont_route", 75f, 1600, 900);
            VisualPreview.Shoot(cam, On(m.Trail(CityMountain.Radius + 4f), 1.7f), On(m.Trail(20f), 1f), "mont_sentier", 75f, 1600, 900);
            VisualPreview.Shoot(cam, On(m.Center - m.Center.normalized * 5f, 1.7f), City.Center - new Vector3(m.Center.x, 0f, m.Center.y), "mont_sommet", 80f, 1600, 900);
        }

        /// <summary>Voitures, avions, épave et battants, de près (.superpowers/shots).</summary>
        public static void CaptureWorld()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == "Decor" || root.name == "Range" || root.name == "AmbientDust") root.SetActive(false);
            var city = Object.FindAnyObjectByType<City>();
            var plan = new CityPlan(6, CityStyle.Town);
            city.BuildNow(plan);
            var cam = VisualPreview.MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            VisualPreview.Shoot(cam, City.Center + Vector3.up * 9f, City.Center + Vector3.forward, "warmup", 60f, 64, 64);
            // Une rangée de voitures au-dessus de tout, sur une dalle.
            var stage = new Vector3(0f, 150f, 100f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = stage + Vector3.down * 0.05f;
            floor.transform.localScale = new Vector3(60f, 0.1f, 40f);
            floor.GetComponent<Renderer>().sharedMaterial = Materials.Concrete;
            for (int i = 0; i < city.Cars.Length; i++)
            {
                var car = Object.Instantiate(city.Cars[i], stage + new Vector3(i * 5.4f - 11f, 0f, 0f), Quaternion.Euler(0f, 60f, 0f));
                var r = car.GetComponentInChildren<MeshRenderer>();
                var mats = r.sharedMaterials;
                mats[0] = city.CarPaints[i];
                r.sharedMaterials = mats;
                foreach (var pane in car.GetComponentsInChildren<MeshRenderer>()) if (pane != r) Debug.Log($"[VRFPS]   {pane.name} : {pane.bounds.size}");
                Debug.Log($"[VRFPS] {car.name} : {r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} triangles, {r.bounds.size}");
            }
            VisualPreview.Shoot(cam, stage + new Vector3(0f, 2.6f, -11f), stage + new Vector3(0f, 0.6f, 0f), "autos_avant", 62f, 2000, 800);
            VisualPreview.Shoot(cam, stage + new Vector3(0f, 2.6f, 11f), stage + new Vector3(0f, 0.6f, 0f), "autos_arriere", 62f, 2000, 800);
            VisualPreview.Shoot(cam, stage + new Vector3(-9.5f, 1.5f, -4.4f), stage + new Vector3(-11f, 0.7f, 0f), "autos_pres", 55f, 1500, 900);
            for (int i = 0; i < city.Cars.Length; i++)
            {
                var place = stage + new Vector3(i * 5.4f - 11f, 0f, 0f);
                var turn = Quaternion.Euler(0f, 60f, 0f);
                bool tall = i >= 3;
                VisualPreview.Shoot(cam, place + turn * new Vector3(0.2f, tall ? 2.1f : 1.6f, 2.2f), place + turn * new Vector3(0f, tall ? 1.4f : 0.9f, 0f), "auto_vitre" + i, 70f, 1200, 800);
            }
            VisualPreview.Shoot(cam, stage + new Vector3(-11f, 0f, 0f) + Quaternion.Euler(0f, 60f, 0f) * new Vector3(-0.95f, 1.2f, 0.35f), stage + new Vector3(-11f, 0f, 0f) + Quaternion.Euler(0f, 60f, 0f) * new Vector3(1f, 1f, -0.1f), "auto_dedans", 80f, 1200, 800);
            var sky = city.GetComponent<CitySky>();
            var jet = Object.Instantiate(sky.Jet, stage + Vector3.up * 30f, Quaternion.Euler(-8f, 140f, 35f));
            VisualPreview.Shoot(cam, stage + new Vector3(8f, 27f, -16f), jet.transform.position, "avion_chasse", 50f, 1500, 900);
            var cargo = Object.Instantiate(sky.Cargo, stage + Vector3.up * 70f, Quaternion.Euler(0f, 150f, 8f));
            VisualPreview.Shoot(cam, stage + new Vector3(10f, 55f, -38f), cargo.transform.position, "avion_transport", 50f, 1500, 900);
            SkyPlan.CrashSite(plan, 9, out var at);
            Object.Instantiate(sky.Wreck, City.Center + at, Quaternion.Euler(0f, 30f, 0f));
            VisualPreview.Shoot(cam, City.Center + at + new Vector3(8f, 3f, -9f), City.Center + at + Vector3.up, "epave", 60f, 1500, 900);
            // Une porte fermée, une fenêtre de chaque sorte.
            var all = CityPassages.Of(plan);
            foreach (var (kind, state, name) in new[] { (OpeningKind.Door, LeafState.Closed, "porte_fermee"), (OpeningKind.Door, LeafState.Open, "porte_ouverte"), (OpeningKind.Door, LeafState.Broken, "porte_cassee"),
                (OpeningKind.Window, LeafState.Closed, "fenetre_fermee"), (OpeningKind.Window, LeafState.Open, "fenetre_ouverte"), (OpeningKind.Window, LeafState.Broken, "fenetre_cassee"), (OpeningKind.Gate, LeafState.Closed, "portail") })
            {
                int i = all.FindIndex(p => p.Kind == kind && p.Start == state && !p.Bare && p.Sill < 1.5f);
                if (i < 0) { Debug.Log("[VRFPS] pas de " + name); continue; }
                var p = all[i];
                float far = kind == OpeningKind.Gate ? 7f : 2.6f;
                VisualPreview.Shoot(cam, City.Center + p.At(0.9f, p.Height * 0.6f, far), City.Center + p.At(0f, p.Height * 0.45f, 0f), name, 60f, 900, 900);
                if (kind == OpeningKind.Door) VisualPreview.Shoot(cam, City.Center + p.At(-0.7f, 1.5f, -2.8f), City.Center + p.At(0f, 1f, 0f), name + "_dedans", 70f, 900, 900);
            }
        }

        /// <summary>Photos des bords de carte : barrages vus de l'intérieur, contour vu du ciel, montagnes lointaines.</summary>
        public static void CaptureEdges()
        {
            foreach (var (style, seed, mountain) in new[] { (CityStyle.Town, 6, false), (CityStyle.Hamlet, 11, true), (CityStyle.Clearing, 5, false) })
            {
                EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (root.name == "Decor" || root.name == "Range" || root.name == "AmbientDust") root.SetActive(false);
                var city = Object.FindAnyObjectByType<City>();
                var cam = VisualPreview.MakeCamera(Color.black);
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 2500f;
                cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
                var plan = new CityPlan(seed, style, mountain);
                city.BuildNow(plan);
                VisualPreview.Shoot(cam, City.Center + Vector3.up * 9f, City.Center + Vector3.forward, "warmup", 60f, 64, 64);
                bool fog = RenderSettings.fog;
                RenderSettings.fog = false;
                VisualPreview.Shoot(cam, City.Center + Vector3.up * 460f, City.Center + Vector3.forward * 0.01f, $"bord_{style}_carte", 45f, 1300, 1300);
                RenderSettings.fog = fog;
                VisualPreview.Shoot(cam, City.Center + new Vector3(-90f, 60f, -110f), City.Center + new Vector3(80f, 5f, 90f), $"bord_{style}_vue", 65f, 1700, 900);
                var kinds = CityBarrier.Kinds(plan);
                foreach (CityBarrier.Kind kind in System.Enum.GetValues(typeof(CityBarrier.Kind)))
                {
                    if (style != CityStyle.Town && kind != CityBarrier.Kind.Fence && kind != CityBarrier.Kind.Road) continue;
                    int i = System.Array.IndexOf(kinds, kind);
                    if (i < 0) { Debug.Log($"[VRFPS] {style} : pas de {kind}"); continue; }
                    Vector2 mid = (plan.Edge.At(i) + plan.Edge.At(i + 1)) * 0.5f, inside = mid - mid.normalized * 9f + new Vector2(-mid.normalized.y, mid.normalized.x) * 3f;
                    Vector3 Up(Vector2 q, float h) => City.Center + new Vector3(q.x, plan.Terrain.Height(q) + h, q.y);
                    VisualPreview.Shoot(cam, Up(inside, 1.7f), Up(mid, 1.9f), $"bord_{style}_{kind}", 75f, 1500, 850);
                }
                long tris = 0; int draws = 0;
                foreach (var f in city.GetComponentsInChildren<MeshFilter>())
                    for (int k = 0; k < f.sharedMesh.subMeshCount; k++) { tris += f.sharedMesh.GetIndexCount(k) / 3; draws++; }
                Debug.Log($"[VRFPS] {style} : {tris} triangles, {draws} dessins en tout");
            }
        }

        public static void Capture()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RangeLighting.Build();
            var cam = VisualPreview.MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            VisualPreview.Shoot(cam, Vector3.up, Vector3.forward, "warmup", 60f, 64, 64);
            File.Delete(".superpowers/shots/warmup.png");

            var trees = TreeAssets.All();
            var row = new GameObject("Rangée");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(row.transform);
            floor.transform.localScale = Vector3.one * 20f;
            floor.GetComponent<Renderer>().sharedMaterial = Materials.Grass;
            for (int i = 0; i < trees.Length; i++) Object.Instantiate(trees[i], new Vector3((i - trees.Length * 0.5f + 0.5f) * 7f, 0f, 0f), Quaternion.identity, row.transform);
            VisualPreview.Shoot(cam, new Vector3(0f, 6f, -48f), new Vector3(0f, 5.5f, 0f), "trees_row", 60f, 2000, 700);
            VisualPreview.Shoot(cam, new Vector3(-31f, 1.7f, -13f), new Vector3(-28f, 5f, 0f), "trees_near", 60f, 1400, 1000);
            Object.DestroyImmediate(row);

            foreach (CityStyle style in System.Enum.GetValues(typeof(CityStyle)))
            {
                var city = Place();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var plan = new CityPlan(4 + (int)style, style);
                long thought = clock.ElapsedMilliseconds;
                city.BuildNow(plan);
                long tris = 0;
                int draws = 0;
                long inside = 0;
                foreach (var f in city.GetComponentsInChildren<MeshFilter>())
                    if (!f.name.StartsWith("Détail")) { draws += f.sharedMesh.subMeshCount; for (int s = 0; s < f.sharedMesh.subMeshCount; s++) { tris += f.sharedMesh.GetIndexCount(s) / 3; if (f.GetComponentInParent<LODGroup>()) inside += f.sharedMesh.GetIndexCount(s) / 3; } }
                Debug.Log($"[VRFPS] {style} : {plan.Buildings.Count} bâtiments, {plan.Props.Count} débris, {plan.Trees.Count} arbres, {tris} triangles (dont {inside} d'intérieur, pas dessinés de loin) et {draws} dessins sans les arbres, " +
                          $"{city.GetComponentsInChildren<Collider>().Length} collisions, plan {thought} ms, tout {clock.ElapsedMilliseconds} ms");
                var c = City.Center;
                RenderSettings.fog = false;
                VisualPreview.Shoot(cam, c + Vector3.up * 430f, c + Vector3.forward * 0.01f, $"city_{style}_map", 40f, 1200, 1200);
                RenderSettings.fog = true;
                VisualPreview.Shoot(cam, c + new Vector3(-120f, 75f, -150f), c + new Vector3(0f, 0f, -20f), $"city_{style}_view", 60f, 1500, 900);
                var spawn = city.Spawn(0);
                VisualPreview.Shoot(cam, spawn.position + Vector3.up * 1.65f, spawn.position + spawn.rotation * new Vector3(0.7f, 1.5f, 5f), $"city_{style}_start", 80f, 1500, 900);
                var b = plan.Buildings[0];
                var door = b.ToCity(new Vector3(3f, 1.65f, -b.Ground.Half.y - 9f)) + c;
                VisualPreview.Shoot(cam, door, b.ToCity(new Vector3(0f, 2.5f, 0f)) + c, $"city_{style}_street", 75f, 1500, 900);
                VisualPreview.Shoot(cam, b.ToCity(new Vector3(-b.Ground.Half.x + 0.8f, 1.65f, -b.Ground.Half.y + 2.2f)) + c, b.ToCity(new Vector3(1f, 1.4f, b.Ground.Half.y)) + c, $"city_{style}_inside", 85f, 1500, 900);
                Object.DestroyImmediate(city.gameObject);
            }
        }
    }
}
