using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Bruits périodiques pour les textures générées : u et v vont de 0 à 1, et la même valeur revient
    /// en u = 1 et en u = 0. Les textures se raccordent donc sans couture quand elles se répètent.
    /// Tout est déterministe : mêmes paramètres, mêmes octets.
    /// </summary>
    public static class Noise
    {
        public static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                h *= 2654435761u;
                return h ^ (h >> 15);
            }
        }

        /// <summary>Valeur pseudo-aléatoire dans [0, 1].</summary>
        public static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777215f;

        public static int Wrap(int i, int p)
        {
            int r = i % p;
            return r < 0 ? r + p : r;
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Grad(int ix, int iy, int px, int py, int seed, float dx, float dy)
        {
            float a = Rand(Wrap(ix, px), Wrap(iy, py), seed) * 6.2831853f;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
        }

        /// <summary>Bruit de gradient périodique, px × py cellules par tuile. Résultat dans [-0,7 ; 0,7] environ.</summary>
        public static float Perlin(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            float a = Grad(ix, iy, px, py, seed, fx, fy);
            float b = Grad(ix + 1, iy, px, py, seed, fx - 1f, fy);
            float c = Grad(ix, iy + 1, px, py, seed, fx, fy - 1f);
            float d = Grad(ix + 1, iy + 1, px, py, seed, fx - 1f, fy - 1f);
            float ux = Fade(fx), uy = Fade(fy);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        public static float Perlin(float u, float v, int period, int seed) => Perlin(u, v, period, period, seed);

        /// <summary>Bruit fractal (somme d'octaves), ramené dans [0, 1] environ.</summary>
        public static float Fbm(float u, float v, int period, int octaves, int seed, float gain = 0.5f) =>
            Fbm(u, v, period, period, octaves, seed, gain);

        public static float Fbm(float u, float v, int px, int py, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Perlin(u, v, px << o, py << o, seed + o * 101);
                norm += amp;
                amp *= gain;
            }
            return Mathf.Clamp01(sum / norm * 0.9f + 0.5f);
        }

        public struct Cell
        {
            /// <summary>Distance au germe le plus proche et au deuxième (en cellules).</summary>
            public float F1, F2;
            /// <summary>Identifiant de la cellule la plus proche (stable d'une tuile à l'autre).</summary>
            public int Id;
            /// <summary>Distance approchée au bord de la cellule.</summary>
            public float Edge => (F2 - F1) * 0.5f;
        }

        /// <summary>Voronoï périodique : cells × cells germes par tuile.</summary>
        public static Cell Voronoi(float u, float v, int cells, int seed, float jitter = 0.9f)
        {
            float x = u * cells, y = v * cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float best = 9f, second = 9f;
            int id = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = ix + dx, cy = iy + dy;
                int wx = Wrap(cx, cells), wy = Wrap(cy, cells);
                float px = cx + 0.5f + (Rand(wx, wy, seed) - 0.5f) * jitter;
                float py = cy + 0.5f + (Rand(wx, wy, seed + 7) - 0.5f) * jitter;
                float ddx = px - x, ddy = py - y;
                float d = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                if (d < best) { second = best; best = d; id = wx + wy * cells; }
                else if (d < second) second = d;
            }
            return new Cell { F1 = best, F2 = second, Id = id };
        }

        /// <summary>Valeur aléatoire attachée à une cellule de Voronoï.</summary>
        public static float CellRand(int id, int seed) => Rand(id, 0, seed);

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float Frac(float x) => x - Mathf.Floor(x);
    }
}
