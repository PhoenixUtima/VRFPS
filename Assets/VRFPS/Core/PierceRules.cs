using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Ce qu'une balle traverse : cloison, tôle, bois. Béton, brique, terre et moteurs l'arrêtent.</summary>
    public enum ThinStuff : byte { None, Plaster, Sheet, Wood }

    /// <summary>Force qui reste à une balle derrière un obstacle, selon la matière, l'épaisseur parcourue et la cartouche.</summary>
    public static class PierceRules
    {
        /// <summary>Plus épais, ce n'est plus une cloison ni une tôle (m).</summary>
        public const float ThickestPlaster = 0.2f, ThickestSheet = 0.27f, ThickestWood = 1.05f;
        /// <summary>En dessous, la balle reste dans l'obstacle.</summary>
        public const float Least = 0.06f;

        public static ThinStuff Of(CityMat mat, Vector3 size)
        {
            float thin = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            switch (mat)
            {
                case CityMat.PlasterGrey: return thin <= ThickestPlaster ? ThinStuff.Plaster : ThinStuff.None;
                case CityMat.MetalGreen:
                case CityMat.MetalRust:
                case CityMat.MetalWhite: return thin <= ThickestSheet ? ThinStuff.Sheet : ThinStuff.None;
                case CityMat.Wood:
                case CityMat.Planks: return thin <= ThickestWood ? ThinStuff.Wood : ThinStuff.None;
                default: return ThinStuff.None;
            }
        }

        /// <summary>Pouvoir de traverser, comparé à la balle de fusil d'assaut.</summary>
        public static float Power(AmmoType ammo)
        {
            switch (ammo)
            {
                case AmmoType.Pistol9: return 0.7f;
                case AmmoType.Smg9: return 0.75f;
                case AmmoType.Shell12: return 0.6f; // chaque plomb est léger
                case AmmoType.Sniper308: return 1.8f;
                default: return 1f;
            }
        }

        /// <summary>Part gardée derrière un obstacle qui laisse <paramref name="through"/> à une balle de fusil d'assaut.</summary>
        public static float Left(float through, AmmoType ammo) => through <= 0f ? 0f : through >= 1f ? 1f : Mathf.Pow(through, 1f / Power(ammo));

        /// <param name="path">Longueur parcourue dedans (m) : de biais, elle perd davantage.</param>
        public static float Left(ThinStuff stuff, float thin, float path, AmmoType ammo)
        {
            float straight = stuff == ThinStuff.Plaster ? 0.65f : stuff == ThinStuff.Sheet ? 0.55f : stuff == ThinStuff.Wood ? (thin <= 0.2f ? 0.65f : 0.35f) : 0f;
            return straight <= 0f ? 0f : Left(Mathf.Pow(straight, Mathf.Max(1f, path / Mathf.Max(0.02f, thin))), ammo);
        }
    }
}
