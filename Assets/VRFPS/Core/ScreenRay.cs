using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Rayon du canon sur un écran plat : l'écran est le plan z = 0 de sa pose, vu de face côté −z (comme un texte
    /// TextMeshPro), centré, de taille donnée. Sert au bouton « Menu » de l'écran des scores, cliqué en tirant dessus.
    /// </summary>
    public static class ScreenRay
    {
        /// <summary>Portée du pointeur (m) : au-delà, l'écran n'est pas visé (pas de laser, tir normal).</summary>
        public const float MaxDistance = 8f;

        /// <summary>Vrai si le rayon (direction unitaire) touche la face avant de l'écran, dans son rectangle et à portée.</summary>
        public static bool Hit(Vector3 origin, Vector3 direction, Pose screen, Vector2 size, out Vector3 point, out Vector2 local,
            float maxDistance = MaxDistance)
        {
            point = default;
            local = default;
            var normal = screen.rotation * Vector3.forward; // la face avant regarde vers −normal
            float toward = Vector3.Dot(direction, normal);
            if (toward <= 1e-4f) return false;
            float t = Vector3.Dot(screen.position - origin, normal) / toward;
            if (t < 0f || t > maxDistance) return false;
            point = origin + direction * t;
            var l = Quaternion.Inverse(screen.rotation) * (point - screen.position);
            local = new Vector2(l.x, l.y);
            return InRect(local, Vector2.zero, size);
        }

        /// <summary>Point de l'écran dans un rectangle (centre, taille), coordonnées de l'écran.</summary>
        public static bool InRect(Vector2 local, Vector2 center, Vector2 size) =>
            Mathf.Abs(local.x - center.x) <= size.x * 0.5f && Mathf.Abs(local.y - center.y) <= size.y * 0.5f;
    }
}
