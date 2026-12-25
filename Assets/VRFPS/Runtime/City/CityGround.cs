using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Sol affiché : terrain (herbe, chaussée, trottoir) en 25 morceaux, et campagne au-delà des barrages.</summary>
    public static class CityGround
    {
        const int Side = 5, Per = CityTerrain.Cells / Side;
        enum Cover { Grass, Road, Sidewalk, Path, Rock }

        static Cover At(CityPlan plan, float x, float z)
        {
            var p = new Vector2(x, z);
            var cover = Cover.Grass;
            foreach (var s in plan.Streets)
            {
                float d = s.Distance(p);
                if (d < CityStreet.HalfRoad) return Cover.Road;
                if (plan.Paved && d < CityStreet.HalfRoad + CityStreet.Sidewalk) cover = Cover.Sidewalk;
            }
            return cover;
        }

        /// <summary>Bords de la montagne en un point du sol : négatif sur le chemin ; négatif sur le rocher.</summary>
        static Vector2 Edges(CityPlan plan, Vector3 at, Vector3 normal)
        {
            var p = new Vector2(at.x, at.z);
            float ragged = CityTerrain.Noise(at.x, at.z, 3.1f, 71) - 0.5f;
            return new Vector2(plan.Terrain.Mountain.PathEdge(p) + ragged * 0.7f, (normal.y - 0.79f) * 8f + ragged * 0.5f);
        }

        /// <summary>
        /// Triangles d'un morceau de montagne, coupés le long du bord du chemin puis de celui du rocher : une matière par carré ferait des dents de scie.
        /// </summary>
        sealed class Cutter
        {
            public List<Vector3> V;
            public List<Vector3> Normals;
            public List<Vector2> Edge;
            public List<int>[] Tris;
            readonly Dictionary<(int, int, int), int> _cuts = new Dictionary<(int, int, int), int>();

            /// <summary>Point de l'arête où ce bord vaut zéro, le même pour les deux triangles qui la partagent.</summary>
            int Cut(int a, int b, int which)
            {
                if (a > b) (a, b) = (b, a);
                if (_cuts.TryGetValue((a, b, which), out int k)) return k;
                float fa = Edge[a][which], fb = Edge[b][which], t = fa / (fa - fb);
                k = V.Count;
                V.Add(Vector3.Lerp(V[a], V[b], t));
                Normals.Add(Vector3.Lerp(Normals[a], Normals[b], t).normalized);
                Edge.Add(Vector2.Lerp(Edge[a], Edge[b], t));
                _cuts[(a, b, which)] = k;
                return k;
            }

            public void Add(int a, int b, int c, int which = 0)
            {
                if (which > 1) { Put(Cover.Grass, a, b, c); return; }
                bool ia = Edge[a][which] < 0f, ib = Edge[b][which] < 0f, ic = Edge[c][which] < 0f;
                var cover = which == 0 ? Cover.Path : Cover.Rock;
                if (ia && ib && ic) { Put(cover, a, b, c); return; }
                if (!ia && !ib && !ic) { Add(a, b, c, which + 1); return; }
                // Le sommet seul de son côté en premier.
                if (ib != ia && ib != ic) (a, b, c, ia) = (b, c, a, ib);
                else if (ic != ia && ic != ib) (a, b, c, ia) = (c, a, b, ic);
                int ab = Cut(a, b, which), ac = Cut(a, c, which);
                Side(ia, cover, which, a, ab, ac);
                Side(!ia, cover, which, ab, b, c);
                Side(!ia, cover, which, ab, c, ac);
            }

            void Side(bool inside, Cover cover, int which, int a, int b, int c)
            {
                if (inside) Put(cover, a, b, c);
                else Add(a, b, c, which + 1);
            }

            void Put(Cover cover, int a, int b, int c) => Tris[(int)cover].AddRange(new[] { a, b, c });
        }

        /// <param name="materials">Herbe, chaussée, trottoir, chemin de montagne, rocher.</param>
        public static IEnumerable<GameObject> Build(CityPlan plan, Transform parent, Material[] materials, List<Object> owned)
        {
            var t = plan.Terrain;
            for (int cz = 0; cz < Side; cz++)
                for (int cx = 0; cx < Side; cx++)
                {
                    int n = Per + 1;
                    var v = new Vector3[n * n];
                    var normals = new Vector3[n * n];
                    var tangents = new Vector4[n * n];
                    var uv = new Vector2[n * n];
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < n; i++)
                        {
                            float x = CityTerrain.Coord(cx * Per + i), z = CityTerrain.Coord(cz * Per + j);
                            int k = j * n + i;
                            v[k] = new Vector3(x, t.At(cx * Per + i, cz * Per + j), z);
                            normals[k] = t.Normal(x, z);
                            tangents[k] = new Vector4(1f, 0f, 0f, 1f);
                            uv[k] = new Vector2(x, z);
                        }
                    var tris = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
                    Cutter cutter = null;
                    for (int j = 0; j < Per; j++)
                        for (int i = 0; i < Per; i++)
                        {
                            int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                            float half = CityTerrain.Step * 0.5f;
                            // Même diagonale que CityTerrain.Height.
                            if (plan.StreetEnds(new Vector2(v[a].x + half, v[a].z + half)))
                            {
                                if (cutter == null)
                                {
                                    var edge = new List<Vector2>(v.Length);
                                    for (int k = 0; k < v.Length; k++) edge.Add(Edges(plan, v[k], normals[k]));
                                    cutter = new Cutter { V = new List<Vector3>(v), Normals = new List<Vector3>(normals), Edge = edge, Tris = tris };
                                }
                                cutter.Add(a, d, b);
                                cutter.Add(a, c, d);
                                continue;
                            }
                            tris[(int)At(plan, v[a].x + half, v[a].z + half)].AddRange(new[] { a, d, b, a, c, d });
                        }
                    if (cutter != null)
                    {
                        v = cutter.V.ToArray();
                        normals = cutter.Normals.ToArray();
                        tangents = new Vector4[v.Length];
                        uv = new Vector2[v.Length];
                        for (int k = 0; k < v.Length; k++) { tangents[k] = new Vector4(1f, 0f, 0f, 1f); uv[k] = new Vector2(v[k].x, v[k].z); }
                    }
                    var mesh = new Mesh { name = $"Sol {cx} {cz}", vertices = v, normals = normals, tangents = tangents, uv = uv };
                    var used = new List<Material>();
                    var filled = new List<List<int>>();
                    for (int s = 0; s < tris.Length; s++)
                        if (tris[s].Count > 0) { used.Add(materials[s]); filled.Add(tris[s]); }
                    mesh.subMeshCount = filled.Count;
                    for (int s = 0; s < filled.Count; s++) mesh.SetTriangles(filled[s], s);
                    owned.Add(mesh);
                    var go = CityMesher.Show(mesh.name, parent, mesh, used.ToArray());
                    go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    yield return go;
                }
            yield return Outskirts(plan, parent, materials, owned);
            yield return Roads(plan, parent, materials[1], owned);
            yield return Mountains(plan, parent, materials, owned);
        }

        static GameObject Far(string name, Transform parent, List<Vector3> v, List<Object> owned, Material[] mats, params List<int>[] tris)
        {
            var uv = new List<Vector2>(v.Count);
            foreach (var p in v) uv.Add(new Vector2(p.x, p.z));
            var mesh = new Mesh { name = name, subMeshCount = tris.Length };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            for (int s = 0; s < tris.Length; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var go = CityMesher.Show(name, parent, mesh, mats);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Prairies et champs, du bord du terrain aux montagnes ; sans collision, personne n'y va. Le premier anneau suit le terrain point par point.</summary>
        static GameObject Outskirts(CityPlan plan, Transform parent, Material[] materials, List<Object> owned)
        {
            var v = new List<Vector3>();
            List<int> grass = new List<int>(), field = new List<int>();
            int rings = CityBeyond.Rings.Length, n = CityBeyond.Around;
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < n; i++)
                {
                    var p = CityBeyond.Border(i) * CityBeyond.Rings[k];
                    v.Add(new Vector3(p.x, plan.Beyond.RingHeight(k, i), p.y));
                }
            for (int k = 0; k + 1 < rings; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, a = k * n + i, b = k * n + j, c = a + n, d = b + n;
                    (plan.Beyond.Field(k, i) ? field : grass).AddRange(new[] { a, b, d, a, d, c });
                }
            return Far("Campagne", parent, v, owned, new[] { materials[0], materials[3] }, grass, field);
        }

        /// <summary>Les rues continuent dans la campagne et s'y perdent.</summary>
        static GameObject Roads(CityPlan plan, Transform parent, Material road, List<Object> owned)
        {
            const float until = 520f;
            var v = new List<Vector3>();
            var tris = new List<int>();
            foreach (var s in plan.Streets)
                foreach (float side in new[] { -1f, 1f })
                {
                    if (plan.StreetEnds(s.Point(side * (CityTerrain.HalfSize - 8f), 0f))) continue;
                    int first = v.Count, rows = 0;
                    for (float t = CityTerrain.HalfSize - 0.5f; t < until; t += t < 240f ? 3f : 12f, rows++)
                        for (int k = -1; k <= 1; k++)
                        {
                            var p = s.Point(side * t, k * CityStreet.HalfRoad);
                            v.Add(new Vector3(p.x, plan.Beyond.Height(p) + Mathf.Lerp(0.02f, 0.5f, (t - 150f) / 350f), p.y));
                        }
                    for (int r = 0; r + 1 < rows; r++)
                        for (int k = 0; k < 2; k++)
                        {
                            int a = first + r * 3 + k, b = a + 1, c = a + 3, d = c + 1;
                            bool up = Vector3.Cross(v[c] - v[a], v[b] - v[a]).y > 0f;
                            tris.AddRange(up ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c });
                        }
                }
            return Far("Routes au loin", parent, v, owned, new[] { road }, tris);
        }

        /// <summary>Montagnes tout autour, bleuies par la brume : la roche en haut, l'herbe en bas.</summary>
        static GameObject Mountains(CityPlan plan, Transform parent, Material[] materials, List<Object> owned)
        {
            const int around = 220, deep = 14;
            const float near = 430f, far = 1050f;
            int seed = (plan.Seed & 0xffff) + 31;
            float Noise(float a, float r, float size, int s)
            {
                // Sur un cercle : aucun raccord visible après un tour.
                return CityTerrain.Noise(Mathf.Cos(a) * 640f + r * 0.35f, Mathf.Sin(a) * 640f + r * 0.2f, size, seed + s);
            }
            var v = new List<Vector3>();
            for (int j = 0; j <= deep; j++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * 2f * Mathf.PI / around, t = j / (float)deep, r = Mathf.Lerp(near, far, t);
                    float ridge = 1f - Mathf.Abs(Noise(a, r, 210f, 0) * 2f - 1f), tall = 0.35f + 0.9f * Noise(a, 0f, 420f, 1);
                    float h = 235f * tall * Mathf.Pow(t, 1.25f) * (0.45f + 0.55f * ridge) + (Noise(a, r, 75f, 2) - 0.5f) * 46f * Mathf.Clamp01(t * 3f);
                    v.Add(new Vector3(Mathf.Cos(a) * r, h - 9f, Mathf.Sin(a) * r));
                }
            List<int> grass = new List<int>(), rock = new List<int>();
            for (int j = 0; j < deep; j++)
                for (int i = 0; i < around; i++)
                {
                    int k = (i + 1) % around, a = j * around + i, b = j * around + k, c = a + around, d = b + around;
                    foreach (var tri in new[] { new[] { a, b, d }, new[] { a, d, c } })
                    {
                        var n = Vector3.Cross(v[tri[1]] - v[tri[0]], v[tri[2]] - v[tri[0]]);
                        if (n.y < 0f) { (tri[1], tri[2]) = (tri[2], tri[1]); n = -n; }
                        float high = (v[tri[0]].y + v[tri[1]].y + v[tri[2]].y) / 3f;
                        (high > 95f || n.normalized.y < 0.8f && high > 35f ? rock : grass).AddRange(tri);
                    }
                }
            return Far("Montagnes", parent, v, owned, new[] { materials[0], materials[4] }, grass, rock);
        }
    }
}
