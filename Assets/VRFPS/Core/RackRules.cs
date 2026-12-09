namespace VRFPS.Core
{
    /// <summary>Râtelier d'armes : portées de la main et droit de prendre un exemplaire de plus.</summary>
    public static class RackRules
    {
        /// <summary>Main à moins de 12 cm d'un emplacement : elle y prend une arme.</summary>
        public const float GrabReach = 0.12f;
        /// <summary>Arme lâchée à moins de 25 cm de l'emplacement de son modèle : elle y retourne.</summary>
        public const float ReturnReach = 0.25f;

        /// <summary>Exemplaires de ce modèle (portés + au sol) sous la limite, et une place libre dans sa catégorie.</summary>
        public static bool CanTake(int copiesOfModel, int limit, bool canCarry) => canCarry && copiesOfModel < limit;
    }
}
