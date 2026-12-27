using System;

namespace VRFPS.Core
{
    /// <summary>Règles du stand de tir.</summary>
    public static class RangeRules
    {
        public static readonly float[] Distances = { 10f, 25f, 50f, 100f, 200f };
        public const float RaiseSeconds = 3f;
        public const float MovingAmplitude = 4f;
        public const float MovingSpeed = 3f;

        /// <summary>10 m → 1, 25 → 2, 50 → 3, 100 → 5, 200 → 10.</summary>
        public static int PointsFor(float distance) =>
            distance >= 200f ? 10 : distance >= 100f ? 5 : distance >= 50f ? 3 : distance >= 25f ? 2 : 1;

        /// <summary>Ligne de tir (0 à 4) de quelqu'un placé là, dans le repère du stand.</summary>
        public static int LaneAt(float x) =>
            Math.Max(0, Math.Min(SpawnSpots.Lanes - 1, (int)Math.Floor(x / SpawnSpots.LaneWidth + SpawnSpots.Lanes * 0.5f)));

        /// <summary>Part des tirs qui touchent, en pour cent ; null sans tir. Une seule cartouche de pompe peut coucher deux cibles : jamais plus de 100.</summary>
        public static int? Accuracy(int hits, int shots) => shots > 0 ? Math.Min(100, (int)Math.Round(100.0 * hits / shots)) : (int?)null;

        /// <summary>Va-et-vient de −amplitude à +amplitude à vitesse constante.</summary>
        public static float MovingOffset(float time)
        {
            float span = 2f * MovingAmplitude;
            float d = (time * MovingSpeed) % (2f * span);
            return (d <= span ? d : 2f * span - d) - MovingAmplitude;
        }
    }
}
