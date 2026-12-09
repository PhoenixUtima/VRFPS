namespace VRFPS.Core
{
    /// <summary>
    /// Haut d'un chargeur (E11) : deux cartouches visibles sur deux rangs décalés ; celle du dessus change de côté à
    /// chaque balle retirée ; rien quand il est vide.
    /// </summary>
    public static class MagazineTop
    {
        /// <summary>Cartouche du dessus, puis celle d'en dessous : visibles ?</summary>
        public static (bool top, bool second) Shown(int rounds) => (rounds >= 1, rounds >= 2);

        /// <summary>Côté de la cartouche du dessus : 0 ou 1 (l'autre rang porte la seconde).</summary>
        public static int TopSide(int rounds) => rounds & 1;
    }
}
