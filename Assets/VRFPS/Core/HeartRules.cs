using UnityEngine;

namespace VRFPS.Core
{
    public enum HeartState : byte { Beats, Down, Dead }

    /// <summary>Le cœur à la place d'une barre de vie : ce que sa santé change à son rythme, sa force et sa régularité (calculs purs).</summary>
    public static class HeartRules
    {
        /// <summary>En dessous, le battement s'entend ; en dessous, il se sent aussi dans les manettes (parts de la santé).</summary>
        public const float HeardUnder = 0.7f, FeltUnder = 0.35f;
        /// <summary>Mal en point : il boite.</summary>
        public static bool Limps(float health) => health < FeltUnder * Vitality.Max;

        /// <summary>Trouble de l'image d'une caméra portée par un blessé, 0 à 1 : rien tant qu'un bandage n'est pas nécessaire, plein tout près de la mort.</summary>
        public static float Blur(float health) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.6f - health) / 0.42f));

        /// <summary>Battements par minute. L'effort accélère un peu, jamais autant qu'une blessure.</summary>
        public static float Rate(float health, float effort) =>
            (health > 0.5f ? Mathf.Lerp(100f, 62f, (health - 0.5f) * 2f) : Mathf.Lerp(165f, 100f, (health - 0.1f) / 0.4f)) + 22f * Mathf.Clamp01(effort);

        /// <summary>Hauteur du tracé : il faiblit tout près de la mort.</summary>
        public static float Strength(float health) => Mathf.Lerp(0.42f, 1f, (health - 0.08f) / 0.3f);

        /// <summary>De combien un battement peut s'écarter du rythme (part de sa durée).</summary>
        public static float Uneven(float health) => 0.34f * Mathf.Clamp01((0.6f - health) / 0.5f);

        /// <summary>Volume du battement, 0 à 1.</summary>
        public static float Loud(float health) => Mathf.Clamp01((HeardUnder - health) / 0.6f);

        static float Bump(float t, float at, float wide) { float k = (t - at) / wide; return Mathf.Exp(-k * k); }

        /// <summary>Forme d'un battement, tant de secondes après son début : petite bosse, pic, creux, bosse ronde.</summary>
        public static float Wave(float t) =>
            0.12f * Bump(t, 0.06f, 0.022f) - 0.14f * Bump(t, 0.125f, 0.010f) + 1f * Bump(t, 0.15f, 0.013f) - 0.30f * Bump(t, 0.178f, 0.013f) + 0.22f * Bump(t, 0.29f, 0.035f);
    }

    /// <summary>Le tracé qui avance, comme à l'hôpital : chaque nouveau point efface l'ancien.</summary>
    public sealed class HeartTrace
    {
        public const int Count = 192;
        /// <summary>Temps pour traverser toute la largeur (s).</summary>
        public const float Sweep = 2.6f;

        public readonly float[] Points = new float[Count];
        /// <summary>Prochain point écrit.</summary>
        public int Head { get; private set; }
        /// <summary>Battements depuis le début.</summary>
        public int Beats { get; private set; }

        readonly System.Random _rng;
        float _since = 10f, _next, _left;

        public HeartTrace(int seed = 7) => _rng = new System.Random(seed);

        /// <summary>Avance ; vrai : un battement commence.</summary>
        public bool Tick(float dt, float health, float effort, HeartState state)
        {
            const float step = Sweep / Count;
            bool beat = false;
            for (_left = Mathf.Min(_left + dt, 0.5f); _left >= step; _left -= step)
            {
                _since += step;
                _next -= step;
                if (state != HeartState.Dead && _next <= 0f)
                {
                    float uneven = state == HeartState.Down ? 0.2f : HeartRules.Uneven(health);
                    _next = 60f / (state == HeartState.Down ? 36f : HeartRules.Rate(health, effort)) * (1f + uneven * (2f * (float)_rng.NextDouble() - 1f));
                    _since = 0f;
                    Beats++;
                    beat = true;
                }
                float strong = state == HeartState.Dead ? 0f : state == HeartState.Down ? 0.14f : HeartRules.Strength(health);
                Points[Head] = HeartRules.Wave(_since) * strong;
                Head = (Head + 1) % Count;
            }
            return beat;
        }
    }
}
