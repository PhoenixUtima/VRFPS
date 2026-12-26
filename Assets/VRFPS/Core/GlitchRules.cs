using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Défauts de la caméra portée aux moments forts : l'image saute une fraction de seconde. Bref et rare, jamais de clignotement : deux secousses
    /// fortes ne se suivent pas de près, et rien ne devient plus clair.
    /// </summary>
    public sealed class GlitchRules
    {
        public const float Shortest = 0.12f, Longest = 0.36f, Death = 0.6f;
        /// <summary>Après un défaut, le suivant reste faible pendant ce temps (s).</summary>
        public const float Rest = 1.5f, Weak = 0.22f;
        /// <summary>Une explosion se voit sur l'image jusque-là (m).</summary>
        public const float BlastReach = 14f;

        float _at = float.NegativeInfinity, _strongAt = float.NegativeInfinity, _strong, _long;

        /// <summary>Force pour une balle qui enlève cette part de la santé.</summary>
        public static float Hit(float share) => Mathf.Lerp(0.25f, 0.8f, share / 0.6f);
        public static float Blast(float meters) => meters >= BlastReach ? 0f : Mathf.Lerp(1f, 0.15f, (meters - 3f) / (BlastReach - 3f));

        public void Kick(float now, float strong, bool death = false)
        {
            if (strong <= 0f) return;
            if (!death && now < _strongAt + Rest) strong = Mathf.Min(strong, Weak);
            if (strong <= At(now)) return;
            _at = now;
            _strong = Mathf.Clamp01(strong);
            _long = death ? Death : Mathf.Lerp(Shortest, Longest, _strong);
            if (_strong > Weak) _strongAt = now;
        }

        /// <summary>Force du défaut à cet instant, 0 à 1.</summary>
        public float At(float now)
        {
            float t = (now - _at) / Mathf.Max(0.01f, _long);
            return t < 0f || t >= 1f ? 0f : _strong * (1f - t * t);
        }
    }
}
