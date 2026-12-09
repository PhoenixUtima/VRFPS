namespace VRFPS.Core
{
    /// <summary>
    /// Course de la pompe tenue par la main du canon (E8) : la main recule le long de l'arme vers la main de tir. Écarts
    /// mesurés le long de l'axe avant de l'arme, de la main de tir à la main du canon ; la référence est prise quand la
    /// main du canon saisit l'arme, la pompe étant alors à <c>baseTravel</c>. Pompe en place : sous
    /// <see cref="ActionRules.PumpDeadZone"/> de recul, rien ne bouge (visée à deux mains). Pompe reprise ouverte : elle
    /// suit la main dans les deux sens, pour qu'on puisse la repousser.
    /// </summary>
    public static class PumpTravel
    {
        public static float From(float referenceSpacing, float spacing, float baseTravel, float maxTravel)
        {
            float pulled = referenceSpacing - spacing;
            if (baseTravel <= ActionRules.HomeEpsilon) pulled = System.Math.Max(0f, pulled - ActionRules.PumpDeadZone);
            return System.Math.Clamp(baseTravel + pulled, 0f, maxTravel);
        }
    }
}
