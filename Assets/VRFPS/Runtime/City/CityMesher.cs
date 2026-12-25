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
        /// <summary>Quand dessiner : toujours, de moins de 120 m environ (intérieurs), de moins de 60 m (petits détails, par carrés deux fois plus petits).</summary>
        const int Always = 0, Indoors = 1, Details = 2;
        static float SizeOf(int level) => level == Details ? Block * 0.5f : Block;

        sealed class Batch
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector4> T = new List<Vector4>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> I = new List<int>();
        }

        readonly Dictionary<(int, int, CityMat, int), Batch> _batches = new Dictionary<(int, int, CityMat, int), Batch>();
        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };
        static readonly Vector2[] Corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };

        /// <summary>L'intérieur d'un quartier n'est plus dessiné sous cette part de la hauteur de l'image : environ 120 m à l'œil, bien plus à la lunette.</summary>
        const float IndoorUntil = 0.21f;

        Batch For(Vector3 at, CityMat mat, int level)
        {
            var key = (Mathf.FloorToInt(at.x / SizeOf(level)), Mathf.FloorToInt(at.z / SizeOf(level)), mat, level);
            if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch();
            return b;
        }

        /// <summary>Un seul maillage pour quelques pièces (battant, avion…) : un sous-maillage par matière, dans l'ordre de <paramref name="mats"/>.</summary>
        public static Mesh Bake(string name, IEnumerable<CityPiece> pieces, List<CityMat> mats)
        {
            var one = new CityMesher();
            foreach (var p in pieces) one.Add(new CityPiece(p.Mat, p.Center, p.Size, p.Euler, shape: p.Shape), Vector3.one * 0.001f, Quaternion.identity);
            var mesh = new Mesh { name = name };
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<Vector4>();
            var uv = new List<Vector2>();
            var tris = new List<List<int>>();
            foreach (var pair in one._batches)
            {
                int first = v.Count;
                var b = pair.Value;
                v.AddRange(b.V); n.AddRange(b.N); t.AddRange(b.T); uv.AddRange(b.Uv);
                mats.Add(pair.Key.Item3);
                tris.Add(b.I.ConvertAll(i => i + first));
            }
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTangents(t);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            return mesh;
        }

        /// <summary>Pièce d'un objet posé là ; tout un objet va dans le quartier de son origine.</summary>
        public void Add(in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            if (!piece.Visible) return;
            // Les pièces de rue partent toutes de l'origine : elles se rangent d'après leur propre place.
            var b = For(origin == Vector3.zero ? piece.Center : origin, piece.Mat, piece.Fine ? Details : piece.Indoor ? Indoors : Always);
            var own = Quaternion.Euler(piece.Euler);
            if (piece.Shape == CityShape.Prism) Prism(b, piece, origin, turn);
            else if (piece.Shape == CityShape.Box) Box(b, piece, origin + turn * piece.Center, turn * own);
            else if (piece.Shape == CityShape.Stain || piece.Shape == CityShape.Drip) Veil(b, piece, origin, turn);
            else if (piece.Shape == CityShape.Wheel) Wheel(b, piece, origin + turn * piece.Center, turn * own);
            else Rings(b, piece, origin + turn * piece.Center, turn * own);
        }

        /// <summary>Boîtes resserrées ou biseautées : des tours empilés, puis un couvercle.</summary>
        static void Rings(Batch b, in CityPiece piece, Vector3 center, Quaternion turn)
        {
            var h = piece.Size * 0.5f;
            float cut = Mathf.Min(0.09f, h.y * 0.7f, h.x * 0.4f, h.z * 0.4f);
            Vector3[] rings; // demi-largeur, hauteur, demi-profondeur
            switch (piece.Shape)
            {
                case CityShape.Taper: rings = new[] { new Vector3(h.x, -h.y, h.z), new Vector3(h.x * 0.72f, h.y, h.z * 0.75f) }; break;
                case CityShape.Foot: rings = new[] { new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z * 0.43f) }; break;
                case CityShape.Bevel: rings = new[] { new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y - cut, h.z), new Vector3(h.x - cut, h.y, h.z - cut) }; break;
                default:
                    rings = new[] { new Vector3(h.x - cut, -h.y, h.z - cut), new Vector3(h.x, -h.y + cut, h.z), new Vector3(h.x, h.y - cut, h.z), new Vector3(h.x - cut, h.y, h.z - cut) };
                    break;
            }
            var c = piece.Center;
            void Face(Vector3 normal, Vector3 tangent, bool flat, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                int first = b.V.Count;
                foreach (var p in new[] { p0, p1, p2, p3 })
                    Vertex(b, center + turn * p, turn * normal, turn * tangent, flat ? new Vector2(c.x + p.x, c.z + p.z) : new Vector2(Vector3.Dot(c + p, tangent), c.y + p.y));
                Fan(b, first, 4);
            }
            for (int i = 0; i + 1 < rings.Length; i++)
            {
                Vector3 lo = rings[i], hi = rings[i + 1];
                for (int s = -1; s <= 1; s += 2)
                {
                    Face(new Vector3(s * (hi.y - lo.y), lo.x - hi.x, 0f).normalized, Vector3.forward, false,
                        new Vector3(s * lo.x, lo.y, -lo.z), new Vector3(s * lo.x, lo.y, lo.z), new Vector3(s * hi.x, hi.y, hi.z), new Vector3(s * hi.x, hi.y, -hi.z));
                    Face(new Vector3(0f, lo.z - hi.z, s * (hi.y - lo.y)).normalized, Vector3.right, false,
                        new Vector3(-lo.x, lo.y, s * lo.z), new Vector3(lo.x, lo.y, s * lo.z), new Vector3(hi.x, hi.y, s * hi.z), new Vector3(-hi.x, hi.y, s * hi.z));
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var r = s < 0 ? rings[0] : rings[rings.Length - 1];
                Face(Vector3.up * s, Vector3.right, true, new Vector3(-r.x, r.y, -r.z), new Vector3(r.x, r.y, -r.z), new Vector3(r.x, r.y, r.z), new Vector3(-r.x, r.y, r.z));
            }
        }

        static void Wheel(Batch b, in CityPiece piece, Vector3 center, Quaternion turn)
        {
            const int n = 14;
            var h = piece.Size * 0.5f;
            Vector3 Rim(int i, float z)
            {
                float a = i * 2f * Mathf.PI / n;
                return new Vector3(Mathf.Cos(a) * h.x, Mathf.Sin(a) * h.y, z);
            }
            for (int i = 0; i < n; i++)
            {
                int first = b.V.Count;
                foreach (var (k, z) in new[] { (i, -h.z), (i + 1, -h.z), (i + 1, h.z), (i, h.z) })
                {
                    var p = Rim(k, z);
                    Vertex(b, center + turn * p, turn * new Vector3(p.x, p.y, 0f).normalized, turn * Vector3.forward, new Vector2(z, k * 0.14f));
                }
                Fan(b, first, 4);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                int first = b.V.Count;
                for (int i = 0; i < n; i++)
                {
                    var p = Rim(i, s * h.z);
                    Vertex(b, center + turn * p, turn * (Vector3.forward * s), turn * Vector3.right, new Vector2(p.x, p.y));
                }
                Fan(b, first, n);
            }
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

        /// <summary>Voile : la seule face tournée vers l'extérieur du bâtiment ; u en mètres (4 m par image), v de 0 (sale) à 1 (propre).</summary>
        static void Veil(Batch b, in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            var half = piece.Size * 0.5f;
            int k = piece.Size.x < piece.Size.z ? 0 : 2, u = 2 - k, first = b.V.Count;
            float s = Mathf.Sign(piece.Center[k]);
            foreach (var c in Corners)
            {
                var at = piece.Center + Axes[k] * (s * half[k]) + Axes[u] * (c.x * half[u]) + Vector3.up * (c.y * half.y);
                Vertex(b, origin + turn * at, turn * (Axes[k] * s), turn * Axes[u], new Vector2((at[u] + piece.Center[k]) * 0.25f, (piece.Shape == CityShape.Stain ? c.y : -c.y) * 0.5f + 0.5f));
            }
            Fan(b, first, 4);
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
            var indoors = new Dictionary<(int, int, int), List<Renderer>>();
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
                if (pair.Key.Item3 == CityMat.Grime) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (pair.Key.Item4 != Always)
                {
                    var block = (pair.Key.Item1, pair.Key.Item2, pair.Key.Item4);
                    if (!indoors.TryGetValue(block, out var parts)) indoors[block] = parts = new List<Renderer>();
                    var r = go.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    parts.Add(r);
                }
                yield return go;
            }
            foreach (var pair in indoors)
            {
                var go = new GameObject($"{(pair.Key.Item3 == Details ? "Habillage" : "Intérieurs")} {pair.Key.Item1} {pair.Key.Item2}");
                go.transform.SetParent(parent, false);
                foreach (var r in pair.Value) r.transform.SetParent(go.transform, true);
                var group = go.AddComponent<LODGroup>();
                // Seuil corrigé du réglage de qualité, qui sinon multiplie les distances.
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, IndoorUntil * QualitySettings.lodBias), pair.Value.ToArray()) });
                group.RecalculateBounds();
                group.size = SizeOf(pair.Key.Item3); // même distance pour tous les quartiers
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
