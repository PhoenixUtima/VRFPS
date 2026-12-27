using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Ce qu'un combattant a fait dans la manche, compté par l'hôte.</summary>
    public sealed class RoundTally
    {
        /// <summary>Deux abattus à moins de tant de secondes d'écart font une même série.</summary>
        public const float Gap = 6f;

        public int Shots, Hits, Chain;
        /// <summary>Abattu le plus loin (m) ; durée de la meilleure série (s).</summary>
        public float Longest, ChainSeconds;
        int _run;
        float _from, _last = float.NegativeInfinity;

        public void Shot(bool hit) { Shots++; if (hit) Hits++; }

        public void Kill(float now, float meters)
        {
            Longest = Mathf.Max(Longest, meters);
            if (now - _last > Gap) { _run = 0; _from = now; }
            _last = now;
            _run++;
            if (_run > Chain || (_run == Chain && now - _from < ChainSeconds)) (Chain, ChainSeconds) = (_run, now - _from);
        }
    }

    /// <summary>Une ligne du tableau de fin de manche.</summary>
    public struct TallyRow
    {
        public ulong Id;
        public string Name;
        public bool Mine;
        public int Kills, Deaths, Shots, Hits, Chain, ChainSeconds;
        public float Longest;

        public string Accuracy => Shots == 0 ? "-" : Mathf.RoundToInt(100f * Hits / Shots) + " %";
        public string Far => Longest < 1f ? "-" : Mathf.RoundToInt(Longest) + " m";
    }

    public static class RoundBoard
    {
        /// <summary>Plus court, un abattu de loin n'a rien d'un exploit (m).</summary>
        public const float FarShot = 25f;

        public static void Sort(List<TallyRow> rows) => rows.Sort((a, b) =>
        {
            if (a.Kills != b.Kills) return b.Kills.CompareTo(a.Kills);
            if (a.Deaths != b.Deaths) return a.Deaths.CompareTo(b.Deaths);
            float x = a.Shots == 0 ? 0f : (float)a.Hits / a.Shots, y = b.Shots == 0 ? 0f : (float)b.Hits / b.Shots;
            return x != y ? y.CompareTo(x) : a.Id.CompareTo(b.Id);
        });

        /// <summary>Le meilleur moment de la manche : la plus grande série, sinon l'abattu le plus lointain ; vide : rien de marquant.</summary>
        public static string Best(IReadOnlyList<TallyRow> rows)
        {
            int chain = -1, far = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Chain >= 2 && (chain < 0 || r.Chain > rows[chain].Chain || (r.Chain == rows[chain].Chain && r.ChainSeconds < rows[chain].ChainSeconds))) chain = i;
                if (r.Longest >= FarShot && (far < 0 || r.Longest > rows[far].Longest)) far = i;
            }
            // Deux d'affilée, c'est courant : un très beau tir passe devant.
            if (far >= 0 && (chain < 0 || (rows[chain].Chain == 2 && rows[far].Longest >= FarShot * 2f))) return $"{rows[far].Name} : un abattu à {rows[far].Far}";
            if (chain < 0) return "";
            int s = Mathf.Max(1, rows[chain].ChainSeconds);
            return $"{rows[chain].Name} : {rows[chain].Chain} abattus en {s} s";
        }
    }
}
