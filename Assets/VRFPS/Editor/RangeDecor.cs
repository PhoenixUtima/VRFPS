using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Décor du stand, généré par code : sol de gravier et prairie sèche, merlons de terre (côtés et fond),
    /// pas de tir couvert (dalle béton, auvent, établis, sacs de sable), marquages, panneaux de distance,
    /// arbres hors des merlons, collines lointaines. Tout est statique.
    /// Colliders : sol, merlons, poteaux d'auvent, établis, murets de sacs. Aucun sur la ligne de visée
    /// (toit et poutres sans collider, panneaux bas sans collider).
    /// </summary>
    public static class RangeDecor
    {
        public const string MeshDir = "Assets/VRFPS/Meshes/Range";

        // Pas de tir.
        public const float PadTop = 0.015f;
        const float PadFront = 1.0f, PadBack = -5.2f, PadHalfX = 10.6f;
        const float RoofFront = 1.7f, RoofBack = -4.6f, RoofHalfX = 9.9f, RoofFrontY = 3.15f, RoofBackY = 2.9f;
        const float PostX = 9.3f, PostFrontZ = 1.35f, PostBackZ = -4.2f;
        public static readonly Vector3 BenchSize = new Vector3(2.6f, 0.9f, 0.6f);

        // Merlons.
        const float BermInner = 12f, BackFoot = 207f;
        // Sol : gravier dans l'enceinte, prairie autour (champ proche puis lointain).
        const float GravelX = 24f, GravelZ0 = -40f, GravelZ1 = 240f;
        const float NearX = 120f, NearZ0 = -120f, NearZ1 = 320f;

        static float LaneX(int i) => (i - 2) * SceneBuilder.LaneWidth;

        public static Transform Build()
        {
            var root = new GameObject("Decor").transform;
            BuildGround(root);
            BuildBerms(root);
            BuildFiringPoint(root);
            BuildMarkings(root);
            BuildSigns(root);
            BuildTrees(root);
            BuildHills(root);
            MarkStatic(root.gameObject);
            return root;
        }

        /// <summary>Décor statique : regroupement (static batching) et sondes ; pas de GI précalculée.
        /// Les textes TextMeshPro restent dynamiques (leur maillage est créé à l'exécution).</summary>
        public static void MarkStatic(GameObject go)
        {
            const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic |
                                            StaticEditorFlags.ReflectionProbeStatic;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, t.GetComponent<TMP_Text>() ? 0 : flags);
        }

        // ---------- Outils ----------

        /// <summary>Bruit fractal en coordonnées monde (taille de motif en mètres), dans [0, 1].</summary>
        static float N(float x, float z, float size, int octaves, int seed) =>
            Noise.Fbm(x / size / 1024f + 0.5f, z / size / 1024f + 0.5f, 1024, octaves, seed);

        static float S(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Profil de merlon le long de d : montée, plateau, descente (adoucis).</summary>
        static float Mound(float d, float rise, float top, float fall)
        {
            if (d <= 0f || d >= rise + top + fall) return 0f;
            if (d < rise) return S(d / rise);
            if (d < rise + top) return 1f;
            return S((rise + top + fall - d) / fall);
        }

        /// <summary>
        /// Champ de hauteur y = h(x, z) sur une grille ; cellules gardées selon keep(xa, za, xb, zb).
        /// Normales par différences centrées, UV en mètres (x, z).
        /// </summary>
        static void Field(MeshKit k, int sub, float x0, float x1, float z0, float z1, float cx, float cz,
            Func<float, float, float> h, Func<float, float, float, float, bool> keep = null)
        {
            int nx = Mathf.RoundToInt((x1 - x0) / cx), nz = Mathf.RoundToInt((z1 - z0) / cz);
            var idx = new int[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++) idx[i, j] = -1;
            int Vtx(int i, int j)
            {
                if (idx[i, j] >= 0) return idx[i, j];
                float x = x0 + i * cx, z = z0 + j * cz;
                float ex = cx * 0.5f, ez = cz * 0.5f;
                var n = new Vector3((h(x - ex, z) - h(x + ex, z)) / (2f * ex), 1f, (h(x, z - ez) - h(x, z + ez)) / (2f * ez));
                return idx[i, j] = k.V(new Vector3(x, h(x, z), z), n.normalized, new Vector2(x, z));
            }
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float xa = x0 + i * cx, za = z0 + j * cz;
                if (keep != null && !keep(xa, za, xa + cx, za + cz)) continue;
                k.Quad(sub, Vtx(i, j), Vtx(i + 1, j), Vtx(i + 1, j + 1), Vtx(i, j + 1));
            }
        }

        static GameObject Make(MeshKit k, string name, Transform parent, params Material[] mats) =>
            k.Build(name, parent, $"{MeshDir}/{name}.asset", mats);

        static Mesh SaveMesh(MeshKit k, string name) => MeshKit.Save(k.ToMesh(name), $"{MeshDir}/{name}.asset");

        /// <summary>Objet affichant un maillage partagé (plusieurs établis, arbres…).</summary>
        public static GameObject Place(string name, Transform parent, Mesh mesh, Material[] mats, Vector3 pos,
            Quaternion rot, float scale = 1f, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static BoxCollider Blocker(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // ---------- Sol ----------

        static float GrassHeight(float x, float z)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x) - NearX);
            float dz = Mathf.Max(0f, Mathf.Max(NearZ0 - z, z - NearZ1));
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= 0f) return 0f; // champ proche plat : pas de jour aux jonctions de grilles
            return (N(x, z, 90f, 3, 21) - 0.5f) * 14f * S(d / 180f);
        }

        static void BuildGround(Transform root)
        {
            var ground = new GameObject("Ground").transform;
            ground.SetParent(root, false);
            // Collider du sol (dessus à y = 0), large pour que personne ne tombe.
            Blocker(ground, "GroundCollider", new Vector3(0f, -0.5f, 100f), new Vector3(800f, 1f, 1000f));

            var k = new MeshKit();
            Field(k, 0, -GravelX, GravelX, GravelZ0, GravelZ1, 8f, 8f, (x, z) => 0f);
            Make(k, "Gravel", ground, Materials.Gravel);

            bool InGravel(float xa, float za, float xb, float zb) => xa >= -GravelX && xb <= GravelX && za >= GravelZ0 && zb <= GravelZ1;
            bool InNear(float xa, float za, float xb, float zb) => xa >= -NearX && xb <= NearX && za >= NearZ0 && zb <= NearZ1;
            k = new MeshKit();
            Field(k, 0, -NearX, NearX, NearZ0, NearZ1, 8f, 8f, GrassHeight, (xa, za, xb, zb) => !InGravel(xa, za, xb, zb));
            Field(k, 0, -1000f, 1000f, -900f, 1100f, 40f, 40f, GrassHeight, (xa, za, xb, zb) => !InNear(xa, za, xb, zb));
            var grass = Make(k, "Prairie", ground, Materials.Grass);
            grass.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- Merlons ----------

        public static float BermHeight(float x, float z)
        {
            float ax = Mathf.Abs(x);
            float side = 0f;
            float d = ax - BermInner;
            if (d > 0f && d < 12f)
            {
                float hs = 3.4f + 0.9f * (N(z, x > 0f ? 300f : -300f, 45f, 2, 11) - 0.5f);
                side = Mound(d, 5f, 2f, 4.5f) * hs * S((z + 9f) / 8f) * S((BackFoot + 20f - z) / 6f);
            }
            float back = 0f;
            float e = z - BackFoot;
            if (e > 0f && e < 21f)
            {
                float hb = 7f + 1.2f * (N(x, 500f, 35f, 2, 12) - 0.5f);
                back = Mound(e, 9f, 3f, 8f) * hb * S((28f - ax) / 6f);
            }
            float h = Mathf.Max(side, back);
            if (h <= 0.001f) return -0.15f; // enterré sous le gravier en bordure
            return h + (N(x, z, 5f, 3, 13) - 0.5f) * 0.45f * Mathf.Min(1f, h) + (N(x, z, 1.4f, 2, 14) - 0.5f) * 0.12f;
        }

        static void BuildBerms(Transform root)
        {
            var k = new MeshKit();
            Field(k, 0, -30f, 30f, -12f, 230f, 1f, 2f, BermHeight, (xa, za, xb, zb) =>
                BermHeight(xa, za) > 0f || BermHeight(xb, za) > 0f || BermHeight(xa, zb) > 0f || BermHeight(xb, zb) > 0f);
            var go = Make(k, "Berms", root, Materials.Dirt);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        }

        // ---------- Pas de tir couvert ----------

        /// <summary>Hauteur du dessous de la tôle de l'auvent à la profondeur z.</summary>
        public static float RoofY(float z) => Mathf.Lerp(RoofBackY, RoofFrontY, (z - RoofBack) / (RoofFront - RoofBack));

        static void BuildFiringPoint(Transform root)
        {
            var fp = new GameObject("FiringPoint").transform;
            fp.SetParent(root, false);

            // Dalle béton, joints sciés sur les séparations de couloirs (décalage d'une demi-tuile de 3 m).
            var concrete = Materials.Concrete;
            concrete.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0f));
            concrete.SetTextureOffset("_MainTex", new Vector2(0.5f, 0f));
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, PadTop - 0.15f, (PadFront + PadBack) * 0.5f), new Vector3(PadHalfX * 2f, 0.3f, PadFront - PadBack), 0.02f);
            Make(k, "FiringPad", fp, concrete);
            // Collider à la surface visible de la dalle (sinon les douilles s'arrêtent dessous, sur le sol à y = 0).
            Blocker(fp, "FiringPadCollider", new Vector3(0f, PadTop - 0.15f, (PadFront + PadBack) * 0.5f), new Vector3(PadHalfX * 2f, 0.3f, PadFront - PadBack));

            BuildCanopy(fp);

            // Établis : un par couloir sur la ligne de tir, deux tables à l'arrière.
            var bench = BenchMesh();
            var wood = Materials.Wood; // joints de la texture calés sur les planches (z = 0,05 + k x 0,1517)
            wood.SetTextureOffset("_BaseMap", new Vector2(0f, -0.05f / (8f * 0.1517f)));
            wood.SetTextureOffset("_MainTex", new Vector2(0f, -0.05f / (8f * 0.1517f)));
            var benchMats = new[] { wood, Materials.SteelGreen };
            for (int i = 0; i < 5; i++)
            {
                var b = Place(i == 2 ? "Bench" : $"Bench {i + 1}", fp, bench, benchMats, new Vector3(LaneX(i), 0f, 0f), Quaternion.identity);
                var col = b.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, BenchSize.y * 0.5f, 0.35f);
                col.size = BenchSize;
            }
            foreach (float x in new[] { -3f, 3f })
            {
                var b = Place("BackTable", fp, bench, benchMats, new Vector3(x, 0f, -3.1f), Quaternion.Euler(0f, 180f, 0f));
                var col = b.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, BenchSize.y * 0.5f, 0.35f);
                col.size = BenchSize;
            }

            BuildSandbags(fp);
        }

        static void BuildCanopy(Transform fp)
        {
            var k = new MeshKit();
            const int G = 0;
            float slope = Mathf.Atan2(RoofFrontY - RoofBackY, RoofFront - RoofBack) * Mathf.Rad2Deg;
            const float sheet = 0.03f, rafterH = 0.18f, beamH = 0.3f;

            // Tôle ondulée (deux faces), ondes de 20 cm, pente vers l'arrière.
            const float period = 0.2f, amp = 0.018f;
            int segs = Mathf.RoundToInt(RoofHalfX * 2f / period) * 6;
            float dydz = (RoofFrontY - RoofBackY) / (RoofFront - RoofBack);
            for (int side = 0; side < 2; side++)
            {
                float off = side == 0 ? 0f : -0.002f;
                float sgn = side == 0 ? 1f : -1f;
                int prevA = -1, prevB = -1;
                for (int i = 0; i <= segs; i++)
                {
                    float x = -RoofHalfX + i * (RoofHalfX * 2f / segs);
                    float w = amp * Mathf.Sin(x / period * Mathf.PI * 2f);
                    float dw = amp * Mathf.Cos(x / period * Mathf.PI * 2f) * Mathf.PI * 2f / period;
                    var n = new Vector3(-dw, 1f, -dydz).normalized * sgn;
                    int a = k.V(new Vector3(x, RoofY(RoofBack) + w + off, RoofBack), n, new Vector2(x, RoofBack));
                    int b = k.V(new Vector3(x, RoofY(RoofFront) + w + off, RoofFront), n, new Vector2(x, RoofFront));
                    if (prevA >= 0) k.Quad(G, prevA, prevB, b, a);
                    prevA = a; prevB = b;
                }
            }
            // Rive avant et arrière.
            foreach (float z in new[] { RoofFront, RoofBack })
                k.Box(G, new Vector3(0f, RoofY(z) - 0.05f, z + (z > 0f ? 0.01f : -0.01f)), new Vector3(RoofHalfX * 2f + 0.04f, 0.16f, 0.02f), 0.004f,
                    Quaternion.Euler(-slope, 0f, 0f));

            // Chevrons (le long de la pente) sous la tôle.
            float zMid = (RoofFront + RoofBack) * 0.5f;
            float len = (RoofFront - RoofBack - 0.2f) / Mathf.Cos(slope * Mathf.Deg2Rad);
            foreach (float x in new[] { -PostX, -PostX / 2f, 0f, PostX / 2f, PostX })
                IBeam(k, G, new Vector3(x, RoofY(zMid) - sheet - rafterH * 0.5f, zMid), len, rafterH, 0.09f, Quaternion.Euler(-slope, 0f, 0f));
            // Poutres transversales sur les poteaux, poteaux et platines.
            foreach (float z in new[] { PostFrontZ, PostBackZ })
            {
                float yTop = RoofY(z) - sheet - rafterH;
                IBeam(k, G, new Vector3(0f, yTop - beamH * 0.5f, z), PostX * 2f + 0.4f, beamH, 0.15f, Quaternion.Euler(0f, 90f, 0f));
                foreach (float x in new[] { -PostX, PostX })
                {
                    float h = yTop - beamH;
                    k.Box(G, new Vector3(x, h * 0.5f + PadTop, z), new Vector3(0.15f, h - PadTop, 0.15f), 0.008f);
                    k.Box(G, new Vector3(x, PadTop + 0.01f, z), new Vector3(0.32f, 0.02f, 0.32f), 0.004f);
                    // Jambes de force vers la poutre.
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        if (Mathf.Abs(x + sx * 0.6f) > PostX) continue;
                        k.Box(G, new Vector3(x + sx * 0.35f, h - 0.35f, z), new Vector3(0.06f, 0.95f, 0.06f), 0.004f,
                            Quaternion.Euler(0f, 0f, -sx * 45f));
                    }
                }
            }
            var canopy = Make(k, "Canopy", fp, Materials.SteelGreen);
            // Seuls les poteaux arrêtent les objets : ni toit ni poutres (au-dessus de la ligne de visée).
            foreach (float z in new[] { PostFrontZ, PostBackZ })
            foreach (float x in new[] { -PostX, PostX })
                Blocker(canopy.transform, "PostCollider", new Vector3(x, 1.4f, z), new Vector3(0.15f, 2.8f, 0.15f));
        }

        /// <summary>Profilé en I centré, axe le long de Z local (âme verticale).</summary>
        static void IBeam(MeshKit k, int sub, Vector3 center, float length, float h, float w, Quaternion rot)
        {
            float tf = Mathf.Max(0.008f, h * 0.07f);
            k.At(center, rot, () =>
            {
                k.Box(sub, new Vector3(0f, h * 0.5f - tf * 0.5f, 0f), new Vector3(w, tf, length), 0.002f);
                k.Box(sub, new Vector3(0f, -h * 0.5f + tf * 0.5f, 0f), new Vector3(w, tf, length), 0.002f);
                k.Box(sub, Vector3.zero, new Vector3(tf * 0.7f, h - tf * 2f, length), 0f);
            });
        }

        /// <summary>Établi (repère : pied avant au sol, plateau de 2,6 x 0,6 m à 0,9 m, de z = 0,05 à 0,65).</summary>
        static Mesh BenchMesh()
        {
            var k = new MeshKit();
            const int W = 0, M = 1;
            float zc = 0.35f, top = BenchSize.y;
            // Plateau : quatre planches épaisses.
            for (int p = 0; p < 4; p++)
            {
                float z = 0.05f + 0.0725f + p * 0.1517f;
                k.Box(W, new Vector3(0f, top - 0.025f, z), new Vector3(BenchSize.x, 0.05f, 0.145f), 0.006f);
            }
            // Cadre en cornière, pieds, entretoises.
            foreach (float z in new[] { 0.09f, 0.61f })
                k.Box(M, new Vector3(0f, top - 0.07f, z), new Vector3(BenchSize.x - 0.1f, 0.04f, 0.04f), 0.003f);
            foreach (float x in new[] { -1.18f, 1.18f })
            {
                foreach (float z in new[] { 0.11f, 0.59f })
                    k.Box(M, new Vector3(x, (top - 0.05f) * 0.5f, z), new Vector3(0.05f, top - 0.05f, 0.05f), 0.004f);
                k.Box(M, new Vector3(x, top - 0.07f, zc), new Vector3(0.04f, 0.04f, 0.5f), 0.003f);
                k.Box(M, new Vector3(x, 0.2f, zc), new Vector3(0.035f, 0.035f, 0.5f), 0.003f);
                foreach (float z in new[] { 0.11f, 0.59f })
                    k.Box(M, new Vector3(x, 0.006f, z), new Vector3(0.1f, 0.012f, 0.1f), 0.002f);
            }
            // Étagère basse.
            k.Box(W, new Vector3(0f, 0.235f, zc), new Vector3(2.3f, 0.025f, 0.46f), 0.004f);
            k.Box(M, new Vector3(0f, 0.2f, 0.12f), new Vector3(2.32f, 0.035f, 0.035f), 0.003f);
            k.Box(M, new Vector3(0f, 0.2f, 0.58f), new Vector3(2.32f, 0.035f, 0.035f), 0.003f);
            return SaveMesh(k, "Bench");
        }

        // ---------- Sacs de sable ----------

        /// <summary>Sac de sable : superellipsoïde aplati et légèrement bosselé (long axe selon X).</summary>
        static void Sandbag(MeshKit k, int sub, Vector3 pos, float yaw, int seed)
        {
            const int lon = 12, lat = 8;
            var size = new Vector3(0.27f, 0.07f, 0.16f);
            float Sg(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
            k.At(pos, Quaternion.Euler(0f, yaw, 0f), () =>
            {
                var ids = new int[lat + 1, lon + 1];
                for (int j = 0; j <= lat; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float phi = -Mathf.PI / 2f + Mathf.PI * j / lat;
                    float th = Mathf.PI * 2f * i / lon;
                    float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                    float x = Sg(cp, 0.45f) * Sg(Mathf.Cos(th), 0.35f);
                    float y = Sg(sp, 0.6f);
                    float z = Sg(cp, 0.45f) * Sg(Mathf.Sin(th), 0.35f);
                    float bump = 1f + 0.06f * Noise.Perlin(i / (float)lon, j / (float)lat, 4, 3, seed);
                    var p = Vector3.Scale(new Vector3(x, y, z), size) * bump;
                    p.y += size.y * 0.15f * (1f - Mathf.Abs(Mathf.Cos(th))); // le sac s'affaisse aux extrémités
                    var n = new Vector3(x / size.x, y / size.y * 0.6f, z / size.z).normalized;
                    ids[j, i] = k.V(p, n, new Vector2(th * 0.2f, phi * 0.12f + seed * 0.37f));
                }
                for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                    k.Quad(sub, ids[j, i], ids[j, i + 1], ids[j + 1, i + 1], ids[j + 1, i]);
            });
        }

        static void BuildSandbags(Transform fp)
        {
            var k = new MeshKit();
            int seed = 0;
            // Murets de part et d'autre du pas de tir (hors couloirs), trois rangs décalés.
            foreach (float x in new[] { -10.15f, 10.15f })
            {
                for (int row = 0; row < 3; row++)
                {
                    float shift = row % 2 == 0 ? 0f : 0.26f;
                    for (float z = -2.4f + shift; z < 1.0f; z += 0.52f)
                        Sandbag(k, 0, new Vector3(x + (Noise.Rand(seed, 1, 5) - 0.5f) * 0.04f, 0.07f + row * 0.125f + PadTop, z),
                            90f + (Noise.Rand(seed, 2, 5) - 0.5f) * 8f, seed++);
                }
                Blocker(fp, "SandbagWall", new Vector3(x, 0.2f, -0.7f), new Vector3(0.36f, 0.4f, 3.4f));
            }
            // Un sac d'appui sur chaque établi.
            for (int i = 0; i < 5; i++)
                Sandbag(k, 0, new Vector3(LaneX(i) + (i == 2 ? 0.2f : 0f), BenchSize.y + 0.06f, 0.5f), (Noise.Rand(i, 3, 5) - 0.5f) * 10f, seed++);
            Make(k, "Sandbags", fp, Materials.Sandbag);
        }

        // ---------- Marquages au sol ----------

        static void BuildMarkings(Transform root)
        {
            var parent = new GameObject("Markings").transform;
            parent.SetParent(root, false);
            var k = new MeshKit();
            const int Wt = 0, Yl = 1;
            float y = PadTop + 0.001f;
            // Ligne d'attente jaune et limites de couloirs prolongées sur la dalle.
            k.Box(Yl, new Vector3(0f, y, -2.6f), new Vector3(SceneBuilder.LaneWidth * 5f, 0.003f, 0.1f), 0f);
            for (int i = 0; i <= 5; i++)
                k.Box(Wt, new Vector3((i - 2.5f) * SceneBuilder.LaneWidth, y, -1.3f), new Vector3(0.06f, 0.003f, 2.5f), 0f);
            Make(k, "PaintLines", parent, Materials.PaintWhite, Materials.PaintYellow).GetComponent<MeshRenderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            // Numéros de couloir peints.
            for (int i = 0; i < 5; i++)
                FlatText(parent, $"Lane {i + 1}", (i + 1).ToString(), new Vector3(LaneX(i), y + 0.001f, -1.6f), 0.55f,
                    new Color(0.93f, 0.92f, 0.86f, 0.9f));
        }

        public static TextMeshPro FlatText(Transform parent, string name, string text, Vector3 pos, float height, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(height * 3f, height * 1.2f);
            tmp.fontSize = height * 10f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.text = text;
            return tmp;
        }

        // ---------- Panneaux de distance ----------

        static void BuildSigns(Transform root)
        {
            var parent = new GameObject("DistanceSigns").transform;
            parent.SetParent(root, false);
            var k = new MeshKit();
            const int Pnl = 0, Pst = 1;
            for (int i = 0; i < RangeRules.Distances.Length; i++)
            {
                float d = RangeRules.Distances[i];
                // Panneau bas près du tireur, à gauche du couloir, incliné vers lui (sous la ligne de visée).
                SignBoard(k, parent, $"{d:0} m", new Vector3(LaneX(i) - 1.05f, 0f, 6.5f), 1f, 0.48f, Pnl, Pst);
                // Rappel au pied de la cible, plus grand avec la distance, sous la plaque.
                float s = Mathf.Clamp(d / 30f, 0.35f, 2.2f);
                SignBoard(k, parent, $"{d:0}", new Vector3(LaneX(i) + 0.45f + 0.28f * s, 0f, d - 0.6f), s, 0.12f + 0.05f * s, Pnl, Pst);
            }
            Make(k, "SignBoards", parent, Materials.SteelWhite, Materials.SteelGreen);
        }

        static void SignBoard(MeshKit k, Transform parent, string text, Vector3 foot, float s, float postH, int pnl, int pst)
        {
            var size = new Vector3(0.5f, 0.28f, 0.012f) * s;
            var tilt = Quaternion.Euler(20f, 0f, 0f);
            var center = foot + new Vector3(0f, postH + size.y * 0.35f, 0f);
            k.Box(pst, foot + new Vector3(0f, postH * 0.5f, 0.02f * s), new Vector3(0.04f * s, postH, 0.04f * s), 0.003f * s);
            k.Box(pnl, center, size, 0.004f * s, tilt);
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center + tilt * new Vector3(0f, 0f, -size.z * 0.5f - 0.002f);
            go.transform.localRotation = tilt;
            var tmp = go.AddComponent<TextMeshPro>();
            // Libellés longs (« 100 m », « 200 m ») : texte réduit pour ne pas déborder du panneau (réglage de l'utilisateur).
            bool longLabel = text.Length >= 5;
            tmp.rectTransform.sizeDelta = new Vector2(size.x * (longLabel ? 1.2f : 0.92f), size.y * 0.9f);
            tmp.fontSize = size.y * (longLabel ? 5.36f : 6.5f);
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.08f, 0.08f, 0.08f);
            tmp.text = text;
        }

        // ---------- Arbres ----------

        static void BuildTrees(Transform root)
        {
            var parent = new GameObject("Trees").transform;
            parent.SetParent(root, false);
            var mats = new[] { Materials.Bark, Materials.Foliage };
            var meshes = new[] { PineMesh(1), PineMesh(2), OakMesh(3), OakMesh(4), BushMesh(5) };
            int n = 0;
            const float step = 9f;
            for (float x = -96f; x <= 96f; x += step)
            for (float z = -84f; z <= 300f; z += step)
            {
                int ix = Mathf.RoundToInt(x / step), iz = Mathf.RoundToInt(z / step);
                float px = x + (Noise.Rand(ix, iz, 31) - 0.5f) * step * 0.9f;
                float pz = z + (Noise.Rand(ix, iz, 32) - 0.5f) * step * 0.9f;
                float ax = Mathf.Abs(px);
                bool allowed = pz < -14f ? ax > 13f || pz < -30f : pz > 232f || ax > 28f;
                if (!allowed) continue;
                // Densité : bosquets (bruit) plus serrés près des merlons, clairsemés au loin.
                float grove = N(px, pz, 40f, 2, 33);
                float density = 0.12f + 0.45f * S((grove - 0.42f) / 0.2f);
                if (Noise.Rand(ix, iz, 34) > density) continue;
                float r = Noise.Rand(ix, iz, 35);
                int type = r < 0.42f ? (r < 0.21f ? 0 : 1) : r < 0.8f ? (r < 0.61f ? 2 : 3) : 4;
                float scale = 0.8f + 0.5f * Noise.Rand(ix, iz, 36);
                Place("Tree", parent, meshes[type], mats, new Vector3(px, GrassHeight(px, pz) - 0.05f, pz),
                    Quaternion.Euler(0f, Noise.Rand(ix, iz, 37) * 360f, 0f), scale);
                n++;
            }
            Debug.Log($"[VRFPS] arbres : {n}");
        }

        /// <summary>Boule de feuillage bosselée ; normales adoucies vers l'extérieur du houppier.</summary>
        static void Blob(MeshKit k, int sub, Vector3 c, Vector3 radius, Vector3 crown, int seed, int lat = 6, int lon = 10)
        {
            var ids = new int[lat + 1, lon + 1];
            for (int j = 0; j <= lat; j++)
            for (int i = 0; i <= lon; i++)
            {
                float phi = -Mathf.PI / 2f + Mathf.PI * j / lat;
                float th = Mathf.PI * 2f * i / lon;
                var dir = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th));
                float bump = 1f + 0.22f * Noise.Perlin(i / (float)lon, j / (float)lat, 3, 3, seed);
                var p = c + Vector3.Scale(dir, radius) * bump;
                var n = (dir + (p - crown).normalized * 0.8f).normalized;
                ids[j, i] = k.V(p, n, new Vector2(th * radius.x, phi * radius.y));
            }
            for (int j = 0; j < lat; j++)
            for (int i = 0; i < lon; i++)
                k.Quad(sub, ids[j, i], ids[j, i + 1], ids[j + 1, i + 1], ids[j + 1, i]);
        }

        static void Trunk(MeshKit k, Vector3 basePos, Quaternion dir, float r0, float r1, float h, int seg = 8) =>
            k.Lathe(0, basePos, dir * Quaternion.Euler(-90f, 0f, 0f), new List<Vector2>
            {
                new Vector2(-0.3f, r0 * 1.3f), new Vector2(0.4f, r0), new Vector2(h * 0.6f, Mathf.Lerp(r0, r1, 0.6f)), new Vector2(h, r1),
            }, seg, 60f);

        /// <summary>Pin : fût droit, étages de feuillage coniques dentelés (dessous fermé).</summary>
        static Mesh PineMesh(int seed)
        {
            var k = new MeshKit();
            float h = 11f + 3f * Noise.Rand(seed, 0, 40);
            Trunk(k, Vector3.zero, Quaternion.identity, 0.24f, 0.05f, h * 0.85f);
            int tiers = 6;
            for (int t = 0; t < tiers; t++)
            {
                float f = t / (float)(tiers - 1);
                float y0 = h * (0.25f + 0.62f * f);
                float r = Mathf.Lerp(2.6f, 0.8f, f) * (0.9f + 0.2f * Noise.Rand(seed, t, 41));
                float th = Mathf.Lerp(3.2f, 2.0f, f);
                const int seg = 9;
                int apex = k.V(new Vector3(0f, y0 + th, 0f), Vector3.up, new Vector2(0f, 0f));
                int under = k.V(new Vector3(0f, y0 + 0.5f, 0f), Vector3.down, new Vector2(0f, 0f));
                var rim = new int[seg + 1];
                var mid = new int[seg + 1];
                var rimU = new int[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    float a = (i % seg + 0.3f * Noise.Rand(seed * 7 + t, i % seg, 42)) / seg * Mathf.PI * 2f;
                    float rr = r * (0.8f + 0.35f * Noise.Rand(seed * 7 + t, i % seg, 43));
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var pr = d * rr + Vector3.up * (y0 - 0.35f * Noise.Rand(seed, i % seg + t * 13, 44));
                    var pm = d * rr * 0.55f + Vector3.up * (y0 + th * 0.45f);
                    rim[i] = k.V(pr, (d + Vector3.up * 0.7f).normalized, new Vector2(a * rr, 0f));
                    mid[i] = k.V(pm, (d + Vector3.up * 0.9f).normalized, new Vector2(a * rr, th * 0.5f));
                    rimU[i] = k.V(pr, (Vector3.down * 0.8f + d * 0.3f).normalized, new Vector2(a * rr, 0f));
                }
                for (int i = 0; i < seg; i++)
                {
                    k.Quad(1, rim[i], rim[i + 1], mid[i + 1], mid[i]);
                    k.Tri(1, mid[i], mid[i + 1], apex);
                    k.Tri(1, rimU[i], rimU[i + 1], under);
                }
            }
            return SaveMesh(k, $"Tree_Pine{seed}");
        }

        /// <summary>Feuillu : tronc légèrement penché, deux charpentières, houppier de boules.</summary>
        static Mesh OakMesh(int seed)
        {
            var k = new MeshKit();
            float h = 7f + 2f * Noise.Rand(seed, 0, 50);
            var lean = Quaternion.Euler((Noise.Rand(seed, 1, 50) - 0.5f) * 8f, 0f, (Noise.Rand(seed, 2, 50) - 0.5f) * 8f);
            Trunk(k, Vector3.zero, lean, 0.32f, 0.12f, h * 0.55f);
            var top = lean * new Vector3(0f, h * 0.55f, 0f);
            for (int b = 0; b < 2; b++)
            {
                var dir = Quaternion.Euler(35f + 15f * Noise.Rand(seed, b, 51), b * 180f + 60f * Noise.Rand(seed, b, 52), 0f);
                Trunk(k, top - Vector3.up * 0.5f, dir, 0.13f, 0.05f, h * 0.3f, 6);
            }
            var crown = top + Vector3.up * h * 0.25f;
            Blob(k, 1, crown, new Vector3(2.6f, 2.0f, 2.6f), crown, seed * 10, 7, 12);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + Noise.Rand(seed, i, 53) * 0.6f) / 6f * Mathf.PI * 2f;
                var c = crown + new Vector3(Mathf.Cos(a) * 2.1f, (Noise.Rand(seed, i, 54) - 0.4f) * 1.8f, Mathf.Sin(a) * 2.1f);
                float s = 1.3f + 0.6f * Noise.Rand(seed, i, 55);
                Blob(k, 1, c, new Vector3(s, s * 0.8f, s), crown, seed * 10 + i + 1);
            }
            return SaveMesh(k, $"Tree_Oak{seed}");
        }

        static Mesh BushMesh(int seed)
        {
            var k = new MeshKit();
            var crown = new Vector3(0f, 0.7f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                var c = crown + new Vector3(Mathf.Cos(a) * 0.6f, (i - 1) * 0.15f, Mathf.Sin(a) * 0.6f);
                Blob(k, 1, c, new Vector3(1.0f, 0.8f, 1.0f), crown - Vector3.up * 0.4f, seed * 10 + i, 5, 8);
            }
            k.Lathe(0, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), new List<Vector2> { new Vector2(-0.2f, 0.08f), new Vector2(0.6f, 0.05f) }, 5);
            return SaveMesh(k, $"Tree_Bush{seed}");
        }

        // ---------- Collines lointaines ----------

        static void BuildHills(Transform root)
        {
            var k = new MeshKit();
            var center = new Vector3(0f, 0f, 100f);
            const int segA = 160, segR = 10;
            const float r0 = 450f, r1 = 980f;
            float H(float a, float r)
            {
                float u = a / (Mathf.PI * 2f);
                float ridge = 25f + 95f * Noise.Fbm(u, 0.37f, 8, 1, 4, 61);
                float lump = (Noise.Fbm(u, r / 2000f, 24, 2, 3, 62) - 0.5f) * 30f;
                return Mathf.Max(-2f, (ridge + lump) * S((r - r0) / 300f) - 2f);
            }
            var ids = new int[segA + 1, segR + 1];
            for (int i = 0; i <= segA; i++)
            for (int j = 0; j <= segR; j++)
            {
                float a = Mathf.PI * 2f * (i % segA) / segA;
                float r = Mathf.Lerp(r0, r1, j / (float)segR);
                float ea = Mathf.PI * 2f / segA * 0.5f, er = (r1 - r0) / segR * 0.5f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var tan = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                var p = center + dir * r + Vector3.up * H(a, r);
                var dpa = tan * r * (2f * ea) + Vector3.up * (H(a + ea, r) - H(a - ea, r));
                var dpr = dir * (2f * er) + Vector3.up * (H(a, r + er) - H(a, r - er));
                var n = Vector3.Cross(dpr, dpa).normalized;
                if (n.y < 0f) n = -n;
                ids[i, j] = k.V(p, n, new Vector2(a * r / 8f, r / 8f));
            }
            for (int i = 0; i < segA; i++)
            for (int j = 0; j < segR; j++)
                k.Quad(0, ids[i, j], ids[i + 1, j], ids[i + 1, j + 1], ids[i, j + 1]);
            var go = Make(k, "Hills", root, Materials.Hills);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
