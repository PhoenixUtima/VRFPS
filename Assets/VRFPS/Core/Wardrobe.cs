using UnityEngine;

namespace VRFPS.Core
{
    public enum OutfitPiece : byte { Helmet, Top, Legs }

    /// <summary>
    /// Penderie du joueur, en un seul nombre (réglage personnel <see cref="SettingId.OutfitColor"/>) : pour chaque camp, laquelle de ses deux teintes
    /// portent le casque, la veste et le pantalon, et le camp qu'on préfère. Les pièces se mélangent, jamais d'un camp à l'autre.
    /// Bits : 0 à 2 la Garde, 3 à 5 les Veilleurs, 6 le camp préféré.
    /// </summary>
    public static class Wardrobe
    {
        public const int Pieces = 3, Count = 128;
        /// <summary>Au départ : Veilleurs, tout en kaki.</summary>
        public const int Default = 64;
        public static readonly string[] PieceNames = { "Casque", "Veste", "Pantalon" };
        static readonly string[] Shades = { "Bleu ardoise", "Gris béton", "Kaki", "Sable" };

        static int Bit(byte camp, OutfitPiece piece) => 1 << (camp * 3 + (int)piece);

        public static byte Camp(int kit) => (kit & 64) != 0 ? Camps.Veilleurs : Camps.Garde;
        public static int WithCamp(int kit, int camp) => camp == Camps.Veilleurs ? kit | 64 : kit & ~64;
        /// <summary>Laquelle des deux teintes de ce camp (0 ou 1).</summary>
        public static int Shade(int kit, byte camp, OutfitPiece piece) => (kit & Bit(camp, piece)) != 0 ? 1 : 0;
        /// <summary>L'autre teinte, pour cette pièce du camp préféré.</summary>
        public static int Turn(int kit, OutfitPiece piece) => kit ^ Bit(Camp(kit), piece);

        public static Color Color(int kit, byte camp, OutfitPiece piece) => Camps.Shade(camp, Shade(kit, camp, piece));
        public static string Name(int kit, OutfitPiece piece) => Shades[Camp(kit) * 2 + Shade(kit, Camp(kit), piece)];

        /// <summary>Toutes les penderies possibles, en mots.</summary>
        public static readonly string[] Names = AllNames();
        static string[] AllNames()
        {
            var all = new string[Count];
            for (int k = 0; k < Count; k++)
            {
                string top = Name(k, OutfitPiece.Top);
                all[k] = Camps.Names[Camp(k)] + ", " + (top == Name(k, OutfitPiece.Helmet) && top == Name(k, OutfitPiece.Legs) ? top.ToLowerInvariant() : "mélangée");
            }
            return all;
        }
    }
}
