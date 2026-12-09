namespace VRFPS.Core
{
    /// <summary>
    /// Rappel d'une arme au sol depuis la tablette (R2) : en créatif seulement, sa propre arme, à plus de
    /// <see cref="MinDistance"/> de la tête, et un étui libre qui l'accepte.
    /// </summary>
    public static class RecallRules
    {
        public const float MinDistance = 10f;
        /// <summary>Marge de l'hôte : la tête et l'arme ne sont pas tout à fait au même endroit sur chaque machine.</summary>
        public const float ServerSlack = 1f;

        public static bool CanRecall(GameMode mode, ulong carrier, ulong me, float distance, bool canStore) =>
            mode == GameMode.Creative && carrier == me && distance >= MinDistance && canStore;

        /// <summary>Vérification de l'hôte (l'étui est vérifié par le propriétaire, qui range l'arme).</summary>
        public static bool ServerAccepts(GameMode mode, ulong carrier, ulong sender, float distance) =>
            CanRecall(mode, carrier, sender, distance + ServerSlack, true);
    }
}
