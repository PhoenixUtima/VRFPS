using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Voitures et camionnettes garées en ville : dessins à nous, sans marque. Elles tiennent dans les collisions de <see cref="CityProp"/> (ce qui
    /// se voit est ce qui arrête). Dessinées nez vers +z, puis tournées : en ville, l'avant est +x.
    /// </summary>
    public static class CarMeshes
    {
        const string MeshDir = "Assets/VRFPS/Meshes/Cars", PrefabDir = "Assets/VRFPS/Prefabs/Cars";
        const int Paint = 0, Glass = 1, Dark = 2, Metal = 3, Lamp = 4, Red = 5;

        static readonly Color[] Paints =
        {
            new Color(0.12f, 0.22f, 0.36f), new Color(0.42f, 0.07f, 0.05f), new Color(0.72f, 0.71f, 0.67f), new Color(0.36f, 0.38f, 0.4f),
            new Color(0.10f, 0.17f, 0.12f), new Color(0.05f, 0.05f, 0.055f), new Color(0.5f, 0.38f, 0.2f),
        };

        static Material PaintOf(int i) => Weathered("CarPaint" + i, Paints[i], 0.74f);

        internal static Material Weathered(string name, Color color, float smoothness)
        {
            var m = Materials.Get(name, color, smoothness: smoothness);
            // Poussière et salissures par larges taches.
            m.SetTexture("_DetailAlbedoMap", ProceduralTextures.Albedo("Weather"));
            m.SetFloat("_DetailAlbedoMapScale", 0.55f);
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one * 0.45f);
            m.EnableKeyword("_DETAIL_SCALED");
            EditorUtility.SetDirty(m);
            return m;
        }

        public static void Fill(City city)
        {
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(PrefabDir);
            city.CarPaints = new Material[CityDetail.CarPaints];
            for (int i = 0; i < city.CarPaints.Length; i++) city.CarPaints[i] = PaintOf(i);
            city.Burnt = Materials.Textured("CarBurnt", "PaintedSteel", 1.1f, new Color(0.16f, 0.10f, 0.075f), "White");
            var mats = new[]
            {
                city.CarPaints[0], Materials.Get("CityCarGlass", new Color(0.10f, 0.13f, 0.15f), smoothness: 0.93f), Materials.Textured("CityDark", "Rubber", 0.6f, new Color(0.75f, 0.75f, 0.78f)),
                Materials.Get("CarRim", new Color(0.55f, 0.56f, 0.58f), smoothness: 0.7f), Materials.Get("CarLamp", new Color(0.82f, 0.85f, 0.86f), smoothness: 0.95f), Materials.Get("CarRed", new Color(0.45f, 0.03f, 0.02f), smoothness: 0.9f),
            };
            city.Cars = new[] { Save("Berline", Sedan, mats), Save("Ancienne", Old, mats), Save("Compacte", Hatch, mats), Save("Fourgon", k => Van(k, false), mats), Save("Minibus", k => Van(k, true), mats) };
        }

        static GameObject Save(string name, System.Action<MeshKit> shape, Material[] mats)
        {
            var k = new MeshKit();
            k.At(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), () => shape(k)); // l'avant en +x
            var go = new GameObject(name);
            var body = k.Build("Caisse", go.transform, $"{MeshDir}/{name}.asset", mats);
            Narrow(body.GetComponent<MeshFilter>().sharedMesh, name == "Fourgon" || name == "Minibus" ? 2.45f : 1.72f);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.008f, new[] { body.GetComponent<Renderer>() }) });
            lod.RecalculateBounds();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Vue de dessus, l'avant et l'arrière se resserrent après les roues : plus de face plate comme un mur.</summary>
        static void Narrow(Mesh mesh, float from)
        {
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) // ici l'avant est déjà en +x, la largeur en z
            {
                float past = Mathf.Abs(v[i].x) - from;
                if (past > 0f) v[i].z *= 1f - past * (v[i].x > 0f ? 0.30f : 0.17f);
            }
            mesh.vertices = v;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        static Vector2 P(float z, float y) => new Vector2(z, y);

        // ---------- Pièces communes ----------

        /// <summary>Bas de caisse vu de côté : le dessus donné, deux passages de roue ronds dessous.</summary>
        static List<Vector2> Side(float axle, float axleBack, float arch, float floor, float hub, params Vector2[] top)
        {
            var p = new List<Vector2>(top); // de l'avant vers l'arrière
            void Arch(float z)
            {
                float a0 = Mathf.Asin(Mathf.Clamp((floor - hub) / arch, -1f, 1f));
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Lerp(Mathf.PI - a0, a0, i / 10f);
                    p.Add(P(z + Mathf.Cos(a) * arch, hub + Mathf.Sin(a) * arch));
                }
            }
            p.Add(P(top[top.Length - 1].x, floor + 0.05f));
            Arch(-axleBack);
            Arch(axle);
            p.Add(P(top[0].x, floor + 0.05f));
            return p;
        }

        static void Flat(MeshKit k, int sub, Vector3 near, params Vector3[] p)
        {
            var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            if (Vector3.Dot(n, near) < 0f) n = -n;
            k.Face(sub, n, p);
        }

        /// <summary>Largeur de l'habitacle à cette hauteur : il se resserre vers le toit.</summary>
        struct Cab
        {
            public float Low, High, WideLow, WideHigh;
            public float At(float y) => Mathf.LerpUnclamped(WideLow, WideHigh, (y - Low) / (High - Low));
            public Vector3 V(Vector2 p, int s, float grow = 0f) => new Vector3(s * (At(p.y) + grow), p.y, p.x);
        }

        /// <summary>Habitacle : contour de côté (de l'avant vers l'arrière), toit arrondi, vitres posées dessus, montants entre elles.</summary>
        /// <param name="panes">Vitres de côté, en contours (z, y).</param>
        static void Cabin(MeshKit k, Cab c, Vector2[] line, bool rearGlass, params Vector2[][] panes)
        {
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                var up = new Vector3(0f, Mathf.Abs(b.x - a.x) + 0.01f, i == 0 ? 1f : i == line.Length - 2 ? -1f : 0f);
                Flat(k, Paint, up, c.V(a, -1), c.V(a, 1), c.V(b, 1), c.V(b, -1));
                bool front = i == 0, back = i == line.Length - 2;
                if (!front && !(back && rearGlass)) continue;
                // Pare-brise, lunette arrière : dans leur cadre, à fleur.
                Vector2 lo = front ? a : b, hi = front ? b : a, l = Vector2.Lerp(lo, hi, 0.08f), h = Vector2.Lerp(lo, hi, 0.93f);
                var out_ = Vector3.Cross(c.V(b, 1) - c.V(a, 1), Vector3.right).normalized;
                if (Vector3.Dot(out_, up) < 0f) out_ = -out_;
                out_ *= 0.006f;
                Flat(k, Glass, up, c.V(l, -1, -0.07f) + out_, c.V(l, 1, -0.07f) + out_, c.V(h, 1, -0.07f) + out_, c.V(h, -1, -0.07f) + out_);
                if (!front) continue;
                foreach (float x in new[] { -0.45f, 0.12f }) // essuie-glaces
                {
                    var w0 = Vector3.Lerp(c.V(l, -1), c.V(l, 1), 0.5f) + Vector3.right * x + out_ * 2f;
                    k.Box(Dark, w0 + new Vector3(0.2f, 0.012f, 0f), new Vector3(0.46f, 0.014f, 0.014f), 0.003f, Quaternion.Euler(0f, 0f, 6f));
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                var side = new Vector3[line.Length];
                for (int i = 0; i < line.Length; i++) side[i] = c.V(line[i], s);
                Flat(k, Paint, Vector3.right * s, side);
                foreach (var pane in panes)
                {
                    var glass = new Vector3[pane.Length];
                    var seal = new Vector3[pane.Length];
                    var mid = Vector2.zero;
                    foreach (var q in pane) mid += q / pane.Length;
                    for (int i = 0; i < pane.Length; i++) { glass[i] = c.V(pane[i], s, 0.007f); seal[i] = c.V(pane[i] + (pane[i] - mid).normalized * 0.022f, s, 0.004f); }
                    Flat(k, Dark, Vector3.right * s, seal);
                    Flat(k, Glass, Vector3.right * s, glass);
                }
            }
        }

        static void Wheel(MeshKit k, float x, float z, float r, float wide, bool caps)
        {
            int s = x > 0f ? 1 : -1;
            k.At(new Vector3(x, r, z), Quaternion.Euler(0f, s * 90f, 0f), () =>
            {
                float h = wide * 0.5f;
                k.Lathe(Dark, Vector3.zero, new[] { P(-h, r * 0.6f), P(-h, r * 0.93f), P(-h * 0.75f, r), P(h * 0.75f, r), P(h, r * 0.93f), P(h, r * 0.66f), P(h * 0.7f, r * 0.62f) }, 28, 50f);
                if (caps) k.Lathe(Metal, Vector3.zero, new[] { P(h * 0.7f, r * 0.63f), P(h * 0.95f, r * 0.55f), P(h * 0.8f, r * 0.35f), P(h * 1.05f, r * 0.16f), P(h * 1.1f, 0f) }, 24, 30f);
                else
                {
                    k.Lathe(Metal, Vector3.zero, new[] { P(h * 0.6f, r * 0.55f), P(h * 0.9f, r * 0.56f), P(h * 0.95f, r * 0.64f), P(h * 0.6f, r * 0.65f) }, 28, 30f);
                    k.Lathe(Dark, Vector3.zero, new[] { P(h * 0.1f, r * 0.6f), P(h * 0.12f, 0f) }, 20);
                    k.Lathe(Metal, Vector3.zero, new[] { P(h * 0.3f, r * 0.15f), P(h * 0.85f, r * 0.14f), P(h * 0.9f, 0f) }, 14);
                    for (int i = 0; i < 5; i++) k.At(Vector3.zero, Quaternion.Euler(0f, 0f, i * 72f), () => k.Box(Metal, new Vector3(0f, r * 0.36f, h * 0.72f), new Vector3(r * 0.17f, r * 0.5f, h * 0.22f), 0.008f));
                }
            });
        }

        static void Wheels(MeshKit k, float half, float axle, float back, float r, float wide, bool caps)
        {
            foreach (int s in new[] { -1, 1 })
            {
                Wheel(k, s * (half - wide * 0.5f - 0.015f), axle, r, wide, caps);
                Wheel(k, s * (half - wide * 0.5f - 0.015f), -back, r, wide, caps);
            }
            // Dessous sombre : on ne voit pas le jour à travers les passages de roue.
            k.Box(Dark, new Vector3(0f, 0.42f, (axle - back) * 0.5f), new Vector3(half * 2f - 0.5f, 0.36f, axle + back + 1f), 0.03f);
        }

        /// <summary>Joints de portière, poignées et bas de caisse, à fleur de la tôle.</summary>
        static void Doors(MeshKit k, float half, float low, float high, float handle, params float[] seams)
        {
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float z in seams) k.Box(Dark, new Vector3(s * (half + 0.0005f), (low + high) * 0.5f, z), new Vector3(0.004f, high - low, 0.009f), 0.001f);
                for (int i = 0; i + 1 < seams.Length; i++)
                    k.Box(Dark, new Vector3(s * (half + 0.012f), handle, seams[i + 1] + 0.15f), new Vector3(0.026f, 0.024f, 0.15f), 0.008f);
            }
        }

        static void Mirrors(MeshKit k, float half, float y, float z, int shell)
        {
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(shell, new Vector3(s * (half + 0.03f), y, z), new Vector3(0.17f, 0.12f, 0.09f), 0.03f);
                k.Box(Glass, new Vector3(s * (half + 0.03f), y, z - 0.046f), new Vector3(0.14f, 0.09f, 0.006f), 0.001f);
            }
        }

        static void Plate(MeshKit k, float y, float z) => k.Box(Lamp, new Vector3(0f, y, z), new Vector3(0.46f, 0.1f, 0.012f), 0.002f);

        // ---------- Modèles ----------

        /// <summary>Berline récente, tout en rondeurs tendues.</summary>
        static void Sedan(MeshKit k)
        {
            var side = Profile.Fillet(4, new Vector3(2.13f, 0.62f, 0.08f), new Vector3(2.02f, 0.76f, 0.12f), new Vector3(0.86f, 0.95f, 0.2f), new Vector3(-1.45f, 0.97f, 0.15f), new Vector3(-2.06f, 0.94f, 0.08f), new Vector3(-2.14f, 0.6f, 0.08f));
            k.Extrude(Paint, Side(1.33f, 1.33f, 0.385f, 0.2f, 0.32f, side.ToArray()), -0.9f, 0.9f, 0.075f);
            var c = new Cab { Low = 0.94f, High = 1.42f, WideLow = 0.8f, WideHigh = 0.61f };
            Cabin(k, c, new[] { P(0.95f, 0.93f), P(0.2f, 1.36f), P(0f, 1.405f), P(-0.45f, 1.42f), P(-0.85f, 1.37f), P(-1.62f, 0.95f) }, true,
                new[] { P(0.62f, 0.99f), P(0.12f, 1.31f), P(-0.27f, 1.355f), P(-0.27f, 0.99f) }, new[] { P(-0.34f, 0.99f), P(-0.34f, 1.355f), P(-0.8f, 1.32f), P(-1.15f, 1.13f), P(-1.12f, 0.99f) });
            Wheels(k, 0.9f, 1.33f, 1.33f, 0.32f, 0.21f, false);
            Doors(k, 0.9f, 0.32f, 0.93f, 0.83f, 0.78f, -0.3f, -1.05f);
            Mirrors(k, 0.86f, 1.0f, 0.62f, Paint);
            Nose(k, 0.9f, 2.13f, 0.62f, 0.66f, false);
            Tail(k, 0.9f, -2.14f, 0.78f, false);
        }

        /// <summary>Berline carrée des années quatre-vingt : pare-chocs noirs, enjoliveurs, baguette.</summary>
        static void Old(MeshKit k)
        {
            var side = Profile.Fillet(2, new Vector3(2.08f, 0.5f, 0.02f), new Vector3(2.05f, 0.83f, 0.04f), new Vector3(0.8f, 0.91f, 0.05f), new Vector3(-1.35f, 0.93f, 0.05f), new Vector3(-2.06f, 0.9f, 0.04f), new Vector3(-2.08f, 0.5f, 0.02f));
            k.Extrude(Paint, Side(1.3f, 1.3f, 0.36f, 0.24f, 0.31f, side.ToArray()), -0.88f, 0.88f, 0.035f);
            var c = new Cab { Low = 0.91f, High = 1.41f, WideLow = 0.82f, WideHigh = 0.67f };
            Cabin(k, c, new[] { P(0.82f, 0.9f), P(0.34f, 1.36f), P(0.2f, 1.4f), P(-0.95f, 1.41f), P(-1.08f, 1.37f), P(-1.38f, 0.92f) }, true,
                new[] { P(0.62f, 0.97f), P(0.27f, 1.33f), P(-0.22f, 1.35f), P(-0.22f, 0.97f) }, new[] { P(-0.29f, 0.97f), P(-0.29f, 1.35f), P(-0.92f, 1.35f), P(-0.98f, 0.97f) });
            Wheels(k, 0.88f, 1.3f, 1.3f, 0.31f, 0.18f, true);
            Doors(k, 0.88f, 0.34f, 0.9f, 0.8f, 0.72f, -0.26f, -1.02f);
            Mirrors(k, 0.87f, 0.99f, 0.6f, Dark);
            foreach (int s in new[] { -1, 1 }) k.Box(Dark, new Vector3(s * 0.885f, 0.6f, 0f), new Vector3(0.018f, 0.05f, 1.75f), 0.005f);
            Nose(k, 0.88f, 2.075f, 0.68f, 0.68f, true);
            Tail(k, 0.88f, -2.085f, 0.7f, true);
        }

        /// <summary>Petite cinq portes, arrière tronqué.</summary>
        static void Hatch(MeshKit k)
        {
            var side = Profile.Fillet(4, new Vector3(2.05f, 0.58f, 0.1f), new Vector3(1.9f, 0.82f, 0.16f), new Vector3(0.95f, 0.98f, 0.15f), new Vector3(-1.4f, 1f, 0.1f), new Vector3(-1.98f, 0.96f, 0.08f), new Vector3(-2.06f, 0.55f, 0.08f));
            k.Extrude(Paint, Side(1.3f, 1.32f, 0.375f, 0.22f, 0.31f, side.ToArray()), -0.88f, 0.88f, 0.09f);
            var c = new Cab { Low = 0.96f, High = 1.44f, WideLow = 0.8f, WideHigh = 0.64f };
            Cabin(k, c, new[] { P(1.04f, 0.96f), P(0.42f, 1.38f), P(0.2f, 1.43f), P(-0.6f, 1.44f), P(-1.38f, 1.39f), P(-1.9f, 0.96f) }, true,
                new[] { P(0.74f, 1.02f), P(0.32f, 1.34f), P(-0.2f, 1.38f), P(-0.2f, 1.02f) }, new[] { P(-0.27f, 1.02f), P(-0.27f, 1.38f), P(-0.95f, 1.36f), P(-0.95f, 1.02f) },
                new[] { P(-1.03f, 1.04f), P(-1.03f, 1.35f), P(-1.27f, 1.33f), P(-1.45f, 1.1f) });
            Wheels(k, 0.88f, 1.3f, 1.32f, 0.31f, 0.19f, false);
            Doors(k, 0.88f, 0.34f, 0.95f, 0.85f, 0.82f, -0.24f, -0.98f);
            Mirrors(k, 0.85f, 1.04f, 0.72f, Paint);
            Nose(k, 0.88f, 2.05f, 0.66f, 0.62f, false);
            Tail(k, 0.88f, -2.05f, 0.78f, false);
        }

        static void Nose(MeshKit k, float half, float z, float lamps, float grille, bool old)
        {
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(Dark, new Vector3(s * (half - 0.25f), lamps, z - 0.05f), new Vector3(0.4f, 0.17f, 0.12f), 0.03f, Quaternion.Euler(-12f, s * (old ? 0f : 16f), 0f));
                k.Box(Lamp, new Vector3(s * (half - 0.26f), lamps, z - 0.035f), new Vector3(0.34f, 0.12f, 0.12f), 0.03f, Quaternion.Euler(-12f, s * (old ? 0f : 16f), 0f));
                if (!old) k.Lathe(Lamp, new Vector3(s * (half - 0.24f), 0.38f, z - 0.03f), new[] { P(0f, 0.06f), P(0.05f, 0.05f), P(0.06f, 0f) }, 14);
            }
            k.Box(Dark, new Vector3(0f, grille, z - 0.03f), new Vector3(0.78f, 0.13f, 0.1f), 0.015f);
            for (int i = 0; i < 3; i++) k.Box(Metal, new Vector3(0f, grille - 0.04f + i * 0.04f, z + 0.022f), new Vector3(0.74f, 0.008f, 0.012f), 0.002f);
            if (old) k.Box(Dark, new Vector3(0f, 0.45f, z + 0.015f), new Vector3(half * 2f + 0.02f, 0.16f, 0.12f), 0.03f);
            else k.Box(Dark, new Vector3(0f, 0.38f, z - 0.045f), new Vector3(1.15f, 0.16f, 0.12f), 0.03f);
            Plate(k, old ? 0.45f : 0.5f, z + (old ? 0.08f : 0.025f));
        }

        static void Tail(MeshKit k, float half, float z, float lamps, bool old)
        {
            foreach (int s in new[] { -1, 1 })
                k.Box(Red, new Vector3(s * (half - (old ? 0.27f : 0.2f)), lamps, z + 0.045f), new Vector3(old ? 0.44f : 0.36f, 0.14f, 0.13f), 0.03f, Quaternion.Euler(0f, s * (old ? 0f : -12f), 0f));
            k.Box(Dark, new Vector3(0f, old ? 0.45f : 0.36f, z - (old ? 0.01f : -0.04f)), new Vector3(old ? half * 2f + 0.02f : 1.3f, 0.16f, 0.12f), 0.03f);
            Plate(k, old ? 0.68f : 0.6f, z - 0.004f);
            k.Lathe(Metal, new Vector3(-0.5f, 0.25f, z), new[] { P(-0.05f, 0.028f), P(0.2f, 0.03f) }, 12);
        }

        /// <summary>Fourgon tôlé, ou minibus vitré.</summary>
        static void Van(MeshKit k, bool windows)
        {
            const float half = 1.06f;
            var side = Profile.Fillet(4, new Vector3(2.92f, 0.62f, 0.1f), new Vector3(2.82f, 1.02f, 0.14f), new Vector3(1.86f, 1.32f, 0.1f), new Vector3(1.75f, 1.36f, 0.05f), new Vector3(-2.96f, 1.36f, 0.02f), new Vector3(-3f, 0.55f, 0.06f));
            k.Extrude(Paint, Side(2f, 1.95f, 0.43f, 0.26f, 0.36f, side.ToArray()), -half, half, 0.07f);
            var c = new Cab { Low = 1.34f, High = 2.36f, WideLow = 1.05f, WideHigh = 0.93f };
            var panes = new List<Vector2[]> { new[] { P(1.62f, 1.42f), P(1.05f, 2.06f), P(0.62f, 2.1f), P(0.62f, 1.42f) } };
            if (windows) foreach (float z in new[] { 0.5f, -0.62f, -1.74f }) panes.Add(new[] { P(z, 1.42f), P(z, 2.08f), P(z - 1.02f, 2.08f), P(z - 1.02f, 1.42f) });
            Cabin(k, c, new[] { P(1.86f, 1.34f), P(1f, 2.24f), P(0.75f, 2.34f), P(-2.75f, 2.36f), P(-2.92f, 2.3f), P(-2.98f, 1.34f) }, false, panes.ToArray());
            Wheels(k, half, 2f, 1.95f, 0.36f, 0.23f, true);
            Doors(k, half, 0.42f, 1.36f, 1.16f, 1.55f, 0.56f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(Dark, new Vector3(s * (half + 0.004f), 1.28f, -1.35f), new Vector3(0.018f, 0.035f, 2.1f), 0.004f); // rail de la porte de côté
                k.Box(Dark, new Vector3(s * (half + 0.001f), 0.85f, -0.62f), new Vector3(0.004f, 0.86f, 0.01f), 0.001f);
                k.Box(Dark, new Vector3(s * (half + 0.004f), 0.56f, 0f), new Vector3(0.02f, 0.12f, 2.9f), 0.006f);
                k.Box(Red, new Vector3(s * (half - 0.08f), 1.05f, -2.97f), new Vector3(0.12f, 0.42f, 0.07f), 0.015f);
                // Vitres arrière et charnières.
                k.Box(Glass, new Vector3(s * 0.46f, 1.78f, -2.965f), new Vector3(0.62f, 0.5f, 0.02f), 0.005f, Quaternion.Euler(-3.5f, 0f, 0f));
                foreach (float y in new[] { 0.7f, 1.25f }) k.Box(Dark, new Vector3(s * (half - 0.03f), y, -3.005f), new Vector3(0.05f, 0.12f, 0.02f), 0.004f);
                k.Box(Dark, new Vector3(s * (half + 0.07f), 1.62f, 1.62f), new Vector3(0.16f, 0.32f, 0.1f), 0.03f);
            }
            k.Box(Dark, new Vector3(0f, 1.3f, -3.003f), new Vector3(0.012f, 1.75f, 0.008f), 0.001f);
            Nose(k, half, 2.92f, 0.86f, 0.8f, true);
            k.Box(Dark, new Vector3(0f, 0.46f, -3.01f), new Vector3(half * 2f, 0.18f, 0.12f), 0.03f);
            Plate(k, 0.72f, -3.012f);
        }
    }
}
