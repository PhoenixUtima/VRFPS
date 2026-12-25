using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Planches clouées en travers d'une porte ou d'une fenêtre (calculs purs). Une planche posée tient à peine ; chaque coup de marteau la
    /// renforce, chaque coup de pied ou balle l'affaiblit. Repère : celui de l'ouverture (<see cref="CityPassage"/>).
    /// </summary>
    public static class BoardRules
    {
        public const int Slots = 3, Most = 6, Pile = 3;
        /// <summary>Tenue d'une planche : juste posée, ajoutée par coup de marteau, entière. 0 : pas de planche.</summary>
        public const byte Fresh = 12, PerBlow = 22, Whole = 100;
        /// <summary>Coup de pied d'un bot, et temps entre deux (s).</summary>
        public const float Kick = 34f, KickEvery = 0.9f;
        /// <summary>Ce que garde une balle qui traverse une planche, et la part de ses dégâts que prend la planche.</summary>
        public const float Through = 0.6f, BulletShare = 0.5f;
        /// <summary>Planche tenue assez près de sa place : elle s'y cale. Tête du marteau assez près : le coup porte (m).</summary>
        public const float SnapReach = 0.3f, StrikeReach = 0.07f;
        /// <summary>Vitesse d'un vrai coup (m/s), et temps le plus court entre deux (s).</summary>
        public const float StrikeSpeed = 1.1f, StrikeEvery = 0.3f;
        /// <summary>Distance au plus pour travailler à l'écran, puis pour l'hôte (m).</summary>
        public const float Near = 1.5f, ServerReach = 3.5f;
        /// <summary>Main à la ceinture : marteau devant, planches derrière (m).</summary>
        public const float HammerReach = 0.09f, PlankReach = 0.12f;
        const float Tall = 0.17f, Thick = 0.028f, Depth = -0.05f;

        /// <summary>Repère du buste, origine aux yeux.</summary>
        public static readonly Vector3 HammerAt = new Vector3(0.05f, -0.84f, 0.12f), PlanksAt = new Vector3(0f, -0.80f, -0.2f);

        static readonly float[] Heights = { 0.22f, 0.5f, 0.78f }, Tilts = { -2.5f, 3f, -1.5f };
        /// <summary>Le milieu d'abord : c'est là qu'elle sert le plus.</summary>
        static readonly int[] Order = { 1, 0, 2 };

        public static bool Takes(in CityPassage p) => p.Kind != OpeningKind.Gate && p.Width <= 2.4f;

        /// <summary>Milieu, orientation et taille de cette planche (repère de la ville).</summary>
        public static Pose Slot(in CityPassage p, int slot, out Vector3 size)
        {
            size = new Vector3(p.Width - 0.02f, Tall, Thick);
            return new Pose(p.At(0f, p.Height * Heights[slot], Depth), p.Turn * Quaternion.Euler(0f, 0f, Tilts[slot]));
        }

        public static byte Struck(byte health) => health == 0 ? (byte)0 : (byte)Mathf.Min(Whole, health + PerBlow);
        public static byte Hurt(byte health, float damage) => (byte)Mathf.Clamp(Mathf.CeilToInt(health - damage), 0, Whole);
        /// <summary>Coups de marteau qu'il faut encore.</summary>
        public static int BlowsLeft(byte health) => health == 0 ? 0 : Mathf.CeilToInt((Whole - health) / (float)PerBlow);

        /// <summary>Ce qu'il y a à faire : reclouer d'abord, sinon poser une planche s'il en reste ; −1 : rien.</summary>
        public static int Next(BoardSet set, int stock, out bool place)
        {
            place = false;
            foreach (int s in Order) if (set[s] > 0 && set[s] < Whole) return s;
            if (stock <= 0) return -1;
            foreach (int s in Order) if (set[s] == 0) { place = true; return s; }
            return -1;
        }

        /// <summary>Ce corps, à cet endroit (repère de la ville, pieds), bute-t-il sur ces planches en allant par là ?</summary>
        public static bool Stops(in CityPassage p, BoardSet set, Vector3 feet, Vector3 way)
        {
            if (set.Empty) return false;
            var at = p.Local(feet);
            float off = at.z - Depth;
            if (Mathf.Abs(at.x) > p.Width * 0.5f + 0.3f || Mathf.Abs(off) > 0.75f || at.y < -1f || at.y > 1f) return false;
            return Vector3.Dot(way, p.Out) * Mathf.Sign(off) < 0f;
        }

        /// <summary>
        /// Ce pas est-il passé au travers de ces planches ? Sur une image très longue, on les a sautées sans les voir.
        /// <paramref name="stop"/> : part du pas où l'on bute, juste devant elles.
        /// </summary>
        public static bool Crossed(in CityPassage p, BoardSet set, Vector3 was, Vector3 now, out float stop)
        {
            stop = 0f;
            if (set.Empty) return false;
            var a = p.Local(was);
            var b = p.Local(now);
            float from = a.z - Depth, to = b.z - Depth;
            if (from * to >= 0f) return false;
            var at = Vector3.Lerp(a, b, from / (from - to));
            stop = Mathf.Max(0f, (Mathf.Abs(from) - 0.5f) / Mathf.Abs(from - to));
            return Mathf.Abs(at.x) <= p.Width * 0.5f + 0.3f && at.y >= -1f && at.y <= 1f;
        }
    }

    /// <summary>Tenue des trois planches d'une ouverture, de bas en haut.</summary>
    public struct BoardSet : System.IEquatable<BoardSet>
    {
        public byte Low, Middle, High;

        public byte this[int slot]
        {
            get => slot == 0 ? Low : slot == 1 ? Middle : High;
            set { if (slot == 0) Low = value; else if (slot == 1) Middle = value; else High = value; }
        }

        public bool Empty => Low == 0 && Middle == 0 && High == 0;
        public bool Equals(BoardSet o) => Low == o.Low && Middle == o.Middle && High == o.High;
    }
}
