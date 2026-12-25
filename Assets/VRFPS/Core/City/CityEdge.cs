using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Contour de la carte : une boucle irrégulière, autre à chaque ville, qui tient dans le carré du terrain et fait le tour de la montagne.
    /// Points arrondis au demi-mètre et calculs sans angle : la même réponse sur toutes les machines. Repère de la ville.
    /// </summary>
    public sealed class CityEdge
    {
        public const int Count = 96;
        /// <summary>Distance au contour en dessous de laquelle on ne pose rien (m).</summary>
        public const float Margin = 3.5f;
        const float Corner = 162f;

        public IReadOnlyList<Vector2> Points => _p;
        readonly Vector2[] _p = new Vector2[Count];

        public CityEdge(int seed, CityMountain mountain)
        {
            var rng = new CityRandom(seed ^ 0x6e21);
            // Trois ondulations : une grande forme, puis des creux.
            var waves = new (int turns, float size, double shift)[]
            {
                (rng.Int(2, 3), rng.Range(0.05f, 0.09f), rng.Range(0f, 6.28f)), (rng.Int(4, 5), rng.Range(0.03f, 0.06f), rng.Range(0f, 6.28f)), (rng.Int(7, 9), rng.Range(0.012f, 0.028f), rng.Range(0f, 6.28f)),
            };
            for (int i = 0; i < Count; i++)
            {
                double a = i * 2.0 * Math.PI / Count;
                float x = (float)Math.Cos(a), z = (float)Math.Sin(a);
                float box = CityTerrain.Buildable / Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)), r = Mathf.Min(box, Corner);
                float bite = 0f;
                foreach (var (turns, size, shift) in waves) bite += size * (0.5f + 0.5f * (float)Math.Sin(a * turns + shift));
                r *= 1f - bite;
                if (mountain != null)
                {
                    // Le rayon sort du pied de la montagne plus loin que cela : le contour passe derrière elle.
                    var dir = new Vector2(x, z);
                    float along = Vector2.Dot(mountain.Center, dir), round = CityMountain.Radius + 6f, off = mountain.Center.sqrMagnitude - along * along;
                    if (along > 0f && off < round * round) r = Mathf.Max(r, Mathf.Min(along + Mathf.Sqrt(round * round - off), (CityTerrain.HalfSize - 4f) / Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))));
                }
                _p[i] = new Vector2(Mathf.Round(x * r * 2f) * 0.5f, Mathf.Round(z * r * 2f) * 0.5f);
            }
        }

        public Vector2 At(int i) => _p[(i % Count + Count) % Count];

        /// <summary>Distance au contour : positive dedans, négative dehors.</summary>
        public float Depth(Vector2 p)
        {
            float best = float.PositiveInfinity;
            bool inside = false;
            for (int i = 0, j = Count - 1; i < Count; j = i++)
            {
                Vector2 a = _p[j], b = _p[i], d = b - a, q = p - a;
                float t = Mathf.Clamp01((q.x * d.x + q.y * d.y) / (d.x * d.x + d.y * d.y));
                float ox = q.x - d.x * t, oz = q.y - d.y * t;
                best = Mathf.Min(best, ox * ox + oz * oz);
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            best = Mathf.Sqrt(best);
            return inside ? best : -best;
        }

        public bool Contains(Vector2 p, float margin = 0f) => Depth(p) >= margin;

        /// <summary>Emprise tout entière dedans.</summary>
        public bool Contains(in Footprint f, float margin = Margin)
        {
            for (int k = 0; k < 4; k++)
                if (Depth(f.ToWorld(new Vector2((k & 1) == 0 ? -f.Half.x : f.Half.x, (k & 2) == 0 ? -f.Half.y : f.Half.y))) < margin) return false;
            return true;
        }
    }
}
