using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Les deux camps : la Garde (équipe 0) et les Veilleurs (équipe 1). Deux tenues chacun, et un brassard qui les distingue : noir ou ocre,
    /// jamais rouge.
    /// </summary>
    public static class Camps
    {
        public const byte Garde = 0, Veilleurs = 1;
        public static readonly string[] Names = { "Garde", "Veilleurs" };

        /// <summary>Drapeaux, zones, noms au-dessus des têtes : se lisent de loin, et l'un de l'autre même pour un daltonien.</summary>
        public static readonly Color GardeSign = new Color(0.34f, 0.50f, 0.78f), VeilleursSign = new Color(0.93f, 0.58f, 0.13f), NeutralSign = new Color(0.90f, 0.89f, 0.85f);
        public static Color Sign(byte side) => side == Garde ? GardeSign : side == Veilleurs ? VeilleursSign : NeutralSign;

        static readonly Color[] Outfits =
        {
            new Color(0.37f, 0.43f, 0.54f), new Color(0.60f, 0.62f, 0.62f), // bleu ardoise, gris béton : aucun camp ne se voit plus que l'autre à 35 m (mesuré)
            new Color(0.62f, 0.64f, 0.46f), new Color(0.82f, 0.72f, 0.52f), // kaki, sable
        };
        /// <summary>Tenue d'un combattant : une des deux de son camp, selon sa place.</summary>
        public static Color Outfit(byte side, int seat) => Shade(side, seat / 2 & 1); // les places se suivent d'un camp à l'autre
        /// <summary>L'une des deux teintes d'un camp (0 ou 1).</summary>
        public static Color Shade(byte side, int which) => Outfits[(side == Garde ? 0 : 2) + (which & 1)];

        /// <summary>Gilet et bottes : gris acier pour la Garde, d'origine (alpha 0) pour les Veilleurs.</summary>
        public static Color Gear(byte side) => side == Garde ? new Color(0.70f, 0.72f, 0.75f, 0.9f) : Color.clear;

        public static Color Armband(byte side) => side == Garde ? new Color(0.018f, 0.018f, 0.020f) : new Color(0.66f, 0.47f, 0.10f);
    }
}
