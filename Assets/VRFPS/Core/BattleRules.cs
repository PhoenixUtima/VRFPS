using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Cercle au sol : (x, z) du monde.</summary>
    public readonly struct Circle
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public Circle(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        public bool Contains(Vector2 point) => (point - Center).sqrMagnitude <= Radius * Radius;
        public bool Contains(Vector3 point) => Contains(new Vector2(point.x, point.z));
    }

    /// <summary>
    /// Cercle d'une manche : quatre paliers, chacun attend puis rétrécit vers un cercle tiré au hasard dans le précédent. Tout
    /// vient de la graine : les joueurs ne partagent qu'elle et l'heure de départ.
    /// </summary>
    public sealed class CircleSchedule
    {
        readonly struct Stage
        {
            public readonly float Wait, Shrink, Radius, Damage;
            public Stage(float wait, float shrink, float radius, float damage) { Wait = wait; Shrink = shrink; Radius = radius; Damage = damage; }
        }

        /// <summary>Rayon de départ (m) : la ville y tient, coins compris.</summary>
        public const float StartRadius = 212f;
        /// <summary>Le centre d'un cercle reste à portée de la carte (m, demi-côté).</summary>
        public const float CenterReach = 100f;

        static readonly Stage[] Stages =
        {
            new Stage(50f, 60f, 110f, 1f), new Stage(45f, 45f, 55f, 2f), new Stage(35f, 35f, 20f, 5f), new Stage(20f, 60f, 0f, 10f),
        };

        public static float TotalSeconds
        {
            get
            {
                float t = 0f;
                foreach (var s in Stages) t += s.Wait + s.Shrink;
                return t;
            }
        }

        readonly Circle[] _circles = new Circle[Stages.Length + 1];

        public CircleSchedule(int seed, Vector2 mapCenter)
        {
            var rng = new System.Random(seed);
            _circles[0] = new Circle(mapCenter, StartRadius);
            for (int i = 0; i < Stages.Length; i++)
            {
                var from = _circles[i];
                Vector2 center;
                do
                {
                    float turn = 2f * Mathf.PI * (float)rng.NextDouble(), far = (from.Radius - Stages[i].Radius) * Mathf.Sqrt((float)rng.NextDouble());
                    center = from.Center + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * far;
                }
                while (Mathf.Max(Mathf.Abs(center.x - mapCenter.x), Mathf.Abs(center.y - mapCenter.y)) > CenterReach);
                _circles[i + 1] = new Circle(center, Stages[i].Radius);
            }
        }

        /// <summary>Palier en cours et temps écoulé dedans ; après le dernier : son numéro est le nombre de paliers.</summary>
        static int StageAt(float t, out float into)
        {
            into = Mathf.Max(0f, t);
            for (int i = 0; i < Stages.Length; i++)
            {
                float length = Stages[i].Wait + Stages[i].Shrink;
                if (into < length) return i;
                into -= length;
            }
            return Stages.Length;
        }

        public Circle At(float t)
        {
            int i = StageAt(t, out float into);
            if (i >= Stages.Length) return _circles[Stages.Length];
            float k = Mathf.Clamp01((into - Stages[i].Wait) / Stages[i].Shrink);
            return new Circle(Vector2.Lerp(_circles[i].Center, _circles[i + 1].Center, k), Mathf.Lerp(_circles[i].Radius, _circles[i + 1].Radius, k));
        }

        /// <summary>Cercle vers lequel celui-ci va.</summary>
        public Circle Next(float t) => _circles[Mathf.Min(StageAt(t, out _) + 1, Stages.Length)];

        /// <summary>Secondes avant qu'il bouge ; 0 s'il rétrécit déjà.</summary>
        public float SecondsToMove(float t)
        {
            int i = StageAt(t, out float into);
            return i >= Stages.Length ? 0f : Mathf.Max(0f, Stages[i].Wait - into);
        }

        /// <summary>Points de santé perdus par seconde hors du cercle.</summary>
        public float DamagePerSecond(float t) => Stages[Mathf.Min(StageAt(t, out _), Stages.Length - 1)].Damage;
    }
}
