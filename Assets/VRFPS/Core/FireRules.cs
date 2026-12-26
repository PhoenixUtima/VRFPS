using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Feu au sol, la même règle pour tous les feux du jeu : où il va, ce qu'il fait à qui est dedans (calculs purs).</summary>
    public static class FireRules
    {
        /// <summary>Écart entre deux foyers (m) ; on est dedans jusqu'à cette distance de l'un d'eux ; hauteur des flammes qui brûlent (m).</summary>
        public const float Cell = 0.5f, Touch = 0.45f, High = 1.1f;
        /// <summary>On brûle encore un instant après en être sorti (s, dégâts par seconde).</summary>
        public const float After = 1.2f, AfterHurt = 8f;
        /// <summary>La chaleur se sent à cette distance des flammes (m).</summary>
        public const float Warm = 2.2f;
        /// <summary>L'hôte blesse par petits coups, tous les (s).</summary>
        public const float Every = 0.25f;

        /// <summary>Dégâts par seconde : de plus en plus, tant qu'on y reste.</summary>
        public static float PerSecond(float inside) => Mathf.Min(14f + 12f * Mathf.Max(0f, inside), 40f);

        /// <summary>Durée d'un feu dehors sous cette pluie (0 à 1).</summary>
        public static float Lasts(float seconds, float rain) => seconds * (1f - 0.45f * Mathf.Clamp01(rain));

        /// <summary>Distance de ces pieds aux flammes, à plat (m) ; infinie à un autre étage.</summary>
        public static float Away(IReadOnlyList<Vector3> cells, Vector3 feet)
        {
            float best = float.PositiveInfinity;
            foreach (var c in cells)
            {
                float up = feet.y - c.y;
                if (up < -0.7f || up > High) continue;
                best = Mathf.Min(best, new Vector2(feet.x - c.x, feet.z - c.z).sqrMagnitude);
            }
            return Mathf.Max(0f, Mathf.Sqrt(best) - Touch);
        }

        /// <summary>Flaque qui s'étend de proche en proche : elle suit la pente, contourne les murs, ne saute ni marche haute ni vide.</summary>
        /// <param name="ground">Sol sous un point, ou null.</param>
        /// <param name="clear">Rien entre ces deux points, juste au-dessus du sol.</param>
        public static List<Vector3> Spread(Vector3 at, float radius, Func<Vector3, Vector3?> ground, Func<Vector3, Vector3, bool> clear)
        {
            var cells = new List<Vector3>();
            if (!(ground(at) is Vector3 first)) return cells;
            var seen = new HashSet<(int, int)> { (0, 0) };
            var next = new Queue<(int x, int z, Vector3 p)>();
            next.Enqueue((0, 0, first));
            float reach = radius - Touch;
            while (next.Count > 0)
            {
                var (x, z, p) = next.Dequeue();
                cells.Add(p);
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (new Vector2(nx, nz).magnitude * Cell > reach || seen.Contains((nx, nz))) continue;
                    if (!(ground(new Vector3(first.x + nx * Cell, p.y, first.z + nz * Cell)) is Vector3 q) || Mathf.Abs(q.y - p.y) > 0.4f || !clear(p, q)) continue;
                    seen.Add((nx, nz));
                    next.Enqueue((nx, nz, q));
                }
            }
            return cells;
        }
    }
}
