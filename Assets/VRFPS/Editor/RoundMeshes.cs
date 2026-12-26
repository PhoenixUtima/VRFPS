using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Cartouches (E11) : maillages de révolution détaillés, partagés par la chambre des armes, le haut des chargeurs, les
    /// cartouches tombées ou tenues, les balles éjectées, la cartouchière. Centrés, axe sur z, culot vers −z.
    /// Sous-maillages : 0 étui (laiton ; tube rouge pour la cartouche de chasse), 1 balle (cuivre ; culot laiton pour la
    /// cartouche de chasse), 2 amorce.
    /// </summary>
    public static class RoundMeshes
    {
        public const string Dir = "Assets/VRFPS/Meshes/Ammo";
        const int Sides = 28;

        /// <summary>Longueur totale et rayon maximal (culot) d'une cartouche, en mètres.</summary>
        public static (float length, float radius) Size(AmmoType t) => WeaponCatalog.RoundOf(t) switch
        {
            AmmoType.Pistol9 => (0.0297f, 0.00498f),
            AmmoType.Rifle556 => (0.0574f, 0.0048f),
            AmmoType.Sniper308 => (0.0711f, 0.00601f),
            _ => (0.070f, 0.0112f),
        };

        /// <summary>Matériaux dans l'ordre des sous-maillages.</summary>
        public static Material[] Mats(AmmoType t)
        {
            if (BlenderModels.Has($"{Dir}/Round_{t}.asset")) return new[] { BlenderModels.Look("Equip_Munitions") };
            // Matériaux unis (les textures d'armes marbrent le laiton) : laiton, cuivre, nickel, plastique rouge.
            var primer = Metal(Materials.Get("RoundPrimer", new Color(0.78f, 0.74f, 0.68f), smoothness: 0.6f), 0.9f);
            if (t == AmmoType.Shell12)
                return new[]
                {
                    Plain(Materials.Get("ShellRed", new Color(0.62f, 0.07f, 0.05f), smoothness: 0.55f)),
                    Metal(Materials.Get("ShellBrass", new Color(0.80f, 0.62f, 0.35f), smoothness: 0.68f), 1f),
                    primer,
                };
            return new[]
            {
                Metal(Materials.Get("RoundBrass", new Color(0.80f, 0.61f, 0.33f), smoothness: 0.70f), 1f),
                Metal(Materials.Get("RoundCopper", new Color(0.74f, 0.42f, 0.29f), smoothness: 0.64f), 1f),
                primer,
            };
        }

        static Material Metal(Material m, float metallic)
        {
            Plain(m);
            m.SetFloat("_Metallic", metallic);
            m.enableInstancing = true;
            UnityEditor.EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Retire toute texture (un matériau du même nom a pu en recevoir une) : couleur unie.</summary>
        static Material Plain(Material m)
        {
            foreach (var p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTexture(p, null);
            foreach (var k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP" }) m.DisableKeyword(k);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureScale("_MainTex", Vector2.one);
            m.SetFloat("_Metallic", 0f); // plastique par défaut ; Metal() le relève ensuite
            UnityEditor.EditorUtility.SetDirty(m);
            return m;
        }

        static readonly Dictionary<AmmoType, Mesh> _built = new Dictionary<AmmoType, Mesh>();

        /// <summary>Maillage enregistré de la cartouche (construit une fois par génération).</summary>
        public static Mesh Live(AmmoType t)
        {
            if (_built.TryGetValue(t, out var m) && m) return m;
            m = MeshKit.Save(t == AmmoType.Shell12 ? ShellMesh() : RoundMesh(t), $"{Dir}/Round_{t}.asset");
            _built[t] = m;
            return m;
        }

        /// <summary>Objet affichant la cartouche (sans collider), posé à cette position locale, axe sur z.</summary>
        public static GameObject Spawn(AmmoType t, string name, Transform parent, Vector3 localPos, Quaternion localRot, bool shadows = false)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.AddComponent<MeshFilter>().sharedMesh = Live(t);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = Mats(t);
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Appelé en début de génération : reconstruire les maillages.</summary>
        public static void Reset() => _built.Clear();

        // ---------- Profils ----------

        struct P { public float z, r; public int sub; public P(float z, float r, int sub) { this.z = z; this.r = r; this.sub = sub; } }

        /// <summary>Ogive de la balle : r(t) = r0·(1 − t^a)^b, t de 0 (base) à 1 (pointe), méplat de rayon tipR.</summary>
        static void Ogive(List<P> p, float z0, float z1, float r0, float a, float b, float tipR, int n = 12)
        {
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                float r = tipR + (r0 - tipR) * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, a)), b);
                p.Add(new P(z0 + (z1 - z0) * t, r, 1));
            }
            p.Add(new P(z1, 0f, 1));
        }

        /// <summary>Culot : amorce (légèrement en retrait), fond, bourrelet, gorge d'extraction, corps.</summary>
        static List<P> Head(float rim, float groove, float body, float primer)
        {
            return new List<P>
            {
                new P(0.0002f, 0f, 2), new P(0.0002f, primer, 2), new P(0f, primer, 0), new P(0f, rim - 0.0003f, 0),
                new P(0.0003f, rim, 0), new P(0.0011f, rim, 0), new P(0.0015f, groove, 0), new P(0.0024f, groove, 0),
                new P(0.0031f, body, 0),
            };
        }

        static Mesh RoundMesh(AmmoType t)
        {
            List<P> p;
            switch (t)
            {
                case AmmoType.Pistol9: // 9 × 19 : étui droit, balle à bout rond
                    p = Head(0.00498f, 0.0040f, 0.00493f, 0.0021f);
                    p.Add(new P(0.0190f, 0.00482f, 0));
                    p.Add(new P(0.01915f, 0.00455f, 0));
                    p.Add(new P(0.01915f, 0.00451f, 1));
                    p.Add(new P(0.0218f, 0.00451f, 1));
                    Ogive(p, 0.0218f, 0.0297f, 0.00451f, 2f, 0.55f, 0.0011f);
                    break;
                case AmmoType.Rifle556: // 5,56 × 45 : épaulement, collet, balle pointue
                    p = Head(0.0048f, 0.0041f, 0.00479f, 0.0018f);
                    p.Add(new P(0.0362f, 0.00450f, 0));
                    p.Add(new P(0.0395f, 0.00318f, 0));
                    p.Add(new P(0.0447f, 0.00318f, 0));
                    p.Add(new P(0.0447f, 0.00285f, 1));
                    p.Add(new P(0.0478f, 0.00285f, 1));
                    Ogive(p, 0.0478f, 0.0574f, 0.00285f, 1.6f, 0.95f, 0.0004f);
                    break;
                default: // 7,62 × 51
                    p = Head(0.00601f, 0.0052f, 0.00600f, 0.0023f);
                    p.Add(new P(0.0396f, 0.00577f, 0));
                    p.Add(new P(0.0434f, 0.00431f, 0));
                    p.Add(new P(0.0512f, 0.00431f, 0));
                    p.Add(new P(0.0512f, 0.00391f, 1));
                    p.Add(new P(0.0560f, 0.00391f, 1));
                    Ogive(p, 0.0560f, 0.0711f, 0.00391f, 1.6f, 0.95f, 0.0005f);
                    break;
            }
            return Lathe(p, Size(t).length, 3, null, "Round_" + t);
        }

        /// <summary>Cartouche de chasse : culot laiton à bourrelet et amorce, tube rouge rainuré, sertissage en étoile.</summary>
        static Mesh ShellMesh()
        {
            const float len = 0.070f, R = 0.0103f, top = 0.0688f;
            var p = new List<P>
            {
                new P(0.0003f, 0f, 2), new P(0.0003f, 0.0028f, 2), new P(0f, 0.0028f, 1), new P(0f, 0.0109f, 1),
                new P(0.0004f, 0.0112f, 1), new P(0.0013f, 0.0112f, 1), new P(0.0016f, 0.0105f, 1), new P(0.0150f, 0.0105f, 1),
                new P(0.0152f, 0.0101f, 1), new P(0.0152f, R, 0), new P(0.0640f, R, 0), new P(0.0665f, 0.0098f, 0),
                new P(0.0682f, 0.0088f, 0), new P(top, 0.0080f, 0),
            };
            var m = Lathe(p, len, 3, (z, a, sub) => sub == 0 && z > 0.0153f && z < 0.064f ? 1f - 0.02f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(a * 20f), 6f) : 1f,
                "Round_Shell12", crimp: (top, 0.0080f, len));
            return m;
        }

        /// <summary>
        /// Révolution du profil ; normales lissées entre segments sauf aux arêtes vives (&gt; 35°). radial(z, angle, sub) :
        /// facteur de rayon (rainures). crimp : disque supérieur plié en étoile (hauteur, rayon) pour la cartouche de chasse.
        /// </summary>
        static Mesh Lathe(List<P> p, float length, int subs, System.Func<float, float, int, float> radial, string name,
            (float z, float r, float len)? crimp = null)
        {
            int sides = radial != null ? Sides * 2 : Sides;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>[subs];
            for (int s = 0; s < subs; s++) tris[s] = new List<int>();
            float half = length / 2f;

            // Normale 2D (dans le plan z, r) de chaque segment.
            int nseg = p.Count - 1;
            var segN = new Vector2[nseg];
            for (int i = 0; i < nseg; i++)
            {
                float dz = p[i + 1].z - p[i].z, dr = p[i + 1].r - p[i].r;
                var n = new Vector2(-dr, dz); // (nz, nr) extérieure
                segN[i] = n.sqrMagnitude > 1e-14f ? n.normalized : new Vector2(0f, 1f);
            }
            Vector2 Smooth(int seg, int end)
            {
                var n = segN[seg];
                int other = end == 0 ? seg - 1 : seg + 1;
                if (other < 0 || other >= nseg) return n;
                if (p[seg].sub != p[seg + 1].sub && end == 1) return n;
                if (Vector2.Angle(n, segN[other]) > 35f) return n;
                return (n + segN[other]).normalized;
            }

            for (int i = 0; i < nseg; i++)
            {
                var a = p[i]; var b = p[i + 1];
                if (a.r <= 0f && b.r <= 0f) continue;
                if (Mathf.Abs(a.z - b.z) < 1e-7f && Mathf.Abs(a.r - b.r) < 1e-7f) continue;
                int sub = Mathf.Max(a.sub, b.sub) == 2 ? 2 : b.sub;
                if (a.sub == 2 && b.sub != 2) sub = b.sub;
                var na = Smooth(i, 0); var nb = Smooth(i, 1);
                int start = verts.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float ang = j * Mathf.PI * 2f / sides, c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                    float fa = radial?.Invoke(a.z, ang, sub) ?? 1f, fb = radial?.Invoke(b.z, ang, sub) ?? 1f;
                    verts.Add(new Vector3(c * a.r * fa, s * a.r * fa, a.z - half));
                    verts.Add(new Vector3(c * b.r * fb, s * b.r * fb, b.z - half));
                    normals.Add(new Vector3(c * na.y, s * na.y, na.x).normalized);
                    normals.Add(new Vector3(c * nb.y, s * nb.y, nb.x).normalized);
                    uvs.Add(new Vector2((float)j / sides, a.z / length));
                    uvs.Add(new Vector2((float)j / sides, b.z / length));
                }
                for (int j = 0; j < sides; j++)
                {
                    int a0 = start + j * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                    tris[sub].AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            }

            if (crimp.HasValue)
            {
                // Étoile à 6 plis : le disque s'enfonce vers le centre, plis creusés le long de 6 rayons.
                var (z0, r0, _) = crimp.Value;
                const int rings = 5, folds = 6;
                int start = verts.Count;
                for (int k = 0; k <= rings; k++)
                {
                    float f = 1f - k / (float)rings;
                    for (int j = 0; j <= sides; j++)
                    {
                        float ang = j * Mathf.PI * 2f / sides;
                        float fold = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ang * folds), 4f);
                        float dz = -0.0018f * (1f - f) - 0.0013f * fold * f * (1f - f) * 4f;
                        verts.Add(new Vector3(Mathf.Cos(ang) * r0 * f, Mathf.Sin(ang) * r0 * f, z0 + dz - half));
                        normals.Add(new Vector3(-Mathf.Sin(ang * folds) * Mathf.Sin(ang) * 0.5f, Mathf.Sin(ang * folds) * Mathf.Cos(ang) * 0.5f, 1f).normalized);
                        uvs.Add(new Vector2((float)j / sides, f));
                    }
                }
                int row = sides + 1;
                for (int k = 0; k < rings; k++)
                    for (int j = 0; j < sides; j++)
                    {
                        int a0 = start + k * row + j, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                        tris[0].AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                    }
            }

            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(tris[s], s);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
