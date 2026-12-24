using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Terrain à aplanir : emprise et hauteur voulue.</summary>
    public sealed class CityPad
    {
        public Footprint Ground;
        public float Height;
    }

    /// <summary>
    /// Sol de la ville : grille de hauteurs de 1,5 m, bosses douces, aplati sous les bâtiments, bordé d'un talus trop raide pour être monté.
    /// Repère de la ville : centre en zéro.
    /// </summary>
    public sealed class CityTerrain
    {
        public const float Size = 300f, HalfSize = Size * 0.5f, Step = 1.5f;
        public const int Cells = 200;
        /// <summary>Talus du bord : largeur du plat du haut, de la pente, et hauteur (m).</summary>
        public const float BermTop = 3f, BermSlope = 5f, BermHeight = 7f;
        /// <summary>Limite de ce qu'on peut poser et des places de départ (m depuis le centre).</summary>
        public const float Buildable = HalfSize - BermTop - BermSlope - 3f;
        /// <summary>Plat autour d'une emprise : tout triangle du sol qui la touche est à sa hauteur.</summary>
        public const float FlatMargin = 2.2f;
        const float Blend = 19f, BlendWeight = 40f;

        readonly float[] _h = new float[(Cells + 1) * (Cells + 1)];
        readonly int _seed;
        /// <summary>Écart entre le creux et la bosse les plus forts, à peu près (m).</summary>
        public float Relief { get; }
        /// <summary>Montagne, ou null ; quartier en hauteur (hauteur 0 : aucun).</summary>
        public CityMountain Mountain { get; }
        public CityRise Rise { get; }

        public CityTerrain(int seed, float relief, CityMountain mountain = null, CityRise rise = default)
        {
            Mountain = mountain;
            Rise = rise;
            _seed = seed;
            Relief = relief;
        }

        public float At(int i, int j) => _h[j * (Cells + 1) + i];
        public static float Coord(int i) => i * Step - HalfSize;

        static float Lattice(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                h *= 2654435761u;
                return ((h ^ (h >> 15)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Bruit doux dans [0, 1], motif de <paramref name="size"/> mètres.</summary>
        public static float Noise(float x, float z, float size, int seed)
        {
            x /= size;
            z /= size;
            int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            float a = Lattice(ix, iz, seed), b = Lattice(ix + 1, iz, seed), c = Lattice(ix, iz + 1, seed), d = Lattice(ix + 1, iz + 1, seed);
            return a + (b - a) * fx + (c - a + (a - b - c + d) * fx) * fz;
        }

        /// <summary>Terrain d'origine, avant d'y poser quoi que ce soit.</summary>
        public float Natural(float x, float z, float shift = 0f)
        {
            float h = shift + Relief * ((Noise(x, z, 95f, _seed) - 0.5f) + 0.22f * (Noise(x, z, 38f, _seed + 1) - 0.5f));
            var p = new Vector2(x, z);
            if (Rise.Height > 0f) h += Rise.At(p);
            return Mountain == null ? h : Mountain.Height(p, h);
        }

        static float Berm(float x, float z)
        {
            float edge = HalfSize - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            return BermHeight * Mathf.Clamp01((BermTop + BermSlope - edge) / BermSlope);
        }

        /// <summary>
        /// Rapproche les hauteurs des plats voisins : la pente entre deux bâtiments serrés reste praticable.
        /// </summary>
        public static void Relax(IReadOnlyList<CityPad> pads)
        {
            var near = new List<(int, int, float)>();
            for (int i = 0; i < pads.Count; i++)
                for (int j = i + 1; j < pads.Count; j++)
                {
                    float gap = pads[i].Ground.Gap(pads[j].Ground);
                    if (gap < 30f) near.Add((i, j, 0.26f * Mathf.Max(0f, gap - 2f * FlatMargin)));
                }
            for (int pass = 0; pass < 200; pass++)
            {
                bool calm = true;
                foreach (var (i, j, limit) in near)
                {
                    float over = pads[i].Height - pads[j].Height, excess = Mathf.Abs(over) - limit;
                    if (excess <= 0.01f) continue;
                    calm = false;
                    float move = Mathf.Sign(over) * excess * 0.5f;
                    pads[i].Height -= move;
                    pads[j].Height += move;
                }
                if (calm) break;
            }
        }

        public void Shape(IReadOnlyList<CityPad> pads)
        {
            int n = Cells + 1;
            var sum = new float[n * n];
            var weight = new float[n * n];
            var shift = Follow(pads);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    sum[j * n + i] = Natural(Coord(i), Coord(j), shift[j * n + i]);
                    weight[j * n + i] = 1f;
                }
            foreach (var p in pads)
            {
                var reach = p.Ground.Extent + Vector2.one * (FlatMargin + Blend);
                int i0 = Index(p.Ground.Center.x - reach.x), i1 = Index(p.Ground.Center.x + reach.x) + 1;
                int j0 = Index(p.Ground.Center.y - reach.y), j1 = Index(p.Ground.Center.y + reach.y) + 1;
                for (int j = Mathf.Max(0, j0); j <= Mathf.Min(Cells, j1); j++)
                    for (int i = Mathf.Max(0, i0); i <= Mathf.Min(Cells, i1); i++)
                    {
                        float d = p.Ground.Distance(new Vector2(Coord(i), Coord(j))) - FlatMargin;
                        if (d >= Blend) continue;
                        d = Mathf.Max(d, 0.001f); // sur le plat : ce poids écrase tous les autres
                        float w = (Blend - d) / (Blend * d);
                        w *= w * BlendWeight;
                        sum[j * n + i] += w * p.Height;
                        weight[j * n + i] += w;
                    }
            }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    _h[j * n + i] = sum[j * n + i] / weight[j * n + i] + Berm(Coord(i), Coord(j));
        }

        /// <summary>
        /// Le sol suit les plats que <see cref="Relax"/> a montés ou descendus : sinon un bourrelet reste entre deux maisons voisines.
        /// </summary>
        float[] Follow(IReadOnlyList<CityPad> pads)
        {
            const float wide = 13f, far = 36f, loose = 0.12f;
            int n = Cells + 1;
            var shift = new float[n * n];
            var weight = new float[n * n];
            foreach (var p in pads)
            {
                float moved = p.Height - Natural(p.Ground.Center.x, p.Ground.Center.y);
                var reach = p.Ground.Extent + Vector2.one * far;
                int i0 = Mathf.Max(0, Index(p.Ground.Center.x - reach.x)), i1 = Mathf.Min(Cells, Index(p.Ground.Center.x + reach.x) + 1);
                int j0 = Mathf.Max(0, Index(p.Ground.Center.y - reach.y)), j1 = Mathf.Min(Cells, Index(p.Ground.Center.y + reach.y) + 1);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float d = Mathf.Max(0f, p.Ground.Distance(new Vector2(Coord(i), Coord(j))));
                        if (d >= far) continue;
                        float edge = 1f - d / far, w = Mathf.Exp(-d * d / (2f * wide * wide)) * edge;
                        shift[j * n + i] += w * moved;
                        weight[j * n + i] += w;
                    }
            }
            for (int k = 0; k < shift.Length; k++) shift[k] /= weight[k] + loose;
            return shift;
        }

        static int Index(float x) => Mathf.FloorToInt((x + HalfSize) / Step);

        /// <summary>Hauteur du sol, exactement celle des triangles affichés (coupés du coin bas-gauche au coin haut-droit).</summary>
        public float Height(float x, float z)
        {
            float gx = Mathf.Clamp((x + HalfSize) / Step, 0f, Cells - 0.001f), gz = Mathf.Clamp((z + HalfSize) / Step, 0f, Cells - 0.001f);
            int i = (int)gx, j = (int)gz;
            float fx = gx - i, fz = gz - j;
            float a = At(i, j), c = At(i + 1, j + 1);
            return fx > fz ? a + (At(i + 1, j) - a) * fx + (c - At(i + 1, j)) * fz : a + (At(i, j + 1) - a) * fz + (c - At(i, j + 1)) * fx;
        }

        public float Height(Vector2 at) => Height(at.x, at.y);

        public Vector3 Normal(float x, float z, float reach = Step)
        {
            float dx = Height(x + reach, z) - Height(x - reach, z), dz = Height(x, z + reach) - Height(x, z - reach);
            return new Vector3(-dx, 2f * reach, -dz).normalized;
        }
    }
}
