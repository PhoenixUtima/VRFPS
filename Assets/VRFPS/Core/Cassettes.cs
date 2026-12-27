using System;
using System.Collections.Generic;
using System.Globalization;

namespace VRFPS.Core
{
    /// <summary>Une cassette du jeu : son titre, et le poids et l'empreinte de ses deux enregistrements (première écoute, puis les suivantes).</summary>
    public sealed class Cassette
    {
        public int Number;
        public string Title;
        public readonly long[] Size = new long[2];
        public readonly string[] Print = new string[2];

        public string Id => Cassettes.IdOf(Number);
        /// <summary>Nom du fichier publié : le début de son empreinte, il ne dit pas quelle cassette c'est.</summary>
        public string File(bool again) => Print[again ? 1 : 0].Substring(0, 16) + ".bin";
    }

    /// <summary>
    /// Cassettes cachées en ville. Une cassette n'est qu'une clé : l'enregistrement n'est pas dans le jeu, il se télécharge à l'accueil avec l'accord du
    /// joueur, chiffré (<see cref="TapeCode"/>), s'écoute, puis il est détruit. Une fois écouté en entier, il revient en moins bonne qualité : la bande s'use à la lecture.
    /// </summary>
    public static class Cassettes
    {
        /// <summary>Dossier publié sur le dépôt du jeu ; à changer si les enregistrements changent.</summary>
        public const string Shelf = "cassettes-2";
        /// <summary>Celle qui ne sort qu'à la fin, et à partir de combien de trouvées.</summary>
        public const int Last = 30, LastAfter = 20;
        /// <summary>Cachées dans une ville.</summary>
        public const int PerCity = 3;

        public static string IdOf(int number) => "KR-" + number.ToString("000", CultureInfo.InvariantCulture);

        /// <summary>« numéro|titre|poids|empreinte|poids|empreinte » (du fichier chiffré, neuf puis usé), une par ligne ; les lignes illisibles sont sautées.</summary>
        public static List<Cassette> Read(string text)
        {
            var all = new List<Cassette>();
            foreach (var line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                var p = line.Split('|');
                if (p.Length != 6 || !int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int n)) continue;
                var c = new Cassette { Number = n, Title = p[1] };
                bool good = true;
                for (int k = 0; k < 2; k++)
                {
                    good &= long.TryParse(p[2 + 2 * k], NumberStyles.None, CultureInfo.InvariantCulture, out c.Size[k]) && p[3 + 2 * k].Length == 64;
                    c.Print[k] = p[3 + 2 * k];
                }
                if (good) all.Add(c);
            }
            return all;
        }

        /// <summary>Celle que le joueur trouve ici ; 0 : il les a toutes.</summary>
        /// <param name="taken">Déjà cachées ailleurs dans cette ville.</param>
        public static int Next(IReadOnlyList<Cassette> all, Progress of, IReadOnlyCollection<int> taken, CityRandom rng)
        {
            var left = new List<int>();
            bool last = false;
            foreach (var c in all)
            {
                if (of.Found(c.Number)) continue;
                bool here = false;
                foreach (int t in taken) here |= t == c.Number;
                if (here) continue;
                if (c.Number == Last) last = of.CassetteCount >= LastAfter; else left.Add(c.Number);
            }
            if (last) left.Add(Last);
            return left.Count == 0 ? 0 : left[rng.Int(0, left.Count - 1)];
        }

        /// <summary>« 0,2 Mo ».</summary>
        public static string Weight(long bytes) => UpdateRules.Megabytes(Math.Max(bytes, 104858));
    }
}
