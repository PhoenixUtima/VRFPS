using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>
    /// Fond les pièces de la ville en grands maillages, un par quartier de 50 m et par matière : quelques centaines d'appels de dessin au
    /// lieu de dizaines de milliers. UV en mètres, comme les maillages du stand.
    /// </summary>
    public sealed class CityMesher
    {
        const float Block = 50f;

        sealed class Batch
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector4> T = new List<Vector4>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> I = new List<int>();
        }

        readonly Dictionary<(int, int, CityMat, bool), Batch> _batches = new Dictionary<(int, int, CityMat, bool), Batch>();
        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };
        static readonly Vector2[] Corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };

        /// <summary>L'intérieur d'un quartier n'est plus dessiné sous cette part de la hauteur de l'image : environ 120 m à l'œil, bien plus à la lunette.</summary>
        const float IndoorUntil = 0.21f;

        Batch For(Vector3 at, CityMat mat, bool indoor)
        {
            var key = (Mathf.FloorToInt(at.x / Block), Mathf.FloorToInt(at.z / Block), mat, indoor);
            if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch();
            return b;
        }

        /// <summary>Pièce d'un objet posé là ; tout un objet va dans le quartier de son origine.</summary>
        public void Add(in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            if (!piece.Visible) return;
            var b = For(origin, piece.Mat, piece.Indoor);
            var own = Quaternion.Euler(piece.Euler);
            if (piece.Shape == CityShape.Prism) Prism(b, piece, origin, turn);
            else Box(b, piece, origin + turn * piece.Center, turn * own);
        }

        static void Vertex(Batch b, Vector3 p, Vector3 n, Vector3 t, Vector2 uv)
        {
            b.V.Add(p);
            b.N.Add(n);
            b.T.Add(new Vector4(t.x, t.y, t.z, 1f));
            b.Uv.Add(uv);
        }

        static void Fan(Batch b, int first, int count)
        {
            // Sens d'après la normale : les faces regardent dehors.
            var turn = Vector3.Cross(b.V[first + 1] - b.V[first], b.V[first + 2] - b.V[first]);
            bool keep = Vector3.Dot(turn, b.N[first]) > 0f;
            for (int i = 1; i + 1 < count; i++)
            {
                b.I.Add(first);
                b.I.Add(first + (keep ? i : i + 1));
                b.I.Add(first + (keep ? i + 1 : i));
            }
        }

        static void Box(Batch b, in CityPiece piece, Vector3 center, Quaternion turn)
        {
            var half = piece.Size * 0.5f;
            for (int k = 0; k < 3; k++)
            {
                // Texture debout sur les murs : v suit la hauteur.
                int u = k == 0 ? 2 : 0, v = k == 1 ? 2 : 1;
                var tangent = turn * Axes[u];
                for (int s = -1; s <= 1; s += 2)
                {
                    int first = b.V.Count;
                    var normal = turn * (Axes[k] * s);
                    foreach (var c in Corners)
                    {
                        var local = Axes[k] * (s * half[k]) + Axes[u] * (c.x * half[u]) + Axes[v] * (c.y * half[v]);
                        var at = piece.Center + local;
                        Vertex(b, center + turn * local, normal, tangent, new Vector2(at[u], at[v]));
                    }
                    Fan(b, first, 4);
                }
            }
        }

        static void Prism(Batch b, in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            var h = piece.Size * 0.5f;
            var c = piece.Center;
            void Face(Vector3 normal, Vector3 tangent, Vector2[] uv, params Vector3[] at)
            {
                int first = b.V.Count;
                for (int i = 0; i < at.Length; i++) Vertex(b, origin + turn * (c + at[i]), turn * normal, turn * tangent, uv[i]);
                Fan(b, first, at.Length);
            }
            float slope = Mathf.Sqrt(h.z * h.z + piece.Size.y * piece.Size.y);
            var flat = new[] { new Vector2(-h.x, 0f), new Vector2(h.x, 0f), new Vector2(h.x, slope), new Vector2(-h.x, slope) };
            for (int s = -1; s <= 1; s += 2)
            {
                Face(new Vector3(0f, h.z, s * piece.Size.y).normalized, Vector3.right, flat,
                    new Vector3(-h.x, -h.y, s * h.z), new Vector3(h.x, -h.y, s * h.z), new Vector3(h.x, h.y, 0f), new Vector3(-h.x, h.y, 0f));
                Face(Vector3.right * s, Vector3.forward, new[] { new Vector2(-h.z, 0f), new Vector2(h.z, 0f), new Vector2(0f, piece.Size.y) },
                    new Vector3(s * h.x, -h.y, -h.z), new Vector3(s * h.x, -h.y, h.z), new Vector3(s * h.x, h.y, 0f));
            }
            Face(Vector3.down, Vector3.right, new[] { new Vector2(-h.x, -h.z), new Vector2(h.x, -h.z), new Vector2(h.x, h.z), new Vector2(-h.x, h.z) },
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z));
        }

        /// <summary>Crée les objets affichés, un par quartier et par matière.</summary>
        public IEnumerable<GameObject> Build(Transform parent, Material[] materials, List<Object> owned)
        {
            var indoors = new Dictionary<(int, int), List<Renderer>>();
            foreach (var pair in _batches)
            {
                var b = pair.Value;
                var mesh = new Mesh { name = $"Ville {pair.Key}", indexFormat = b.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(b.V);
                mesh.SetNormals(b.N);
                mesh.SetTangents(b.T);
                mesh.SetUVs(0, b.Uv);
                mesh.SetTriangles(b.I, 0);
                mesh.UploadMeshData(true);
                owned.Add(mesh);
                var go = Show(mesh.name, parent, mesh, materials[(int)pair.Key.Item3]);
                if (pair.Key.Item4)
                {
                    var block = (pair.Key.Item1, pair.Key.Item2);
                    if (!indoors.TryGetValue(block, out var parts)) indoors[block] = parts = new List<Renderer>();
                    var r = go.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    parts.Add(r);
                }
                yield return go;
            }
            foreach (var pair in indoors)
            {
                var go = new GameObject($"Intérieurs {pair.Key}");
                go.transform.SetParent(parent, false);
                foreach (var r in pair.Value) r.transform.SetParent(go.transform, true);
                var group = go.AddComponent<LODGroup>();
                // Seuil corrigé du réglage de qualité, qui sinon multiplie les distances.
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, IndoorUntil * QualitySettings.lodBias), pair.Value.ToArray()) });
                group.RecalculateBounds();
                group.size = Block; // même distance pour tous les quartiers
                yield return go;
            }
        }

        public static GameObject Show(string name, Transform parent, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        // ---------- Collisions ----------

        static Mesh s_wedge;

        /// <summary>Toit à deux pentes de 1 × 1 × 1 m, pour les collisions.</summary>
        static Mesh Wedge()
        {
            if (s_wedge) return s_wedge;
            const float h = 0.5f;
            s_wedge = new Mesh
            {
                name = "Toit",
                vertices = new[] { new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, -h, h), new Vector3(-h, -h, h), new Vector3(-h, h, 0f), new Vector3(h, h, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 4, 1, 1, 4, 5, 3, 2, 5, 3, 5, 4, 0, 3, 4, 1, 5, 2 },
            };
            return s_wedge;
        }

        /// <summary>Objet invisible qui porte les collisions de ces pièces.</summary>
        public static GameObject Collide(string name, Transform parent, IEnumerable<CityPiece> pieces, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            foreach (var p in pieces)
            {
                if (!p.Solid) continue;
                if (p.Euler == Vector3.zero && p.Shape == CityShape.Box)
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = p.Center;
                    box.size = p.Size;
                    continue;
                }
                var part = new GameObject("Pièce").transform;
                part.SetParent(go.transform, false);
                part.localPosition = p.Center;
                part.localRotation = Quaternion.Euler(p.Euler);
                if (p.Shape == CityShape.Box) part.gameObject.AddComponent<BoxCollider>().size = p.Size;
                else
                {
                    part.localScale = p.Size;
                    var hull = part.gameObject.AddComponent<MeshCollider>();
                    hull.convex = true;
                    hull.sharedMesh = Wedge();
                }
            }
            return go;
        }
    }
}
