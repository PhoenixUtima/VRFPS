using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Coup de crosse (calculs purs) : à portée de bras, devant soi. Il blesse fort, sans abattre d'un seul coup quelqu'un en pleine santé.</summary>
    public static class MeleeRules
    {
        /// <summary>De l'œil au corps touché, vu de dessus (m) ; demi-angle devant soi (degrés).</summary>
        public const float Reach = 1.7f, HalfAngle = 38f;
        /// <summary>Points de santé ; part prise à une planche ou à une porte.</summary>
        public const float Damage = 65f, WoodDamage = 60f;
        /// <summary>Temps entre deux coups, durée du geste, et moment où il porte (s).</summary>
        public const float Every = 0.9f, Seconds = 0.5f, Lands = 0.16f;
        /// <summary>Un coup s'entend jusque-là (m).</summary>
        public const float Heard = 12f;

        /// <summary>Distance de ce corps s'il est à portée ; null : le coup passe à côté.</summary>
        /// <param name="eyes">Yeux de celui qui est visé ; <paramref name="feetY"/> : son sol.</param>
        public static float? Distance(Vector3 from, Vector3 way, Vector3 eyes, float feetY)
        {
            var flat = new Vector2(eyes.x - from.x, eyes.z - from.z);
            float far = flat.magnitude;
            if (far > Reach) return null;
            // Le point du corps le plus proche de là où l'on frappe.
            float y = Mathf.Clamp(from.y + way.normalized.y * Mathf.Max(far, 0.4f), Mathf.Min(feetY + 0.2f, eyes.y), eyes.y);
            if (Mathf.Abs(y - from.y) > Reach) return null;
            var to = new Vector3(eyes.x, y, eyes.z) - from;
            return far < 0.35f || Vector3.Angle(way, to) <= HalfAngle ? far : (float?)null;
        }

        /// <summary>Avancée du coup, 0 au repos, 1 quand il porte.</summary>
        public static float Swing(float since) => since <= 0f || since >= Seconds ? 0f
            : since < Lands ? Mathf.SmoothStep(0f, 1f, since / Lands) : Mathf.SmoothStep(1f, 0f, (since - Lands) / (Seconds - Lands));
    }
}
