using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Affiches de la ville (<see cref="CityPosters"/>) : une seule matière et une seule image ; un maillage par quartier, dessiné seulement d'assez près.</summary>
    public static class PosterWalls
    {
        const float Block = 25f, Off = 0.006f, Until = 0.24f, UntilOnPhone = 0.42f;
        const int Across = 4, Up = 5;

        public static IEnumerable<object> Raise(List<Poster> posters, Transform parent, List<Object> owned)
        {
            var look = Resources.Load<Material>("VRFPS/Posters");
            if (!look || posters.Count == 0) yield break;
            var blocks = new Dictionary<Vector2Int, List<Poster>>();
            foreach (var p in posters)
            {
                var key = new Vector2Int(Mathf.FloorToInt(p.At.x / Block), Mathf.FloorToInt(p.At.z / Block));
                if (!blocks.TryGetValue(key, out var l)) blocks[key] = l = new List<Poster>();
                l.Add(p);
            }
            foreach (var pair in blocks)
            {
                var mesh = Make(pair.Value);
                owned.Add(mesh);
                var go = CityMesher.Show($"Affiches {pair.Key.x} {pair.Key.y}", parent, mesh, look);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, (Desktop.PhoneQuality.On ? UntilOnPhone : Until) * QualitySettings.lodBias), new Renderer[] { r }) });
                group.RecalculateBounds();
                group.size = Block;
                yield return null;
            }
        }

        public static Mesh Make(List<Poster> posters)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            foreach (var p in posters)
            {
                var size = p.Size;
                var rect = CityPosters.RectOf(p.Number);
                var turn = Quaternion.Euler(0f, p.Yaw, 0f) * Quaternion.Euler(0f, 0f, p.Roll);
                bool flat = CityPosters.Plate(p.Number) || p.Layer == 2;
                // Papier : un coin ou deux qui se décollent, toujours les mêmes pour une même affiche.
                int seed = CityDetail.SeedOf(new Vector2(p.At.x, p.At.z)) & 0xffff;
                float curl = flat ? 0f : 0.012f + 0.03f * (seed % 7) / 6f;
                int corner = seed / 7 % 4;
                int first = v.Count;
                for (int j = 0; j < Up; j++)
                    for (int i = 0; i < Across; i++)
                    {
                        float x = i / (Across - 1f), y = j / (Up - 1f);
                        float cx = corner % 2 == 0 ? x : 1f - x, cy = corner / 2 == 0 ? y : 1f - y;
                        float lift = curl * Mathf.Pow(Mathf.Clamp01(1f - (cx + cy) * 1.4f), 2f);
                        // Vu de face, la droite de l'image est du côté −x de ce repère.
                        v.Add(p.At + turn * new Vector3((0.5f - x) * size.x, (y - 0.5f) * size.y, Off * (1 + p.Layer) + lift));
                        n.Add(turn * new Vector3(lift * 6f * (corner % 2 == 0 ? -1f : 1f), 0f, 1f).normalized);
                        uv.Add(new Vector2(rect.x + rect.width * x, rect.y + rect.height * y));
                    }
                for (int j = 0; j < Up - 1; j++)
                    for (int i = 0; i < Across - 1; i++)
                    {
                        int a = first + j * Across + i;
                        tris.Add(a); tris.Add(a + Across); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(a + Across); tris.Add(a + Across + 1);
                    }
            }
            var mesh = new Mesh { name = "Affiches", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
