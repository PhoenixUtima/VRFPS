using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Défauts de la caméra portée aux moments forts : l'image saute une fraction de seconde. Bref et rare : seulement un gros coup, plusieurs petits qui
    /// s'ajoutent, une explosion proche ou la mort ; puis plus rien pendant un moment. Jamais de clignotement, et rien ne devient plus clair.
    /// </summary>
    public sealed class GlitchRules
    {
        public const float Shortest = 0.12f, Longest = 0.36f, Death = 0.6f;
        /// <summary>Après un défaut, aucun autre pendant ce temps (s), sauf la mort.</summary>
        public const float Rest = 5f;
        /// <summary>Part de la santé perdue d'un coup, ou en plusieurs, qui fait sauter l'image ; les petits coups s'oublient après ce temps (s).</summary>
        public const float Big = 0.32f, Sum = 0.55f, Forget = 4f;
        /// <summary>Une explosion se voit sur l'image jusque-là (m).</summary>
        public const float BlastReach = 14f;

        float _at = float.NegativeInfinity, _strong, _long, _lost, _lostAt;

        /// <summary>Une balle vient d'enlever cette part de la santé.</summary>
        public void Hit(float now, float share)
        {
            if (now > _lostAt + Forget) _lost = 0f;
            _lostAt = now;
            _lost += share;
            if (share >= Big || _lost >= Sum) Kick(now, Mathf.Lerp(0.4f, 0.8f, (Mathf.Max(share, _lost - 0.2f) - 0.3f) / 0.4f));
        }

        public static float Blast(float meters) => meters >= BlastReach ? 0f : Mathf.Lerp(1f, 0.15f, (meters - 3f) / (BlastReach - 3f));

        public void Kick(float now, float strong, bool death = false)
        {
            if (strong <= 0f || (!death && now < _at + Rest)) return;
            _lost = 0f;
            _at = now;
            _strong = Mathf.Clamp01(strong);
            _long = death ? Death : Mathf.Lerp(Shortest, Longest, _strong);
        }

        /// <summary>Force du défaut à cet instant, 0 à 1.</summary>
        public float At(float now)
        {
            float t = (now - _at) / Mathf.Max(0.01f, _long);
            return t < 0f || t >= 1f ? 0f : _strong * (1f - t * t);
        }
    }
}
