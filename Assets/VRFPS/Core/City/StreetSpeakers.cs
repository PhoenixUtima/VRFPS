using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Un poteau à deux haut-parleurs dos à dos, dans l'axe de la rue (repère de la ville).</summary>
    public readonly struct StreetSpeaker
    {
        /// <summary>Hauteur du collier ; du fût au pivot d'un pavillon ; du fût au milieu de sa cloche (m).</summary>
        const float High = 4.45f;
        public const float Out = 0.29f, Bell = 0.45f;

        public readonly Vector3 Post;
        public readonly float Yaw;

        public StreetSpeaker(Vector3 foot, float yaw) { Post = foot + Vector3.up * High; Yaw = yaw; }

        /// <summary>Milieu de la cloche (0 : devant, 1 : derrière).</summary>
        public Vector3 Horn(int i) => Post + Quaternion.Euler(0f, Yaw + 180f * i, 0f) * Vector3.forward * Bell;
    }

    /// <summary>Ce qui se passe autour du haut-parleur : cela choisit ce qu'il dit.</summary>
    public enum SpeakerMood : byte { Day, Night, Dark, Fight }

    /// <summary>Haut-parleurs d'une ville : les mêmes partout, loin les uns des autres, et ce qu'ils passent.</summary>
    public static class StreetSpeakers
    {
        public const int Most = 9;
        const float Apart = 48f;
        /// <summary>Une balle qui passe à cette distance du milieu d'une cloche les fait taire (m).</summary>
        public const float Radius = 0.21f;
        /// <summary>Un tir si près coupe le message ; un tir jusque-là depuis peu en change le ton (m, s).</summary>
        public const float Hush = 14f, FightNear = 45f, FightLasts = 12f;
        /// <summary>Attente avant le premier message, puis entre deux (s).</summary>
        public const float FirstLeast = 35f, FirstMost = 70f, Least = 100f, Longest = 200f;
        /// <summary>Un message sur vingt vient d'une bande abîmée.</summary>
        public const float Damaged = 0.05f;

        static readonly int[] s_day = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 44, 45, 46 };
        static readonly int[] s_night = { 11, 12, 13, 14, 23, 24, 26, 35, 36, 37, 38 };
        static readonly int[] s_dark = { 15, 16, 39, 40 };
        static readonly int[] s_fight = { 17, 18, 19, 41, 42, 43 };
        static readonly int[] s_damaged = { 20, 21, 22 };
        public const int Lines = 46;

        public static IReadOnlyList<int> Of(SpeakerMood mood) => mood == SpeakerMood.Dark ? s_dark : mood == SpeakerMood.Fight ? s_fight : mood == SpeakerMood.Night ? s_night : s_day;
        public static IReadOnlyList<int> DamagedLines => s_damaged;

        /// <summary>Message suivant, jamais un des derniers passés tant qu'il en reste d'autres.</summary>
        /// <param name="roll">Tirage de 0 (compris) à 1.</param>
        public static int Next(SpeakerMood mood, List<int> said, Func<float> roll)
        {
            var from = roll() < Damaged ? s_damaged : Of(mood);
            var fresh = new List<int>();
            foreach (int l in from) if (!said.Contains(l)) fresh.Add(l);
            if (fresh.Count == 0)
            {
                foreach (int l in from) if (said[said.Count - 1] != l) fresh.Add(l); // tous dits : n'importe lequel, sauf le dernier
            }
            int line = fresh[Mathf.Min((int)(roll() * fresh.Count), fresh.Count - 1)];
            said.Remove(line);
            said.Add(line);
            return line;
        }

        public static List<StreetSpeaker> Of(CityPlan plan)
        {
            var all = new List<StreetSpeaker>();
            var watched = StreetCameras.Of(plan);
            var lamps = StreetLamps.Of(plan);
            lamps.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            var taken = new List<Vector3>();
            foreach (var l in lamps)
            {
                if (all.Count >= Most) break;
                bool Near(Vector3 at, float reach) { float x = at.x - l.Foot.x, z = at.z - l.Foot.z; return x * x + z * z < reach * reach; }
                if (taken.Exists(t => Near(t, Apart)) || watched.Exists(w => Near(w.Post, 1f))) continue;
                taken.Add(l.Foot);
                all.Add(new StreetSpeaker(l.Foot, l.AlongX ? 90f : 0f));
            }
            return all;
        }

        static int Rank(StreetLamp l) => new CityRandom(CityDetail.SeedOf(new Vector2(l.Foot.x, l.Foot.z)) ^ 0x6d17).Int(0, 1000000);

        public static bool Hit(Vector3 horn, Vector3 from, Vector3 way, float reach)
        {
            float along = Mathf.Clamp(Vector3.Dot(horn - from, way), 0f, reach);
            return (from + way * along - horn).sqrMagnitude < Radius * Radius;
        }
    }
}
