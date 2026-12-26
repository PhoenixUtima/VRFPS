using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Ce qui se passe au-dessus de la ville. Valeurs partagées en réseau : ajouter à la fin.</summary>
    public enum SkyEventKind : byte { None, Patrol, Cargo, Barrage, Duel }

    /// <summary>
    /// Événements du ciel : trajets d'avion calculés d'après une graine et l'heure, donc les mêmes sur chaque machine sans rien envoyer d'autre.
    /// Repère de la ville (m), temps en secondes depuis le début de l'événement.
    /// </summary>
    public static class SkyPlan
    {
        /// <summary>Attente avant le premier événement, puis entre deux (s).</summary>
        public const float FirstMin = 35f, FirstMax = 70f, GapMin = 55f, GapMax = 130f;

        /// <summary>Combat aérien : instant du coup au but, puis de l'écrasement.</summary>
        public const float HitAt = 24f, CrashAt = 29f, DuelSeconds = 46f;
        /// <summary>Souffle de la chute : mortel jusque-là, sans effet au-delà (m).</summary>
        public const float Deadly = 7f, Blast = 18f, GlassBlast = 45f;

        public static float Seconds(SkyEventKind kind) => kind == SkyEventKind.Patrol ? 16f : kind == SkyEventKind.Cargo ? 32f : kind == SkyEventKind.Barrage ? 24f : DuelSeconds;

        public static int Planes(SkyEventKind kind) => kind == SkyEventKind.Patrol ? 3 : kind == SkyEventKind.Cargo ? 1 : kind == SkyEventKind.Duel ? 2 : 0;

        /// <summary>Suite des événements : le combat aérien vient tôt, une seule fois par ville (son épave reste).</summary>
        public static SkyEventKind Next(int already, bool crashed, CityRandom rng)
        {
            if (!crashed && (already >= 2 || (already == 1 && rng.Chance(0.5f)))) return SkyEventKind.Duel;
            float r = rng.Range(0f, 1f);
            return r < 0.42f ? SkyEventKind.Patrol : r < 0.68f ? SkyEventKind.Cargo : SkyEventKind.Barrage;
        }

        // ---------- Trajets ----------

        /// <summary>Place de l'avion n (0 : le premier) à cet instant. <paramref name="crash"/> : où tombe le perdant du combat.</summary>
        public static Vector3 Position(SkyEventKind kind, int seed, int plane, float t, Vector3 crash)
        {
            if (kind == SkyEventKind.Duel)
            {
                var fight = Arena(crash);
                if (plane == 0) return t < HitAt ? Chase(fight, t) : Fall(fight, t, crash);
                // Le vainqueur suit d'une bonne seconde, puis dégage en montant.
                var behind = Chase(fight, t - 1.15f) + new Vector3(0f, 5f, 0f);
                float away = Mathf.Max(0f, t - HitAt - 1f);
                return behind + new Vector3(0f, away * away * 1.1f, 0f) + fight.way * Vector3.right * (away * away * 1.6f);
            }
            var rng = new CityRandom(seed);
            float turn = rng.Range(0f, 360f), aside = rng.Range(-60f, 60f);
            var way = Quaternion.Euler(0f, turn, 0f);
            switch (kind)
            {
                case SkyEventKind.Patrol:
                    var gap = plane == 0 ? Vector3.zero : new Vector3(plane == 1 ? -26f : 26f, plane == 1 ? 3f : -2f, -30f);
                    return way * (new Vector3(aside, 105f, -1240f + 155f * t) + gap);
                case SkyEventKind.Cargo:
                    return way * new Vector3(aside, 135f, -1080f + 68f * t);
                default: return Vector3.zero;
            }
        }

        /// <summary>Distance au sol, avant le point de chute, où l'avion est touché (m) : assez pour tomber sans freiner en plein ciel.</summary>
        const float FallReach = 300f;

        static Vector3 Ring(float t)
        {
            float a = t * 0.62f;
            return new Vector3(Mathf.Sin(a) * 165f, 120f + 26f * Mathf.Sin(a * 1.7f + 0.6f), Mathf.Cos(a) * 135f - 20f);
        }

        /// <summary>
        /// Où se tient le combat, d'après le point de chute : l'avion touché file déjà vers lui. Le cercle commence au-dessus de la ville et glisse
        /// peu à peu ; son orientation est celle qui le fait glisser le moins.
        /// </summary>
        static (Quaternion way, Vector3 shift) Arena(Vector3 crash)
        {
            Vector3 hit = Ring(HitAt), ahead = Vector3.ProjectOnPlane(Ring(HitAt + 0.05f) - Ring(HitAt - 0.05f), Vector3.up).normalized;
            var need = hit + ahead * FallReach; // où il tomberait, sans tourner ni glisser
            need.y = 0f;
            var goal = new Vector3(crash.x, 0f, crash.z);
            var way = goal.sqrMagnitude > 1f ? Quaternion.Euler(0f, Vector3.SignedAngle(need, goal, Vector3.up), 0f) : Quaternion.identity;
            return (way, goal - way * need);
        }

        /// <summary>Poursuite : ils arrivent de loin, puis tournent serré au-dessus de la ville.</summary>
        static Vector3 Chase((Quaternion way, Vector3 shift) fight, float t)
        {
            float early = Mathf.Max(0f, 1f - t / 6f); // le poursuivant part d'un peu avant
            return fight.way * (Ring(t) + new Vector3(-500f, 60f, 300f) * (early * early)) + fight.shift * Mathf.SmoothStep(0f, 1f, (t - 6f) / (HitAt - 6f));
        }

        /// <summary>Touché : il garde son élan, puis pique vers le sol.</summary>
        static Vector3 Fall((Quaternion way, Vector3 shift) fight, float t, Vector3 crash)
        {
            var from = Chase(fight, HitAt);
            float span = CrashAt - HitAt, s = Mathf.Clamp01((t - HitAt) / span);
            var speed = (Chase(fight, HitAt) - Chase(fight, HitAt - 0.1f)) * 10f;
            var flat = Vector3.ProjectOnPlane(crash - from, Vector3.up);
            var end = (flat.sqrMagnitude > 1f ? flat.normalized : Vector3.forward) * 80f + Vector3.down * 50f;
            float s2 = s * s, s3 = s2 * s;
            return (2f * s3 - 3f * s2 + 1f) * from + (s3 - 2f * s2 + s) * span * speed + (3f * s2 - 2f * s3) * crash + (s3 - s2) * span * end;
        }

        /// <summary>Place et assiette : le nez vers où il va, les ailes penchées dans le virage ; le perdant part en vrille lente.</summary>
        public static Pose At(SkyEventKind kind, int seed, int plane, float t, Vector3 crash)
        {
            const float d = 0.08f;
            Vector3 a = Position(kind, seed, plane, t - d, crash), b = Position(kind, seed, plane, t, crash), c = Position(kind, seed, plane, t + d, crash);
            bool falling = kind == SkyEventKind.Duel && plane == 0 && t >= HitAt;
            if (falling && t + d > CrashAt) c = b + (b - a);
            if (falling && t - d < HitAt) a = b - (c - b);
            var ahead = c - b;
            if (ahead.sqrMagnitude < 1e-6f) return new Pose(b, Quaternion.identity);
            var pull = (c - 2f * b + a) / (d * d) + Vector3.up * 9.8f; // ce que les ailes portent
            var up = falling ? Vector3.up : Vector3.ProjectOnPlane(pull, ahead).normalized;
            var turn = Quaternion.LookRotation(ahead, up);
            if (falling) turn *= Quaternion.Euler(0f, 0f, 70f * (t - HitAt));
            return new Pose(b, turn);
        }

        // ---------- Combat ----------

        /// <summary>Rafales du poursuivant : la dernière touche.</summary>
        public static readonly float[] Bursts = { 9.5f, 12.2f, 15.8f, 18.4f, 21.3f, 23.6f };

        /// <summary>Terrain libre où l'avion tombe : loin des murs, des arbres et des départs, et pas dans la pente.</summary>
        public static bool CrashSite(CityPlan plan, int seed, out Vector3 at)
        {
            var rng = new CityRandom(seed ^ 0x3c6e);
            at = default;
            for (int i = 0; i < 460; i++)
            {
                float room = i < 200 ? 8f : 5.5f, reach = i < 100 ? 85f : 120f;
                var p = new Vector2(rng.Range(-reach, reach), rng.Range(-reach, reach));
                if (!Clear(plan, p, room)) continue;
                // Ni panneau ni lampadaire qui sorte de l'épave : loin du trottoir, sauf ville trop serrée.
                if (i < 260 && plan.Paved && plan.Streets.Any(s => s.Distance(p) < CityStreet.HalfRoad + CityStreet.Sidewalk + 7.5f)) continue;
                float y = plan.Terrain.Height(p.x, p.y);
                bool flat = true;
                for (int k = 0; k < 4; k++) flat &= Mathf.Abs(plan.Terrain.Height(p.x + (k % 2 * 2 - 1) * 4f, p.y + (k / 2 * 2 - 1) * 4f) - y) < 1f;
                if (!flat) continue;
                at = new Vector3(p.x, y, p.y);
                return true;
            }
            return false;
        }

        static bool Clear(CityPlan plan, Vector2 p, float room)
        {
            if (!plan.Edge.Contains(p, room + 2f)) return false;
            foreach (var b in plan.Buildings) if (b.Ground.Distance(p) < room) return false;
            foreach (var o in plan.Props) if (o.Ground.Distance(p) < room - 2.5f) return false;
            foreach (var s in plan.Spawns) if ((new Vector2(s.Position.x, s.Position.z) - p).magnitude < Blast + 5f) return false;
            foreach (var s in plan.Bases) if ((new Vector2(s.Position.x, s.Position.z) - p).magnitude < Blast + 8f) return false;
            if ((plan.MiddleGround.Center - p).magnitude < room) return false;
            foreach (var t in plan.Trees) if ((new Vector2(t.Position.x, t.Position.z) - p).magnitude < room - 2f) return false;
            return true;
        }

        /// <summary>Dégâts du souffle à cette distance (m).</summary>
        public static float Damage(float distance) => distance <= Deadly ? 1000f : distance >= Blast ? 0f : 90f * (Blast - distance) / (Blast - Deadly);

        // ---------- Tirs d'artillerie au loin ----------

        /// <summary>Obus n : quand, et où derrière les collines.</summary>
        public static (float at, Vector3 where) Shell(int seed, int n)
        {
            var rng = new CityRandom(seed + n * 977);
            float a = (rng.Range(-28f, 28f) + new CityRandom(seed).Range(0f, 360f)) * Mathf.Deg2Rad, far = rng.Range(270f, 420f);
            return (n * 1.9f + rng.Range(0f, 1.5f), new Vector3(Mathf.Sin(a) * far, rng.Range(2f, 14f), Mathf.Cos(a) * far));
        }
        public const int Shells = 9;
    }
}
