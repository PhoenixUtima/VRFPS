using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Combat
{
    /// <summary>Manche en cours, vue par tous.</summary>
    public struct MatchStateNet : INetworkSerializeByMemcpy, IEquatable<MatchStateNet>
    {
        public MatchMode Mode;
        public Opposition Opposition;
        public GamePhase Phase;
        public byte Winner, Wave, ZoneSide;
        public ushort Round, WaveLeft;
        /// <summary>Il manque un adversaire pour commencer.</summary>
        public bool Lonely;
        /// <summary>Durée de la préparation (s).</summary>
        public float Prepare;
        /// <summary>Début de la phase, et de la prochaine vague (0 : vague en cours), à l'heure de l'hôte (s).</summary>
        public double Since, NextWaveAt;
        public Vector3 Zone;
        public int CircleSeed;

        public bool Equals(MatchStateNet o) =>
            Mode == o.Mode && Opposition == o.Opposition && Phase == o.Phase && Winner == o.Winner && Wave == o.Wave && ZoneSide == o.ZoneSide
            && Round == o.Round && WaveLeft == o.WaveLeft && Lonely == o.Lonely && Prepare == o.Prepare && Since == o.Since && NextWaveAt == o.NextWaveAt
            && Zone == o.Zone && CircleSeed == o.CircleSeed;
    }

    /// <summary>Un combattant de la manche, vu par tous.</summary>
    public struct FighterNet : INetworkSerializeByMemcpy, IEquatable<FighterNet>
    {
        public const byte Never = 255;
        public ulong Id;
        public byte Side, Seat, Lives, Kills;
        /// <summary>Secondes avant son retour ; <see cref="Never"/> : plus de retour.</summary>
        public byte Wait;
        public bool Bot, Up;
        /// <summary>Points de son camp.</summary>
        public ushort Points;
        /// <summary>Secondes pendant lesquelles un allié peut le relever ; avancée du geste, sur <see cref="RescueRules.Steps"/> ; où il est tombé.</summary>
        public byte Rescue, Help;
        public Vector3 Fell;

        public static FighterNet Of(Fighter f, float points) => new FighterNet
        {
            Id = f.Id, Side = f.Side, Seat = (byte)f.Seat, Lives = (byte)f.Lives, Kills = (byte)Mathf.Min(255, f.Kills), Bot = f.Bot, Up = f.Up,
            Wait = f.Up ? (byte)0 : float.IsPositiveInfinity(f.Wait) ? Never : (byte)Mathf.Clamp(Mathf.CeilToInt(f.Wait), 0, 254),
            Points = (ushort)points,
            Rescue = (byte)Mathf.CeilToInt(f.Rescue), Help = (byte)(f.Help / RescueRules.Takes * RescueRules.Steps), Fell = f.Rescue > 0f ? f.Fell : default,
        };

        public bool InPlay => Up || Wait != Never;
        public bool Equals(FighterNet o) =>
            Id == o.Id && Side == o.Side && Seat == o.Seat && Lives == o.Lives && Kills == o.Kills && Wait == o.Wait && Bot == o.Bot && Up == o.Up && Points == o.Points
            && Rescue == o.Rescue && Help == o.Help && Fell == o.Fell;
    }

    /// <summary>Bilan d'un combattant, envoyé une fois la manche finie.</summary>
    public struct TallyNet : INetworkSerializeByMemcpy, IEquatable<TallyNet>
    {
        public ulong Id;
        public byte Seat, Kills, Deaths, Chain, ChainSeconds;
        public bool Bot;
        public ushort Shots, Hits, Longest;
        public bool Equals(TallyNet o) => Id == o.Id && Seat == o.Seat && Kills == o.Kills && Deaths == o.Deaths && Chain == o.Chain && ChainSeconds == o.ChainSeconds
            && Bot == o.Bot && Shots == o.Shots && Hits == o.Hits && Longest == o.Longest;
    }

    public struct LobbyNet : INetworkSerializeByMemcpy, IEquatable<LobbyNet>
    {
        public ulong Id;
        public byte Spot, Side;
        public bool Host, Ready;
        public bool Equals(LobbyNet o) => Id == o.Id && Spot == o.Spot && Side == o.Side && Host == o.Host && Ready == o.Ready;
    }

    public struct FlagNet : INetworkSerializeByMemcpy, IEquatable<FlagNet>
    {
        public byte Side;
        /// <summary>Objet réseau du porteur ; 0 : posé à <see cref="At"/>.</summary>
        public ulong Carrier;
        public Vector3 Home, At;
        public bool Equals(FlagNet o) => Side == o.Side && Carrier == o.Carrier && Home == o.Home && At == o.At;
    }
}
