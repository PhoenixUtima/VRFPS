using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static VRFPS.EditorTools.Noise;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Textures générées par code, sans téléchargement. Chaque jeu produit trois PNG :
    ///   {nom}_A : couleur (sRGB) ;
    ///   {nom}_N : normal map, dérivée d'une hauteur ;
    ///   {nom}_M : masque linéaire au format URP Lit (R = métal, G = occlusion, A = lissé).
    /// Les fichiers ne sont réécrits que si leur contenu change. Les réglages d'import sont posés par
    /// <see cref="TextureImportRules"/> selon le suffixe.
    /// </summary>
    public static class ProceduralTextures
    {
        public const string Dir = "Assets/VRFPS/Textures";
        public const int Version = 1;

        /// <summary>Un texel : couleur sRGB, hauteur [0,1], métal, occlusion, lissé.</summary>
        public struct Px
        {
            public Color Albedo;
            public float Height, Metal, Ao, Smooth;
        }

        /// <summary>Description d'un jeu de textures.</summary>
        public sealed class Set
        {
            public string Name;
            public int Size;
            /// <summary>Force du relief de la normal map : pente par unité de hauteur et par texel (à 512 px).</summary>
            public float Relief;
            /// <summary>Variantes de couleur ; la hauteur et le masque sont communs (variante 0).</summary>
            public string[] Variants = { "" };
            public Func<float, float, int, Px> Shade;
        }

        public static string AlbedoPath(string set, string variant = "") => $"{Dir}/{set}{variant}_A.png";
        public static string NormalPath(string set) => $"{Dir}/{set}_N.png";
        public static string MaskPath(string set) => $"{Dir}/{set}_M.png";

        /// <summary>Jeux venus de matières photographiées (CC0, tools/matieres.py) : leurs fichiers ne sont pas recalculés ici.</summary>
        static readonly HashSet<string> Photographed = new HashSet<string>
        {
            "Asphalt", "Brick", "Concrete", "Plaster", "Tiles", "Wood", "GrassDry", "Dirt", "Gravel", "Bark", "FloorTile", "PaintedSteel", "Burlap",
            "Anodized", "GunWorn", "BarrelSteel", "Rubber", "Camo", "Cordura", "PlasterWorn", "Grime", "Rock",
        };

        static readonly Dictionary<string, Set> s_sets = new Dictionary<string, Set>();
        static bool s_built;

        public static IEnumerable<Set> All
        {
            get
            {
                if (s_sets.Count == 0) foreach (var s in Define()) s_sets[s.Name] = s;
                return s_sets.Values;
            }
        }

        /// <summary>Génère (ou vérifie) toutes les textures. Appelé une fois par génération des assets.</summary>
        public static void BuildAll()
        {
            if (s_built) return;
            Directory.CreateDirectory(Dir);
            var changed = new List<string>();
            foreach (var set in All) if (!Photographed.Contains(set.Name)) changed.AddRange(Generate(set));
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in changed) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh();
            s_built = true;
            Debug.Log($"[VRFPS] textures OK ({changed.Count} fichiers réécrits)");
        }

        public static Texture2D Albedo(string set, string variant = "") => Load(AlbedoPath(set, variant));
        public static Texture2D Normal(string set) => Load(NormalPath(set));
        public static Texture2D Mask(string set) => Load(MaskPath(set));

        static Texture2D Load(string path)
        {
            BuildAll();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                   ?? throw new Exception("Texture introuvable : " + path);
        }

        // ---------- Génération ----------

        static List<string> Generate(Set set)
        {
            int n = set.Size;
            var height = new float[n * n];
            var mask = new Color32[n * n];
            var albedos = new Color32[set.Variants.Length][];
            for (int k = 0; k < albedos.Length; k++) albedos[k] = new Color32[n * n];

            Parallel.For(0, n, y =>
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    int i = y * n + x;
                    for (int k = 0; k < albedos.Length; k++)
                    {
                        var p = set.Shade(u, v, k);
                        albedos[k][i] = (Color32)Clamp(p.Albedo);
                        if (k != 0) continue;
                        height[i] = p.Height;
                        mask[i] = new Color32(B(p.Metal), B(p.Ao), 0, B(p.Smooth));
                    }
                }
            });

            var normal = new Color32[n * n];
            float k8 = set.Relief * n / 512f;
            Parallel.For(0, n, y =>
            {
                int yu = (y + 1) % n, yd = (y + n - 1) % n;
                for (int x = 0; x < n; x++)
                {
                    int xr = (x + 1) % n, xl = (x + n - 1) % n;
                    float dx = (height[y * n + xr] - height[y * n + xl]) * 0.5f;
                    float dy = (height[yu * n + x] - height[yd * n + x]) * 0.5f;
                    var nv = new Vector3(-dx * k8, -dy * k8, 1f).normalized;
                    normal[y * n + x] = new Color32(B(nv.x * 0.5f + 0.5f), B(nv.y * 0.5f + 0.5f), B(nv.z * 0.5f + 0.5f), 255);
                }
            });

            var written = new List<string>();
            for (int k = 0; k < albedos.Length; k++)
                if (WritePng(AlbedoPath(set.Name, set.Variants[k]), albedos[k], n, false)) written.Add(AlbedoPath(set.Name, set.Variants[k]));
            if (WritePng(NormalPath(set.Name), normal, n, false)) written.Add(NormalPath(set.Name));
            if (WritePng(MaskPath(set.Name), mask, n, true)) written.Add(MaskPath(set.Name));
            return written;
        }

        static byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);
        static Color Clamp(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

        static bool WritePng(string path, Color32[] px, int size, bool alpha)
        {
            var tex = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false, true);
            tex.SetPixels32(px);
            var bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return false;
            File.WriteAllBytes(path, bytes);
            return true;
        }

        // ---------- Matières ----------

        static Color C(float r, float g, float b) => new Color(r, g, b);
        static Color Mix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, Mathf.Clamp01(t));
        static Color Mul(Color a, float k) => new Color(a.r * k, a.g * k, a.b * k);

        static IEnumerable<Set> Define()
        {
            // Gravier du sol : cailloux (deux tailles) dans une matrice de sable, taches larges.
            yield return new Set
            {
                Name = "Gravel", Size = 1024, Relief = 10f,
                Shade = (u, v, _) =>
                {
                    var big = Voronoi(u, v, 36, 11);
                    var small = Voronoi(u, v, 96, 23);
                    float patch = Fbm(u, v, 3, 4, 31);
                    float grain = Fbm(u, v, 128, 2, 41);
                    float sBig = CellRand(big.Id, 5) < 0.62f ? Smooth(0.02f, 0.22f, big.Edge) : 0f;
                    float sSmall = CellRand(small.Id, 6) < 0.55f ? Smooth(0.03f, 0.25f, small.Edge) : 0f;
                    float hBig = Mathf.Sqrt(sBig) * (0.7f + 0.3f * CellRand(big.Id, 9));
                    float hSmall = Mathf.Sqrt(sSmall) * 0.55f;
                    float h = Mathf.Max(hBig, hSmall) * 0.85f + grain * 0.15f;

                    var sand = Mix(C(0.50f, 0.45f, 0.37f), C(0.60f, 0.55f, 0.46f), grain * 1.4f - 0.2f);
                    sand = Mix(sand, C(0.42f, 0.38f, 0.31f), Smooth(0.55f, 0.8f, patch));
                    bool onBig = hBig >= hSmall;
                    float r = CellRand(onBig ? big.Id : small.Id, onBig ? 13 : 17);
                    var stone = r < 0.35f ? C(0.55f, 0.54f, 0.51f) : r < 0.6f ? C(0.63f, 0.58f, 0.49f)
                        : r < 0.8f ? C(0.40f, 0.39f, 0.37f) : C(0.52f, 0.44f, 0.36f);
                    stone = Mul(stone, 0.85f + 0.3f * Fbm(u, v, 64, 2, 51));
                    float s = onBig ? sBig : sSmall;
                    var col = Mix(sand, stone, Smooth(0.05f, 0.35f, s));
                    col = Mul(col, 0.9f + 0.18f * patch);
                    return new Px
                    {
                        Albedo = col, Height = h, Metal = 0f,
                        Ao = Mathf.Lerp(0.45f, 1f, Smooth(0f, 0.45f, h)),
                        Smooth = Mathf.Lerp(0.12f, 0.38f, s),
                    };
                },
            };

            // Terre des buttes : sol brun, mottes, quelques cailloux.
            yield return new Set
            {
                Name = "Dirt", Size = 1024, Relief = 8f,
                Shade = (u, v, _) =>
                {
                    float f = Fbm(u, v, 4, 6, 61);
                    float fine = Fbm(u, v, 64, 3, 67);
                    var clod = Voronoi(u, v, 24, 71, 1f);
                    var peb = Voronoi(u, v, 80, 73);
                    float c = CellRand(clod.Id, 3) < 0.5f ? Smooth(0.0f, 0.3f, clod.Edge) : 0f;
                    float p = CellRand(peb.Id, 4) < 0.12f ? Smooth(0.05f, 0.25f, peb.Edge) : 0f;
                    float h = f * 0.45f + c * 0.35f + fine * 0.15f + p * 0.4f;
                    var dry = C(0.56f, 0.45f, 0.33f);
                    var wet = C(0.36f, 0.27f, 0.19f);
                    var col = Mix(wet, dry, Smooth(0.3f, 0.75f, f + fine * 0.3f - 0.1f));
                    col = Mix(col, C(0.52f, 0.5f, 0.47f), Smooth(0.2f, 0.6f, p));
                    col = Mul(col, 0.85f + 0.25f * c);
                    return new Px
                    {
                        Albedo = col, Height = h, Metal = 0f,
                        Ao = Mathf.Lerp(0.55f, 1f, Smooth(0.1f, 0.6f, h)),
                        Smooth = 0.08f + 0.2f * p,
                    };
                },
            };

            // Herbe sèche autour du stand.
            yield return new Set
            {
                Name = "GrassDry", Size = 512, Relief = 4f,
                Shade = (u, v, _) =>
                {
                    float patch = Fbm(u, v, 3, 4, 81);
                    float blades = Fbm(u, v, 48, 160, 2, 83);
                    float speck = Fbm(u, v, 96, 2, 87);
                    var straw = C(0.62f, 0.55f, 0.34f);
                    var green = C(0.36f, 0.40f, 0.21f);
                    var col = Mix(green, straw, Smooth(0.35f, 0.7f, patch + (speck - 0.5f) * 0.4f));
                    col = Mul(col, 0.7f + 0.5f * blades);
                    float h = blades * 0.6f + speck * 0.4f;
                    return new Px { Albedo = col, Height = h, Metal = 0f, Ao = Mathf.Lerp(0.6f, 1f, h), Smooth = 0.12f };
                },
            };

            // Béton du pas de tir : granulats, pores, taches, finition au balai, joints sciés (bord de tuile).
            yield return new Set
            {
                Name = "Concrete", Size = 1024, Relief = 4f,
                Shade = (u, v, _) =>
                {
                    float stain = Fbm(u, v, 3, 5, 91);
                    float agg = Fbm(u, v, 160, 2, 93);
                    float broom = Perlin(u, v, 3, 420, 97) * 0.5f + 0.5f;
                    var pore = Voronoi(u, v, 150, 99);
                    float hole = CellRand(pore.Id, 2) < 0.25f ? 1f - Smooth(0.05f, 0.14f, pore.F1) : 0f;
                    float jointDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float joint = 1f - Smooth(0.0012f, 0.0028f, jointDist);
                    float h = 0.6f + agg * 0.15f + broom * 0.08f - hole * 0.35f - joint * 0.5f;
                    var col = Mix(C(0.62f, 0.61f, 0.58f), C(0.52f, 0.5f, 0.46f), Smooth(0.45f, 0.75f, stain));
                    col = Mul(col, 0.92f + 0.16f * agg - 0.35f * hole - 0.45f * joint);
                    return new Px
                    {
                        Albedo = col, Height = h, Metal = 0f,
                        Ao = 1f - hole * 0.5f - joint * 0.6f,
                        Smooth = 0.22f + 0.1f * (1f - stain),
                    };
                },
            };

            // Planches de bois vieilli : 8 planches par tuile (le long de v), veinage déformé, nœuds, joints.
            yield return new Set
            {
                Name = "Wood", Size = 1024, Relief = 5f,
                // Planches empilées selon v, fil du bois selon u (le long des planches de l'établi).
                Shade = (v, u, _) =>
                {
                    const int planks = 8;
                    int pi = Mathf.FloorToInt(u * planks);
                    float lu = u * planks - pi;
                    float pr = Rand(pi, 0, 101);
                    float warp = Fbm(u, v, 4, 1, 4, 103 + pi);
                    float ring = Mathf.Sin((lu * 7f + warp * 5f + pr * 9f) * 6.2831853f) * 0.5f + 0.5f;
                    float fiber = Fbm(u, v, 96, 8, 2, 107);
                    var knot = Voronoi(u, v, 6, 109 + pi, 0.8f);
                    float k = CellRand(knot.Id, 1) < 0.18f ? 1f - Smooth(0.03f, 0.12f, knot.F1) : 0f;
                    // Bout de planche : un joint en travers, décalé selon la planche.
                    float end = Mathf.Abs(Frac(v + pr) - 0.5f) * 2f;
                    float seam = Mathf.Max(1f - Smooth(0.0f, 0.05f, Mathf.Min(lu, 1f - lu)),
                        Smooth(0.996f, 0.999f, end));
                    var light = Mix(C(0.58f, 0.45f, 0.31f), C(0.5f, 0.47f, 0.42f), pr * 0.6f); // grisaillé
                    var dark = Mix(C(0.40f, 0.29f, 0.19f), C(0.36f, 0.33f, 0.29f), pr * 0.6f);
                    var col = Mix(dark, light, ring * 0.6f + fiber * 0.4f);
                    col = Mix(col, C(0.25f, 0.17f, 0.11f), k * 0.8f);
                    col = Mul(col, 1f - seam * 0.6f);
                    float h = 0.55f + ring * 0.12f + fiber * 0.15f - seam * 0.5f - k * 0.1f;
                    return new Px
                    {
                        Albedo = col, Height = h, Metal = 0f,
                        Ao = 1f - seam * 0.6f,
                        Smooth = 0.25f + 0.1f * ring,
                    };
                },
            };

            // Écorce : fissures verticales.
            yield return new Set
            {
                Name = "Bark", Size = 512, Relief = 8f,
                Shade = (u, v, _) =>
                {
                    float ridge = 1f - Mathf.Abs(Perlin(u, v, 10, 3, 111) * 1.6f);
                    float fine = Fbm(u, v, 32, 8, 3, 113);
                    float h = Mathf.Clamp01(ridge * 0.7f + fine * 0.3f);
                    var col = Mix(C(0.18f, 0.14f, 0.11f), C(0.42f, 0.37f, 0.31f), h);
                    return new Px { Albedo = col, Height = h, Metal = 0f, Ao = Mathf.Lerp(0.4f, 1f, h), Smooth = 0.1f };
                },
            };

            // Écorce de bouleau : blanche, traits sombres couchés.
            yield return new Set
            {
                Name = "BirchBark", Size = 256, Relief = 3f,
                Shade = (u, v, _) =>
                {
                    float dash = Smooth(0.62f, 0.72f, Fbm(u, v, 3, 26, 3, 411));
                    float fine = Fbm(u, v, 24, 3, 413);
                    var col = Mix(C(0.80f, 0.78f, 0.73f), C(0.62f, 0.59f, 0.54f), fine);
                    return new Px { Albedo = Mix(col, C(0.14f, 0.12f, 0.11f), dash), Height = 0.6f - dash * 0.4f, Metal = 0f, Ao = 1f, Smooth = 0.15f };
                },
            };

            // Taches d'usure posées en grand sur les autres textures ; neutre = 0,735 (0,5 en lumière).
            yield return new Set
            {
                Name = "Weather", Size = 512, Relief = 1f,
                Shade = (u, v, _) =>
                {
                    float big = Fbm(u, v, 2, 5, 431), mid = Fbm(u, v, 7, 4, 433), warm = Fbm(u, v, 3, 3, 437);
                    float k = 0.735f + (big - 0.5f) * 0.62f + (mid - 0.5f) * 0.3f;
                    return new Px { Albedo = C(k * (1f + (warm - 0.5f) * 0.16f), k, k * (1f - (warm - 0.5f) * 0.2f)), Height = 0.5f, Metal = 0f, Ao = 1f, Smooth = 0.1f };
                },
            };

            // Carrelage de sol : damier usé, 8 × 8 carreaux.
            yield return new Set
            {
                Name = "FloorTile", Size = 512, Relief = 3f,
                Shade = (u, v, _) =>
                {
                    const int n = 8;
                    int i = Mathf.FloorToInt(u * n), j = Mathf.FloorToInt(v * n);
                    float du = Frac(u * n), dv = Frac(v * n), edge = Mathf.Min(Mathf.Min(du, 1f - du), Mathf.Min(dv, 1f - dv));
                    float joint = 1f - Smooth(0.015f, 0.045f, edge), dirt = Fbm(u, v, 5, 4, 441);
                    var col = Mul((i + j) % 2 == 0 ? C(0.72f, 0.68f, 0.6f) : C(0.34f, 0.3f, 0.28f), 0.86f + 0.2f * Rand(i, j, 443));
                    col = Mix(Mix(col, C(0.38f, 0.34f, 0.28f), Smooth(0.45f, 0.8f, dirt) * 0.5f), C(0.3f, 0.28f, 0.25f), joint);
                    return new Px { Albedo = col, Height = 0.7f - joint * 0.4f, Metal = 0f, Ao = 1f - joint * 0.4f, Smooth = Mathf.Lerp(0.55f, 0.15f, Mathf.Max(joint, dirt * 0.8f)) };
                },
            };

            // Enduit de façade : grain fin, coulures et taches.
            yield return new Set
            {
                Name = "Plaster", Size = 512, Relief = 2f,
                Shade = (u, v, _) =>
                {
                    float grain = Fbm(u, v, 64, 3, 421), stain = Fbm(u, v, 5, 4, 423), streak = Fbm(u, v, 22, 2, 3, 425);
                    float dirt = Smooth(0.5f, 0.8f, stain * 0.6f + streak * 0.4f);
                    var col = Mul(C(0.86f, 0.85f, 0.83f), 0.9f + 0.14f * grain);
                    return new Px { Albedo = Mix(col, C(0.52f, 0.49f, 0.45f), dirt * 0.55f), Height = grain, Metal = 0f, Ao = 1f, Smooth = 0.12f };
                },
            };

            // Briques : 8 rangs de 4 par tuile, joints clairs.
            yield return new Set
            {
                Name = "Brick", Size = 512, Relief = 5f,
                Shade = (u, v, _) =>
                {
                    float y = v * 8f;
                    int row = Mathf.FloorToInt(y);
                    float x = u * 4f + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(x) % 4;
                    float fx = x - Mathf.Floor(x), fy = y - row;
                    float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) * 2f, Mathf.Min(fy, 1f - fy));
                    float brick = Smooth(0.05f, 0.11f, edge), grain = Fbm(u, v, 48, 3, 431), tone = Rand(col, row, 433);
                    var clay = Mul(Mix(C(0.42f, 0.19f, 0.13f), C(0.60f, 0.31f, 0.21f), tone), 0.8f + 0.35f * grain);
                    return new Px { Albedo = Mix(Mul(C(0.60f, 0.57f, 0.52f), 0.8f + 0.3f * grain), clay, brick), Height = brick * 0.8f + grain * 0.2f, Metal = 0f, Ao = Mathf.Lerp(0.6f, 1f, brick), Smooth = 0.12f };
                },
            };

            // Tuiles : rangs qui se recouvrent, 8 par 8.
            yield return new Set
            {
                Name = "Tiles", Size = 512, Relief = 9f,
                Shade = (u, v, _) =>
                {
                    float y = v * 8f;
                    int row = Mathf.FloorToInt(y);
                    float x = u * 8f + (row % 2) * 0.5f, fy = y - row, fx = x - Mathf.Floor(x);
                    int col = Mathf.FloorToInt(x) % 8;
                    float round = Mathf.Sqrt(Mathf.Max(0f, 1f - (fx * 2f - 1f) * (fx * 2f - 1f) * 0.95f));
                    float h = round * 0.6f + (1f - fy) * 0.4f, tone = Rand(col, row, 441), moss = Smooth(0.55f, 0.75f, Fbm(u, v, 6, 4, 443));
                    var clay = Mul(Mix(C(0.44f, 0.20f, 0.13f), C(0.62f, 0.33f, 0.21f), tone), 0.55f + 0.5f * h);
                    return new Px { Albedo = Mix(clay, C(0.27f, 0.27f, 0.18f), moss * 0.45f), Height = h, Metal = 0f, Ao = Mathf.Lerp(0.5f, 1f, h), Smooth = 0.15f };
                },
            };

            // Goudron : gravillons sombres, usure plus claire.
            yield return new Set
            {
                Name = "Asphalt", Size = 512, Relief = 3f,
                Shade = (u, v, _) =>
                {
                    float grit = Fbm(u, v, 110, 2, 451), wear = Fbm(u, v, 5, 4, 453);
                    float crack = 1f - Smooth(0f, 0.012f, Mathf.Abs(Perlin(u, v, 6, 6, 455)));
                    var col = Mul(Mix(C(0.17f, 0.17f, 0.18f), C(0.30f, 0.29f, 0.28f), wear), 0.7f + 0.6f * grit);
                    return new Px { Albedo = Mul(col, 1f - 0.45f * crack), Height = grit * 0.7f - crack * 0.5f, Metal = 0f, Ao = 1f, Smooth = 0.2f };
                },
            };

            // Feuillage : amas de feuilles (cellules), teintes variées.
            yield return new Set
            {
                Name = "Foliage", Size = 512, Relief = 4f,
                Shade = (u, v, _) =>
                {
                    var leaf = Voronoi(u, v, 40, 121, 1f);
                    var leaf2 = Voronoi(u, v, 90, 123, 1f);
                    float r = CellRand(leaf.Id, 1);
                    float d = Mathf.Sqrt(Smooth(0f, 0.35f, leaf.Edge));
                    float d2 = Mathf.Sqrt(Smooth(0f, 0.35f, leaf2.Edge));
                    float clump = Fbm(u, v, 4, 3, 127);
                    var col = Mix(C(0.16f, 0.25f, 0.09f), C(0.33f, 0.42f, 0.15f), r);
                    col = Mix(col, C(0.45f, 0.44f, 0.18f), CellRand(leaf.Id, 2) < 0.08f ? 0.7f : 0f);
                    col = Mul(col, 0.6f + 0.4f * d * d2 + 0.25f * clump);
                    float h = d * 0.7f + d2 * 0.3f;
                    return new Px { Albedo = col, Height = h, Metal = 0f, Ao = Mathf.Lerp(0.35f, 1f, h * (0.5f + clump)), Smooth = 0.3f };
                },
            };

            // Acier peint des cibles et structures : peinture granitée, éclats montrant l'acier, impacts repeints.
            yield return new Set
            {
                Name = "PaintedSteel", Size = 512, Relief = 3f,
                Variants = new[] { "White", "Orange", "Green" },
                Shade = (u, v, k) =>
                {
                    float peel = Fbm(u, v, 48, 2, 131);
                    float wear = Fbm(u, v, 12, 4, 133);
                    float chip = Smooth(0.78f, 0.80f, wear + Fbm(u, v, 64, 2, 135) * 0.1f);
                    var dent = Voronoi(u, v, 10, 137, 1f);
                    float dz = CellRand(dent.Id, 1) < 0.3f ? 1f - Smooth(0.0f, 0.22f, dent.F1) : 0f;
                    float dirt = Fbm(u, v, 5, 4, 139);
                    var paint = k == 0 ? C(0.86f, 0.86f, 0.83f) : k == 1 ? C(0.88f, 0.40f, 0.09f) : C(0.33f, 0.38f, 0.31f);
                    paint = Mix(paint, Mul(paint, 0.78f) * new Color(1f, 0.96f, 0.88f), Smooth(0.5f, 0.8f, dirt));
                    var steel = Mix(C(0.45f, 0.44f, 0.42f), C(0.42f, 0.30f, 0.2f), Smooth(0.4f, 0.7f, dirt)); // apprêt, rouille
                    var col = Mix(paint, steel, chip);
                    float h = 0.6f + peel * 0.06f - chip * 0.08f - dz * dz * 0.35f;
                    return new Px
                    {
                        Albedo = col, Height = h, Metal = chip * 0.5f,
                        Ao = 1f - dz * 0.25f,
                        Smooth = Mathf.Lerp(0.42f - dirt * 0.15f, 0.35f, chip),
                    };
                },
            };

            // Toile de jute des sacs de sable.
            yield return new Set
            {
                Name = "Burlap", Size = 512, Relief = 3f,
                Shade = (u, v, _) =>
                {
                    const int threads = 64;
                    float tu = u * threads, tv = v * threads;
                    bool over = ((Mathf.FloorToInt(tu) + Mathf.FloorToInt(tv)) & 1) == 0;
                    float a = Mathf.Sin(Frac(tu) * Mathf.PI), b = Mathf.Sin(Frac(tv) * Mathf.PI);
                    float h = over ? 0.5f + 0.5f * b * a : 0.3f + 0.4f * a * b;
                    float dirt = Fbm(u, v, 4, 4, 141);
                    float fuzz = Fbm(u, v, 128, 2, 143);
                    var col = Mix(C(0.58f, 0.52f, 0.38f), C(0.44f, 0.38f, 0.27f), Smooth(0.45f, 0.75f, dirt));
                    col = Mul(col, 0.75f + 0.3f * h + 0.1f * fuzz);
                    return new Px { Albedo = col, Height = h, Metal = 0f, Ao = Mathf.Lerp(0.6f, 1f, h), Smooth = 0.1f };
                },
            };

            // Métal anodisé noir des armes : grain fin et traces d'usinage.
            yield return new Set
            {
                Name = "Anodized", Size = 512, Relief = 0.6f,
                Shade = (u, v, _) =>
                {
                    float grain = Fbm(u, v, 128, 2, 151);
                    float mill = Perlin(u, v, 4, 360, 153) * 0.5f + 0.5f;
                    float scuff = Smooth(0.62f, 0.8f, Fbm(u, v, 5, 5, 155));
                    var col = Mix(C(0.045f, 0.046f, 0.05f), C(0.09f, 0.09f, 0.095f), grain * 0.5f + scuff * 0.5f);
                    return new Px
                    {
                        Albedo = col, Height = 0.5f + grain * 0.12f + mill * 0.1f, Metal = 0.35f,
                        Ao = 1f, Smooth = 0.5f - scuff * 0.15f + mill * 0.05f,
                    };
                },
            };

            // Bords usés : aluminium nu rayé (posé sur les chanfreins des pièces anodisées).
            yield return new Set
            {
                Name = "GunWorn", Size = 256, Relief = 1f,
                Shade = (u, v, _) =>
                {
                    float scratch = Perlin(u, v, 2, 200, 161) * 0.5f + 0.5f;
                    float grain = Fbm(u, v, 64, 2, 163);
                    float rest = Smooth(0.45f, 0.65f, Fbm(u, v, 6, 3, 165)); // restes d'anodisation
                    var col = Mix(C(0.40f, 0.40f, 0.42f), C(0.08f, 0.08f, 0.085f), rest * 0.6f);
                    col = Mul(col, 0.85f + 0.2f * scratch);
                    return new Px
                    {
                        Albedo = col, Height = 0.5f + scratch * 0.2f + grain * 0.1f, Metal = 1f - rest * 0.5f,
                        Ao = 1f, Smooth = 0.55f + 0.1f * grain,
                    };
                },
            };

            // Polymère texturé (granité fin), gris neutre : teinté par le matériau.
            yield return new Set
            {
                Name = "Polymer", Size = 512, Relief = 1.5f,
                Shade = (u, v, _) =>
                {
                    var st = Voronoi(u, v, 120, 171, 1f);
                    float bump = Mathf.Sqrt(Smooth(0f, 0.4f, st.Edge));
                    float grain = Fbm(u, v, 64, 2, 173);
                    float scuff = Smooth(0.65f, 0.85f, Fbm(u, v, 5, 4, 175));
                    var col = Mul(C(0.5f, 0.5f, 0.5f), 0.94f + 0.1f * grain + 0.08f * scuff);
                    return new Px
                    {
                        Albedo = col, Height = bump * 0.7f + grain * 0.3f, Metal = 0f,
                        Ao = Mathf.Lerp(0.8f, 1f, bump), Smooth = 0.32f - 0.08f * bump + 0.15f * scuff,
                    };
                },
            };

            // Acier de canon phosphaté : grain, traces de polissage le long de l'axe (v).
            yield return new Set
            {
                Name = "BarrelSteel", Size = 512, Relief = 1f,
                Shade = (u, v, _) =>
                {
                    float brush = Perlin(u, v, 240, 3, 181) * 0.5f + 0.5f;
                    float grain = Fbm(u, v, 128, 2, 183);
                    float heat = Fbm(u, v, 3, 3, 185);
                    var col = Mix(C(0.10f, 0.10f, 0.105f), C(0.17f, 0.16f, 0.15f), grain * 0.5f + brush * 0.3f + heat * 0.2f);
                    return new Px
                    {
                        Albedo = col, Height = 0.5f + brush * 0.15f + grain * 0.15f, Metal = 0.85f,
                        Ao = 1f, Smooth = 0.42f + brush * 0.1f,
                    };
                },
            };

            // Caoutchouc de poignée : quadrillage en pointes de diamant.
            yield return new Set
            {
                Name = "Rubber", Size = 512, Relief = 5f,
                Shade = (u, v, _) =>
                {
                    const int n = 24;
                    float a = Mathf.Abs(Frac((u + v) * n) - 0.5f) * 2f;
                    float b = Mathf.Abs(Frac((u - v) * n) - 0.5f) * 2f;
                    float h = Mathf.Min(a, b);
                    float grain = Fbm(u, v, 64, 2, 191);
                    var col = Mul(C(0.075f, 0.075f, 0.075f), 0.85f + 0.3f * h + 0.1f * grain);
                    return new Px { Albedo = col, Height = h, Metal = 0f, Ao = Mathf.Lerp(0.6f, 1f, h), Smooth = 0.2f + 0.08f * h };
                },
            };
        }
    }

    /// <summary>Réglages d'import des textures générées, selon le suffixe du fichier.</summary>
    public class TextureImportRules : AssetPostprocessor
    {
        public override uint GetVersion() => 9;

        static readonly string[] Held = { "Pistol", "Rifle", "Carbine", "Smg", "Shotgun", "Sniper", "Dmr", "Chargeur_", "Viseur_", "Main_", "Equip_", "Matiere_", "Stand_Comptoir", "Stand_Etabli", "Stand_Tampon", "Stand_Radio", "Stand_Tableau", "Stand_Camera" };

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/VRFPS/Resources/VRFPS/Casses/")) // vitres cassées : des mesures, pas des couleurs
            {
                var glass = (TextureImporter)assetImporter;
                glass.sRGBTexture = false;
                glass.alphaSource = TextureImporterAlphaSource.FromInput;
                glass.alphaIsTransparency = false;
                glass.mipmapEnabled = false;
                glass.npotScale = TextureImporterNPOTScale.None;
                glass.wrapMode = TextureWrapMode.Clamp;
                glass.filterMode = FilterMode.Bilinear;
                glass.textureCompression = TextureImporterCompression.CompressedHQ;
                glass.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_4x4 });
                return;
            }
            if (!assetPath.StartsWith(ProceduralTextures.Dir + "/")) return;
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Fx/")) return; // textures des particules : réglées par FxBuilder
            var ti = (TextureImporter)assetImporter;
            var name = Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Cuites/"))
            {
                // Images cuites dans Blender : couleur, relief, masque (métal, ombre, et brillance dans la transparence).
                bool relief = name.EndsWith("_relief"), mask = name.EndsWith("_masque");
                ti.textureType = relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !relief && !mask;
                ti.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                // Ce qu'on tient contre son œil garde toute sa finesse ; le reste se contente de la moitié.
                bool held = System.Array.Exists(Held, name.StartsWith), desk = name == "Regie_Mur_couleur" || name == "Regie_Objets_couleur"; // le poste : toute la pièce dans une image
                ti.maxTextureSize = mask ? (held ? 1024 : 512) : relief ? (held ? 2048 : 1024) : name.Contains("_brule") ? 1024 : desk ? 4096 : 2048;
                ti.textureCompression = held || mask ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Android", overridden = true, maxTextureSize = desk ? 2048 : held && !mask ? 1024 : 512, format = TextureImporterFormat.ASTC_6x6,
                });
                return;
            }
            if (assetPath.StartsWith(SkyPhotos.Dir + "/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.compressionQuality = 100;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.BC6H, compressionQuality = 100 });
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_HDR_6x6, compressionQuality = 100 });
                return;
            }
            ti.mipmapEnabled = true;
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Ville/Rouille"))
            {
                // Des nombres, pas des couleurs ; se répète.
                ti.sRGBTexture = false;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/FeuilleCamp"))
            {
                // Une photo, et à part, dans sa transparence, l'usure de l'encre : les couleurs restent telles quelles.
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.StartsWith(Branding.Dir + "/"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/Arme") || assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/Encre") || assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/Craie") || assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/Lettres") || assetPath.StartsWith(ProceduralTextures.Dir + "/Menu/Motifs") || assetPath.StartsWith(ProceduralTextures.Dir + "/Ville/Mots"))
            {
                // Armes de profil de la tablette (CinemaStudio.TakeArmPhotos) : découpées.
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.StartsWith(ProceduralTextures.Dir + "/Ville/Enduit"))
            {
                bool bump = name.EndsWith("_N"), color = name.EndsWith("_A");
                ti.textureType = bump ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = color;
                ti.alphaSource = bump ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = color;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 4;
                ti.maxTextureSize = color ? 2048 : 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = color ? 1024 : 512, format = TextureImporterFormat.ASTC_6x6 });
                return;
            }
            if (name.StartsWith("Leaves"))
            {
                // Rameau découpé : la transparence garde sa surface de loin, sinon l'arbre maigrit.
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = true;
                ti.mipMapsPreserveCoverage = true;
                ti.alphaTestReferenceValue = TreeAssets.Cutoff;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 2;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.maxTextureSize = name.StartsWith("Fighter") ? 2048 : 1024;
            ti.streamingMipmaps = false;
            if (name.EndsWith("_N"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
            }
            else if (name.EndsWith("_M"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
            }
        }
    }
}
