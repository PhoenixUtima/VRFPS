using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une caméra de surveillance sur un lampadaire (repère de la ville).</summary>
    public readonly struct StreetCamera
    {
        /// <summary>Hauteur du collier, avance de la tête au bout du bras, de l'objectif devant et sous son pivot (m).</summary>
        const float High = 3.75f, Arm = 0.36f, Lens = 0.18f, Under = 0.17f;
        /// <summary>Penchée vers la rue ; balayage de chaque côté (degrés).</summary>
        public const float Pitch = 15f, Sweep = 20f;

        public readonly int Number;
        public readonly Vector3 Post;
        /// <summary>Cap du bras, puis milieu du balayage (degrés).</summary>
        public readonly float ArmYaw, Yaw;

        public StreetCamera(int number, Vector3 foot, float armYaw, float yaw) { Number = number; Post = foot + Vector3.up * High; ArmYaw = armYaw; Yaw = yaw; }

        /// <summary>Pivot de la tête.</summary>
        public Vector3 Pivot => Post + Quaternion.Euler(0f, ArmYaw, 0f) * Vector3.forward * Arm;
        public Quaternion Look(float time) => Quaternion.Euler(Pitch, Yaw + Sweep * Turn(time + Number * 5.3f), 0f);
        public Vector3 Eye(Quaternion look) => Pivot + look * new Vector3(0f, -Under, Lens);

        /// <summary>Va d'un bord à l'autre, s'y arrête, repart : −1 à 1.</summary>
        static float Turn(float t)
        {
            const float go = 7f, wait = 3f;
            t = Mathf.Repeat(t, 2f * (go + wait));
            float back = t >= go + wait ? 1f : 0f;
            float k = Mathf.SmoothStep(-1f, 1f, Mathf.Clamp01((t - back * (go + wait)) / go));
            return back > 0f ? -k : k;
        }
    }

    /// <summary>Caméras de surveillance d'une ville : les mêmes partout, espacées, tournées le long des rues vers le centre.</summary>
    public static class StreetCameras
    {
        public const int Most = 12;
        const float Apart = 26f;
        /// <summary>Une balle qui passe à cette distance de la tête la casse (m).</summary>
        public const float Radius = 0.17f;
        /// <summary>Champ de l'objectif, en hauteur (degrés) ; distance où un homme se voit encore (m).</summary>
        public const float Field = 48f, Sees = 45f;

        public static List<StreetCamera> Of(CityPlan plan)
        {
            var lamps = StreetLamps.Of(plan);
            lamps.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            var all = new List<StreetCamera>();
            var taken = new List<Vector3>();
            foreach (var l in lamps)
            {
                if (all.Count >= Most) break;
                if (taken.Exists(t => (t - l.Foot).sqrMagnitude < Apart * Apart)) continue;
                taken.Add(l.Foot);
                float arm = l.AlongX ? (l.Foot.x > 0f ? 270f : 90f) : l.Foot.z > 0f ? 180f : 0f;
                Vector3 along = Quaternion.Euler(0f, arm, 0f) * Vector3.forward, road = l.AlongX ? new Vector3(0f, 0f, l.ToRoad) : new Vector3(l.ToRoad, 0f, 0f);
                all.Add(new StreetCamera(all.Count + 1, l.Foot, arm, arm + 14f * Mathf.Sign(Vector3.Cross(along, road).y)));
            }
            return all;
        }

        static int Rank(StreetLamp l) => new CityRandom(CityDetail.SeedOf(new Vector2(l.Foot.x, l.Foot.z)) ^ 0x2c1b).Int(0, 1000000);

        public static bool Hit(Vector3 head, Vector3 from, Vector3 way, float reach)
        {
            float along = Mathf.Clamp(Vector3.Dot(head - from, way), 0f, reach);
            return (from + way * along - head).sqrMagnitude < Radius * Radius;
        }
    }
}
