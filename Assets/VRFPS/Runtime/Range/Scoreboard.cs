using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Range
{
    /// <summary>Compte d'une ligne de tir.</summary>
    public struct LaneScore : INetworkSerializeByMemcpy, IEquatable<LaneScore>
    {
        public int Points, Hits, Shots, Best;
        /// <summary>Dernier tireur de la ligne.</summary>
        public ulong Shooter;

        public int? Accuracy => RangeRules.Accuracy(Hits, Shots);
        public bool Used => Shots > 0 || Hits > 0;
        public bool Equals(LaneScore o) => Points == o.Points && Hits == o.Hits && Shots == o.Shots && Best == o.Best && Shooter == o.Shooter;
        public override bool Equals(object o) => o is LaneScore s && Equals(s);
        public override int GetHashCode() => HashCode.Combine(Points, Hits, Shots, Best, Shooter);
    }

    /// <summary>
    /// Points du stand, un compte par ligne de tir, tenus par l'hôte et lus par les tablettes des établis (UI/LaneTablet) et le grand écran
    /// (UI/RangeRanking). Les points vont à la ligne d'où l'on tire, quelle que soit la cible.
    /// </summary>
    public class Scoreboard : NetworkBehaviour
    {
        readonly NetworkList<LaneScore> _lanes = new NetworkList<LaneScore>();

        public static Scoreboard Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer) while (_lanes.Count < SpawnSpots.Lanes) _lanes.Add(default);
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        public LaneScore this[int lane] => lane >= 0 && lane < _lanes.Count ? _lanes[lane] : default;

        /// <summary>Ligne où se tient ce joueur, ou −1.</summary>
        int LaneOf(ulong client)
        {
            var body = NetworkManager.ConnectedClients.TryGetValue(client, out var c) ? c.PlayerObject : null;
            var avatar = body ? body.GetComponent<PlayerAvatar>() : null;
            if (!avatar) return -1;
            var at = avatar.Head ? avatar.Head.position : avatar.transform.position;
            return RangeRules.LaneAt(at.x); // le stand est à l'origine du monde
        }

        /// <summary>Hôte : un coup est parti.</summary>
        public void AddShot(ulong shooter) => Count(shooter, 0, 0, 1);

        /// <summary>Hôte : une cible est tombée.</summary>
        public void AddHit(ulong shooter, int points) => Count(shooter, points, 1, 0);

        void Count(ulong shooter, int points, int hits, int shots)
        {
            if (!IsServer) return;
            int lane = LaneOf(shooter);
            if (lane < 0) return;
            var s = this[lane];
            s.Points += points;
            s.Hits += hits;
            s.Shots += shots;
            s.Best = Math.Max(s.Best, s.Points);
            s.Shooter = shooter;
            _lanes[lane] = s;
        }

        /// <summary>Remet une ligne à zéro ; son meilleur score reste. N'importe quel joueur peut le demander.</summary>
        [Rpc(SendTo.Server)]
        public void ResetLaneRpc(int lane) => ResetLane(lane);

        public void ResetLane(int lane)
        {
            if (!IsServer || lane < 0 || lane >= _lanes.Count) return;
            var s = _lanes[lane];
            (s.Points, s.Hits, s.Shots) = (0, 0, 0);
            _lanes[lane] = s;
        }
    }
}
