using UnityEngine;

namespace VRFPS.Core
{
    public enum CareKind : byte { Bandage, Plate }

    /// <summary>Bandages et plaques de protection : où ils se portent, combien de temps ils prennent (calculs purs).</summary>
    public static class CareRules
    {
        public const int Kinds = 2;
        /// <summary>Portés au plus, et au début d'une manche.</summary>
        public static int Most(CareKind kind) => kind == CareKind.Bandage ? 4 : 2;
        public static int AtStart(CareKind kind) => kind == CareKind.Bandage ? 2 : 0;
        /// <summary>Temps de pose, main en place (s).</summary>
        public static float Seconds(CareKind kind) => kind == CareKind.Bandage ? 3f : 2f;
        public static string Name(CareKind kind) => kind == CareKind.Bandage ? "Bandage" : "Plaque";

        /// <summary>Distance de la main à ce qu'elle prend, puis à l'endroit où elle le pose (m).</summary>
        public const float Reach = 0.09f, PoseReach = 0.15f;

        /// <summary>Place à la hanche, du côté de la main faible, à l'écart de la cartouchière (repère du buste, origine aux yeux).</summary>
        public static Vector3 Carried(CareKind kind, bool leftHanded)
        {
            var at = kind == CareKind.Bandage ? new Vector3(-0.20f, -0.86f, 0.03f) : new Vector3(-0.17f, -0.87f, -0.17f);
            return leftHanded ? new Vector3(-at.x, at.y, at.z) : at;
        }

        /// <summary>Écart du énième porté avec le premier : bandages deux par deux, plaques l'une contre l'autre vers le dehors.</summary>
        public static Vector3 Beside(CareKind kind, int i, float side) =>
            kind == CareKind.Bandage ? new Vector3(0f, -0.078f * (i / 2), 0.061f * (i % 2)) : new Vector3(side * 0.014f * i, 0f, 0f);

        /// <summary>Où se pose une plaque (même repère) ; un bandage va à l'autre avant-bras, si loin du poignet (m).</summary>
        public static readonly Vector3 Chest = new Vector3(0f, -0.50f, 0.10f);
        public const float ForearmBack = 0.12f;

        /// <summary>Ce soin sert-il à quelque chose ?</summary>
        public static bool Useful(CareKind kind, float health, float armor) =>
            health > 0f && (kind == CareKind.Bandage ? health < Vitality.Max - 0.5f : armor < Vitality.MaxArmor - 0.5f);
    }

    /// <summary>Relever un allié à terre (calculs purs).</summary>
    public static class RescueRules
    {
        /// <summary>Temps pour être relevé, temps que cela prend (s), et santé rendue.</summary>
        public const float Window = 30f, Takes = 4f, Health = 40f;
        /// <summary>Distance au plus pour l'hôte, à l'écran, puis au casque de la paume à la poitrine (m).</summary>
        public const float Reach = 3f, Near = 1.9f, Palm = 0.3f, Height = 1.6f;
        /// <summary>Pas envoyés à tous pendant le geste.</summary>
        public const int Steps = 20;

        /// <summary>Traîné à deux mains : il suit à cette distance (m), à cette allure (m/s) ; plus loin que <see cref="Lost"/>, il a échappé.</summary>
        public const float Rope = 0.95f, Pace = 1.2f, Lost = 2.6f;

        /// <summary>Où il arrive quand celui qui le tire est là.</summary>
        public static Vector3 Hauled(Vector3 lies, Vector3 puller, float dt)
        {
            var to = Vector3.ProjectOnPlane(puller - lies, Vector3.up);
            float far = to.magnitude;
            if (far <= Rope) return lies;
            var next = lies + to / far * Mathf.Min(far - Rope, Pace * 1.6f * dt);
            next.y = Mathf.MoveTowards(lies.y, puller.y, 1.5f * dt);
            return next;
        }
    }
}
