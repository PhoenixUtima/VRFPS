using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Arbres générés : tronc et branches ramifiés, rameaux de feuilles découpés dans une texture dessinée par code (rien de téléchargé).
    /// Cinq espèces et l'arbre mort, deux modèles chacun, trois niveaux de détail. Servent en ville et au stand.
    /// </summary>
    public static class TreeAssets
    {
        public const string MeshDir = "Assets/VRFPS/Meshes/Trees", PrefabDir = "Assets/VRFPS/Prefabs/Trees";
        /// <summary>Seuil de découpe des feuilles.</summary>
        public const float Cutoff = 0.4f;
        public const int Details = 3;

        // ---------- Rameaux (textures) ----------

        struct Leaf
        {
            public Vector2 Base, Dir;
            public float Length, Width, Shade;
        }

        static Color32[] Sprig(int size, List<Leaf> leaves, List<(Vector2 a, Vector2 b, float r)> twigs, Color dark, Color light, bool lobed)
        {
            var px = new Color32[size * size];
            var clear = Color.Lerp(dark, light, 0.5f);
            clear.a = 0f;
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    var c = clear;
                    foreach (var (a, b, r) in twigs)
                    {
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                        if ((p - Vector2.Lerp(a, b, t)).magnitude < r) c = new Color(0.24f, 0.19f, 0.13f, 1f);
                    }
                    foreach (var l in leaves)
                    {
                        var d = p - l.Base;
                        float along = Vector2.Dot(d, l.Dir) / l.Length;
                        if (along < 0f || along > 1f) continue;
                        float aside = Mathf.Abs(l.Dir.x * d.y - l.Dir.y * d.x);
                        float half = l.Width * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(along, 0.8f)), 0.75f);
                        if (lobed) half *= 0.78f + 0.22f * Mathf.Cos(along * 6f * Mathf.PI);
                        if (aside > half) continue;
                        float vein = Mathf.Clamp01(aside / (half * 0.18f + 0.0005f));
                        c = Color.Lerp(dark, light, l.Shade) * Mathf.Lerp(0.72f, 1f, vein) * Mathf.Lerp(0.85f, 1.1f, along);
                        c.a = 1f;
                    }
                    px[y * size + x] = c;
                }
            });
            return px;
        }

        static Vector2 Turn(Vector2 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static string Relief(string name) => $"{ProceduralTextures.Dir}/Rameau{name}_N.png";

        static Texture2D LeafTexture(string name)
        {
            var path = $"{ProceduralTextures.Dir}/Leaves{name}.png";
            const int size = 512;
            if (File.Exists(Relief(name))) return AssetDatabase.LoadAssetAtPath<Texture2D>(path); // faits dans Blender : tools/blender/rameaux.py
            var rng = new System.Random(name.Length * 97 + name[0]);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var leaves = new List<Leaf>();
            var twigs = new List<(Vector2, Vector2, float)>();
            bool pine = name == "Pine", oak = name == "Oak";
            // Rameau : une tige, des tiges de côté, et les feuilles le long de chacune.
            var stems = new List<(Vector2 a, Vector2 b)> { (new Vector2(0.5f, 0.0f), new Vector2(0.5f, 0.86f)) };
            int sides = pine ? 11 : 8;
            for (int i = 0; i < sides; i++)
            {
                float t = Mathf.Clamp01(0.06f + 0.78f * i / (sides - 1f) + R(-0.05f, 0.05f));
                var from = new Vector2(0.5f, t * 0.86f);
                float reach = (pine ? 0.4f : 0.38f) * (1f - 0.5f * t) * R(0.55f, 1.15f);
                stems.Add((from, from + Turn(Vector2.up, (i % 2 == 0 ? 1f : -1f) * R(32f, 74f)) * reach));
            }
            foreach (var (a, b) in stems)
            {
                twigs.Add((a, b, pine ? 0.006f : 0.005f));
                var dir = (b - a).normalized;
                float length = (b - a).magnitude;
                float every = pine ? 0.009f : oak ? 0.05f : 0.042f;
                for (float s = pine ? 0.02f : 0.05f; s <= length; s += every)
                    for (int side = -1; side <= 1; side += 2)
                        if (pine || R(0f, 1f) < 0.82f) leaves.Add(new Leaf
                        {
                            Base = a + dir * s, Dir = Turn(dir, side * (pine ? R(32f, 55f) : R(35f, 70f))),
                            Length = pine ? R(0.07f, 0.1f) : oak ? R(0.085f, 0.13f) : R(0.06f, 0.1f),
                            Width = pine ? 0.0036f : oak ? R(0.028f, 0.036f) : R(0.022f, 0.03f), Shade = R(0f, 1f),
                        });
                if (!pine) leaves.Add(new Leaf { Base = b, Dir = dir, Length = 0.1f, Width = 0.03f, Shade = R(0f, 1f) });
            }
            // Mélange : sinon toutes les feuilles d'un côté passent devant.
            for (int i = leaves.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (leaves[i], leaves[j]) = (leaves[j], leaves[i]); }
            leaves.RemoveAll(l => l.Base.x + l.Dir.x * l.Length < 0.01f || l.Base.x + l.Dir.x * l.Length > 0.99f || l.Base.y + l.Dir.y * l.Length > 0.99f || l.Base.y + l.Dir.y * l.Length < 0.01f);

            if (name == "Grass")
            {
                leaves.Clear();
                twigs.Clear();
                for (int i = 0; i < 34; i++)
                {
                    float x = R(0.16f, 0.84f);
                    leaves.Add(new Leaf { Base = new Vector2(x, -0.12f), Dir = Turn(Vector2.up, (0.5f - x) * 46f + R(-16f, 16f)), Length = R(0.55f, 1.08f), Width = R(0.011f, 0.018f), Shade = R(0f, 1f) });
                }
            }

            var (dark, light) = name == "Grass" ? (new Color(0.24f, 0.30f, 0.13f), new Color(0.50f, 0.50f, 0.27f)) : pine ? (new Color(0.09f, 0.16f, 0.08f), new Color(0.19f, 0.28f, 0.13f))
                : oak ? (new Color(0.13f, 0.20f, 0.07f), new Color(0.27f, 0.35f, 0.13f))
                : (new Color(0.19f, 0.27f, 0.10f), new Color(0.37f, 0.43f, 0.18f));
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(Sprig(size, leaves, twigs, dark, light, oak));
            var bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            Directory.CreateDirectory(ProceduralTextures.Dir);
            if (!File.Exists(path) || !AreSame(File.ReadAllBytes(path), bytes))
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static bool AreSame(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);

        public static Material LeafMaterial(string name)
        {
            var mat = Materials.Get("Leaves" + name, Color.white, smoothness: 0.08f);
            mat.SetTexture("_BaseMap", LeafTexture(name));
            mat.SetTexture("_MainTex", LeafTexture(name));
            var relief = AssetDatabase.LoadAssetAtPath<Texture2D>(Relief(name));
            mat.SetTexture("_BumpMap", relief);
            mat.SetFloat("_BumpScale", 0.8f);
            if (relief) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
            if (relief) { mat.SetFloat("_Smoothness", 0.28f); mat.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.80f)); }
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", Cutoff);
            mat.SetFloat("_AlphaToMask", 1f); // bords adoucis par le MSAA
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.doubleSidedGI = true;
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- Squelette ----------

        sealed class Branch
        {
            public readonly List<Vector3> At = new List<Vector3>();
            public float From, To;
            public int Level;
        }

        struct Tuft
        {
            public Vector3 At, Dir, Flat;
            public float Size;
        }

        sealed class Skeleton
        {
            public readonly List<Branch> Branches = new List<Branch>();
            public readonly List<Tuft> Tufts = new List<Tuft>();
            public Vector3 Crown = Vector3.up * 5f;
            public System.Random Rng;

            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();

            /// <summary>Branche un peu tordue ; <paramref name="lift"/> la redresse vers le ciel (négatif : elle retombe).</summary>
            public Branch Grow(Vector3 from, Vector3 dir, float length, float r0, float r1, int level, int parts, float bend, float lift)
            {
                var b = new Branch { From = r0, To = r1, Level = level };
                b.At.Add(from);
                for (int i = 0; i < parts; i++)
                {
                    dir = (dir + new Vector3(R(-bend, bend), R(-bend, bend) * 0.5f + lift / parts, R(-bend, bend))).normalized;
                    from += dir * (length / parts);
                    b.At.Add(from);
                }
                Branches.Add(b);
                return b;
            }

            public (Vector3 at, Vector3 dir, float r) Along(Branch b, float t)
            {
                float f = Mathf.Clamp(t * (b.At.Count - 1), 0f, b.At.Count - 1.001f);
                int i = (int)f;
                return (Vector3.Lerp(b.At[i], b.At[i + 1], f - i), (b.At[i + 1] - b.At[i]).normalized, Mathf.Lerp(b.From, b.To, t));
            }

            public void Leaves(Vector3 at, Vector3 dir, float size, float flat)
            {
                var side = Vector3.ProjectOnPlane(new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)), dir).normalized;
                var up = Vector3.ProjectOnPlane(Vector3.up, dir);
                Tufts.Add(new Tuft { At = at, Dir = dir, Flat = Vector3.Slerp(side, up.sqrMagnitude > 0.01f ? up.normalized : side, flat).normalized, Size = size });
            }
        }

        /// <summary>Direction autour d'un axe : écartée de <paramref name="open"/> degrés, tournée de <paramref name="around"/>.</summary>
        static Vector3 Off(Vector3 axis, float open, float around)
        {
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            return Quaternion.AngleAxis(around, axis) * Quaternion.AngleAxis(open, side) * axis;
        }

        static Skeleton Plan(TreeKind kind, int model)
        {
            var k = new Skeleton { Rng = new System.Random(1000 + (int)kind * 17 + model * 101) };
            switch (kind)
            {
                case TreeKind.Pine: Conifer(k); break;
                case TreeKind.Oak: Broadleaf(k, k.R(2.2f, 2.9f), 0.3f, true); break;
                case TreeKind.Dead: Broadleaf(k, k.R(2.4f, 3.4f), 0.24f, false); break;
                case TreeKind.Birch: Slender(k, k.R(9.5f, 11.5f), 0.14f, 2.3f, 46, 46f, 2.3f, -0.5f, 0.62f, 0.24f); break;
                case TreeKind.Poplar: Slender(k, k.R(13f, 15.5f), 0.22f, 1.5f, 70, 24f, 2.6f, 0.45f, 0.85f, 0.4f); break;
                default: Shrub(k); break;
            }
            return k;
        }

        static void Conifer(Skeleton k)
        {
            float h = k.R(11.5f, 14.5f);
            var trunk = k.Grow(Vector3.down * 0.3f, Vector3.up, h, 0.22f, 0.02f, 0, 7, 0.02f, 0f);
            float around = 0f, first = k.R(1.9f, 2.6f);
            for (float y = first; y < h - 0.5f; y += Mathf.Lerp(0.42f, 0.3f, y / h))
            {
                float f = (y - first) / (h - first), reach = Mathf.Lerp(2.7f, 0.35f, Mathf.Pow(f, 0.85f)) * k.R(0.82f, 1.12f);
                int n = f > 0.85f ? 4 : 6;
                around += 37f;
                var (at, _, _) = k.Along(trunk, y / h);
                for (int i = 0; i < n; i++)
                {
                    if (f < 0.12f && k.R(0f, 1f) < 0.45f) continue; // le bas se dégarnit
                    var dir = Off(Vector3.up, Mathf.Lerp(98f, 58f, f) + k.R(-7f, 7f), around + 360f * i / n + k.R(-14f, 14f));
                    float len = reach * k.R(0.8f, 1.1f);
                    var b = k.Grow(at, dir, len, Mathf.Lerp(0.035f, 0.012f, f), 0.005f, 1, 3, 0.05f, 0.16f);
                    int tufts = Mathf.Max(1, Mathf.RoundToInt(len / 0.45f));
                    for (int t = 0; t < tufts; t++)
                    {
                        var (p, d, _) = k.Along(b, (t + 0.35f) / tufts);
                        k.Leaves(p, (d + Vector3.down * 0.12f).normalized, Mathf.Lerp(1.25f, 0.75f, f), t % 2 == 0 ? 0.95f : 0.45f);
                    }
                }
            }
            for (int i = 0; i < 3; i++) k.Leaves(new Vector3(0f, h - 1f, 0f), Off(Vector3.up, 8f, i * 120f), 0.9f, 0f);
            k.Crown = new Vector3(0f, h * 0.45f, 0f);
        }

        static void Broadleaf(Skeleton k, float bole, float r, bool leafy)
        {
            var trunk = k.Grow(Vector3.down * 0.3f, Off(Vector3.up, k.R(0f, 5f), k.R(0f, 360f)), bole + 0.3f, r, r * 0.72f, 0, 4, 0.06f, 0f);
            var fork = trunk.At[trunk.At.Count - 1];
            int limbs = k.Rng.Next(4, 6);
            float turn = k.R(0f, 360f);
            for (int i = 0; i <= limbs; i++)
            {
                bool leader = i == limbs; // une charpentière monte au milieu
                var dir = leader ? Off(Vector3.up, k.R(3f, 14f), k.R(0f, 360f)) : Off(Vector3.up, k.R(42f, 64f), turn + 360f * i / limbs + k.R(-18f, 18f));
                float len = leader ? k.R(3.8f, 4.8f) : k.R(3.4f, 4.5f);
                var from = leader ? fork : Vector3.Lerp(fork, trunk.At[trunk.At.Count - 2], k.R(0f, 0.6f));
                var limb = k.Grow(from, dir, len, r * (leader ? 0.55f : 0.46f), r * 0.14f, 1, 5, 0.17f, leader ? 0.1f : 0.35f);
                int boughs = 8;
                for (int b = 0; b < boughs; b++)
                {
                    var (at, d, rr) = k.Along(limb, 0.22f + 0.78f * b / (boughs - 1f));
                    var bough = k.Grow(at, Off(d, k.R(32f, 62f), b * 137f + k.R(-25f, 25f)), k.R(1.1f, 1.9f), rr * 0.55f, 0.012f, 2, 3, 0.2f, 0.15f);
                    for (int t = 0; t < 6; t++)
                    {
                        var (p, td, tr) = k.Along(bough, 0.2f + 0.8f * t / 5f);
                        var twig = Off(td, k.R(25f, 65f), t * 137f + k.R(-30f, 30f));
                        if (leafy) k.Leaves(p, twig, k.R(0.8f, 1.1f), 0.35f);
                        else k.Grow(p, twig, k.R(0.5f, 1f), Mathf.Max(0.008f, tr * 0.6f), 0.003f, 3, 2, 0.25f, 0.1f);
                    }
                }
            }
            k.Crown = fork + Vector3.up * 1.4f;
        }

        static void Slender(Skeleton k, float h, float r, float first, int count, float open, float reach, float lift, float size, float every)
        {
            var trunk = k.Grow(Vector3.down * 0.3f, Off(Vector3.up, k.R(0f, 3f), k.R(0f, 360f)), h, r, 0.015f, 0, 8, 0.045f, 0.03f);
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Lerp(first / h, 0.97f, i / (count - 1f)), f = i / (count - 1f);
                var (at, d, rr) = k.Along(trunk, t);
                float len = reach * Mathf.Lerp(1f, 0.35f, f) * Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(f * 5f)) * k.R(0.8f, 1.15f);
                var b = k.Grow(at, Off(d, open + k.R(-8f, 8f), i * 137.5f), len, Mathf.Min(0.045f, rr * 0.5f), 0.005f, 1, 4, 0.1f, lift);
                int tufts = Mathf.Max(2, Mathf.RoundToInt(len / every));
                for (int n = 0; n < tufts; n++)
                {
                    var (p, bd, _) = k.Along(b, 0.2f + 0.8f * n / (tufts - 1f));
                    k.Leaves(p, Off(bd, k.R(15f, 55f), n * 137f + k.R(-30f, 30f)), size * k.R(0.85f, 1.15f), 0.2f);
                }
            }
            k.Leaves(trunk.At[trunk.At.Count - 1] + Vector3.down * 0.4f, Vector3.up, size, 0f);
            k.Crown = new Vector3(0f, h * 0.55f, 0f);
        }

        static void Shrub(Skeleton k)
        {
            for (int i = 0; i < 9; i++)
            {
                var stem = k.Grow(new Vector3(k.R(-0.15f, 0.15f), -0.1f, k.R(-0.15f, 0.15f)), Off(Vector3.up, k.R(12f, 58f), i * 137f), k.R(0.9f, 1.5f), 0.022f, 0.005f, 1, 3, 0.16f, 0.2f);
                for (int t = 0; t < 6; t++)
                {
                    var (p, d, _) = k.Along(stem, 0.2f + 0.8f * t / 5f);
                    k.Leaves(p, Off(d, k.R(20f, 65f), t * 137f + k.R(-30f, 30f)), k.R(0.6f, 0.85f), 0.25f);
                }
            }
            k.Crown = Vector3.up * 0.3f;
        }

        // ---------- Maillages ----------

        /// <summary>Tube à section ronde le long d'une branche, normales lisses.</summary>
        static void Tube(MeshKit m, Branch b, int sides, int skip)
        {
            int[] last = null;
            float run = 0f;
            for (int i = 0; i < b.At.Count; i += skip)
            {
                if (i + skip >= b.At.Count) i = b.At.Count - 1; // toujours jusqu'au bout
                float r = Mathf.Lerp(b.From, b.To, b.Level == 0 ? Mathf.InverseLerp(b.At[0].y, b.At[b.At.Count - 1].y, b.At[i].y) : i / (b.At.Count - 1f));
                var axis = (b.At[Mathf.Min(i + 1, b.At.Count - 1)] - b.At[Mathf.Max(i - 1, 0)]).normalized;
                var x = Vector3.Cross(axis, Mathf.Abs(axis.z) > 0.9f ? Vector3.right : Vector3.forward).normalized;
                var y = Vector3.Cross(axis, x);
                if (i > 0) run += Vector3.Distance(b.At[i], b.At[Mathf.Max(0, i - skip)]);
                var ring = new int[sides + 1];
                for (int s = 0; s <= sides; s++)
                {
                    float a = 2f * Mathf.PI * s / sides;
                    var n = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                    // Pied évasé, avec le départ des racines ; tronc un peu bosselé.
                    float high = b.At[i].y, wide = r;
                    if (b.Level == 0) wide *= 1f + Mathf.Exp(-Mathf.Max(0f, high) * 3.2f) * (0.42f + 0.34f * Mathf.Cos(a * 5f + b.From * 90f)) + 0.05f * Mathf.Sin(a * 3f + high * 2.1f);
                    ring[s] = m.V(b.At[i] + n * wide, n, new Vector2(s / (float)sides * Mathf.Max(0.3f, 2f * Mathf.PI * b.From), run));
                }
                if (last != null)
                    for (int s = 0; s < sides; s++) m.Quad(0, last[s], last[s + 1], ring[s + 1], ring[s]);
                last = ring;
            }
        }

        /// <summary>Tranches de plus au pied du tronc, là où il s'évase.</summary>
        static void Rings(Branch b)
        {
            var foot = b.At[0];
            var next = b.At[1];
            int k = 1;
            foreach (float high in new[] { 0f, 0.12f, 0.3f, 0.6f, 1.1f })
            {
                float t = (high - foot.y) / (next.y - foot.y);
                if (t > 0.02f && t < 0.95f) b.At.Insert(k++, Vector3.Lerp(foot, next, t));
            }
        }

        static void Card(MeshKit m, Tuft t, Vector3 crown, float size, Vector3 flat, bool curved = false)
        {
            var side = Vector3.Cross(t.Dir, flat).normalized * (size * 0.5f);
            var end = t.Dir * size;
            int Corner(Vector3 p, Vector2 uv)
            {
                // Lumière du houppier entier, pas de chaque feuille : ombres douces, dessous sombre.
                var n = ((p - crown).normalized + Vector3.up * 0.35f + flat * 0.25f).normalized;
                return m.V(p, n, uv);
            }
            var at = t.At - t.Dir * (size * 0.06f);
            if (curved)
            {
                // De près, le rameau retombe et se creuse au lieu d'être une feuille de carton.
                const int n = 3;
                var down = Vector3.down * (size * 0.16f);
                var dish = flat * (size * 0.07f);
                int[] last = null;
                for (int i = 0; i <= n; i++)
                {
                    float v = i / (float)n;
                    var mid = at + end * v + down * (v * v);
                    var row = new[] { Corner(mid - side + dish, new Vector2(0f, v)), Corner(mid - dish * 0.4f, new Vector2(0.5f, v)), Corner(mid + side + dish, new Vector2(1f, v)) };
                    if (last != null) for (int s = 0; s < 2; s++) m.Quad(1, last[s], last[s + 1], row[s + 1], row[s]);
                    last = row;
                }
                return;
            }
            m.Quad(1, Corner(at - side, new Vector2(0f, 0f)), Corner(at + side, new Vector2(1f, 0f)), Corner(at + side + end, new Vector2(1f, 1f)), Corner(at - side + end, new Vector2(0f, 1f)));
        }

        /// <summary>Maillage d'un arbre au détail 0 (près), 1 ou 2 (loin). Moins de rameaux, mais plus grands : la silhouette reste.</summary>
        static Mesh Build(TreeKind kind, int model, int detail)
        {
            var k = Plan(kind, model);
            var m = new MeshKit();
            foreach (var b in k.Branches)
            {
                int thinnest = kind == TreeKind.Dead ? 3 - detail : 2 - detail;
                if (b.Level > thinnest) continue;
                int sides = b.Level == 0 ? (detail == 0 ? 20 : detail == 1 ? 8 : 4) : b.Level == 1 ? (detail == 0 ? 7 : 3) : detail == 0 ? 4 : 3;
                if (b.Level == 0 && detail < 2) Rings(b);
                Tube(m, b, sides, detail == 0 ? 1 : detail == 1 ? 2 : 4);
            }
            int every = detail == 0 ? 1 : detail == 1 ? 2 : 6;
            float grow = detail == 0 ? 1f : detail == 1 ? 1.3f : 2f;
            for (int i = 0; i < k.Tufts.Count; i += every)
            {
                var t = k.Tufts[i];
                Card(m, t, k.Crown, t.Size * grow, t.Flat, detail == 0);
                if (detail < 2 && kind != TreeKind.Pine) Card(m, t, k.Crown, t.Size * grow, Vector3.Cross(t.Dir, t.Flat).normalized);
            }
            return MeshKit.Save(m.ToMesh($"{kind}{model + 1}_{detail}"), $"{MeshDir}/{kind}{model + 1}_{detail}.asset");
        }

        // ---------- Prefabs ----------

        static GameObject[] s_prefabs;

        public static Material[] MaterialsOf(TreeKind kind)
        {
            var bark = kind == TreeKind.Birch ? Materials.Textured("BirchBark", "BirchBark", 0.9f, Color.white)
                : kind == TreeKind.Dead ? Materials.Textured("DeadBark", "Bark", 1.2f, new Color(1f, 0.98f, 0.95f)) : Materials.Bark;
            if (kind == TreeKind.Dead) return new[] { bark };
            var leaves = LeafMaterial(kind == TreeKind.Pine ? "Pine" : kind == TreeKind.Oak || kind == TreeKind.Bush ? "Oak" : "Birch");
            return new[] { bark, leaves };
        }

        public static Mesh MeshOf(TreeKind kind, int model, int detail)
        {
            All();
            return AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshDir}/{kind}{model + 1}_{detail}.asset");
        }

        /// <summary>Tous les arbres, rangés par espèce puis modèle (ordre attendu par City.Trees).</summary>
        public static GameObject[] All()
        {
            if (s_prefabs != null && s_prefabs[0]) return s_prefabs;
            Directory.CreateDirectory(PrefabDir);
            var made = new List<GameObject>();
            var report = "";
            foreach (TreeKind kind in Enum.GetValues(typeof(TreeKind)))
            {
                var mats = MaterialsOf(kind);
                for (int model = 0; model < CityPlan.TreeModels; model++)
                {
                    var go = new GameObject($"{kind}{model + 1}");
                    var levels = new LOD[Details];
                    float[] until = { 0.32f, 0.11f, 0.008f };
                    for (int d = 0; d < Details; d++)
                    {
                        var part = new GameObject("Détail " + d);
                        part.transform.SetParent(go.transform, false);
                        var mesh = Build(kind, model, d);
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = part.AddComponent<MeshRenderer>();
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = d < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        levels[d] = new LOD(until[d], new Renderer[] { r });
                        long tris = 0;
                        for (int s = 0; s < mesh.subMeshCount; s++) tris += mesh.GetIndexCount(s) / 3;
                        report += $" {mesh.name}:{tris}";
                    }
                    var group = go.AddComponent<LODGroup>();
                    group.SetLODs(levels);
                    group.RecalculateBounds();
                    made.Add(PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{go.name}.prefab"));
                    Object.DestroyImmediate(go);
                }
            }
            Debug.Log("[VRFPS] arbres (triangles) :" + report);
            return s_prefabs = made.ToArray();
        }
    }
}
