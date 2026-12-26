using System;
using System.Text;

namespace VRFPS.Core
{
    /// <summary>Qui se bat contre qui. Stand : personne, sauf des bots ajoutés à la main depuis le menu ≡.</summary>
    public enum Opposition : byte { Range, PlayersVsBots, PlayersAndBots, PlayersOnly }

    /// <summary>Qui peut entrer : ce PC seulement, le réseau local, ou Internet par un pont.</summary>
    public enum MatchAccess : byte { Solo, Lan, Internet }

    /// <summary>Où l'on joue : le stand, ou une ville nouvelle, d'un genre au hasard ou choisi.</summary>
    public enum MatchMap : byte { Range, AnyCity, Clearing, Hamlet, Town, Dense }

    /// <summary>Partie choisie au menu de démarrage.</summary>
    public readonly struct MatchSetup : IEquatable<MatchSetup>
    {
        public Opposition Opposition { get; }
        /// <summary>Joueurs et bots réunis, 2 à 10.</summary>
        public int Places { get; }
        public MatchAccess Access { get; }

        public MatchMap Map { get; }
        public MatchMode Mode { get; }
        /// <summary>Mêlée : combien de fois on revient.</summary>
        public int Returns { get; }
        /// <summary>Adresse des bots au départ ; l'hôte la change ensuite au menu ≡.</summary>
        public BotLevel Level { get; }

        /// <summary>Un mode de jeu se joue en ville, avec des adversaires ; la survie, tous contre les bots.</summary>
        public MatchSetup(Opposition opposition, int places, MatchAccess access, MatchMap map = MatchMap.Range,
            MatchMode mode = MatchMode.Free, int returns = 2, BotLevel level = BotLevel.Normal)
        {
            Level = level;
            if (mode != MatchMode.Free)
            {
                if (map == MatchMap.Range) map = MatchMap.AnyCity;
                opposition = MatchModes.Fit(mode, opposition);
            }
            Mode = mode;
            Returns = Math.Max(0, Math.Min(MatchModes.MaxReturns, returns));
            Opposition = opposition;
            Places = Math.Max(MatchRules.MinPlaces, Math.Min(MatchRules.MaxPlaces, places));
            Access = access;
            Map = map;
        }

        public MatchSetup With(Opposition? opposition = null, int? places = null, MatchAccess? access = null, MatchMap? map = null,
            MatchMode? mode = null, int? returns = null, BotLevel? level = null) =>
            new MatchSetup(opposition ?? Opposition, places ?? Places, access ?? Access, map ?? Map, mode ?? Mode, returns ?? Returns, level ?? Level);

        /// <summary>Le stand, 10 places, sur ce PC.</summary>
        public static MatchSetup Range => new MatchSetup(Opposition.Range, MatchRules.MaxPlaces, MatchAccess.Solo);

        public bool Equals(MatchSetup o) => Opposition == o.Opposition && Places == o.Places && Access == o.Access && Map == o.Map && Mode == o.Mode && Returns == o.Returns && Level == o.Level;
        public override bool Equals(object obj) => obj is MatchSetup o && Equals(o);
        public override int GetHashCode() => ((((int)Opposition * 31 + Places) * 31 + (int)Access) * 31 + (int)Map) * 31 + ((int)Mode * 10 + Returns) * 3 + (int)Level;
    }

    /// <summary>Places, bots et camps (calculs purs, tenus par l'hôte).</summary>
    public static class MatchRules
    {
        public const int MinPlaces = 2, MaxPlaces = 10;

        static readonly string[] OppositionNames = { "Personne", "Contre les bots", "Chacun pour soi", "Joueurs seuls" };
        static readonly string[] AccessNames = { "Moi seul", "Réseau local", "Internet" };

        static readonly string[] MapNames = { "Stand", "Au hasard", "Clairière", "Hameau", "Bourg", "Dense" };

        public static string Name(MatchMap m) => MapNames[(int)m];
        /// <summary>Genre de ville demandé ; null : au hasard (ou pas de ville).</summary>
        public static CityStyle? Style(MatchMap m) => m < MatchMap.Clearing ? (CityStyle?)null : (CityStyle)(m - MatchMap.Clearing);
        public static string Name(Opposition o) => OppositionNames[(int)o];
        public static string Name(MatchAccess a) => AccessNames[(int)a];

        /// <summary>Les bots prennent les places vides.</summary>
        public static bool FillsWithBots(Opposition o) => o == Opposition.PlayersVsBots || o == Opposition.PlayersAndBots;

        /// <summary>La partie fixe le nombre de bots (sinon, au stand, c'est le menu ≡).</summary>
        public static bool SetsBots(Opposition o) => o != Opposition.Range;

        public static int Bots(MatchSetup setup, int players) =>
            FillsWithBots(setup.Opposition) ? Math.Max(0, setup.Places - players) : 0;

        /// <summary>Les joueurs peuvent être blessés. Au stand : seulement s'il y a des bots.</summary>
        public static bool Combat(Opposition o, int bots) => o != Opposition.Range || bots > 0;

        /// <summary>J vs Bots : deux camps. Sinon, chacun pour soi.</summary>
        public static bool CanHurt(Opposition o, bool shooterIsBot, bool otherIsBot) =>
            o != Opposition.PlayersVsBots || shooterIsBot != otherIsBot;
    }

    public enum JoinAnswer : byte { Welcome, WrongCode, OtherBuild, Full }

    /// <summary>Ce qu'un invité présente à l'hôte : le code et la construction de son jeu.</summary>
    public static class JoinTicket
    {
        const char Separator = '|';
        /// <summary>Au-delà, ce n'est pas un billet : refusé sans le lire.</summary>
        public const int MaxBytes = 128;

        public static byte[] Write(string code, string build) => Encoding.UTF8.GetBytes((code ?? "") + Separator + (build ?? ""));

        /// <param name="code">Code de la partie ; vide : partie sans code (ligne de commande, ce PC).</param>
        /// <param name="build">Construction du jeu de l'hôte ; vide (éditeur) : pas de comparaison.</param>
        public static JoinAnswer Check(byte[] ticket, string code, string build, int players, int places)
        {
            var parts = ticket == null || ticket.Length > MaxBytes ? new string[0] : Encoding.UTF8.GetString(ticket).Split(Separator);
            string theirCode = parts.Length > 0 ? parts[0] : "", theirBuild = parts.Length > 1 ? parts[1] : "";
            if (!string.IsNullOrEmpty(code) && theirCode != code) return JoinAnswer.WrongCode;
            if (!string.IsNullOrEmpty(build) && theirBuild.Length > 0 && theirBuild != build) return JoinAnswer.OtherBuild;
            return players >= places ? JoinAnswer.Full : JoinAnswer.Welcome;
        }

        /// <summary>Texte reçu à la déconnexion s'il vient de notre hôte ; null pour les messages techniques du réseau.</summary>
        public static string Refusal(string received)
        {
            foreach (var a in new[] { JoinAnswer.WrongCode, JoinAnswer.OtherBuild, JoinAnswer.Full })
                if (received == Reason(a)) return received;
            return null;
        }

        public static string Reason(JoinAnswer a)
        {
            switch (a)
            {
                case JoinAnswer.WrongCode: return "Ce code n'est pas celui de la partie.";
                case JoinAnswer.OtherBuild: return "L'hôte n'a pas la même version du jeu que toi.";
                case JoinAnswer.Full: return "La partie est complète.";
                default: return "";
            }
        }
    }
}
