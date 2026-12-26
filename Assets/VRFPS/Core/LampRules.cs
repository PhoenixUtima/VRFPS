using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Lampe d'une arme selon la lumière du lieu, et l'éblouissement qu'elle donne (calculs purs). La nuit elle brûle l'image, comme une vraie
    /// caméra : le joueur y tient, ne pas l'adoucir. En plein soleil il n'en reste presque rien.
    /// </summary>
    public static class LampRules
    {
        /// <summary>Puissance de nuit, et combien elle perd en plein soleil (en puissances de e).</summary>
        public const float Night = 260f, Drowned = 6.2f;
        /// <summary>L'éblouissement passe en tant de secondes.</summary>
        public const float Recover = 1.1f;
        /// <summary>Au casque, nettement plus doux.</summary>
        public const float Headset = 0.45f;

        /// <summary>Jour dehors, 0 (lune, nuit noire) à 1, d'après l'obscurité de l'heure.</summary>
        public static float Day(float darkness) => Mathf.Clamp01((0.85f - darkness) / 0.7f);

        /// <summary>Lumière d'un lieu, 0 (nuit) à 1 (plein soleil).</summary>
        /// <param name="open">Part du ciel visible de là.</param>
        /// <param name="sun">Le soleil y tombe.</param>
        public static float Level(float day, float open, float sun) => Mathf.Clamp01(day * (0.22f + 0.38f * Mathf.Clamp01(open) + 0.40f * Mathf.Clamp01(sun)));

        public static float Power(float level) => Night * Mathf.Exp(-Drowned * Mathf.Clamp01(level));

        static float Falls(float from, float to, float x) { float t = Mathf.Clamp01((x - from) / (to - from)); return 1f - t * t * (3f - 2f * t); }

        /// <summary>Éblouissement, 0 à 1.</summary>
        /// <param name="off">Écart entre le faisceau et les yeux (degrés).</param>
        /// <param name="aside">Écart entre le regard et la lampe (degrés).</param>
        public static float Dazzle(float off, float aside, float distance, float level) =>
            Falls(4f, 20f, off) * Falls(20f, 70f, aside) * Mathf.Clamp01(1.25f - distance / 30f) * (1f - Mathf.Clamp01(level)) * (1f - Mathf.Clamp01(level));
    }
}
