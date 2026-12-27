using System;

namespace VRFPS.Core
{
    /// <summary>
    /// « Ennemi abattu », dit en russe par la radio de celui qui vient de le faire : on l'entend tout près de lui, les bots aussi. Chacun garde sa
    /// voix, tirée de son camp, de sa silhouette et de sa taille.
    /// </summary>
    public static class RadioRules
    {
        /// <summary>Portée (m), moitié moins à travers un mur ; silence entre deux phrases du même (s) : plusieurs d'un coup, une seule phrase.</summary>
        public const float Reach = 6f, Every = 2.5f;
        /// <summary>Phrases enregistrées par voix.</summary>
        public const int Phrases = 3;

        /// <summary>Voix fabriquées, par camp puis silhouette (homme, femme) ; du plus grave au plus aigu.</summary>
        static readonly int[,] Voices = { { 5, 5 }, { 5, 5 } };

        public static int Count(byte camp, int figure) => Voices[camp & 1, figure & 1];

        /// <summary>
        /// Fichier de sa voix. <paramref name="height"/> : taille debout (m), 0 si elle n'est pas connue (écran, bots) : c'est alors son numéro
        /// réseau qui la choisit, le même chez tous.
        /// </summary>
        public static string Voice(byte camp, int figure, ulong id, float height = 0f)
        {
            camp &= 1; figure &= 1;
            if (Count(camp, figure) == 0) figure ^= 1;
            int n = Count(camp, figure);
            int k = height > 0f ? (int)(Math.Clamp((1.95f - height) / 0.42f, 0f, 0.999f) * n) : (int)((id * 2654435761UL >> 7) % (ulong)n);
            return $"{(camp == Camps.Garde ? 'G' : 'V')}{figure}{k}";
        }

        /// <summary>Phrase suivante, jamais deux fois la même de suite (−1 : aucune avant). <paramref name="dice"/> : de 0 à 1.</summary>
        public static int Next(int last, float dice)
        {
            if (last < 0) return Math.Min((int)(dice * Phrases), Phrases - 1);
            return (last + 1 + Math.Min((int)(dice * (Phrases - 1)), Phrases - 2)) % Phrases;
        }
    }
}
