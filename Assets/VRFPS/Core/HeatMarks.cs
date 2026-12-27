using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Trace tiède laissée sur le décor : semelle ou impact. Vue par la lunette thermique seulement.</summary>
    public struct HeatMark
    {
        public Vector3 At, Normal;
        /// <summary>Cap de la botte (degrés) ; sans effet sur un impact.</summary>
        public float Yaw;
        /// <summary>Largeur et longueur (m).</summary>
        public Vector2 Size;
        public float Born, Life, Heat;
        public bool Sole;
    }

    /// <summary>Traces de chaleur : durées, forces, et les plus récentes gardées (la plus vieille laisse sa place).</summary>
    public sealed class HeatMarks
    {
        public const int Max = 256;
        /// <summary>Une semelle ne chauffe le sol qu'un peu ; on la perd de vue bien avant la fin.</summary>
        public const float StepHeat = 0.16f, StepLife = 40f;
        public const float ImpactHeat = 0.45f, ImpactLife = 6f, ImpactSize = 0.12f;
        /// <summary>Sous la pluie, tout refroidit plus vite.</summary>
        public const float RainLife = 0.4f;
        public static readonly Vector2 SoleSize = new Vector2(0.11f, 0.29f);
        /// <summary>Milieu de la semelle devant la cheville (m).</summary>
        public const float SoleAhead = 0.06f;

        readonly HeatMark[] _all = new HeatMark[Max];
        int _next;
        public int Count { get; private set; }
        /// <summary>Change à chaque ajout ou effacement.</summary>
        public int Version { get; private set; }
        public ref readonly HeatMark this[int i] => ref _all[i];

        /// <summary>Chaleur en plus du décor, à cet âge : vite au début, puis lentement jusqu'à rien. Même calcul que HeatTrace.shader.</summary>
        public static float Left(float heat, float age, float life) =>
            age < 0f || age >= life ? 0f : heat * Mathf.Exp(-2.5f * age / life) * (1f - age / life);

        public void Step(Vector3 ankle, Vector3 floor, Vector3 normal, float yaw, float scale, float now, bool rain)
        {
            var ahead = Vector3.ProjectOnPlane(Ahead(yaw), normal).normalized;
            var at = new Vector3(ankle.x, floor.y, ankle.z) + ahead * (SoleAhead * scale);
            Add(new HeatMark { At = at, Normal = normal, Yaw = yaw, Size = SoleSize * scale, Born = now, Life = StepLife * (rain ? RainLife : 1f), Heat = StepHeat, Sole = true });
        }

        public void Impact(Vector3 at, Vector3 normal, float now, bool rain) =>
            Add(new HeatMark { At = at, Normal = normal, Size = Vector2.one * ImpactSize, Born = now, Life = ImpactLife * (rain ? RainLife : 1f), Heat = ImpactHeat });

        void Add(in HeatMark m)
        {
            _all[_next] = m;
            _next = (_next + 1) % Max;
            Count = Mathf.Min(Max, Count + 1);
            Version++;
        }

        public void Clear()
        {
            if (Count == 0) return;
            Count = _next = 0;
            Version++;
        }

        /// <summary>Une trace se voit encore.</summary>
        public bool Any(float now)
        {
            for (int i = 0; i < Count; i++) if (now - _all[i].Born < _all[i].Life) return true;
            return false;
        }

        static Vector3 Ahead(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        /// <summary>Axes de la trace à plat sur sa surface : côté, puis avant (demi-longueurs).</summary>
        public static (Vector3 side, Vector3 ahead) Axes(in HeatMark m)
        {
            var ahead = Vector3.ProjectOnPlane(Ahead(m.Yaw), m.Normal);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.ProjectOnPlane(Vector3.up, m.Normal);
            ahead.Normalize();
            return (Vector3.Cross(m.Normal, ahead) * (m.Size.x * 0.5f), ahead * (m.Size.y * 0.5f));
        }
    }
}
