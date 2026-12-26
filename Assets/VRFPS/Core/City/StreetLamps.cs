using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>État d'un lampadaire au début de la partie : la ville est en guerre, tous ne marchent pas.</summary>
    public enum LampState : byte { Works, Flickers, Dead }

    /// <summary>Un lampadaire (repère de la ville).</summary>
    public readonly struct StreetLamp
    {
        /// <summary>Hauteur de l'ampoule, avance du bras au-dessus de la chaussée (m).</summary>
        const float High = 5.17f, Arm = 1.28f;

        public readonly Vector3 Foot;
        public readonly bool AlongX;
        /// <summary>De quel côté est la chaussée (+1 ou −1, en travers de la rue).</summary>
        public readonly float ToRoad;
        public readonly LampState State;

        public StreetLamp(Vector3 foot, bool alongX, float toRoad, LampState state) { Foot = foot; AlongX = alongX; ToRoad = toRoad; State = state; }

        public Vector3 Bulb => Foot + (AlongX ? new Vector3(0f, 0f, ToRoad) : new Vector3(ToRoad, 0f, 0f)) * Arm + Vector3.up * High;
    }

    /// <summary>Lampadaires d'une ville, les mêmes partout, et ce que leur lumière change au jeu.</summary>
    public static class StreetLamps
    {
        /// <summary>Rayon de la flaque de lumière au sol (m).</summary>
        public const float Pool = 5.5f;
        /// <summary>Une balle qui passe à cette distance de l'ampoule la casse (m) ; une explosion, à celle-là.</summary>
        public const float Bulb = 0.24f, Blast = 6f;
        /// <summary>De combien un bot voit de plus loin quelqu'un en pleine lumière, la nuit.</summary>
        public const float Seen = 1.35f;
        /// <summary>Obscurité où ils s'allument.</summary>
        public const float Dusk = 0.3f;

        public static List<StreetLamp> Of(CityPlan plan)
        {
            var all = new List<StreetLamp>();
            if (!plan.Paved) return all;
            const float reach = CityTerrain.HalfSize;
            foreach (var street in plan.Streets)
            {
                int post = 0;
                for (float s = -reach + 9f; s < reach - 6f; s += 24f, post++)
                {
                    if (CityDetail.Crossing(plan, street, s, 3f)) continue;
                    float aside = (post % 2 == 0 ? 1f : -1f) * (CityStreet.HalfRoad + 0.35f);
                    var at = street.Point(s, aside);
                    if (CityDetail.Near(plan, at)) continue;
                    float luck = new CityRandom(CityDetail.SeedOf(at) ^ 0x51a7).Range(0f, 1f);
                    all.Add(new StreetLamp(new Vector3(at.x, plan.Terrain.Height(at.x, at.y), at.y), street.AlongX, aside > 0f ? -1f : 1f,
                        luck < 0.66f ? LampState.Works : luck < 0.80f ? LampState.Flickers : LampState.Dead));
                }
            }
            return all;
        }

        /// <summary>Lumière d'une ampoule qui fait des siennes, à cet instant (s) : allumée le plus souvent, des coupures par paquets.</summary>
        public static float Flicker(int lamp, float time)
        {
            float t = time + lamp * 7.31f, slow = Mathf.PerlinNoise(t * 0.35f, lamp * 1.7f);
            if (slow < 0.42f) return 1f;
            if (slow > 0.72f) return 0f;
            return Mathf.PerlinNoise(t * 9f, lamp * 3.1f) > 0.45f ? 1f : 0.12f;
        }

        /// <summary>Part de lumière reçue au sol à cette distance du pied de l'ampoule.</summary>
        public static float Share(float away) { float k = Mathf.Clamp01(1f - away * away / (Pool * Pool)); return k * k; }

        /// <summary>Rayon qui passe assez près de l'ampoule pour la casser.</summary>
        public static bool Hit(Vector3 bulb, Vector3 from, Vector3 way, float reach)
        {
            float along = Mathf.Clamp(Vector3.Dot(bulb - from, way), 0f, reach);
            return (from + way * along - bulb).sqrMagnitude < Bulb * Bulb;
        }
    }
}
