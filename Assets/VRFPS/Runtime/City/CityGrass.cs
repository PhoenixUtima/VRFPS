using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Touffes d'herbe basses, par carrés de 25 m dessinés de près seulement. Ni collision ni cachette : elles s'arrêtent au mollet.</summary>
    public static class CityGrass
    {
        const float Block = 25f, Every = 1.05f, Until = 0.26f;

        /// <summary>Places des touffes : hors des rues, des bâtiments et des objets, plus serrées par plaques. Calcul pur, hors de la boucle du jeu.</summary>
        public static List<Vector4> Places(CityPlan plan)
        {
            var rng = new CityRandom(plan.Seed ^ 0x3f7);
            var list = new List<Vector4>();
            float road = CityStreet.HalfRoad + (plan.Paved ? CityStreet.Sidewalk : 0f) + 0.25f;
            const float reach = CityTerrain.HalfSize - 1f;
            // Les obstacles par case de 10 m : chaque touffe n'en regarde que quelques-uns.
            var near = new Dictionary<(int, int), List<Footprint>>();
            void Block_(Footprint f)
            {
                var e = f.Extent + Vector2.one * 0.3f;
                for (int i = Mathf.FloorToInt((f.Center.x - e.x) / 10f); i <= Mathf.FloorToInt((f.Center.x + e.x) / 10f); i++)
                    for (int j = Mathf.FloorToInt((f.Center.y - e.y) / 10f); j <= Mathf.FloorToInt((f.Center.y + e.y) / 10f); j++)
                    {
                        if (!near.TryGetValue((i, j), out var l)) near[(i, j)] = l = new List<Footprint>();
                        l.Add(f);
                    }
            }
            foreach (var b in plan.Buildings) Block_(b.Ground);
            foreach (var b in plan.Beyond.Buildings) Block_(b.Ground);
            foreach (var f in plan.Beyond.Parcels) Block_(f.Ground);
            foreach (var d in plan.Beyond.Drives) Block_(d);
            foreach (var p in plan.Props) Block_(p.Ground);
            foreach (var s in plan.Shelters) Block_(s);
            for (float x = -reach; x < reach; x += Every)
                for (float z = -reach; z < reach; z += Every)
                {
                    var p = new Vector2(x + rng.Range(0f, Every), z + rng.Range(0f, Every));
                    float thick = CityTerrain.Noise(p.x, p.y, 9f, 21);
                    if (!rng.Chance(Mathf.Clamp01(0.5f + thick * 0.7f))) continue;
                    bool free = true;
                    if (plan.StreetEnds(p)) free = !plan.Terrain.Mountain.OnPath(p, 0.3f) && plan.Terrain.Normal(p.x, p.y).y > 0.8f;
                    else foreach (var s in plan.Streets) free &= s.Distance(p) > road;
                    if (free && near.TryGetValue((Mathf.FloorToInt(p.x / 10f), Mathf.FloorToInt(p.y / 10f)), out var around))
                        foreach (var f in around) free &= f.Distance(p) > 0.22f;
                    if (free) list.Add(new Vector4(p.x, plan.Terrain.Height(p.x, p.y), p.y, rng.Range(0.16f, 0.34f)));
                }
            return list;
        }

        const int Side = (int)CityTerrain.HalfSize * 2;

        /// <summary>Mètres carrés où pousse une touffe.</summary>
        public static bool[] Cells(List<Vector4> places)
        {
            var cells = new bool[Side * Side];
            foreach (var p in places)
            {
                int x = Mathf.FloorToInt(p.x) + Side / 2, z = Mathf.FloorToInt(p.z) + Side / 2;
                if (x >= 0 && z >= 0 && x < Side && z < Side) cells[z * Side + x] = true;
            }
            return cells;
        }

        /// <summary>Au moins une touffe sur trois des neuf mètres carrés autour.</summary>
        public static bool Thick(bool[] cells, float x, float z)
        {
            int cx = Mathf.FloorToInt(x) + Side / 2, cz = Mathf.FloorToInt(z) + Side / 2, n = 0;
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cz - 1; j <= cz + 1; j++)
                    if (i >= 0 && j >= 0 && i < Side && j < Side && cells[j * Side + i]) n++;
            return n >= 4;
        }

        public static IEnumerable<GameObject> Build(List<Vector4> places, Transform parent, Material material, List<Object> owned)
        {
            var blocks = new Dictionary<(int, int), List<Vector4>>();
            foreach (var p in places)
            {
                var key = (Mathf.FloorToInt(p.x / Block), Mathf.FloorToInt(p.z / Block));
                if (!blocks.TryGetValue(key, out var l)) blocks[key] = l = new List<Vector4>();
                l.Add(p);
            }
            foreach (var pair in blocks)
            {
                int n = pair.Value.Count * 8;
                var v = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                var tris = new int[pair.Value.Count * 12];
                int i = 0, t = 0;
                foreach (var p in pair.Value)
                {
                    float turn = p.x * 37f + p.z * 91f;
                    for (int k = 0; k < 2; k++)
                    {
                        float a = turn + k * 1.5f, wide = p.w * 1.35f;
                        var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (wide * 0.5f);
                        var foot = new Vector3(p.x, p.y - 0.03f, p.z);
                        var lean = new Vector3(-side.z, 0f, side.x) * 0.3f + Vector3.up * p.w;
                        v[i] = foot - side; v[i + 1] = foot + side; v[i + 2] = foot + side + lean; v[i + 3] = foot - side + lean;
                        uv[i] = Vector2.zero; uv[i + 1] = Vector2.right; uv[i + 2] = Vector2.one; uv[i + 3] = Vector2.up;
                        for (int c = 0; c < 4; c++) normals[i + c] = Vector3.up; // éclairée comme le sol
                        foreach (int c in new[] { 0, 2, 1, 0, 3, 2 }) tris[t++] = i + c;
                        i += 4;
                    }
                }
                var mesh = new Mesh { name = $"Herbe {pair.Key}", vertices = v, normals = normals, uv = uv, triangles = tris };
                mesh.UploadMeshData(false); // relu par Burn
                owned.Add(mesh);
                var go = CityMesher.Show(mesh.name, parent, mesh, material);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, Until * QualitySettings.lodBias), new Renderer[] { r }) });
                group.RecalculateBounds();
                group.size = Block;
                yield return go;
            }
        }

        /// <summary>Plus d'herbe à moins de <paramref name="round"/> mètres de là (monde) : elle a brûlé.</summary>
        public static void Burn(Transform city, Vector3 at, float round)
        {
            var v = new List<Vector3>();
            foreach (var f in city.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.name.StartsWith("Herbe") || !f.sharedMesh) continue;
                var o = f.transform.InverseTransformPoint(at);
                if (f.sharedMesh.bounds.SqrDistance(o) > round * round) continue;
                f.sharedMesh.GetVertices(v);
                for (int i = 0; i + 7 < v.Count; i += 8)
                {
                    var foot = (v[i] + v[i + 1]) * 0.5f;
                    if (new Vector2(foot.x - o.x, foot.z - o.z).sqrMagnitude > round * round) continue;
                    for (int k = 0; k < 8; k++) v[i + k] = foot;
                }
                f.sharedMesh.SetVertices(v);
            }
        }
    }
}
