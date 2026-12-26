using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Règle de boussole du haut de l'écran (calculs purs). Le nord est +z, comme pour le soleil de <see cref="SunMath"/>.</summary>
    public static class CompassRules
    {
        /// <summary>Degrés visibles sur toute la règle, entre deux traits, entre deux chiffres.</summary>
        public const float Span = 110f;
        public const int Tick = 5, Label = 15;

        static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };
        static readonly string[] Numbers = MakeNumbers();

        static string[] MakeNumbers()
        {
            var all = new string[360 / Label];
            for (int i = 0; i < all.Length; i++) all[i] = i * Label % 45 == 0 ? Points[i * Label / 45] : (i * Label).ToString();
            return all;
        }

        /// <summary>Cap de cette direction, 0 à 360 ; à la verticale, 0.</summary>
        public static float Heading(Vector3 dir) => dir.x * dir.x + dir.z * dir.z < 1e-8f ? 0f : Mathf.Repeat(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 360f);

        /// <summary>Ce qui s'écrit sous ce trait (un multiple de 5, même négatif ou au-delà de 360) ; null : rien.</summary>
        public static string Text(int degrees)
        {
            int d = (degrees % 360 + 360) % 360;
            return d % Label == 0 ? Numbers[d / Label] : null;
        }

        /// <summary>Un des huit points (N, NE…), écrit plus gros que les chiffres.</summary>
        public static bool IsPoint(int degrees) => degrees % 45 == 0;

        /// <summary>Place d'un cap sur la règle : −1 au bord gauche, 0 sous le curseur, 1 au bord droit ; au-delà, dehors.</summary>
        public static float Place(float heading, float cap) => Mathf.DeltaAngle(cap, heading) / (Span * 0.5f);

        /// <summary>Un objectif reste toujours visible : hors de la règle, il attend au bord du côté le plus court.</summary>
        public static float Held(float place) => Mathf.Clamp(place, -1f, 1f);

        /// <summary>Force d'un trait : s'efface vers les bords.</summary>
        public static float Strength(float place) => Mathf.Clamp01((1f - Mathf.Abs(place)) / 0.3f);
    }
}
