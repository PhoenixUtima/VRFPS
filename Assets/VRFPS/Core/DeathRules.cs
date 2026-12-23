using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Déroulé d'une mise hors combat, vue par celui qui tombe (calculs purs).</summary>
    public static class DeathRules
    {
        /// <summary>Du coup reçu au retour (s) ; l'image est noire au changement de vue et juste avant le retour.</summary>
        public const float Seconds = 4.5f, CutHold = 0.08f, CutFade = 0.3f, EndFade = 0.5f, BackFade = 0.5f;
        /// <summary>Distance et hauteur de la vue par rapport au corps (m).</summary>
        public const float Distance = 2.7f, Height = 1.75f;

        /// <summary>Celui qui tombe reste debout jusqu'à ce que son image revienne (s).</summary>
        public const float FallDelay = CutHold + CutFade * 0.7f;

        static readonly float[] Around = { 28f, -28f, 60f, -60f, 100f, -100f, 150f, -150f };

        /// <summary>Noirceur de l'image, 0 à 1, tant de secondes après le coup. Reste noire si le retour tarde.</summary>
        /// <param name="ends">Durée totale avant le retour (s) ; infinie : pas encore connue.</param>
        public static float Dark(float since, float ends = Seconds)
        {
            float start = 1f - Mathf.Clamp01((since - CutHold) / CutFade);
            float end = Mathf.Clamp01((since - (ends - EndFade)) / (EndFade * 0.8f));
            return Mathf.Max(start, end);
        }

        /// <summary>
        /// D'où regarder : derrière le corps par rapport au tireur, un peu de côté, pour voir les deux ; ailleurs si un mur gêne.
        /// </summary>
        /// <param name="room">Distance libre du point donné vers une direction, au plus la longueur demandée.</param>
        public static Vector3 ViewPoint(Vector3 feet, Vector3 from, Func<Vector3, Vector3, float, float> room)
        {
            var chest = feet + Vector3.up * 1.1f;
            var away = Vector3.ProjectOnPlane(feet - from, Vector3.up);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.back;
            var best = chest;
            float most = -1f;
            foreach (float angle in Around)
            {
                var to = Quaternion.Euler(0f, angle, 0f) * away * Distance + Vector3.up * (Height - 1.1f);
                float length = to.magnitude, free = room(chest, to / length, length);
                if (free <= most + 0.05f) continue;
                most = free;
                best = chest + to / length * free;
                if (free >= length - 0.01f) break;
            }
            return best;
        }
    }
}
