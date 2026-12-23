using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Tirages d'une ville : la même graine donne la même suite sur toutes les machines.</summary>
    public sealed class CityRandom
    {
        readonly System.Random _rng;
        public CityRandom(int seed) => _rng = new System.Random(seed);

        /// <summary>Arrondi au centimètre : rien ne dépend des dernières décimales du processeur.</summary>
        public float Range(float min, float max) => Mathf.Round((min + (max - min) * (float)_rng.NextDouble()) * 100f) / 100f;
        /// <summary>Bornes comprises.</summary>
        public int Int(int min, int max) => _rng.Next(min, max + 1);
        public bool Chance(float p) => _rng.NextDouble() < p;
        public T Pick<T>(params T[] of) => of[_rng.Next(of.Length)];

        public void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    /// <summary>Emprise au sol : rectangle tourné. x du monde → x, z du monde → y.</summary>
    public readonly struct Footprint
    {
        public readonly Vector2 Center, Half;
        public readonly float Yaw, Cos, Sin;

        public Footprint(Vector2 center, Vector2 half, float yaw)
        {
            Center = center;
            Half = half;
            Yaw = yaw;
            // Sinus et cosinus peuvent différer d'un processeur à l'autre à la dernière décimale : arrondis, ils ne le peuvent plus.
            Cos = (float)Math.Round(Math.Cos(yaw * Math.PI / 180.0), 5);
            Sin = (float)Math.Round(Math.Sin(yaw * Math.PI / 180.0), 5);
        }

        public Vector2 Right => new Vector2(Cos, -Sin);
        public Vector2 Forward => new Vector2(Sin, Cos);

        public Vector2 ToWorld(Vector2 local) => Center + Right * local.x + Forward * local.y;
        public Vector2 ToLocal(Vector2 world) => new Vector2(Vector2.Dot(world - Center, Right), Vector2.Dot(world - Center, Forward));

        /// <summary>Distance d'un point à l'emprise ; 0 dedans.</summary>
        public float Distance(Vector2 world)
        {
            var l = ToLocal(world);
            float x = Mathf.Max(0f, Mathf.Abs(l.x) - Half.x), y = Mathf.Max(0f, Mathf.Abs(l.y) - Half.y);
            return Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>Demi-largeur vue selon une direction.</summary>
        float Reach(Vector2 axis) => Half.x * Mathf.Abs(Vector2.Dot(axis, Right)) + Half.y * Mathf.Abs(Vector2.Dot(axis, Forward));

        /// <summary>Plus grand espace trouvé entre les deux emprises (négatif : elles se chevauchent).</summary>
        public float Gap(in Footprint o)
        {
            var d = o.Center - Center;
            float gap = float.NegativeInfinity;
            foreach (var axis in new[] { Right, Forward, o.Right, o.Forward })
                gap = Mathf.Max(gap, Mathf.Abs(Vector2.Dot(d, axis)) - Reach(axis) - o.Reach(axis));
            return gap;
        }

        /// <summary>Demi-taille de la boîte alignée sur les axes du monde.</summary>
        public Vector2 Extent => new Vector2(Reach(Vector2.right), Reach(Vector2.up));
    }
}
