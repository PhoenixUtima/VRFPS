using System;

namespace VRFPS.Core
{
    /// <summary>Icône du bureau : quand la proposer, et quand réparer celle que le jeu a faite.</summary>
    public static class IconRules
    {
        /// <summary>Lancement d'essai (journal choisi, page ouverte tout droit) : on ne demande rien.</summary>
        static readonly string[] s_trials = { "-batchmode", "-logFile", "-page", "-magasin", "-coupure", "-mesure", "-maj-essai", "-nographics" };

        public static bool Trial(string[] args)
        {
            foreach (var a in args) if (Array.Exists(s_trials, t => string.Equals(t, a, StringComparison.OrdinalIgnoreCase))) return true;
            return false;
        }

        public static bool Ask(bool asked, bool exists, bool trial) => !asked && !exists && !trial;

        /// <summary>Le jeu a été déplacé : son icône vise un programme disparu.</summary>
        public static bool Repair(bool made, string target, string game, Func<string, bool> there) => made && !string.IsNullOrEmpty(target) && !Same(target, game) && !there(target);

        public static bool Same(string a, string b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.Equals(a.Replace('/', '\\').TrimEnd('\\'), b.Replace('/', '\\').TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }
}
