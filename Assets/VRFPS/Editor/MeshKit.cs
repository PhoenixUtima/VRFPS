using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Petit générateur de maillages : boîte à chanfreins, révolution (cylindres, tubes, cônes),
    /// profil extrudé à chanfreins. Les pièces s'ajoutent dans des sous-maillages (un par matériau) ;
    /// les chanfreins peuvent aller dans un sous-maillage à part (bords usés).
    /// UV en mètres : le matériau fixe la taille de la tuile de texture.
    /// Les triangles sont orientés d'après les normales des sommets.
    /// </summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<List<int>> _sub = new List<List<int>>();

        /// <summary>Repère courant (rotation + translation) appliqué aux pièces ajoutées.</summary>
        public Matrix4x4 M = Matrix4x4.identity;

        public int Triangles
        {
            get { int t = 0; foreach (var s in _sub) t += s.Count / 3; return t; }
        }

        public bool Empty => _v.Count == 0;

        List<int> Sub(int i)
        {
            while (_sub.Count <= i) _sub.Add(new List<int>());
            return _sub[i];
        }

        // ---------- Primitives de base ----------

        /// <summary>Sommet au repère courant ; uv explicite (en mètres).</summary>
        public int V(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(M.MultiplyPoint3x4(p));
            _n.Add(TN(n));
            _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>Sommet au repère courant ; uv par projection plane selon l'axe dominant de la normale.</summary>
        public int VP(Vector3 p, Vector3 n)
        {
            var wp = M.MultiplyPoint3x4(p);
            var wn = TN(n);
            _v.Add(wp);
            _n.Add(wn);
            _uv.Add(Planar(wp, wn));
            return _v.Count - 1;
        }

        Matrix4x4 _nmFor = Matrix4x4.identity, _nm = Matrix4x4.identity;

        /// <summary>Normale transformée (inverse transposée : juste même avec une échelle non uniforme).</summary>
        Vector3 TN(Vector3 n)
        {
            if (M != _nmFor) { _nmFor = M; _nm = M.inverse.transpose; }
            return _nm.MultiplyVector(n).normalized;
        }

        static Vector2 Planar(Vector3 p, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z * Mathf.Sign(n.x), p.y);
            if (ay >= az) return new Vector2(p.x, p.z * Mathf.Sign(n.y));
            return new Vector2(-p.x * Mathf.Sign(n.z), p.y);
        }

        /// <summary>Triangle orienté pour que sa face avant suive les normales de ses sommets.</summary>
        public void Tri(int sub, int a, int b, int c)
        {
            var g = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (g.sqrMagnitude < 1e-16f) return;
            var s = _n[a] + _n[b] + _n[c];
            var list = Sub(sub);
            list.Add(a);
            if (Vector3.Dot(g, s) >= 0f) { list.Add(b); list.Add(c); }
            else { list.Add(c); list.Add(b); }
        }

        public void Quad(int sub, int a, int b, int c, int d)
        {
            Tri(sub, a, b, c);
            Tri(sub, a, c, d);
        }

        /// <summary>Retire les triangles que ce test désigne (trois sommets, en place) ; combien.</summary>
        public int Cut(int sub, System.Func<Vector3, Vector3, Vector3, bool> gone)
        {
            var list = Sub(sub);
            int cut = 0;
            for (int t = list.Count - 3; t >= 0; t -= 3)
                if (gone(_v[list[t]], _v[list[t + 1]], _v[list[t + 2]])) { list.RemoveRange(t, 3); cut++; }
            return cut;
        }

        /// <summary>Face plane convexe (polygone en éventail), normale imposée.</summary>
        public void Face(int sub, Vector3 n, params Vector3[] pts)
        {
            int first = VP(pts[0], n);
            int prev = VP(pts[1], n);
            for (int i = 2; i < pts.Length; i++)
            {
                int cur = VP(pts[i], n);
                Tri(sub, first, prev, cur);
                prev = cur;
            }
        }

        /// <summary>Exécute body dans le repère courant décalé (centre, rotation).</summary>
        public void At(Vector3 pos, Quaternion rot, System.Action body)
        {
            var keep = M;
            M = M * Matrix4x4.TRS(pos, Q(rot), Vector3.one);
            body();
            M = keep;
        }

        public void At(Vector3 pos, System.Action body) => At(pos, Quaternion.identity, body);

        /// <summary>Comme At, avec une échelle (pièces ovales).</summary>
        public void At(Vector3 pos, Quaternion rot, Vector3 scale, System.Action body)
        {
            var keep = M;
            M = M * Matrix4x4.TRS(pos, Q(rot), scale);
            body();
            M = keep;
        }

        // ---------- Boîte à chanfreins ----------

        /// <summary>Boîte centrée, chanfrein c sur toutes les arêtes (faces 45° et coins triangulaires).</summary>
        public void Box(int sub, Vector3 center, Vector3 size, float c, Quaternion rot = default, int edgeSub = -1)
        {
            rot = Q(rot);
            if (edgeSub < 0) edgeSub = sub;
            var h = size * 0.5f;
            c = Mathf.Min(c, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            At(center, rot, () =>
            {
                if (c <= 1e-5f)
                {
                    for (int k = 0; k < 3; k++)
                    for (int s = -1; s <= 1; s += 2)
                        Face(sub, Axis(k) * s, BoxFace(h, k, s, 0f));
                    return;
                }
                for (int k = 0; k < 3; k++)
                for (int s = -1; s <= 1; s += 2)
                    Face(sub, Axis(k) * s, BoxFace(h, k, s, c));
                // Arêtes : faces à 45° entre deux faces voisines.
                for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                {
                    int k = 3 - i - j;
                    for (int si = -1; si <= 1; si += 2)
                    for (int sj = -1; sj <= 1; sj += 2)
                    {
                        var n = (Axis(i) * si + Axis(j) * sj).normalized;
                        Vector3 P(float a, float b, float kk) => Axis(i) * a + Axis(j) * b + Axis(k) * kk;
                        float hk = Comp(h, k) - c;
                        Face(edgeSub, n,
                            P(si * Comp(h, i), sj * (Comp(h, j) - c), -hk),
                            P(si * Comp(h, i), sj * (Comp(h, j) - c), hk),
                            P(si * (Comp(h, i) - c), sj * Comp(h, j), hk),
                            P(si * (Comp(h, i) - c), sj * Comp(h, j), -hk));
                    }
                }
                // Coins.
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var n = new Vector3(sx, sy, sz).normalized;
                    Face(edgeSub, n,
                        new Vector3(sx * h.x, sy * (h.y - c), sz * (h.z - c)),
                        new Vector3(sx * (h.x - c), sy * h.y, sz * (h.z - c)),
                        new Vector3(sx * (h.x - c), sy * (h.y - c), sz * h.z));
                }
            });
        }

        /// <summary>Le quaternion par défaut (0,0,0,0) devient l'identité.</summary>
        static Quaternion Q(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        static Vector3 Axis(int k) => k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward;
        static float Comp(Vector3 v, int k) => k == 0 ? v.x : k == 1 ? v.y : v.z;

        static Vector3[] BoxFace(Vector3 h, int k, int s, float c)
        {
            int i = (k + 1) % 3, j = (k + 2) % 3;
            float a = Comp(h, i) - c, b = Comp(h, j) - c;
            var o = Axis(k) * (s * Comp(h, k));
            return new[]
            {
                o + Axis(i) * -a + Axis(j) * -b,
                o + Axis(i) * a + Axis(j) * -b,
                o + Axis(i) * a + Axis(j) * b,
                o + Axis(i) * -a + Axis(j) * b,
            };
        }

        // ---------- Révolution ----------

        /// <summary>
        /// Surface de révolution autour de l'axe +Z local (à partir de pos, tourné par rot).
        /// profile : points (z, rayon), parcourus de l'arrière vers l'avant pour une surface extérieure
        /// (de l'avant vers l'arrière pour un alésage). Un point de rayon 0 ferme la pièce.
        /// Arêtes vives au-delà de smoothDeg. ridges/ridgeDepth : moletage (rayon modulé).
        /// </summary>
        public void Lathe(int sub, Vector3 pos, Quaternion rot, IList<Vector2> profile, int seg = 24,
            float smoothDeg = 40f, int ridges = 0, float ridgeDepth = 0f)
        {
            rot = Q(rot);
            int m = profile.Count;
            var segN = new Vector2[m - 1]; // normale (nz, nr) de chaque segment
            for (int j = 0; j < m - 1; j++)
            {
                var d = profile[j + 1] - profile[j];
                segN[j] = new Vector2(-d.y, d.x).normalized;
            }
            float rRef = 0f;
            foreach (var p in profile) rRef = Mathf.Max(rRef, p.y);
            At(pos, rot, () =>
            {
                float arc = 0f;
                for (int j = 0; j < m - 1; j++)
                {
                    float len = Vector2.Distance(profile[j], profile[j + 1]);
                    if (len < 1e-7f) continue;
                    var nA = EndNormal(segN, j, true, smoothDeg);
                    var nB = EndNormal(segN, j, false, smoothDeg);
                    int baseA = _v.Count;
                    for (int i = 0; i <= seg; i++) Ring(profile[j], nA, i, seg, rRef, arc, ridges, ridgeDepth);
                    int baseB = _v.Count;
                    for (int i = 0; i <= seg; i++) Ring(profile[j + 1], nB, i, seg, rRef, arc + len, ridges, ridgeDepth);
                    for (int i = 0; i < seg; i++)
                        Quad(sub, baseA + i, baseA + i + 1, baseB + i + 1, baseB + i);
                    arc += len;
                }
            });
        }

        public void Lathe(int sub, Vector3 pos, IList<Vector2> profile, int seg = 24, float smoothDeg = 40f) =>
            Lathe(sub, pos, Quaternion.identity, profile, seg, smoothDeg);

        static Vector2 EndNormal(Vector2[] segN, int j, bool start, float smoothDeg)
        {
            int other = start ? j - 1 : j + 1;
            if (other < 0 || other >= segN.Length) return segN[j];
            if (Vector2.Angle(segN[j], segN[other]) > smoothDeg) return segN[j];
            return (segN[j] + segN[other]).normalized;
        }

        void Ring(Vector2 p, Vector2 n, int i, int seg, float rRef, float arc, int ridges, float depth)
        {
            // Couture en bas (-Y), là où elle se voit le moins.
            float t = -Mathf.PI * 0.5f + 2f * Mathf.PI * i / seg;
            float r = p.y;
            var radial = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
            var normal = new Vector3(radial.x * n.y, radial.y * n.y, n.x);
            if (ridges > 0 && r > 0f)
            {
                float w = 0.5f + 0.5f * Mathf.Cos(ridges * t);
                float dr = r * depth * 0.5f * ridges * Mathf.Sin(ridges * t); // dérivée du rayon / angle
                r *= 1f - depth * w;
                var tangent = new Vector3(-radial.y, radial.x, 0f);
                normal = (normal - tangent * (dr / Mathf.Max(r, 1e-4f)) * n.y).normalized;
            }
            V(new Vector3(radial.x * r, radial.y * r, p.x), normal, new Vector2(rRef * 2f * Mathf.PI * i / seg, arc));
        }

        /// <summary>Cylindre plein le long de +Z (de z0 à z1), arêtes chanfreinées de c.</summary>
        public void Cylinder(int sub, Vector3 pos, Quaternion rot, float r, float z0, float z1, float c = 0f, int seg = 24)
        {
            c = Mathf.Min(c, r * 0.5f, (z1 - z0) * 0.45f);
            var p = c > 0f
                ? new[] { new Vector2(z0, 0f), new Vector2(z0, r - c), new Vector2(z0 + c, r), new Vector2(z1 - c, r), new Vector2(z1, r - c), new Vector2(z1, 0f) }
                : new[] { new Vector2(z0, 0f), new Vector2(z0, r), new Vector2(z1, r), new Vector2(z1, 0f) };
            Lathe(sub, pos, rot, p, seg, 30f);
        }

        /// <summary>Tube (rayons extérieur et intérieur) le long de +Z, extrémités chanfreinées.</summary>
        public void Tube(int sub, Vector3 pos, Quaternion rot, float r, float rIn, float z0, float z1, float c = 0f, int seg = 24)
        {
            c = Mathf.Min(c, (r - rIn) * 0.45f, (z1 - z0) * 0.45f);
            var p = new List<Vector2>
            {
                new Vector2(z0, rIn), new Vector2(z0, r - c), new Vector2(z0 + c, r),
                new Vector2(z1 - c, r), new Vector2(z1, r - c), new Vector2(z1, rIn),
                new Vector2(z0, rIn),
            };
            if (c <= 0f) { p.RemoveAt(4); p.RemoveAt(2); }
            Lathe(sub, pos, rot, p, seg, 30f);
        }

        // ---------- Profil extrudé ----------

        /// <summary>
        /// Profil 2D (z, y) extrudé le long de X entre x0 et x1, arêtes latérales chanfreinées de c.
        /// Le profil peut être concave (pas de trou). Les chanfreins vont dans edgeSub (bords usés).
        /// Les parois sont lissées entre deux segments dont l'angle est inférieur à smoothDeg.
        /// </summary>
        public void Extrude(int sub, IList<Vector2> profile, float x0, float x1, float c = 0f, int edgeSub = -1, float smoothDeg = 35f)
        {
            if (edgeSub < 0) edgeSub = sub;
            var p = new List<Vector2>(profile);
            Clean(p);
            if (SignedArea(p) < 0f) p.Reverse();
            int n = p.Count;
            if (n < 3) return;
            c = Mathf.Min(c, (x1 - x0) * 0.45f);

            var en = new Vector2[n]; // normale extérieure de l'arête i (p[i] → p[i+1])
            for (int i = 0; i < n; i++)
            {
                var d = p[(i + 1) % n] - p[i];
                en[i] = new Vector2(d.y, -d.x).normalized;
            }
            // Profil rentré de c (onglets) pour les faces d'extrémité. Si le chanfrein dépasse un arrondi
            // du profil, le profil rentré se croiserait : on réduit alors le chanfrein.
            var inset = new List<Vector2>(n);
            List<int> tris = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                inset.Clear();
                for (int i = 0; i < n; i++)
                {
                    var a = en[(i + n - 1) % n];
                    var b = en[i];
                    var mdir = (a + b).normalized;
                    float cos = Mathf.Max(0.35f, Vector2.Dot(mdir, b));
                    inset.Add(p[i] - mdir * (c / cos));
                }
                bool ok = true;
                for (int i = 0; i < n && ok; i++)
                    ok = Vector2.Dot(inset[(i + 1) % n] - inset[i], p[(i + 1) % n] - p[i]) > 0f;
                if (ok)
                {
                    tris = Triangulate(c > 0f ? inset : p);
                    if (Covers(tris, c > 0f ? inset : p)) break;
                }
                if (c <= 0f) break;
                c = attempt < 8 ? c * 0.7f : 0f;
            }
            if (tris == null || !Covers(tris, c > 0f ? inset : p))
            {
                tris = Triangulate(c > 0f ? inset : p);
                Debug.LogWarning($"[VRFPS] MeshKit.Extrude : triangulation incomplète ({tris.Count / 3}/{n - 2})");
            }
            bool Smooth(int i) => Vector2.Angle(en[(i + n - 1) % n], en[i]) < smoothDeg; // au sommet i
            Vector2 Nrm(int vert, int edge) => Smooth(vert) ? (en[(vert + n - 1) % n] + en[vert]).normalized : en[edge];
            Vector3 N3(Vector2 nv, float x) => new Vector3(x, nv.y, nv.x);
            Vector3 P3(Vector2 q, float x) => new Vector3(x, q.y, q.x);

            float s = 0f;
            float xa = x0 + c, xb = x1 - c;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float len = Vector2.Distance(p[i], p[j]);
                var ni = Nrm(i, i);
                var nj = Nrm(j, i);
                // Paroi.
                Quad(sub,
                    V(P3(p[i], xa), N3(ni, 0f), new Vector2(s, xa)),
                    V(P3(p[j], xa), N3(nj, 0f), new Vector2(s + len, xa)),
                    V(P3(p[j], xb), N3(nj, 0f), new Vector2(s + len, xb)),
                    V(P3(p[i], xb), N3(ni, 0f), new Vector2(s, xb)));
                if (c > 0f)
                {
                    // Chanfreins des deux côtés.
                    var bi = N3(ni, 1f).normalized;
                    var bj = N3(nj, 1f).normalized;
                    Quad(edgeSub,
                        V(P3(p[i], xb), bi, new Vector2(s, xb)),
                        V(P3(p[j], xb), bj, new Vector2(s + len, xb)),
                        V(P3(inset[j], x1), bj, new Vector2(s + len, x1)),
                        V(P3(inset[i], x1), bi, new Vector2(s, x1)));
                    bi = N3(ni, -1f).normalized;
                    bj = N3(nj, -1f).normalized;
                    Quad(edgeSub,
                        V(P3(p[i], xa), bi, new Vector2(s, xa)),
                        V(P3(p[j], xa), bj, new Vector2(s + len, xa)),
                        V(P3(inset[j], x0), bj, new Vector2(s + len, x0)),
                        V(P3(inset[i], x0), bi, new Vector2(s, x0)));
                }
                s += len;
            }
            // Faces d'extrémité.
            var cap = c > 0f ? inset : p;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? x0 : x1;
                var nrm = side == 0 ? Vector3.left : Vector3.right;
                int b0 = _v.Count;
                foreach (var q in cap) VP(P3(q, x), nrm);
                for (int t = 0; t < tris.Count; t += 3) Tri(sub, b0 + tris[t], b0 + tris[t + 1], b0 + tris[t + 2]);
            }
        }

        static void Clean(List<Vector2> p)
        {
            for (int i = p.Count - 1; i >= 0 && p.Count > 3; i--)
                if (Vector2.Distance(p[i], p[(i + 1) % p.Count]) < 1e-6f) p.RemoveAt(i);
        }

        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var q = p[i]; var r = p[(i + 1) % p.Count];
                a += q.x * r.y - r.x * q.y;
            }
            return a * 0.5f;
        }

        /// <summary>Triangulation par oreilles d'un polygone simple orienté dans le sens direct.</summary>
        public static List<int> Triangulate(IList<Vector2> p)
        {
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            var res = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    var a = p[ia]; var b = p[ib]; var c = p[ic];
                    if (Cross(b - a, c - b) <= 1e-12f) continue; // sommet rentrant
                    bool inside = false;
                    foreach (int o in idx)
                    {
                        if (o == ia || o == ib || o == ic) continue;
                        if (InTri(p[o], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(ia); res.Add(ib); res.Add(ic);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (clipped) continue;
                // Pas d'oreille : on retire un sommet aligné (il est sur une arête, sans surface), sinon on s'arrête.
                int flat = -1;
                for (int k = 0; k < idx.Count && flat < 0; k++)
                {
                    var a = p[idx[(k + idx.Count - 1) % idx.Count]]; var b = p[idx[k]]; var c = p[idx[(k + 1) % idx.Count]];
                    if (Mathf.Abs(Cross(b - a, c - b)) <= 1e-12f) flat = k;
                }
                if (flat < 0) break;
                idx.RemoveAt(flat);
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Vrai si les triangles couvrent la surface du polygone (à 0,5 % près).</summary>
        static bool Covers(List<int> tris, IList<Vector2> poly)
        {
            float sum = 0f;
            for (int t = 0; t < tris.Count; t += 3)
                sum += Mathf.Abs(Cross(poly[tris[t + 1]] - poly[tris[t]], poly[tris[t + 2]] - poly[tris[t]])) * 0.5f;
            float area = Mathf.Abs(SignedArea(poly));
            return area > 0f && Mathf.Abs(sum - area) <= area * 0.005f;
        }

        static bool InTri(Vector2 q, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(b - a, q - a) >= 0f && Cross(c - b, q - b) >= 0f && Cross(a - c, q - c) >= 0f;

        // ---------- Sortie ----------

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = _sub.Count;
            for (int i = 0; i < _sub.Count; i++) mesh.SetTriangles(_sub[i], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>Enregistre le maillage en asset ; s'il existe, son contenu est remplacé (même GUID).</summary>
        public static Mesh Save(Mesh mesh, string path)
        {
            if (BlenderModels.TryLoad(path, out var made, out _)) { Object.DestroyImmediate(mesh); return made; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = Path.GetFileNameWithoutExtension(path); existing.UploadMeshData(false); // sinon la carte graphique garde l'ancien découpage
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            mesh.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Crée l'objet (MeshFilter + MeshRenderer) avec un sous-maillage par matériau ; les sous-maillages
        /// vides sont retirés avec leur matériau.
        /// </summary>
        public GameObject Build(string name, Transform parent, string assetPath, IList<Material> mats, bool castShadows = true)
        {
            if (BlenderModels.TryLoad(assetPath, out var made, out var look))
            {
                var o = new GameObject(name);
                if (parent) o.transform.SetParent(parent, false);
                o.AddComponent<MeshFilter>().sharedMesh = made;
                var draw = o.AddComponent<MeshRenderer>();
                draw.sharedMaterials = look ? new[] { look } : BlenderModels.Pick(assetPath, mats);
                draw.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return o;
            }
            // Retire les sous-maillages vides.
            var keptMats = new List<Material>();
            var keptSubs = new List<List<int>>();
            for (int i = 0; i < _sub.Count && i < mats.Count; i++)
                if (_sub[i].Count > 0) { keptMats.Add(mats[i]); keptSubs.Add(_sub[i]); }
            _sub.Clear();
            _sub.AddRange(keptSubs);

            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            var mesh = Save(ToMesh(name), assetPath);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = keptMats.ToArray();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }

    /// <summary>Aides pour écrire des profils 2D (z, y) : coins arrondis, arcs, bandes le long d'un chemin.</summary>
    public static class Profile
    {
        /// <summary>Polygone dont chaque point (z, y, rayon) a son coin arrondi au rayon donné.</summary>
        public static List<Vector2> Fillet(int seg, params Vector3[] pts)
        {
            var res = new List<Vector2>();
            int n = pts.Length;
            for (int i = 0; i < n; i++)
            {
                var p = (Vector2)pts[i];
                float r = pts[i].z;
                var a = (Vector2)pts[(i + n - 1) % n];
                var b = (Vector2)pts[(i + 1) % n];
                if (r <= 0f) { res.Add(p); continue; }
                var u1 = (a - p).normalized;
                var u2 = (b - p).normalized;
                float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(u1, u2), -1f, 1f));
                if (ang < 1e-3f || ang > Mathf.PI - 1e-3f) { res.Add(p); continue; }
                float half = ang * 0.5f;
                float t = r / Mathf.Tan(half);
                float tMax = 0.48f * Mathf.Min(Vector2.Distance(a, p), Vector2.Distance(b, p));
                if (t > tMax) { t = tMax; r = t * Mathf.Tan(half); }
                var s1 = p + u1 * t;
                var s2 = p + u2 * t;
                var center = p + (u1 + u2).normalized * (r / Mathf.Sin(half));
                float f1 = Mathf.Atan2(s1.y - center.y, s1.x - center.x);
                float f2 = Mathf.Atan2(s2.y - center.y, s2.x - center.x);
                float d = Mathf.DeltaAngle(f1 * Mathf.Rad2Deg, f2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int k = 0; k <= seg; k++)
                {
                    float f = f1 + d * k / seg;
                    res.Add(center + new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * r);
                }
            }
            return res;
        }

        public static List<Vector2> Fillet(params Vector3[] pts) => Fillet(4, pts);

        /// <summary>Rectangle aux coins arrondis.</summary>
        public static List<Vector2> RoundRect(float z0, float y0, float z1, float y1, float r, int seg = 4) =>
            Fillet(seg, new Vector3(z0, y0, r), new Vector3(z1, y0, r), new Vector3(z1, y1, r), new Vector3(z0, y1, r));

        /// <summary>
        /// Bande d'épaisseur t le long d'un chemin ouvert (pontet, levier) : polygone fermé
        /// (bord extérieur puis bord intérieur à l'envers).
        /// </summary>
        public static List<Vector2> Band(IList<Vector2> path, float t)
        {
            int n = path.Count;
            var left = new List<Vector2>();
            var right = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                Vector2 d;
                if (i == 0) d = path[1] - path[0];
                else if (i == n - 1) d = path[n - 1] - path[n - 2];
                else d = (path[i + 1] - path[i]).normalized + (path[i] - path[i - 1]).normalized;
                d.Normalize();
                var nrm = new Vector2(-d.y, d.x);
                float scale = 1f;
                if (i > 0 && i < n - 1)
                {
                    var e = (path[i + 1] - path[i]).normalized;
                    scale = 1f / Mathf.Max(0.4f, Vector2.Dot(nrm, new Vector2(-e.y, e.x)));
                }
                left.Add(path[i] + nrm * (t * 0.5f * scale));
                right.Add(path[i] - nrm * (t * 0.5f * scale));
            }
            right.Reverse();
            left.AddRange(right);
            return left;
        }

        /// <summary>Points d'un arc de cercle (z, y), angles en degrés.</summary>
        public static List<Vector2> Arc(Vector2 center, float r, float fromDeg, float toDeg, int seg)
        {
            var res = new List<Vector2>();
            for (int k = 0; k <= seg; k++)
            {
                float f = Mathf.Lerp(fromDeg, toDeg, (float)k / seg) * Mathf.Deg2Rad;
                res.Add(center + new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * r);
            }
            return res;
        }
    }
}
