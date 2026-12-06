using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Player.Hands
{
    /// <summary>
    /// Maillage du gant tactique, construit une seule fois par côté (cache) : paume arrondie, manchette,
    /// phalanges en capsules effilées à normales lisses, renforts plus clairs (jointures, dos de la main,
    /// dessus des premières phalanges). Chaque pièce est liée rigidement à son os ; les calottes sphériques
    /// centrées sur les articulations gardent les jointures fermées quelle que soit la flexion.
    /// UV : moitié gauche de la texture = tissu, moitié droite = renfort.
    /// </summary>
    public static class GloveMeshBuilder
    {
        static Mesh _right, _left;

        public static Mesh Get(HandSide side)
        {
            if (side == HandSide.Right) return _right ? _right : _right = Build(HandSide.Right);
            return _left ? _left : _left = Build(HandSide.Left);
        }

        struct Ring
        {
            public float Z, Ax, By;
            public Ring(float z, float ax, float by) { Z = z; Ax = ax; By = by; }
        }

        sealed class Data
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<BoneWeight> W = new List<BoneWeight>();
            public readonly List<int> T = new List<int>();
        }

        const int SegmentSides = 10;

        public static Mesh Build(HandSide side)
        {
            var bones = HandSkeleton.Get(HandSide.Right);
            var bind = HandSkeleton.BindToRoot(HandSide.Right);
            var d = new Data();

            // --- Paume (pavé arrondi, plus étroit au poignet) ---
            var palm = bind[HandSkeleton.Palm];
            Loft(d, PalmRings(), 18, 0.62f, palm, HandSkeleton.Palm, false);
            // Manchette et sangle.
            Loft(d, Rounded(-0.090f, -0.046f, 0.0245f, 0.0335f, 10, 4f, 0.97f), 16, 0.9f, palm, HandSkeleton.Palm, false);
            Loft(d, Rounded(-0.074f, -0.058f, 0.0262f, 0.0352f, 6, 6f, 1f), 16, 0.9f, palm, HandSkeleton.Palm, true);
            // Renfort du dos de la main (plaque bombée) et protège-jointures.
            Loft(d, Rounded(-0.040f, 0.028f, 0.0045f, 0.029f, 8, 2.2f, 0.92f), 12, 0.8f,
                palm * Matrix4x4.Translate(new Vector3(0.0128f, 0.0015f, 0f)), HandSkeleton.Palm, true);
            Loft(d, Rounded(-0.037f, 0.037f, 0.0062f, 0.0115f, 10, 5f, 1f), 10, 0.85f,
                palm * Matrix4x4.TRS(new Vector3(0.0105f, 0.0005f, 0.0385f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one),
                HandSkeleton.Palm, true);

            // --- Doigts et pouce ---
            for (int i = 1; i < HandSkeleton.BoneCount; i++)
            {
                var b = bones[i];
                Loft(d, Capsule(b.Length, b.R0, b.R1), SegmentSides, 1f, bind[i], i, false);
                bool proximal = i == HandSkeleton.ThumbMcp || (i >= 4 && (i - 4) % 3 == 0);
                if (proximal)
                {
                    // Coussinet sur le dessus de la première phalange.
                    float len = b.Length - 0.016f;
                    Loft(d, Rounded(0f, len, b.R0 * 0.32f, b.R0 * 0.62f, 6, 2.5f, 1f), 8, 0.9f,
                        bind[i] * Matrix4x4.Translate(new Vector3(0f, b.R0 * 0.78f, 0.006f)) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f)),
                        i, true);
                }
            }

            var mesh = new Mesh { name = side == HandSide.Right ? "Gant_Droit" : "Gant_Gauche" };
            if (side == HandSide.Left) MirrorData(d);
            mesh.SetVertices(d.V);
            mesh.SetNormals(d.N);
            mesh.SetUVs(0, d.UV);
            mesh.SetTriangles(d.T, 0);
            mesh.boneWeights = d.W.ToArray();
            var sideBind = HandSkeleton.BindToRoot(side);
            var bindposes = new Matrix4x4[HandSkeleton.BoneCount];
            for (int i = 0; i < bindposes.Length; i++) bindposes[i] = sideBind[i].inverse;
            mesh.bindposes = bindposes;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(false);
            return mesh;
        }

        public static int TriangleCount(Mesh m) => m.triangles.Length / 3;

        static void MirrorData(Data d)
        {
            for (int i = 0; i < d.V.Count; i++)
            {
                var v = d.V[i]; d.V[i] = new Vector3(-v.x, v.y, v.z);
                var n = d.N[i]; d.N[i] = new Vector3(-n.x, n.y, n.z);
            }
            for (int i = 0; i < d.T.Count; i += 3) (d.T[i + 1], d.T[i + 2]) = (d.T[i + 2], d.T[i + 1]);
        }

        // ---------- Profils ----------

        static Ring[] PalmRings()
        {
            const int n = 14;
            const float z0 = -0.054f, z1 = 0.048f;
            var r = new Ring[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float end = Mathf.Pow(1f - Mathf.Pow(Mathf.Abs(2f * t - 1f), 3.2f), 1f / 3.2f);
                float width = Mathf.Lerp(0.034f, 0.0425f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.6f)));
                float thick = Mathf.Lerp(0.0165f, 0.0140f, t);
                r[i] = new Ring(Mathf.Lerp(z0, z1, t), thick * end, width * end);
            }
            return r;
        }

        /// <summary>Volume allongé de z0 à z1, extrémités arrondies (exposant p : plus grand = plus plat).</summary>
        static Ring[] Rounded(float z0, float z1, float ax, float by, int n, float p, float taper)
        {
            var r = new Ring[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float end = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(2f * t - 1f), p)), 1f / p);
                float k = Mathf.Lerp(1f, taper, t) * end;
                r[i] = new Ring(Mathf.Lerp(z0, z1, t), ax * k, by * k);
            }
            return r;
        }

        /// <summary>Capsule effilée de 0 à L : calottes centrées sur les articulations, taille un peu creusée (jointures marquées).</summary>
        static Ring[] Capsule(float len, float r0, float r1)
        {
            const int cap = 3, body = 3;
            var r = new List<Ring>();
            for (int i = 0; i <= cap; i++)
            {
                float a = Mathf.PI * 0.5f * (1f - i / (float)cap); // 90° → 0°
                r.Add(new Ring(-r0 * Mathf.Sin(a), r0 * Mathf.Cos(a), r0 * Mathf.Cos(a)));
            }
            for (int i = 1; i < body; i++)
            {
                float t = i / (float)body;
                float rad = Mathf.Lerp(r0, r1, t) * (1f - 0.07f * Mathf.Sin(Mathf.PI * t));
                r.Add(new Ring(len * t, rad, rad));
            }
            for (int i = 0; i <= cap; i++)
            {
                float a = Mathf.PI * 0.5f * (i / (float)cap); // 0° → 90°
                r.Add(new Ring(len + r1 * Mathf.Sin(a), r1 * Mathf.Cos(a), r1 * Mathf.Cos(a)));
            }
            return r.ToArray();
        }

        // ---------- Surface ----------

        static float SPow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        static Vector3 P(Ring[] rings, int i, int u, int nu, float e)
        {
            float a = 2f * Mathf.PI * u / nu;
            var r = rings[i];
            return new Vector3(r.Ax * SPow(Mathf.Cos(a), e), r.By * SPow(Mathf.Sin(a), e), r.Z);
        }

        /// <summary>
        /// Surface balayée le long de +Z local (sections en super-ellipse), normales lisses calculées sur la grille,
        /// puis placée dans le repère de la racine par <paramref name="toRoot"/> et liée à l'os <paramref name="bone"/>.
        /// </summary>
        static void Loft(Data d, Ring[] rings, int nu, float e, Matrix4x4 toRoot, int bone, bool light)
        {
            int n = rings.Length, start = d.V.Count;
            float u0 = light ? 0.51f : 0.01f;
            float maxR = 1e-6f;
            foreach (var r in rings) maxR = Mathf.Max(maxR, r.Ax, r.By);
            for (int i = 0; i < n; i++)
            {
                // Vers les calottes, la bande de texture se resserre : pas de tourbillon de trame au bout.
                float uSpan = 0.48f * Mathf.Lerp(0.12f, 1f, Mathf.Max(rings[i].Ax, rings[i].By) / maxR);
                for (int u = 0; u <= nu; u++)
                {
                    var p = P(rings, i, u % nu, nu, e);
                    var du = P(rings, i, (u + 1) % nu, nu, e) - P(rings, i, (u - 1 + nu) % nu, nu, e);
                    var di = P(rings, Mathf.Min(i + 1, n - 1), u % nu, nu, e) - P(rings, Mathf.Max(i - 1, 0), u % nu, nu, e);
                    Vector3 normal;
                    if (du.sqrMagnitude < 1e-12f) normal = new Vector3(0f, 0f, i == 0 ? -1f : 1f);
                    else
                    {
                        normal = Vector3.Cross(du, di);
                        if (normal.sqrMagnitude < 1e-14f) normal = new Vector3(0f, 0f, i == 0 ? -1f : 1f);
                    }
                    d.V.Add(toRoot.MultiplyPoint3x4(p));
                    d.N.Add(toRoot.MultiplyVector(normal).normalized);
                    d.UV.Add(new Vector2(u0 + 0.24f + uSpan * (u / (float)nu - 0.5f), 0.02f + 0.96f * i / (n - 1f)));
                    d.W.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                }
            }
            int stride = nu + 1;
            for (int i = 0; i < n - 1; i++)
                for (int u = 0; u < nu; u++)
                {
                    int a = start + i * stride + u, b = a + 1, c = a + stride, dd = c + 1;
                    d.T.Add(a); d.T.Add(b); d.T.Add(c);
                    d.T.Add(b); d.T.Add(dd); d.T.Add(c);
                }
        }
    }
}
