using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une volée d'oiseaux posée : par terre, ou en file au bord d'un toit plat (repère de la ville ; la hauteur se lit sur le décor).</summary>
    public sealed class BirdFlock
    {
        public Vector2 At;
        public bool Crows, OnRoof;
        /// <summary>Place et orientation de chacun ; retard à l'envol (s).</summary>
        public readonly List<(Vector2 at, float yaw, float late)> Birds = new List<(Vector2, float, float)>();
    }

    /// <summary>Oiseaux d'une ville : les mêmes volées chez tous, ce qui les fait partir, et leur vol.</summary>
    public static class StreetBirds
    {
        public const int Most = 14;
        const float Apart = 26f;
        /// <summary>Un tir, un tir au silencieux, une explosion les font partir d'aussi loin (m).</summary>
        public const float Shot = 42f, Quiet = 11f, Blast = 85f;
        /// <summary>Quelqu'un qui court, qui marche, qui approche tout doucement (m) ; vitesses qui les séparent (m/s).</summary>
        public const float Runner = 10f, Walker = 4.5f, Creeper = 1.6f, Runs = 3.6f, Creeps = 1.3f;
        /// <summary>Durée du vol jusqu'à disparaître ; absence (s) ; personne à moins de cela pour qu'ils reviennent (m).</summary>
        public const float Flight = 7f, AwayLeast = 70f, AwayMost = 130f, Calm = 32f;

        /// <summary>De combien près il faut passer, à cette vitesse, pour les faire partir.</summary>
        public static float Fright(float speed) => speed > Runs ? Runner : speed > Creeps ? Walker : Creeper;

        public static List<BirdFlock> Of(CityPlan plan)
        {
            var all = new List<BirdFlock>();
            var rng = new CityRandom(plan.Seed ^ 0x2b1d);
            // Au bord des toits plats, du côté de la rue ou non.
            for (int i = 0; i < 60 && all.Count < Most / 3 && plan.Buildings.Count > 0; i++)
            {
                var b = plan.Buildings[rng.Int(0, plan.Buildings.Count - 1)];
                float side = rng.Chance(0.5f) ? 1f : -1f, along = rng.Range(-0.5f, 0.5f), turn = rng.Range(0f, 1f);
                if (!b.FlatRoof || b.Ruined || !Alone(all, b.Ground.Center)) continue;
                var f = new BirdFlock { OnRoof = true, Crows = Crow(plan, rng), At = b.Ground.ToWorld(new Vector2(along * b.Ground.Half.x, side * (b.Ground.Half.y - CityBuilding.Wall * 0.5f))) };
                int n = rng.Int(3, 7);
                for (int k = 0; k < n; k++)
                    f.Birds.Add((f.At + b.Ground.Right * ((k - n * 0.5f) * 0.42f + rng.Range(-0.12f, 0.12f)), b.Ground.Yaw + (side > 0f ? 0f : 180f) + (rng.Chance(0.3f) ? 180f : 0f) + rng.Range(-25f, 25f), rng.Range(0f, 0.45f)));
                all.Add(f);
            }
            for (int i = 0; i < 900 && all.Count < Most; i++)
            {
                float a = rng.Range(0f, 360f) * Mathf.Deg2Rad, r = 95f * Mathf.Sqrt(rng.Range(0f, 1f));
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!plan.Edge.Contains(p, 6f) || !Alone(all, p) || !Open(plan, p, 2.6f)) continue;
                var f = new BirdFlock { At = p, Crows = Crow(plan, rng) };
                int n = f.Crows ? rng.Int(3, 5) : rng.Int(5, 9);
                for (int k = 0; k < n; k++)
                {
                    float t = rng.Range(0f, 360f) * Mathf.Deg2Rad, far = 1.7f * Mathf.Sqrt(rng.Range(0.02f, 1f));
                    f.Birds.Add((p + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * far, rng.Range(0f, 360f), rng.Range(0f, 0.35f)));
                }
                all.Add(f);
            }
            return all;
        }

        /// <summary>Corbeaux à la campagne, pigeons en ville, quelques exceptions.</summary>
        static bool Crow(CityPlan plan, CityRandom rng) => rng.Chance(plan.Paved ? 0.2f : 0.8f);
        static bool Alone(List<BirdFlock> all, Vector2 p) => !all.Exists(f => (f.At - p).sqrMagnitude < Apart * Apart);
        static bool Open(CityPlan plan, Vector2 p, float room)
        {
            foreach (var b in plan.Buildings) if (b.Ground.Distance(p) < room + 0.6f) return false;
            foreach (var o in plan.Props) if (o.Ground.Distance(p) < room * 0.7f) return false;
            foreach (var t in plan.Trees) if ((new Vector2(t.Position.x, t.Position.z) - p).sqrMagnitude < room * room) return false;
            return true;
        }

        /// <summary>Où en est un oiseau, tant de secondes après son envol : écart à sa place. <paramref name="steep"/> : pris entre des murs, il monte presque droit.</summary>
        public static Vector3 Path(float t, float yaw, int bird, bool steep)
        {
            float own = Mathf.Sin(bird * 2.4f), turn = yaw + own * 22f + own * 9f * t;
            float speed = steep ? 2.2f : 7.5f + own, climb = steep ? 5.2f : 3.1f + 0.5f * Mathf.Cos(bird * 1.7f);
            float gone = t < 0.8f ? t * t * 0.625f : t - 0.4f; // il prend son élan
            return Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (speed * gone) + Vector3.up * (climb * (t < 0.3f ? t * t * 1.667f : t - 0.15f));
        }
    }
}
