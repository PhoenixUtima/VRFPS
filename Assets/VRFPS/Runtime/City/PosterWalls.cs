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

        public static IEnumerable<object> Raise(List<Poster> posters, Transform parent, List<Object> owned, Material metal)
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
                var shown = new List<Renderer> { r };
                var lamps = Lamps(pair.Value);
                if (lamps)
                {
                    owned.Add(lamps);
                    var l = CityMesher.Show("Lampes", go.transform, lamps, metal).GetComponent<MeshRenderer>();
                    l.shadowCastingMode = ShadowCastingMode.Off;
                    shown.Add(l);
                }
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, (Desktop.PhoneQuality.On ? UntilOnPhone : Until) * QualitySettings.lodBias), shown.ToArray()) });
                group.RecalculateBounds();
                group.size = Block;
                yield return null;
            }
        }

        /// <summary>Place de l'ampoule dans le repère de l'affiche (z vers la rue), depuis le haut de celle-ci.</summary>
        public static readonly Vector3 Bulb = new Vector3(0f, 0.105f, 0.235f);

        /// <summary>Petite lampe à col : une platine, un bras, un abat-jour penché vers le mur. Null : aucune ici.</summary>
        static Mesh Lamps(List<Poster> posters)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            foreach (var p in posters)
            {
                if (!p.Lamp) continue;
                var turn = Quaternion.Euler(0f, p.Yaw, 0f);
                var top = p.At + Vector3.up * p.Size.y * 0.5f;
                // Six faces, chacune ses sommets : arêtes nettes. a : bout du mur, b : l'autre ; demi-largeurs et demi-hauteurs aux deux bouts.
                void Bar(Vector3 a, Vector3 b, Vector2 at, Vector2 to)
                {
                    var look = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
                    var c = new Vector3[8];
                    for (int i = 0; i < 8; i++)
                    {
                        var h = i < 4 ? at : to;
                        c[i] = top + turn * ((i < 4 ? a : b) + look * new Vector3((i % 4 == 0 || i % 4 == 3 ? -1f : 1f) * h.x, (i % 4 < 2 ? -1f : 1f) * h.y, 0f));
                    }
                    foreach (var f in new[] { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 } })
                    {
                        int first = v.Count;
                        foreach (int i in f) { v.Add(c[i]); uv.Add(new Vector2(c[i].x + c[i].z, c[i].y)); }
                        tris.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                    }
                }
                Bar(new Vector3(0f, 0.10f, 0f), new Vector3(0f, 0.10f, 0.012f), new Vector2(0.030f, 0.045f), new Vector2(0.026f, 0.040f));
                Bar(new Vector3(0f, 0.11f, 0.01f), new Vector3(0f, 0.18f, 0.13f), new Vector2(0.006f, 0.006f), new Vector2(0.006f, 0.006f));
                Bar(new Vector3(0f, 0.18f, 0.125f), new Vector3(0f, 0.165f, 0.245f), new Vector2(0.006f, 0.006f), new Vector2(0.006f, 0.006f));
                Bar(new Vector3(0f, 0.170f, 0.250f), Bulb + new Vector3(0f, 0.008f, 0f), new Vector2(0.115f, 0.016f), new Vector2(0.150f, 0.050f));
            }
            if (v.Count == 0) return null;
            var mesh = new Mesh { name = "Lampes d'affiches" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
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
