using System;

namespace VRFPS.Core
{
    public enum ChallengePhase : byte { Idle, Ready, Run, Done }

    /// <summary>Niveau du défi. Il ne change que le compte de cette ligne : les cibles sont à tout le monde.</summary>
    public enum ChallengeLevel : byte { Easy, Medium, Hard }

    /// <summary>Bips du défi : décompte, départ, dix dernières secondes, fin.</summary>
    public enum ChallengeCue : byte { None, Count, Go, Soon, End }

    /// <summary>Durées du défi de 60 secondes au stand. Tout se lit dans l'heure du départ : rien d'autre à envoyer pour le décompte.</summary>
    public static class ChallengeRules
    {
        public const double ReadySeconds = 3, RunSeconds = 60, DoneSeconds = 12, SoonSeconds = 10;

        public const int Levels = 3;
        /// <summary>Le seul niveau dont le record est gardé d'une partie à l'autre.</summary>
        public const ChallengeLevel Kept = ChallengeLevel.Hard;

        static readonly string[] Names = { "SIMPLE", "MOYEN", "DIFFICILE" };
        static readonly string[] Rules = { "TOUTES LES CIBLES", "DÈS 25 M", "DÈS 50 M, RATÉ -1" };
        public static string Name(ChallengeLevel l) => Names[(int)l];
        public static string Rule(ChallengeLevel l) => Rules[(int)l];

        /// <summary>Points que rapporte la cible la plus proche qui compte.</summary>
        public static int Least(ChallengeLevel l) => l == ChallengeLevel.Easy ? 0 : RangeRules.PointsFor(l == ChallengeLevel.Medium ? 25f : 50f);
        /// <summary>Points perdus par un tir qui ne rapporte rien.</summary>
        public static int Miss(ChallengeLevel l) => l == ChallengeLevel.Hard ? 1 : 0;

        /// <param name="start">Heure du bip de départ ; 0 : pas de défi.</param>
        public static ChallengePhase Phase(double start, double now) =>
            start <= 0 || now >= start + RunSeconds + DoneSeconds ? ChallengePhase.Idle
            : now < start ? ChallengePhase.Ready
            : now < start + RunSeconds ? ChallengePhase.Run : ChallengePhase.Done;

        /// <summary>Ce résultat peut entrer dans le record de <paramref name="me"/> : le sien, en difficile, fini depuis une demi-seconde (tout est arrivé de l'hôte).</summary>
        public static bool Counts(double start, ulong owner, ulong me, ChallengeLevel level, double now) =>
            owner == me && level == Kept && Phase(start, now - 0.5) == ChallengePhase.Done;

        /// <summary>Secondes à afficher : 3, 2, 1 avant le départ, puis 60 à 1.</summary>
        public static int Left(double start, double now)
        {
            switch (Phase(start, now))
            {
                case ChallengePhase.Ready: return (int)Math.Ceiling(Math.Min(ReadySeconds, start - now));
                case ChallengePhase.Run: return (int)Math.Ceiling(start + RunSeconds - now);
                default: return 0;
            }
        }

        /// <summary>Bip à jouer entre deux images ; le plus important s'il y en a deux, aucun après un long arrêt.</summary>
        public static ChallengeCue Cue(double start, double before, double now)
        {
            if (start <= 0 || now <= before || now - before > 1) return ChallengeCue.None;
            bool Passed(double at) => before < at && now >= at;
            if (Passed(start + RunSeconds)) return ChallengeCue.End;
            if (Passed(start)) return ChallengeCue.Go;
            if (Passed(start + RunSeconds - SoonSeconds)) return ChallengeCue.Soon;
            for (int i = 1; i <= (int)ReadySeconds; i++) if (Passed(start - i)) return ChallengeCue.Count;
            return ChallengeCue.None;
        }
    }

    /// <summary>
    /// Défi d'une ligne de tir, tenu par l'hôte. Il lit le compte de la ligne (Scoreboard) et ne garde que ce qui s'y ajoute pendant la minute,
    /// par celui qui l'a lancé et avec une arme : une grenade ne compte pas.
    /// </summary>
    public sealed class ChallengeLane
    {
        public double Start { get; private set; }
        public ulong Owner { get; private set; }
        public int Points { get; private set; }
        public int Hits { get; private set; }
        public int Shots { get; private set; }
        public ChallengeLevel Level { get; private set; }
        /// <summary>Meilleur défi mené au bout sur cette ligne, à ce niveau.</summary>
        public int Best => _bests[(int)Level];

        readonly int[] _bests = new int[ChallengeRules.Levels];
        int _points, _hits, _shots;
        bool _open;

        /// <summary>Lance le défi, ou l'arrête s'il est à lui. Celui d'un autre ne se touche pas.</summary>
        public void Press(ulong who, ChallengeLevel level, double now)
        {
            if (_open)
            {
                if (who == Owner) Cancel();
                return;
            }
            (Owner, Level, Points, Hits, Shots) = (who, level, 0, 0, 0);
            Start = now + ChallengeRules.ReadySeconds;
            _open = true;
        }

        /// <summary>Arrêté en route : le résultat est perdu.</summary>
        public void Cancel()
        {
            if (!_open) return;
            _open = false;
            Start = 0;
        }

        /// <summary>À chaque image : totaux de la ligne et son dernier tireur.</summary>
        public void Step(int points, int hits, int shots, ulong shooter, double now)
        {
            int p = points - _points, h = hits - _hits, s = shots - _shots;
            (_points, _hits, _shots) = (points, hits, shots);
            if (!_open) return;
            if (p < 0 || h < 0 || s < 0) { Cancel(); return; } // ligne remise à zéro
            var phase = ChallengeRules.Phase(Start, now);
            if (phase == ChallengePhase.Run && s > 0 && shooter == Owner)
            {
                Shots += s;
                // Une cartouche de pompe peut en coucher plusieurs d'un coup : leur moyenne décide.
                bool counts = h > 0 && p >= ChallengeRules.Least(Level) * h;
                if (counts)
                {
                    Points += p;
                    Hits += h;
                }
                int missed = counts ? Math.Max(0, s - h) : s; // une touche et un raté dans la même image : le raté coûte aussi
                Points = Math.Max(0, Points - ChallengeRules.Miss(Level) * missed);
            }
            else if (phase == ChallengePhase.Done || phase == ChallengePhase.Idle)
            {
                _open = false;
                _bests[(int)Level] = Math.Max(Best, Points);
            }
        }
    }
}
