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
                    case CityMat.PlasterCream: return Materials.Textured("CityCream", "Plaster", 4f, Bright(0.78f, 0.72f, 0.6f));
                    case CityMat.PlasterOchre: return Materials.Textured("CityOchre", "Plaster", 4f, Bright(0.7f, 0.55f, 0.38f));
                    case CityMat.PlasterGrey: return Materials.Textured("CityGrey", "Plaster", 4f, Bright(0.52f, 0.54f, 0.56f));
                    case CityMat.Brick: return Materials.Textured("CityBrick", "Brick", 1f, Bright(0.8f, 0.78f, 0.76f));
                    case CityMat.Concrete: return Materials.Concrete;
                    case CityMat.Roof: return Materials.Textured("CityRoof", "Tiles", 2f, Bright(0.72f, 0.68f, 0.66f));
                    case CityMat.Wood: return Materials.Wood;
                    case CityMat.MetalGreen: return Materials.SteelGreen;
                    case CityMat.MetalRust: return Materials.Textured("CityRust", "PaintedSteel", 1.5f, Bright(0.42f, 0.24f, 0.17f), "White");
                    case CityMat.MetalWhite: return Materials.Textured("CityMetal", "PaintedSteel", 1.5f, Bright(0.5f, 0.55f, 0.6f), "White");
                    case CityMat.Rubble: return Materials.Gravel;
                    case CityMat.Sandbag: return Materials.Sandbag;
                    case CityMat.Hay: return Materials.Textured("CityHay", "Burlap", 0.8f, Bright(0.72f, 0.6f, 0.34f));
                    default: return Materials.Bark;
                }
            }
            var all = new List<Material>();
            foreach (CityMat m in System.Enum.GetValues(typeof(CityMat))) all.Add(Of(m));
            return all.ToArray();
        }

        /// <summary>Objet réseau « Ville » de la scène de jeu : vide tant qu'aucune partie ne la demande.</summary>
        public static City Place()
        {
            var go = new GameObject("City");
            go.AddComponent<NetworkObject>();
            var city = go.AddComponent<City>();
            city.Materials = PieceMaterials();
            city.GroundMaterials = new[] { Materials.Textured("CityGrass", "GrassDry", 9f, Bright(0.8f, 0.84f, 0.74f)), Materials.Textured("CityRoad", "Asphalt", 4f, Color.white), Materials.Concrete, Materials.Dirt };
            city.Trees = TreeAssets.All();
            return city;
        }

        // ---------- Captures ----------

        /// <summary>Arbres côte à côte, puis quatre villes : vue du ciel, vue oblique et à hauteur d'homme. Écrit dans .superpowers/shots.</summary>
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
