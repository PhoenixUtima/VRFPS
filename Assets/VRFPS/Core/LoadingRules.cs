namespace VRFPS.Core
{
    /// <summary>Mise en page de l'écran de chargement.</summary>
    public enum LoadingLook { Corner, Cinema, Column }

    /// <summary>Ce que montre l'écran de chargement : jamais deux fois de suite la même chose.</summary>
    public static class LoadingRules
    {
        /// <summary>Un numéro de 0 à <paramref name="count"/> − 1, différent du dernier. <paramref name="roll"/> : tirage de 0 à 1.</summary>
        public static int Pick(int count, int last, float roll)
        {
            if (count <= 1) return 0;
            bool skip = last >= 0 && last < count;
            int free = skip ? count - 1 : count, n = (int)(roll * free);
            if (n >= free) n = free - 1;
            return skip && n >= last ? n + 1 : n;
        }

        /// <summary>Nom du film : le premier porte le nom de la carte, les suivants un numéro.</summary>
        public static string Film(MatchMap map, int n) => n == 0 ? map.ToString() : map + "_" + (n + 1);
    }
}
