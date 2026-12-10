using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Couleurs de la tenue de l'avatar (réglage personnel <see cref="SettingId.OutfitColor"/>), posées en teinte sur la
    /// toile blanche de la tenue (<c>MaterialPropertyBlock</c>) : les valeurs tiennent compte du grain brun de la toile.
    /// </summary>
    public static class OutfitPalette
    {
        public static readonly string[] Names =
            { "Kaki", "Olive", "Sable", "Gris urbain", "Noir", "Bleu marine", "Neige", "Rouge brique" };

        static readonly Color[] Colors =
        {
            new Color(0.62f, 0.64f, 0.46f), // kaki (teinte d'origine)
            new Color(0.40f, 0.46f, 0.28f), // olive
            new Color(0.82f, 0.72f, 0.52f), // sable
            new Color(0.52f, 0.55f, 0.58f), // gris urbain
            new Color(0.17f, 0.17f, 0.18f), // noir
            new Color(0.20f, 0.25f, 0.40f), // bleu marine
            new Color(0.92f, 0.94f, 0.96f), // neige
            new Color(0.62f, 0.28f, 0.22f), // rouge brique
        };

        public static int Count => Colors.Length;

        /// <summary>Couleur d'une valeur du réglage (bornée).</summary>
        public static Color Color(int value) => Colors[Mathf.Clamp(value, 0, Colors.Length - 1)];
    }
}
