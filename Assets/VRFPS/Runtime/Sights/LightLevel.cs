using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Sights
{
    /// <summary>Lumière d'un endroit : l'heure, le ciel qu'on voit de là, et le soleil s'il y tombe.</summary>
    public static class LightLevel
    {
        static readonly Vector3[] s_sky = { Vector3.up, new Vector3(1f, 0.9f, 0f), new Vector3(-1f, 0.9f, 0f), new Vector3(0f, 0.9f, 1f), new Vector3(0f, 0.9f, -1f) };

        /// <param name="normal">Du côté libre ; nul : en l'air.</param>
        public static float At(Vector3 p, Vector3 normal)
        {
            var time = TimeOfDay.Current;
            float day = time ? LampRules.Day(time.Darkness) : 0f;
            if (day <= 0f) return 0f;
            var from = p + normal * 0.08f;
            float open = 0f;
            foreach (var way in s_sky) if (!Ballistics.Scenery(from, way.normalized, 45f, out _)) open += 1f / s_sky.Length;
            bool sun = false;
            if (time.Sun)
            {
                var to = -time.Sun.transform.forward;
                sun = (normal == Vector3.zero || Vector3.Dot(normal, to) > 0.05f) && !Ballistics.Scenery(from, to, 90f, out _);
            }
            return LampRules.Level(day, open, sun ? 1f : 0f);
        }
    }
}
