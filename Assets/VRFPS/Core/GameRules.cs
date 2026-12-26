using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Règle du jeu d'une partie en ville. Libre : pas de manche, on se bat sans fin.</summary>
    public enum MatchMode : byte { Free, LastStanding, Teams, FlagSolo, FlagTeams, Hold, Survival, BattleRoyale }

    public enum GamePhase : byte { Off, Prepare, Play, Over }

    /// <summary>Textes et constantes des modes.</summary>
    public static class MatchModes
    {
        public const int Count = 8, MaxReturns = 9;
        /// <summary>Camp de personne ; les camps 0 et 1 sont deux équipes, les suivants un joueur chacun.</summary>
        public const byte Nobody = 255, FirstSolo = 2;

        static readonly string[] Names = { "Libre", "Mêlée", "Équipes", "Drapeau", "Drapeau éq.", "Zone", "Survie", "B. royale" };
        static readonly string[] LongNames =
            { "Combat libre", "Mêlée générale", "Équipe contre équipe", "Capture du drapeau", "Capture du drapeau par équipes", "Zone à tenir", "Survie", "Battle royale" };
        static readonly string[] Goals =
        {
            "On se bat sans fin, sans gagnant.",
            "Tous contre tous, bots compris. « Retours » : combien de fois on revient.",
            "Mets toute l'équipe adverse à terre en même temps.",
            "Tous contre tous : rapporte 3 fois le drapeau du centre à ton abri.",
            "Vole le drapeau adverse et rapporte-le 3 fois à ta base.",
            "Reste seul dans la zone pour marquer. 100 points gagnent.",
            "Choisissez vos armes au centre, puis tenez 10 vagues de bots.",
            "Deux équipes, une seule vie, et le cercle se referme.",
        };

        public static string Name(MatchMode m) => Names[(int)m];
        public static string LongName(MatchMode m) => LongNames[(int)m];
        public static string Goal(MatchMode m) => Goals[(int)m];

        /// <summary>Deux équipes, même sans bots en face.</summary>
        public static bool TwoTeams(MatchMode m) => m == MatchMode.Teams || m == MatchMode.FlagTeams || m == MatchMode.Hold || m == MatchMode.BattleRoyale;

        /// <summary>On choisit son arme avant le début, et on la retrouve à chaque retour.</summary>
        public static bool ChoosesWeapon(MatchMode m) => m != MatchMode.Free && m != MatchMode.Survival && m != MatchMode.BattleRoyale;
        /// <summary>Celui qui tombe laisse au sol ses armes et ses munitions. Libre et survie : il garde tout.</summary>
        public static bool DropsAll(MatchMode m) => m != MatchMode.Free && m != MatchMode.Survival;
        /// <summary>Le nombre de camps vient du mode, pas des adversaires choisis : seule la survie met les bots tous ensemble.</summary>
        public static Opposition Fit(MatchMode m, Opposition o) => m == MatchMode.Free ? o : m == MatchMode.Survival ? Opposition.PlayersVsBots
            : o == Opposition.PlayersOnly ? o : Opposition.PlayersAndBots;
        public static bool HasFlags(MatchMode m) => m == MatchMode.FlagSolo || m == MatchMode.FlagTeams;

        /// <summary>Points qui font gagner ; 0 : pas de points.</summary>
        public static int Target(MatchMode m) => HasFlags(m) ? 3 : m == MatchMode.Hold ? 100 : m == MatchMode.Survival ? 10 : 0;

        /// <summary>Durée d'une manche au plus (s) ; 0 : pas de limite.</summary>
        public static float TimeLimit(MatchMode m)
        {
            switch (m)
            {
                case MatchMode.Teams: return 720f;
                case MatchMode.LastStanding: case MatchMode.FlagSolo: case MatchMode.FlagTeams: case MatchMode.Hold: return 600f;
                default: return 0f;
            }
        }
    }

    /// <summary>Place dans une partie : un joueur, ou un bot.</summary>
    public sealed class Fighter
    {
        public ulong Id;
        public bool Bot;
        public byte Side;
        /// <summary>Numéro de place, stable toute la manche : abri de départ, camp en solo.</summary>
        public int Seat;
        public bool Up = true;
        /// <summary>Équipe choisie, gardée d'une manche à l'autre ; <see cref="MatchModes.Nobody"/> : pas de préférence.</summary>
        public byte Wanted = MatchModes.Nobody;
        /// <summary>Retours qui lui restent (mêlée).</summary>
        public int Lives;
        public int Deaths, Kills;
        /// <summary>Secondes avant son retour ; infini : pas avant la prochaine manche (ou la prochaine vague).</summary>
        public float Wait;
        public Vector3 At;
        /// <summary>Parti il y a tant de secondes : sa place attend un remplaçant ; négatif : présent.</summary>
        public float Gone = -1f;

        /// <summary>Où il est tombé ; secondes pendant lesquelles un allié peut encore le relever (0 : non), et temps déjà passé à le relever.</summary>
        public Vector3 Fell;
        public float Rescue, Help;
        /// <summary>Ses affaires sont encore sur lui.</summary>
        internal bool Kept;
        internal float HelpedAt = float.NegativeInfinity;

        public bool Here => Gone < 0f;
        public bool Returning => !Up && !float.IsPositiveInfinity(Wait);
        public bool InPlay => Up || Returning;
    }

    public sealed class Flag
    {
        /// <summary>Équipe à qui il est ; <see cref="MatchModes.Nobody"/> : le drapeau du centre.</summary>
        public byte Side;
        public Vector3 Home, At;
        public Fighter Carrier;
        public float Dropped;
        public bool AtHome => Carrier == null && (At - Home).sqrMagnitude < 0.01f;

        public void GoHome()
        {
            Carrier = null;
            At = Home;
            Dropped = 0f;
        }
    }

    /// <summary>
    /// Arbitre d'une partie, tenu par l'hôte : places et camps, manches à la chaîne, vies et retours, drapeaux, zone, vagues. Pur : on lui dit
    /// où sont les combattants et qui tombe ; il dit qui revient et qui gagne.
    /// </summary>
    public sealed class MatchGame
    {
        /// <summary>Préparation ; en survie, le temps de choisir ses armes au centre.</summary>
        public const float PrepareSeconds = 8f, ArmingSeconds = 30f, OverSeconds = 10f, SeatSeconds = 3f;
        public const float FlagReach = 1.8f, BaseReach = 3.5f, FlagSeconds = 25f;
        public const float ZoneRadius = 8f, ZoneSeconds = 90f;
        /// <summary>Entre deux vagues : les armes du centre reviennent, le temps d'en changer et de refaire le plein.</summary>
        public const float BreakSeconds = 30f;
        /// <summary>Survie : on prévient quand il reste ce temps avant que les armes du centre s'en aillent (s).</summary>
        public const float ArmsWarning = 10f;

        public MatchMode Mode { get; }
        public Opposition Opposition { get; }
        public int Returns { get; }

        /// <summary>Une seule manche, puis <see cref="Ended"/> : on repasse par la salle de préparation.</summary>
        public bool Once { get; set; }
        public bool Ended { get; private set; }

        /// <summary>Durée de la préparation de cette manche (s).</summary>
        public float Prepare { get; set; }
        public GamePhase Phase { get; private set; }
        public float PhaseSeconds { get; private set; }
        public int Round { get; private set; }
        public byte Winner { get; private set; } = MatchModes.Nobody;
        public IReadOnlyList<Fighter> Fighters => _fighters;
        public IReadOnlyList<Flag> Flags => _flags;
        public Vector3 Zone { get; private set; }
        /// <summary>Seul camp dans la zone, ou personne.</summary>
        public byte ZoneSide { get; private set; } = MatchModes.Nobody;
        public float ZoneMovesIn => ZoneSeconds - PhaseSeconds % ZoneSeconds;
        public int Wave { get; private set; }
        /// <summary>Bots à abattre pour finir la vague.</summary>
        public int WaveLeft { get; private set; }
        /// <summary>Pause avant la vague suivante (s) ; 0 : vague en cours.</summary>
        public float Break { get; private set; }
        /// <summary>Survie : les armes du centre sont sorties (avant la première vague, puis entre deux vagues).</summary>
        public bool ArmsOut => Mode == MatchMode.Survival && (Phase == GamePhase.Prepare || (Phase == GamePhase.Play && Break > 0f));

        /// <summary>Nouvelle manche : tout le monde est à remettre à sa place, en pleine santé.</summary>
        public event Action RoundStarted;
        public event Action PhaseChanged;
        /// <summary>Ce combattant a changé d'équipe pendant la préparation : à remettre à sa place.</summary>
        public event Action<Fighter> SideChanged;
        /// <summary>Ce combattant revient.</summary>
        public event Action<Fighter> Returned;
        /// <summary>Un allié l'a relevé, là où il est tombé.</summary>
        public event Action<Fighter> Raised;
        /// <summary>À terre pour de bon : ses affaires tombent où il est.</summary>
        public event Action<Fighter> Lost;
        /// <summary>À annoncer à tous.</summary>
        public event Action<string> Said;

        /// <summary>Base d'un combattant (abri, ou base de son équipe), en monde.</summary>
        public Func<Fighter, Vector3> Base = _ => Vector3.zero;
        /// <summary>Place du n-ième lieu disputé (zone), et du drapeau du centre (0).</summary>
        public Func<int, Vector3> Place = _ => Vector3.zero;

        readonly List<Fighter> _fighters = new List<Fighter>();
        readonly List<Flag> _flags = new List<Flag>();
        readonly float[] _points = new float[64];
        int _toCome, _zoneNumber;

        public MatchGame(MatchMode mode, Opposition opposition, int returns)
        {
            Mode = mode;
            Prepare = mode == MatchMode.Survival ? ArmingSeconds : PrepareSeconds;
            Opposition = MatchModes.Fit(mode, opposition);
            Returns = returns;
        }

        // ---------- Places et camps ----------

        public Fighter Find(ulong id)
        {
            foreach (var f in _fighters) if (f.Here && f.Id == id) return f;
            return null;
        }

        /// <summary>Un combattant arrive : il reprend la place laissée par le dernier parti, sinon une nouvelle.</summary>
        public Fighter Join(ulong id, bool bot)
        {
            foreach (var free in _fighters)
            {
                if (free.Here || (Opposition == Opposition.PlayersVsBots && free.Bot != bot)) continue;
                (free.Id, free.Bot, free.Gone) = (id, bot, -1f);
                return free;
            }
            int seat = 0;
            while (_fighters.Exists(f => f.Seat == seat)) seat++;
            var made = new Fighter { Id = id, Bot = bot, Seat = seat, Lives = Returns };
            made.Side = SideFor(made);
            if (Mode == MatchMode.Survival && bot) Bench(made);
            _fighters.Add(made);
            return made;
        }

        public void Leave(ulong id)
        {
            var f = Find(id);
            if (f == null) return;
            f.Gone = 0f;
            f.Rescue = f.Help = 0f;
            f.Kept = false;
            Drop(f);
        }

        byte SideFor(Fighter f)
        {
            if (Opposition == Opposition.PlayersVsBots) return (byte)(f.Bot ? 1 : 0);
            if (!MatchModes.TwoTeams(Mode)) return (byte)(MatchModes.FirstSolo + f.Seat);
            int blue = 0, red = 0;
            foreach (var o in _fighters)
                if (o != f && o.Here) { if (o.Side == 0) blue++; else red++; }
            return (byte)(blue <= red ? 0 : 1);
        }

        /// <summary>Équipes rééquilibrées, joueurs répartis d'abord.</summary>
        void ShareSides()
        {
            if (Opposition == Opposition.PlayersVsBots || !MatchModes.TwoTeams(Mode))
            {
                foreach (var f in _fighters) f.Side = SideFor(f);
                return;
            }
            // L'équipe demandée d'abord, puis les autres joueurs, puis les bots : chacun dans la moins nombreuse.
            int blue = 0, red = 0, n = Round; // à égalité, on change d'une manche à l'autre
            void Put(Fighter f, byte side)
            {
                f.Side = side;
                if (side == 0) blue++; else red++;
            }
            foreach (var f in _fighters) if (!f.Bot && f.Wanted < 2) Put(f, f.Wanted);
            foreach (bool bots in new[] { false, true })
                foreach (var f in _fighters)
                    if (f.Bot == bots && (bots || f.Wanted >= 2)) Put(f, blue == red ? (byte)(n++ % 2) : (byte)(blue < red ? 0 : 1));
        }

        /// <summary>Un joueur choisit son équipe : tout de suite pendant la préparation, sinon pour la manche suivante.</summary>
        public bool ChooseSide(ulong id, byte side)
        {
            var f = Find(id);
            if (f == null || f.Bot || side > 1 || !MatchModes.TwoTeams(Mode)) return false;
            f.Wanted = side;
            if (Phase != GamePhase.Prepare || f.Side == side) return true;
            f.Side = side;
            SideChanged?.Invoke(f);
            // Un bot de cette équipe prend sa place en face, si les équipes en deviennent plus égales.
            int here = 0, there = 0;
            Fighter bot = null;
            foreach (var o in _fighters)
            {
                if (!o.Here) continue;
                if (o.Side != side) { there++; continue; }
                here++;
                if (o.Bot) bot = o;
            }
            if (bot == null || here - there < 2) return true;
            bot.Side = (byte)(1 - side);
            SideChanged?.Invoke(bot);
            return true;
        }

        /// <summary>Tout le monde est prêt : plus que quelques secondes.</summary>
        public void Hurry(float left = 3f)
        {
            if (Phase == GamePhase.Prepare) PhaseSeconds = Mathf.Max(PhaseSeconds, Prepare - left);
        }

        public static bool Enemies(byte a, byte b) => a != b;

        public float Points(byte side) => side < _points.Length ? _points[side] : 0f;

        // ---------- Départs ----------

        /// <summary>Un départ est écarté tant que la zone, ou un adversaire debout, est plus près que cela (m).</summary>
        public const float ZoneClear = 55f, EnemyClear = 22f;

        /// <summary>
        /// Départ d'un combattant dans la zone à tenir, parmi ceux-ci (rangés du sien au plus loin de sa base) : jamais près de la zone ni nez à nez
        /// avec un adversaire ; deux alliés n'ont pas le même tant qu'il en reste. Tous écartés : le plus loin de la zone.
        /// </summary>
        public int StartAwayFromZone(Fighter f, IReadOnlyList<Vector3> spots)
        {
            int rank = 0, farthest = 0;
            foreach (var o in _fighters) if (o != f && o.Side == f.Side && o.Seat < f.Seat) rank++;
            var good = new List<int>();
            for (int i = 0; i < spots.Count; i++)
            {
                if (Flat(spots[i], Zone) > Flat(spots[farthest], Zone)) farthest = i;
                bool clear = Flat(spots[i], Zone) >= ZoneClear;
                foreach (var o in _fighters) clear &= !(o.Here && o.Up && o.Side != f.Side && Phase == GamePhase.Play && Flat(o.At, spots[i]) < EnemyClear);
                if (clear) good.Add(i);
            }
            return good.Count == 0 ? farthest : good[rank % good.Count];
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- Déroulé ----------

        public void Start()
        {
            _fighters.RemoveAll(f => !f.Here);
            Round++;
            ShareSides();
            Array.Clear(_points, 0, _points.Length);
            Winner = ZoneSide = MatchModes.Nobody;
            Wave = WaveLeft = _toCome = 0;
            Break = 0f;
            foreach (var f in _fighters)
            {
                f.Up = true;
                f.Wait = 0f;
                f.Lives = Returns;
                f.Deaths = f.Kills = 0;
                f.Rescue = f.Help = 0f;
                f.Kept = false;
                if (Mode == MatchMode.Survival && f.Bot) Bench(f);
            }
            _flags.Clear();
            if (Mode == MatchMode.FlagSolo) _flags.Add(NewFlag(MatchModes.Nobody, Place(Round)));
            if (Mode == MatchMode.FlagTeams)
                for (byte side = 0; side < 2; side++) _flags.Add(NewFlag(side, Base(new Fighter { Side = side })));
            _zoneNumber = Round * 100;
            Zone = Place(_zoneNumber);
            Enter(GamePhase.Prepare);
            RoundStarted?.Invoke();
        }

        static Flag NewFlag(byte side, Vector3 home) => new Flag { Side = side, Home = home, At = home };

        static void Bench(Fighter f)
        {
            f.Up = false;
            f.Wait = float.PositiveInfinity;
        }

        void Enter(GamePhase phase)
        {
            Phase = phase;
            PhaseSeconds = 0f;
            PhaseChanged?.Invoke();
        }

        void Finish(byte winner)
        {
            Winner = winner;
            foreach (var f in _flags) f.Carrier = null;
            Enter(GamePhase.Over);
        }

        /// <summary>Il manque des adversaires pour commencer.</summary>
        public bool Lonely => SidesHere() < 2;

        int SidesHere()
        {
            ulong seen = 0;
            foreach (var f in _fighters) if (f.Here) seen |= 1ul << f.Side;
            int n = 0;
            for (; seen != 0; seen &= seen - 1) n++;
            return n;
        }

        public void Tick(float dt)
        {
            if (Phase == GamePhase.Off) return;
            float before = PhaseSeconds;
            PhaseSeconds += dt;
            for (int i = _fighters.Count - 1; i >= 0; i--)
            {
                var f = _fighters[i];
                if (f.Here) continue;
                f.Gone += dt;
                if (f.Gone > SeatSeconds) _fighters.RemoveAt(i);
            }
            switch (Phase)
            {
                case GamePhase.Prepare:
                    if (Mode == MatchMode.Survival && !Lonely) WarnArms(Prepare - before, Prepare - PhaseSeconds);
                    if (PhaseSeconds < Prepare || Lonely) return;
                    Enter(GamePhase.Play);
                    if (Mode == MatchMode.Survival) NextWave();
                    return;
                case GamePhase.Over:
                    if (PhaseSeconds < OverSeconds) return;
                    if (Once) Ended = true; else Start();
                    return;
            }
            CountRescues(dt);
            CountReturns(dt);
            if (MatchModes.HasFlags(Mode)) TickFlags(dt);
            if (Mode == MatchMode.Hold) TickZone(dt);
            if (Mode == MatchMode.Survival) TickWave(dt);
            if (Phase == GamePhase.Play) CheckEnd();
        }

        // ---------- Chutes et retours ----------

        /// <summary>Ce combattant vient de tomber.</summary>
        public void Down(ulong id, ulong? killer)
        {
            var f = Find(id);
            if (f == null || !f.Up) return;
            f.Up = false;
            f.Fell = f.At;
            f.Rescue = f.Help = 0f;
            f.Kept = true;
            Drop(f);
            if (Phase != GamePhase.Play)
            {
                f.Wait = 0f;
                Lose(f);
                return;
            }
            f.Deaths++;
            if (killer.HasValue && Find(killer.Value) is Fighter k && Enemies(k.Side, f.Side)) k.Kills++;
            f.Wait = WaitAfterDeath(f);
            if (HasRescuer(f)) f.Rescue = Mathf.Min(RescueRules.Window, f.Wait);
            else Lose(f);
        }

        /// <summary>Quelqu'un de son camp est debout pour le relever. En survie, les vagues ne se relèvent pas.</summary>
        bool HasRescuer(Fighter f)
        {
            foreach (var o in _fighters) if (o != f && (!o.Bot || Mode != MatchMode.Survival) && o.Here && o.Up && o.Side == f.Side) return true;
            return false;
        }

        void Lose(Fighter f)
        {
            f.Rescue = f.Help = 0f;
            if (!f.Kept) return;
            f.Kept = false;
            Lost?.Invoke(f);
        }

        /// <summary>Ce joueur a la main sur cet allié à terre, pendant ce temps. Vrai s'il vient de le relever.</summary>
        public bool Help(ulong helper, ulong id, float dt)
        {
            Fighter by = Find(helper), f = Find(id);
            if (Phase != GamePhase.Play || by == null || f == null || !by.Up || f.Up || f.Rescue <= 0f || by.Side != f.Side) return false;
            if (Flat(by.At, f.Fell) > RescueRules.Reach || Mathf.Abs(by.At.y - f.Fell.y) > RescueRules.Height) return false;
            f.HelpedAt = PhaseSeconds;
            f.Help += dt;
            if (f.Help < RescueRules.Takes) return false;
            f.Rescue = f.Help = f.Wait = 0f;
            f.Kept = false;
            f.Up = true;
            f.Deaths--;
            Raised?.Invoke(f);
            return true;
        }

        void CountRescues(float dt)
        {
            foreach (var f in _fighters)
            {
                if (!f.Here || f.Up || f.Rescue <= 0f || Helped(f)) continue; // une main sur lui : le temps s'arrête
                f.Help = 0f;
                f.Rescue -= dt;
                if (f.Rescue <= 0f) Lose(f);
            }
        }

        bool Helped(Fighter f) => PhaseSeconds - f.HelpedAt < 0.3f;

        float WaitAfterDeath(Fighter f)
        {
            switch (Mode)
            {
                case MatchMode.LastStanding:
                    if (f.Lives <= 0) return float.PositiveInfinity;
                    f.Lives--;
                    return 5f;
                case MatchMode.Teams: return 5f + 5f * f.Deaths;
                case MatchMode.BattleRoyale: return float.PositiveInfinity;
                case MatchMode.Survival:
                    if (!f.Bot) return float.PositiveInfinity;
                    WaveLeft = Mathf.Max(0, WaveLeft - 1);
                    if (_toCome <= 0) return float.PositiveInfinity;
                    _toCome--;
                    return 3f;
                default: return 8f;
            }
        }

        /// <summary>Vitesse du compte à rebours : en équipes, il faut un allié debout, et chacun de plus l'accélère.</summary>
        public float ReturnRate(Fighter f)
        {
            if (Mode != MatchMode.Teams) return 1f;
            int up = 0;
            foreach (var o in _fighters) if (o.Side == f.Side && o.Up && o.Here) up++;
            return up == 0 ? 0f : 1f + 0.25f * (up - 1);
        }

        void CountReturns(float dt)
        {
            for (int i = 0; i < _fighters.Count; i++)
            {
                var f = _fighters[i];
                if (!f.Here || !f.Returning || (f.Rescue > 0f && Helped(f))) continue;
                f.Wait -= dt * ReturnRate(f);
                if (f.Wait <= 0f) Bring(f);
            }
        }

        void Bring(Fighter f)
        {
            Lose(f);
            f.Up = true;
            f.Wait = 0f;
            Returned?.Invoke(f);
        }

        // ---------- Objectifs ----------

        static bool Near(Vector3 a, Vector3 b, float reach) =>
            Mathf.Abs(a.y - b.y) < 2.5f && new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude <= reach * reach;

        void Drop(Fighter f)
        {
            foreach (var flag in _flags)
                if (flag.Carrier == f)
                {
                    flag.Carrier = null;
                    flag.Dropped = 0f;
                    Said?.Invoke("Drapeau à terre");
                }
        }

        bool Carries(Fighter f)
        {
            foreach (var flag in _flags) if (flag.Carrier == f) return true;
            return false;
        }

        void TickFlags(float dt)
        {
            foreach (var flag in _flags)
            {
                if (flag.Carrier != null)
                {
                    flag.At = flag.Carrier.At;
                    if (!Near(flag.At, Base(flag.Carrier), BaseReach)) continue;
                    byte side = flag.Carrier.Side;
                    flag.GoHome();
                    _points[side]++;
                    Said?.Invoke("Drapeau rapporté");
                    if (_points[side] < MatchModes.Target(Mode)) continue;
                    Finish(side);
                    return;
                }
                foreach (var f in _fighters)
                {
                    if (!f.Up || !f.Here || !Near(f.At, flag.At, FlagReach)) continue;
                    if (flag.Side == f.Side)
                    {
                        if (flag.AtHome) continue;
                        flag.GoHome();
                        Said?.Invoke("Drapeau repris");
                        break;
                    }
                    if (Carries(f)) continue;
                    flag.Carrier = f;
                    Said?.Invoke("Drapeau pris");
                    break;
                }
                if (flag.Carrier != null || flag.AtHome) continue;
                flag.Dropped += dt;
                if (flag.Dropped >= FlagSeconds) flag.GoHome();
            }
        }

        void TickZone(float dt)
        {
            int number = Round * 100 + (int)(PhaseSeconds / ZoneSeconds);
            if (number != _zoneNumber)
            {
                _zoneNumber = number;
                Zone = Place(number);
                Said?.Invoke("La zone a changé de place");
            }
            ZoneSide = MatchModes.Nobody;
            bool shared = false;
            foreach (var f in _fighters)
            {
                if (!f.Up || !f.Here || !Near(f.At, Zone, ZoneRadius)) continue;
                if (ZoneSide == MatchModes.Nobody) ZoneSide = f.Side;
                else if (ZoneSide != f.Side) shared = true;
            }
            if (shared) ZoneSide = MatchModes.Nobody;
            if (ZoneSide == MatchModes.Nobody) return;
            _points[ZoneSide] += dt;
            if (_points[ZoneSide] >= MatchModes.Target(Mode)) Finish(ZoneSide);
        }

        /// <summary>Bots à abattre dans cette vague.</summary>
        public static int WaveSize(int wave) => 2 + 2 * wave;

        void NextWave()
        {
            Wave++;
            Break = 0f;
            WaveLeft = _toCome = WaveSize(Wave);
            float after = 0.5f;
            foreach (var f in _fighters)
            {
                if (!f.Bot || !f.Here || _toCome <= 0) continue;
                _toCome--;
                f.Up = false;
                f.Wait = after;
                after += 0.7f;
            }
            Said?.Invoke($"Vague {Wave} : {WaveLeft} ennemis");
        }

        void WarnArms(float before, float now)
        {
            if (before > ArmsWarning && now <= ArmsWarning) Said?.Invoke("Les armes s'en vont dans 10 s");
        }

        void TickWave(float dt)
        {
            if (Break > 0f)
            {
                WarnArms(Break, Break - dt);
                Break -= dt;
                if (Break <= 0f) NextWave();
                return;
            }
            // Un bot arrivé en cours de vague (à la place d'un joueur parti) prend son tour.
            if (_toCome > 0)
                foreach (var f in _fighters)
                    if (f.Bot && f.Here && !f.InPlay && _toCome > 0) { _toCome--; f.Wait = 1f; }
            if (WaveLeft > 0) return;
            _points[0] = Wave;
            if (Wave >= MatchModes.Target(Mode)) { Finish(0); return; }
            Break = BreakSeconds;
            Said?.Invoke($"Vague {Wave} repoussée : armes au centre");
            foreach (var f in _fighters)
                if (f.Bot) Bench(f);
                else if (!f.Up && f.Here) Bring(f);
        }

        // ---------- Fin ----------

        bool Counts(Fighter f) => Mode == MatchMode.Teams || Mode == MatchMode.Survival ? f.Up : f.InPlay;

        void CheckEnd()
        {
            if (Mode == MatchMode.Survival)
            {
                foreach (var f in _fighters) if (!f.Bot && f.Up) return;
                Finish(1);
                return;
            }
            ulong standing = 0;
            byte last = MatchModes.Nobody;
            foreach (var f in _fighters)
                if (Counts(f)) { standing |= 1ul << f.Side; last = f.Side; }
            bool elimination = MatchModes.Target(Mode) == 0;
            if (elimination && (standing & (standing - 1)) == 0) { Finish(last); return; }
            if (!elimination && Lonely && _fighters.TrueForAll(f => f.Here)) { Finish(last); return; } // plus d'adversaire
            float limit = MatchModes.TimeLimit(Mode);
            if (limit > 0f && PhaseSeconds >= limit) Finish(Leader());
        }

        /// <summary>Camp en tête : points, puis vies restantes, puis adversaires abattus ; égalité : personne.</summary>
        public byte Leader()
        {
            byte best = MatchModes.Nobody;
            float most = -1f;
            bool tie = false;
            foreach (var f in _fighters)
            {
                if (f.Side == best) continue;
                float rank = Rank(f.Side);
                if (rank > most) { most = rank; best = f.Side; tie = false; }
                else if (rank == most) tie = true;
            }
            return tie ? MatchModes.Nobody : best;
        }

        float Rank(byte side)
        {
            int lives = 0, kills = 0;
            foreach (var f in _fighters)
                if (f.Side == side) { lives += Mode == MatchMode.LastStanding ? f.Lives + (f.InPlay ? 1 : 0) : 0; kills += f.Kills; }
            return Mathf.Floor(_points[side]) * 10000f + lives * 100f + kills;
        }

        public int Kills(byte side)
        {
            int n = 0;
            foreach (var f in _fighters) if (f.Side == side) n += f.Kills;
            return n;
        }
    }
}
