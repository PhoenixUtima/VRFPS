using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Montagne d'une ville : un cône adouci, bosselé de rochers, qu'une route monte en tournant et qu'un sentier raide coupe tout droit. Le flanc
    /// lisse passe par la hauteur de la route : elle l'entaille à peine. Repère de la ville.
    /// </summary>
    public sealed class CityMountain
    {
        public const float Top = 45f, Radius = 76f, Summit = 9f;
        /// <summary>Largeur plate de la route et du sentier de chaque côté de leur axe, et où le flanc reprend (m).</summary>
        public const float HalfRoad = 2.6f, RoadBlend = 6.5f, HalfTrail = 1.6f, TrailBlend = 4.5f;
        /// <summary>Rien ne se construit à moins de cette distance de son pied (m).</summary>
        public const float Apart = 5f;
        const float Turns = 1.12f, Rocks = 4.5f, RockSize = 17f, FullTurn = 2f * Mathf.PI;

        public Vector2 Center { get; }
        readonly float _start, _trail;
        readonly int _seed, _way;

        public CityMountain(Vector2 center, int seed, int way)
        {
            Center = center;
            _seed = seed;
            _way = way < 0 ? -1 : 1;
            // La route et le sentier partent du côté de la ville.
            float home = Mathf.Atan2(-center.y, -center.x);
            _start = home - _way * 1.05f;
            _trail = home + _way * 0.6f;
        }

        /// <summary>Hauteur du flanc lisse à cette distance de l'axe.</summary>
        public static float Flank(float r)
        {
            float u = Mathf.Clamp01((Radius - r) / (Radius - Summit));
            return Top * Mathf.Lerp(u, u * u * (3f - 2f * u), 0.25f);
        }

        /// <summary>Distance de la route à l'axe, à cette part de la montée (0 au pied, 1 en haut).</summary>
        static float RoadRadius(float t) => Mathf.Lerp(Radius, Summit, t);

        public bool Contains(Vector2 p, float margin = 0f) => (p - Center).sqrMagnitude < (Radius + margin) * (Radius + margin);

        /// <summary>Point de la route à cette part de la montée.</summary>
        public Vector2 Road(float t)
        {
            float a = _start + _way * Turns * FullTurn * t, r = RoadRadius(t);
            return Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        /// <summary>Point du sentier à cette distance de l'axe.</summary>
        public Vector2 Trail(float r) => Center + new Vector2(Mathf.Cos(_trail), Mathf.Sin(_trail)) * r;

        /// <summary>Distance à l'axe de la route, et la hauteur de celle-ci au plus près.</summary>
        public float FromRoad(Vector2 p, out float height)
        {
            var d = p - Center;
            float r = d.magnitude, turn = Mathf.Repeat(_way * (Mathf.Atan2(d.y, d.x) - _start), FullTurn), best = float.PositiveInfinity;
            height = 0f;
            for (int k = -1; k <= 1; k++)
            {
                float t = Mathf.Clamp01((turn + k * FullTurn) / (Turns * FullTurn));
                float far = Vector2.Distance(p, Road(t));
                if (far >= best) continue;
                best = far;
                height = Flank(RoadRadius(t));
            }
            return best;
        }

        public float FromTrail(Vector2 p)
        {
            var axis = new Vector2(Mathf.Cos(_trail), Mathf.Sin(_trail));
            float along = Mathf.Clamp(Vector2.Dot(p - Center, axis), 0f, Radius);
            return Vector2.Distance(p, Center + axis * along);
        }

        /// <summary>Sur la route ou le sentier : rien n'y pousse, rien n'y traîne.</summary>
        public bool OnPath(Vector2 p, float margin = 0f) =>
            Contains(p, 3f) && (FromRoad(p, out _) < HalfRoad + margin || FromTrail(p) < HalfTrail + margin);

        /// <summary>Distance au bord de la route ou du sentier : négative dessus.</summary>
        public float PathEdge(Vector2 p) => Mathf.Min(FromRoad(p, out _) - HalfRoad, FromTrail(p) - HalfTrail);

        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Hauteur du sol, là où sans montagne il serait à <paramref name="ground"/>.</summary>
        public float Height(Vector2 p, float ground)
        {
            float r = Vector2.Distance(p, Center);
            if (r >= Radius + RoadBlend) return ground;
            float up = Flank(r), rise = Mathf.Clamp01(up / 8f);
            float low = ground * (1f - 0.75f * rise);
            // Rochers : absents au pied et sur le sommet, plat.
            float rocks = Rocks * Ease((Radius - r) / 14f) * Ease((r - Summit) / 8f)
                * ((CityTerrain.Noise(p.x, p.y, RockSize, _seed) - 0.5f) * 1.6f + (CityTerrain.Noise(p.x, p.y, 7f, _seed + 1) - 0.5f) * 0.5f);
            float h = low + up + rocks;
            float road = FromRoad(p, out float level);
            h = Mathf.Lerp(low + level, h, Ease((road - HalfRoad) / (RoadBlend - HalfRoad)));
            return Mathf.Lerp(low + up, h, Ease((FromTrail(p) - HalfTrail) / (TrailBlend - HalfTrail)));
        }
    }

    /// <summary>Quartier en hauteur : un plateau aux bords doux, que les rues montent.</summary>
    public readonly struct CityRise
    {
        public const float Flat = 22f, Slope = 80f;
        public readonly Vector2 Center;
        public readonly float Height;
        public CityRise(Vector2 center, float height) { Center = center; Height = height; }

        public float At(Vector2 p)
        {
            float u = Mathf.Clamp01((Flat + Slope - Vector2.Distance(p, Center)) / Slope);
            return Height * u * u * (3f - 2f * u);
        }
    }
}
