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
        /// <summary>Quand dessiner : toujours, de moins de 120 m environ (intérieurs), de moins de 60 m (petits détails du dehors, et des
        /// pièces ; par carrés deux fois plus petits).</summary>
        const int Always = 0, Indoors = 1, Details = 2, Rooms = 3, Trims = 4, Shade = 5;
        static float SizeOf(int level) => level == Details || level == Rooms ? Block * 0.5f : Block;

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
        const float IndoorUntil = 0.21f, DetailUntil = 0.28f, DetailOnPhone = 0.45f; // petits détails du dehors : 45 m, 28 sur téléphone

        Batch For(Vector3 at, CityMat mat, int level)
        {
            var key = (Mathf.FloorToInt(at.x / SizeOf(level)), Mathf.FloorToInt(at.z / SizeOf(level)), mat, level);
            if (!_batches.TryGetValue(key, out var b)) _batches[key] = b = new Batch();
            return b;
        }

        /// <summary>Un seul maillage pour quelques pièces (battant, avion…) : un sous-maillage par matière, dans l'ordre de <paramref name="mats"/>.</summary>
        public static Mesh Bake(string name, IEnumerable<CityPiece> pieces, List<CityMat> mats)
        {
            var one = new CityMesher { _asDrawn = true };
            foreach (var p in pieces) one.Add(new CityPiece(p.Mat, p.Center, p.Size, p.Euler, shape: p.Shape, part: p.Part, second: p.Second, mirror: p.Mirror), Vector3.one * 0.001f, Quaternion.identity);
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

        /// <summary>Petits objets : leurs boîtes restent des boîtes.</summary>
        bool _asDrawn;

        /// <summary>Modèle de Blender qui remplace une boîte de la ville, d'après sa matière et sa forme. <paramref name="inset"/> : de loin, on garde la boîte,
        /// plus petite d'autant (cachée dans le modèle de près) ; 0 : le modèle se voit de partout.</summary>
        static CityPart Stand(in CityPiece p, out int count, out bool quarter, out float inset)
        {
            var s = p.Size;
            count = 1;
            quarter = false;
            inset = 0f;
            int Along(float each) => Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(s.x, s.z) / each));
            bool tumbled = !p.Indoor && p.Euler.x != 0f && p.Euler.z != 0f;
            switch (p.Mat)
            {
                case CityMat.Sandbag when p.Shape == CityShape.Pillow: quarter = s.z > s.x; count = Along(0.62f); inset = 0.1f; return CityPart.Bag;
                case CityMat.Sandbag when p.Shape == CityShape.Bevel: inset = 0.16f; return CityPart.Gabion;
                case CityMat.Concrete when p.Shape == CityShape.Foot: count = Along(2f); return CityPart.Block;
                case CityMat.Concrete when p.Shape == CityShape.Bevel && s.y > 2f: inset = 0.05f; return CityPart.TWall;
                case CityMat.Concrete when p.Indoor && Mathf.Abs(s.y - 0.28f) < 0.001f && s.x < 0.35f: return CityPart.Step;
                case CityMat.Hay when p.Shape == CityShape.Box && s.y > 0.8f && s.x > 1f: inset = 0.16f; return CityPart.Bale;
                case CityMat.Bark when s.x > 2f && !p.Indoor: inset = 0.24f; return CityPart.Trunk;
                case CityMat.Rubble when p.Shape == CityShape.Taper:
                case CityMat.Rubble when tumbled:
                case CityMat.Brick when tumbled:
                case CityMat.Concrete when tumbled: return Mathf.RoundToInt(p.Center.x * 100f) % 2 == 0 ? CityPart.Stone : CityPart.Stone2;
                case CityMat.MetalRust when s.y > 1.3f && s.x < 0.2f && s.z < 0.2f: return CityPart.Beam;
                case CityMat.MetalGreen when Mathf.Abs(s.y - 1f) < 0.001f && Mathf.Min(s.x, s.z) < 0.07f: quarter = s.z > s.x; count = Along(1.6f); return CityPart.Guard;
                case CityMat.Wood when p.Shape == CityShape.Box && !p.Fine && Mathf.Min(s.x, s.y, s.z) > 0.05f: return CityPart.Board;
                case CityMat.Planks when p.Shape == CityShape.Box && !p.Fine && Mathf.Min(s.x, s.y, s.z) > 0.05f: return CityPart.Board;
                default: return CityPart.None;
            }
        }

        /// <summary>Pièce d'un objet posé là ; tout un objet va dans le quartier de son origine.</summary>
        public void Add(in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            if (!piece.Visible)
            {
                // Rampe sous les marches : on ne la voit pas, elle fait l'ombre de l'escalier.
                if (piece.Indoor && !_asDrawn)
                {
                    var lean = Quaternion.Euler(piece.Euler);
                    var under = new CityPiece(piece.Mat, piece.Center + lean * Vector3.down * 0.13f, new Vector3(piece.Size.x, 0.05f, piece.Size.z), piece.Euler);
                    Box(For(origin == Vector3.zero ? piece.Center : origin, piece.Mat, Shade), under, origin + turn * under.Center, turn * lean);
                }
                return;
            }
            if (!_asDrawn && piece.Shape != CityShape.Kit && Stand(piece, out int count, out bool quarter, out float inset) is var part && part != CityPart.None && CityKit.Find(part) != null)
            {
                var way = Quaternion.Euler(piece.Euler);
                var s = quarter ? new Vector3(piece.Size.z, piece.Size.y, piece.Size.x) : piece.Size;
                var along = way * (quarter ? Vector3.forward : Vector3.right);
                var turned = quarter ? (way * Quaternion.Euler(0f, 90f, 0f)).eulerAngles : piece.Euler;
                s.x /= count;
                for (int i = 0; i < count; i++)
                    Add(new CityPiece(piece.Mat, piece.Center + along * ((i - (count - 1) * 0.5f) * s.x), s, turned, shape: CityShape.Kit, indoor: piece.Indoor, fine: piece.Fine || inset > 0f, part: part, second: piece.Mat,
                        mirror: (Mathf.RoundToInt(piece.Center.z * 100f) + i) % 2 == 0), origin, turn);
                if (inset == 0f) return;
                AddShape(new CityPiece(piece.Mat, piece.Center, Vector3.Max(piece.Size - Vector3.one * inset, piece.Size * 0.3f), piece.Euler, shape: piece.Shape, indoor: piece.Indoor), origin, turn);
                return;
            }
            AddShape(piece, origin, turn);
        }

        void AddShape(in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            // Les pièces de rue partent toutes de l'origine : elles se rangent d'après leur propre place.
            var place = origin == Vector3.zero ? piece.Center : origin;
            int level = piece.Fine ? Details : !piece.Indoor ? Always : piece.Shape == CityShape.Kit && piece.Part != CityPart.Step && piece.Part != CityPart.Guard ? Rooms : Indoors;
            var own = Quaternion.Euler(piece.Euler);
            if (piece.Shape == CityShape.Kit && CityKit.Find(piece.Part) is CityKit.Entry e)
            {
                if (level == Always && !_asDrawn)
                {
                    // Reliefs collés au mur ou au trottoir : toujours là, sans ombre. Objets détaillés : une forme simple de loin et pour l'ombre, le modèle de près.
                    if (Flush(piece.Part)) level = Trims;
                    else if (Simple(piece, out var plain))
                    {
                        AddShape(plain, origin, turn);
                        if (FarOnly) return;
                        level = Details;
                    }
                }
                foreach (var sub in e.Subs) Model(For(place, sub.Slot == CityKit.First ? piece.Mat : sub.Slot == CityKit.Second ? piece.Second : (CityMat)(sub.Slot - CityKit.Fixed), level), e, sub, piece, origin, turn, own);
                return;
            }
            var b = For(place, piece.Mat, level);
            if (piece.Shape == CityShape.Prism) Prism(b, piece, origin, turn);
            else if (piece.Shape == CityShape.Box || piece.Shape == CityShape.Kit) Box(b, piece, origin + turn * piece.Center, turn * own);
            else if (piece.Shape == CityShape.Stain || piece.Shape == CityShape.Drip) Veil(b, piece, origin, turn);
            else if (piece.Shape == CityShape.Peel) Peel(b, piece, origin, turn);
            else if (piece.Shape == CityShape.Wheel) Wheel(b, piece, origin + turn * piece.Center, turn * own);
            else Rings(b, piece, origin + turn * piece.Center, turn * own);
        }

        /// <summary>Décor au-delà des barrages : jamais vu de près.</summary>
        public bool FarOnly;

        static bool Flush(CityPart p) => p == CityPart.Kerb || p == CityPart.Course || p == CityPart.Coping || p == CityPart.Skirt;

        static bool Fallen(CityPart p) => p == CityPart.Masonry || p == CityPart.Masonry2 || p == CityPart.Slab;

        /// <summary>Forme simple qui tient dans le modèle.</summary>
        static bool Simple(in CityPiece p, out CityPiece plain)
        {
            Vector3 size = Vector3.one, shift = Vector3.zero;
            var shape = CityShape.Box;
            switch (p.Part)
            {
                case CityPart.Beam: size = new Vector3(0.5f, 0.98f, 0.8f); break;
                case CityPart.Block: size = new Vector3(0.96f, 0.92f, 0.86f); shift.y = -0.03f; shape = CityShape.Foot; break;
                case CityPart.Chimney: size = new Vector3(0.72f, 0.8f, 0.7f); shift.y = -0.1f; break;
                case CityPart.Antenna: size = new Vector3(0.03f, 0.98f, 0.06f); break;
                case CityPart.Guard: size = new Vector3(0.98f, 0.04f, 0.5f); shift.y = 0.47f; break;
                case CityPart.Dish: size = new Vector3(0.55f, 0.55f, 0.12f); break;
                case CityPart.Crate: size = Vector3.one * 0.9f; break;
                default: plain = default; return false;
            }
            var own = Quaternion.Euler(p.Euler);
            plain = new CityPiece(p.Mat, p.Center + own * Vector3.Scale(shift, p.Size), Vector3.Scale(size, p.Size), p.Euler, solid: false, shape: shape, indoor: p.Indoor);
            return true;
        }

        /// <summary>Pièce modelée, étirée à sa taille ; textures posées comme sur les boîtes, en mètres.</summary>
        static void Model(Batch b, CityKit.Entry e, CityKit.Sub sub, in CityPiece piece, Vector3 origin, Quaternion turn, Quaternion own)
        {
            int first = b.V.Count;
            Vector3 size = piece.Size, model = e.Size, margin = e.Margin;
            bool fallen = Fallen(piece.Part);
            for (int i = 0; i < sub.V.Length; i++)
            {
                Vector3 v = sub.V[i], n = sub.N[i];
                v = new Vector3(CityKit.Stretch(v.x, model.x, margin.x, size.x), CityKit.Stretch(v.y, model.y, margin.y, size.y), CityKit.Stretch(v.z, model.z, margin.z, size.z));
                if (piece.Mirror) { v.x = -v.x; n.x = -n.x; }
                var at = piece.Center + own * v;
                // Quart de tour des façades de côté : l'axe de la facette tourne avec la pièce.
                if (fallen)
                {
                    // Morceau tombé : ses rangs de briques sont tombés avec lui.
                    int a = sub.Axis[i], along = a == 0 ? 2 : 0;
                    Vertex(b, origin + turn * at, turn * (own * n), turn * (own * Axes[along]), new Vector2(v[along], v[a == 1 ? 2 : 1]));
                    continue;
                }
                var way = own * Axes[sub.Axis[i]];
                float x = Mathf.Abs(way.x), y = Mathf.Abs(way.y), z = Mathf.Abs(way.z);
                int k = x > y && x > z ? 0 : y > z ? 1 : 2, u = k == 0 ? 2 : 0;
                Vertex(b, origin + turn * at, turn * (own * n), turn * Axes[u], new Vector2(at[u], at[k == 1 ? 2 : 1]));
            }
            for (int i = 0; i < sub.I.Length; i += 3)
            {
                b.I.Add(first + sub.I[i]);
                b.I.Add(first + sub.I[i + (piece.Mirror ? 2 : 1)]);
                b.I.Add(first + sub.I[i + (piece.Mirror ? 1 : 2)]);
            }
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

        /// <summary>Plaque d'enduit tombé : un rectangle, son image rognée comme lui.</summary>
        static void Peel(Batch b, in CityPiece piece, Vector3 origin, Quaternion turn)
        {
            var half = piece.Size * 0.5f;
            int k = piece.Size.x < piece.Size.z ? 0 : 2, u = 2 - k, first = b.V.Count;
            float s = Mathf.Sign(piece.Center[k]) * (piece.Indoor ? -1f : 1f), way = Mathf.Sign(piece.Uv.z - piece.Uv.x);
            foreach (var c in Corners)
                Vertex(b, origin + turn * (piece.Center + Axes[k] * (s * half[k]) + Axes[u] * (c.x * half[u]) + Vector3.up * (c.y * half.y)), turn * (Axes[k] * s), turn * (Axes[u] * way),
                    new Vector2(c.x < 0f ? piece.Uv.x : piece.Uv.z, c.y < 0f ? piece.Uv.y : piece.Uv.w));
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
                if (pair.Key.Item3 == CityMat.Grime || pair.Key.Item3 == CityMat.Peel || pair.Key.Item4 == Trims) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (pair.Key.Item4 != Always && pair.Key.Item4 != Trims)
                {
                    var block = (pair.Key.Item1, pair.Key.Item2, pair.Key.Item4);
                    if (!indoors.TryGetValue(block, out var parts)) indoors[block] = parts = new List<Renderer>();
                    var r = go.GetComponent<MeshRenderer>();
                    // Cloisons, escaliers : le soleil d'une fenêtre ne les traverse pas.
                    r.shadowCastingMode = pair.Key.Item4 == Shade ? ShadowCastingMode.ShadowsOnly : pair.Key.Item4 == Indoors && pair.Key.Item3 == CityMat.PlasterGrey ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    parts.Add(r);
                }
                yield return go;
            }
            foreach (var pair in indoors)
            {
                var go = new GameObject($"{(pair.Key.Item3 == Details ? "Habillage" : pair.Key.Item3 == Rooms ? "Pièces" : "Intérieurs")} {pair.Key.Item1} {pair.Key.Item2}");
                go.transform.SetParent(parent, false);
                foreach (var r in pair.Value) r.transform.SetParent(go.transform, true);
                var group = go.AddComponent<LODGroup>();
                // Seuil corrigé du réglage de qualité, qui sinon multiplie les distances.
                group.SetLODs(new[] { new LOD(Mathf.Min(0.95f, (pair.Key.Item3 != Details ? IndoorUntil : Desktop.PhoneQuality.On ? DetailOnPhone : DetailUntil) * QualitySettings.lodBias), pair.Value.ToArray()) });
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
                if (p.Euler == Vector3.zero && (p.Shape == CityShape.Box || p.Shape == CityShape.Kit))
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = p.Center;
                    box.size = p.Size;
                    ThinWalls.Note(box, p);
                    continue;
                }
                var part = new GameObject("Pièce").transform;
                part.SetParent(go.transform, false);
                part.localPosition = p.Center;
                part.localRotation = Quaternion.Euler(p.Euler);
                if (p.Shape == CityShape.Box || p.Shape == CityShape.Kit) 
                {
                    var box = part.gameObject.AddComponent<BoxCollider>();
                    box.size = p.Size;
                    ThinWalls.Note(box, p);
                }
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
