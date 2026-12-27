using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Balle qui passe tout près de la tête sans la toucher.</summary>
    public static class NearMissRules
    {
        /// <summary>Plus loin, on n'entend que le coup ; tirée de plus près que <see cref="Least"/>, le coup couvre tout (m).</summary>
        public const float Reach = 2.2f, Least = 4f;
        /// <summary>Le claquement ne vient jamais de l'intérieur de la tête : on doit sentir le côté.</summary>
        public const float Aside = 0.7f;
        public const float ShakeMost = 0.13f, ShakeSeconds = 0.22f;

        /// <summary>De 0 (rien) à 1 (à ras) ; <paramref name="from"/> : d'où vient le claquement.</summary>
        public static float Pass(Vector3 origin, Vector3 end, Vector3 eye, out Vector3 from)
        {
            from = eye;
            var way = end - origin;
            float length = way.magnitude;
            if (length < Least) return 0f;
            way /= length;
            float along = Vector3.Dot(eye - origin, way);
            if (along < Least || along > length - 0.3f) return 0f; // arrêtée avant, ou reçue
            var side = origin + way * along - eye;
            float d = side.magnitude;
            if (d >= Reach) return 0f;
            from = eye + (d > 0.01f ? side / d : Vector3.up) * Mathf.Max(d, Aside);
            return 1f - 0.75f * d / Reach;
        }

        /// <summary>Une balle de fusil dépasse le son et claque ; celle d'un pistolet ou un plomb siffle à peine.</summary>
        public static float Loud(AmmoType ammo) => ammo == AmmoType.Pistol9 || ammo == AmmoType.Smg9 ? 0.55f : ammo == AmmoType.Shell12 ? 0.4f : 1f;
    }
}
