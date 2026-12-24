using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Sol affiché : terrain (herbe, chaussée, trottoir) en 25 morceaux, et campagne au-delà du talus.</summary>
    public static class CityGround
    {
        const int Side = 5, Per = CityTerrain.Cells / Side;
        enum Cover { Grass, Road, Sidewalk, Path, Rock }

        static Cover At(CityPlan plan, float x, float z)
        {
            var p = new Vector2(x, z);
            var cover = Cover.Grass;
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > CityTerrain.HalfSize - CityTerrain.BermTop - CityTerrain.BermSlope) return cover; // la rue s'arrête au talus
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
            yield return Outskirts(parent, materials[0], owned);
        }

        /// <summary>Prairie vue des étages, du pied du talus aux collines ; sans collision, personne n'y va.</summary>
        static GameObject Outskirts(Transform parent, Material grass, List<Object> owned)
        {
            const float step = 24f, inner = 132f;
            const int half = 21;
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int j = -half; j <= half; j++)
                for (int i = -half; i <= half; i++) v.Add(new Vector3(i * step, -3f + 5f * CityTerrain.Noise(i * step, j * step, 130f, 5), j * step));
            int n = half * 2 + 1;
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i;
                    var far = v[a] + new Vector3(step, 0f, step);
                    if (Mathf.Max(Mathf.Abs(v[a].x), Mathf.Abs(far.x)) <= inner && Mathf.Max(Mathf.Abs(v[a].z), Mathf.Abs(far.z)) <= inner) continue;
                    // Sous la ville : enfoncé, pour ne pas percer un creux du terrain.
                    tris.AddRange(new[] { a, a + n + 1, a + 1, a, a + n, a + n + 1 });
                }
            for (int k = 0; k < v.Count; k++)
                if (Mathf.Max(Mathf.Abs(v[k].x), Mathf.Abs(v[k].z)) < CityTerrain.HalfSize) v[k] += Vector3.down * 25f;
            var uv = new List<Vector2>();
            foreach (var p in v) uv.Add(new Vector2(p.x, p.z));
            var mesh = new Mesh { name = "Campagne" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var go = CityMesher.Show(mesh.name, parent, mesh, grass);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
