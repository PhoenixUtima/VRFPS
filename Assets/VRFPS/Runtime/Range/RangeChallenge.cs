using System;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Shop;
using VRFPS.Urban;

namespace VRFPS.Range
{
    /// <summary>Défi d'une ligne, tel que tous le voient.</summary>
    public struct ChallengeView : INetworkSerializeByMemcpy, IEquatable<ChallengeView>
    {
        /// <summary>Heure du serveur au bip de départ ; 0 : pas de défi.</summary>
        public double Start;
        public ulong Owner;
        public ChallengeLevel Level;
        public int Points, Hits, Shots, Best;

        public bool Equals(ChallengeView o) =>
            Start == o.Start && Owner == o.Owner && Level == o.Level && Points == o.Points && Hits == o.Hits && Shots == o.Shots && Best == o.Best;
        public override bool Equals(object o) => o is ChallengeView v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(Start, Owner, Level, Points, Hits, Shots, Best);
    }

    /// <summary>Défi de 60 secondes, un par ligne de tir, à côté du Scoreboard. L'hôte compte ; les tablettes (UI/LaneTablet) lancent, affichent et sonnent.</summary>
    public sealed class RangeChallenge : NetworkBehaviour
    {
        readonly NetworkList<ChallengeView> _views = new NetworkList<ChallengeView>();
        readonly ChallengeLane[] _lanes = new ChallengeLane[SpawnSpots.Lanes];
        double _before, _kept;

        public static RangeChallenge Instance { get; private set; }

        /// <summary>Sur chaque machine : bip d'une ligne.</summary>
        public static event Action<int, ChallengeCue> AnyCue;

        /// <summary>Le stand ne sert pas : partie en ville, ou salle de préparation.</summary>
        static bool Away => City.Playing || City.InLobby;
        /// <summary>Son record en difficile, gardé avec sa progression sur cet appareil.</summary>
        public static int Record => ProgressFile.Now.Challenge;
        /// <summary>Ligne où il vient de battre son record ; −1 : aucune.</summary>
        public int Beaten { get; private set; } = -1;

        public double Now => NetworkManager.ServerTime.Time;
        public ChallengeView this[int lane] => lane >= 0 && lane < _views.Count ? _views[lane] : default;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _before = Now;
            if (!IsServer) return;
            for (int i = 0; i < _lanes.Length; i++)
            {
                _lanes[i] = new ChallengeLane();
                if (_views.Count <= i) _views.Add(default);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Lance le défi d'une ligne à ce niveau, ou arrête le sien.</summary>
        [Rpc(SendTo.Server)]
        public void PressRpc(int lane, ChallengeLevel level, RpcParams rpc = default)
        {
            if (lane >= 0 && lane < _lanes.Length && (int)level < ChallengeRules.Levels && !Away) _lanes[lane].Press(rpc.Receive.SenderClientId, level, Now);
        }

        void LateUpdate() // après les tirs de l'image
        {
            if (!IsSpawned) return;
            double now = Now;
            if (IsServer) Count(now);
            for (int i = 0; i < _views.Count; i++)
            {
                var cue = ChallengeRules.Cue(_views[i].Start, _before, now);
                if (cue != ChallengeCue.None) AnyCue?.Invoke(i, cue);
                Keep(i, now);
            }
            _before = now;
        }

        /// <summary>Mon défi difficile est fini : son résultat est écrit s'il est meilleur. Chaque machine n'écrit que celui de son joueur.</summary>
        void Keep(int lane, double now)
        {
            var v = _views[lane];
            if (v.Owner != NetworkManager.LocalClientId || v.Start <= 0) return;
            if (Beaten == lane && now < v.Start) Beaten = -1; // il recommence
            if (v.Start == _kept || !ChallengeRules.Counts(v.Start, v.Owner, NetworkManager.LocalClientId, v.Level, now)) return;
            _kept = v.Start;
            if (Write(v.Points)) Beaten = lane;
        }

        /// <summary>À part : ce que la fonction capture coûterait sinon de la mémoire à chaque image.</summary>
        static bool Write(int points) => ProgressFile.Do(p => p.Beat(points));

        void Count(double now)
        {
            var board = Scoreboard.Instance;
            for (int i = 0; i < _lanes.Length; i++)
            {
                var lane = _lanes[i];
                if (Away || !NetworkManager.ConnectedClients.ContainsKey(lane.Owner)) lane.Cancel(); // parti en ville, ou déconnecté
                if (board)
                {
                    var s = board[i];
                    lane.Step(s.Points, s.Hits, s.Shots, s.Shooter, now);
                }
                var view = new ChallengeView { Start = lane.Start, Owner = lane.Owner, Level = lane.Level, Points = lane.Points, Hits = lane.Hits, Shots = lane.Shots, Best = lane.Best };
                if (!view.Equals(_views[i])) _views[i] = view;
            }
        }
    }
}
