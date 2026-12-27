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

        /// <summary>« Ennemi abattu » : durée d'un grésillement (s), et sa part sur l'image entière, assez légère pour continuer à viser.</summary>
        public const float CrackleSeconds = 0.2f, CrackleImage = 0.09f;

        /// <summary>Force du grésillement d'un message, 0 à 1 : un à son arrivée, un à son départ, rien entre les deux.</summary>
        public static float Crackle(float since, float seconds)
        {
            if (since < 0f || since >= seconds) return 0f;
            float k = since < CrackleSeconds ? since / CrackleSeconds : (since - (seconds - CrackleSeconds)) / CrackleSeconds;
            return k < 0f || k >= 1f ? 0f : Mathf.Sin(k * Mathf.PI);
        }

        /// <summary>Le message n'est là qu'entre les deux : il naît au milieu du premier et meurt au milieu du second.</summary>
        public static bool Between(float since, float seconds) => since >= CrackleSeconds * 0.5f && since < seconds - CrackleSeconds * 0.5f;

        /// <summary>Force du défaut à cet instant, 0 à 1.</summary>
        public float At(float now)
        {
            float t = (now - _at) / Mathf.Max(0.01f, _long);
            return t < 0f || t >= 1f ? 0f : _strong * (1f - t * t);
        }
    }
}
