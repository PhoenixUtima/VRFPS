using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Collisions de la ville qu'une balle peut traverser.</summary>
    public static class ThinWalls
    {
        static readonly Dictionary<Collider, (ThinStuff stuff, float thin)> s_all = new Dictionary<Collider, (ThinStuff, float)>();

        public static void Clear() => s_all.Clear();

        public static void Note(Collider c, CityPiece p)
        {
            var stuff = p.Shape == CityShape.Box || p.Shape == CityShape.Prism ? PierceRules.Of(p.Mat, p.Size) : ThinStuff.None;
            if (stuff != ThinStuff.None) s_all[c] = (stuff, Mathf.Min(p.Size.x, Mathf.Min(p.Size.y, p.Size.z)));
        }

        /// <summary>Traversable à cet endroit : par où elle ressort, et ce qui lui reste.</summary>
        public static bool Through(RaycastHit hit, Vector3 direction, AmmoType ammo, out RaycastHit exit, out float left, out ThinStuff stuff)
        {
            exit = default;
            left = 0f;
            stuff = ThinStuff.None;
            if (!hit.collider || !s_all.TryGetValue(hit.collider, out var of)) return false;
            stuff = of.stuff;
            float far = hit.collider.bounds.size.magnitude + 0.1f;
            if (!hit.collider.Raycast(new Ray(hit.point + direction * far, -direction), out exit, far)) return false;
            left = PierceRules.Left(of.stuff, of.thin, far - exit.distance, ammo);
            return true;
        }
    }
}
