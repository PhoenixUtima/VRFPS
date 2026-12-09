namespace VRFPS.Core
{
    /// <summary>Plages de numéros d'objets créés par le propriétaire.</summary>
    public static class ItemSerials
    {
        /// <summary>
        /// Premier numéro des exemplaires pris au râtelier : au-dessus des armes de départ (1..4) et des numéros
        /// réservés aux viseurs. L'hôte contrôle la limite d'exemplaires sur cette plage.
        /// </summary>
        public const int FirstFree = 64;
    }
}
