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

        /// <summary>Base de la balle de chambre au repos : juste devant l'arrière de la fenêtre (m).</summary>
        public const float RoundSetback = 0.001f;
        /// <summary>Jour laissé entre la face de la culasse et l'arrière de la balle au contrôle de chambre (m).</summary>
        public const float FaceGap = 0.003f;

        /// <summary>
        /// Avance de la balle de chambre (m) : la culasse, qui couvre la fenêtre de l'arrière vers l'avant au repos, recule
        /// de la course ; la balle se tient un jour devant sa face (contrôle de chambre), sans reculer derrière son repos
        /// (culasse toute ouverte : balle entière dans la fenêtre).
        /// </summary>
        public static float RoundShift(float travel, float portLength) =>
            System.Math.Max(0f, portLength - System.Math.Max(0f, travel) + FaceGap - RoundSetback);
    }
}
