using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une rue qui arrive à un carrefour : tout ce qui s'y trouve (marquage, potelets, panneau, trottoir abaissé) lit sa place ici.</summary>
    public readonly struct StreetCrossing
    {
        public const float Half = 1.1f;
        public readonly CityStreet Street;
        /// <summary>De quel côté du carrefour, le long de la rue (−1 ou 1) ; milieu du passage piéton, le long de la rue.</summary>
        public readonly float Before, Mid;
        /// <summary>Passage piéton peint ; la rue laisse passer l'autre ; par un stop (sinon cédez-le-passage).</summary>
        public readonly bool Marked, Yields, Stop;
        public StreetCrossing(CityStreet street, float before, float mid, bool marked, bool yields, bool stop) { Street = street; Before = before; Mid = mid; Marked = marked; Yields = yields; Stop = stop; }
        /// <summary>Où l'on s'arrête, juste avant le passage.</summary>
        public float Line => Marked ? Mid + Before * (Half + 0.6f) : Mid - Before * 0.7f;
        /// <summary>Trottoir à droite de qui arrive.</summary>
        public float Right => StreetPlaces.Right(Street, Before);
    }

    /// <summary>Quelques places de stationnement le long d'un trottoir.</summary>
    public readonly struct CityParking
    {
        public const int Places = 3;
        public const float Long = 5.8f, Wide = 2.1f, Length = Places * Long;
        public readonly CityStreet Street;
        /// <summary>Début, le long de la rue ; côté de la rue (−1 ou 1).</summary>
        public readonly float From, Side;
        public CityParking(CityStreet street, float from, float side) { Street = street; From = from; Side = side; }
        public float Aside => Side * (CityStreet.HalfRoad - Wide * 0.5f);
        public Vector2 Place(int i) => Street.Point(From + (i + 0.5f) * Long, Aside);
        public Footprint Ground => new Footprint(Street.Point(From + Length * 0.5f, Aside), Street.AlongX ? new Vector2(Length, Wide) * 0.5f : new Vector2(Wide, Length) * 0.5f, 0f);
    }

    public static class StreetPlaces
    {
        /// <summary>Côté du trottoir de droite pour qui roule vers −before.</summary>
        public static float Right(CityStreet s, float before) => s.AlongX ? before : -before;
        /// <summary>Panneau tourné vers qui roule vers −before.</summary>
        public static float Facing(CityStreet s, float before) => s.AlongX ? (before > 0f ? 90f : 270f) : before > 0f ? 0f : 180f;

        public static List<StreetCrossing> Crossings(CityPlan plan)
        {
            var all = new List<StreetCrossing>();
            if (!plan.Paved) return all;
            var rng = new CityRandom(plan.Seed ^ 0x3d17);
            bool mainX = rng.Chance(0.5f); // les rues d'un même sens passent d'abord, dans toute la ville
            foreach (var s in plan.Streets)
                foreach (var o in plan.Streets)
                {
                    if (o.AlongX == s.AlongX) continue;
                    // Les deux branches d'une même rue ont le même panneau.
                    bool stop = new CityRandom(plan.Seed ^ (int)(s.At * 100f) * 31 ^ (int)(o.At * 100f)).Chance(0.5f);
                    foreach (float before in new[] { -1f, 1f })
                    {
                        float mid = o.At + before * (CityStreet.HalfRoad + CityStreet.Sidewalk + 0.3f + StreetCrossing.Half);
                        bool marked = rng.Chance(0.8f);
                        if (plan.StreetEnds(s.Point(mid, 0f)) || !plan.Edge.Contains(s.Point(mid, 0f))) continue;
                        all.Add(new StreetCrossing(s, before, mid, marked, s.AlongX != mainX, stop));
                    }
                }
            return all;
        }
    }
}
