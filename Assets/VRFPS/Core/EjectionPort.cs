namespace VRFPS.Core
{
    /// <summary>
    /// Fenêtre d'éjection du fusil à pompe : la culasse recule avec la pompe et découvre la fenêtre par l'avant
    /// (cartouche ou douille de la chambre visible à mi-course, comme le contrôle de chambre du pistolet).
    /// </summary>
    public static class EjectionPort
    {
        /// <summary>Part de la fenêtre encore couverte par la culasse (1 = fermée, 0 = toute ouverte).</summary>
        public static float BoltCover(float travel, float portLength) =>
            portLength <= 0f ? 1f : System.Math.Clamp(1f - System.Math.Max(0f, travel) / portLength, 0f, 1f);
    }
}
