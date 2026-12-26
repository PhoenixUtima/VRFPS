using UnityEngine;

namespace VRFPS.Core
{
    public enum HitZone : byte { Head, Torso, Legs }

    /// <summary>Rayon contre un corps debout ou accroupi : tête (boule), buste et jambes (capsules verticales).</summary>
    public static class BodyHit
    {
        public const float HeadRadius = 0.13f, TorsoRadius = 0.20f, LegsRadius = 0.16f;
        /// <summary>Couché : demi-épaisseur du buste et des jambes (m).</summary>
        public const float LyingTorso = 0.17f, LyingLegs = 0.13f;
        /// <summary>Le centre de la tête est derrière les yeux (m).</summary>
        public const float HeadBack = 0.07f;

        /// <param name="eyes">Yeux (position et regard).</param>
        /// <param name="feetY">Hauteur du sol sous ce corps.</param>
        /// <param name="lying">Couché : direction de la tête vers les pieds (monde, 1 m) ; nul debout.</param>
        /// <param name="aside">Écart de la tête penchée de côté (monde) : les jambes restent en arrière, le buste entre les deux.</param>
        public static bool Ray(Vector3 origin, Vector3 direction, Pose eyes, float feetY, float max, out float distance, out HitZone zone, Vector3 aside = default, Vector3 lying = default)
        {
            distance = max;
            zone = HitZone.Torso;
            bool any = false;
            void Take(float? d, HitZone z, ref float best, ref HitZone bestZone)
            {
                if (!d.HasValue || d.Value > best) return;
                best = d.Value;
                bestZone = z;
                any = true;
            }
            var head = eyes.position - eyes.rotation * Vector3.forward * HeadBack;
            var axis = new Vector3(head.x, 0f, head.z);
            float height = Mathf.Max(0.5f, eyes.position.y - feetY);
            float hips = feetY + height * 0.55f, neck = eyes.position.y - HeadRadius - 0.05f;
            Vector3 At(float y) => axis - aside * 0.35f + Vector3.up * y;
            Vector3 Leg(float y) => axis - aside * 0.9f + Vector3.up * y;
            Take(Sphere(origin, direction, head, HeadRadius), HitZone.Head, ref distance, ref zone);
            if (lying != Vector3.zero)
            {
                // Couché : des boules le long du corps, qui suivent la pente.
                Vector3 On(float along, float up) => new Vector3(head.x, feetY + up, head.z) + lying * along;
                for (float a = 0.16f; a < 0.6f; a += 0.13f) Take(Sphere(origin, direction, On(a, LyingTorso), LyingTorso), HitZone.Torso, ref distance, ref zone);
                for (float a = 0.68f; a < 1.6f; a += 0.13f) Take(Sphere(origin, direction, On(a, LyingLegs), LyingLegs), HitZone.Legs, ref distance, ref zone);
                return any;
            }
            Take(Capsule(origin, direction, At(hips), At(Mathf.Max(hips, neck - TorsoRadius)), TorsoRadius), HitZone.Torso, ref distance, ref zone);
            Take(Capsule(origin, direction, Leg(feetY + LegsRadius), Leg(hips), LegsRadius), HitZone.Legs, ref distance, ref zone);
            return any;
        }

        /// <summary>Distance d'entrée du rayon (direction unitaire) dans la boule, 0 si on part de dedans, null si raté.</summary>
        public static float? Sphere(Vector3 origin, Vector3 direction, Vector3 center, float radius)
        {
            var to = center - origin;
            float along = Vector3.Dot(to, direction);
            float off2 = to.sqrMagnitude - along * along, r2 = radius * radius;
            if (to.sqrMagnitude <= r2) return 0f;
            if (along < 0f || off2 > r2) return null;
            return along - Mathf.Sqrt(r2 - off2);
        }

        /// <summary>Même chose pour une capsule verticale de <paramref name="a"/> (bas) à <paramref name="b"/> (haut).</summary>
        public static float? Capsule(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, float radius)
        {
            float? best = null;
            void Take(float? d) { if (d.HasValue && (!best.HasValue || d.Value < best.Value)) best = d; }
            Take(Sphere(origin, direction, a, radius));
            Take(Sphere(origin, direction, b, radius));
            // Cylindre : le rayon vu de dessus contre un cercle, gardé s'il entre entre les deux bouts.
            var flat = new Vector2(direction.x, direction.z);
            var to = new Vector2(a.x - origin.x, a.z - origin.z);
            float speed2 = flat.sqrMagnitude, r2 = radius * radius;
            if (to.sqrMagnitude <= r2 && origin.y >= a.y && origin.y <= b.y) return 0f;
            if (speed2 < 1e-9f) return best;
            float mid = Vector2.Dot(to, flat) / speed2;
            float off2 = to.sqrMagnitude - mid * mid * speed2;
            if (off2 > r2) return best;
            float t = mid - Mathf.Sqrt((r2 - off2) / speed2);
            float y = origin.y + direction.y * t;
            if (t >= 0f && y >= a.y && y <= b.y) Take(t);
            return best;
        }
    }

    /// <summary>Santé d'un joueur ou d'un bot (tenue par l'hôte).</summary>
    public sealed class Vitality
    {
        public const float Max = 100f, HeadFactor = 2.5f, LegsFactor = 0.7f;
        /// <summary>Récupération d'un joueur : après ce temps sans être touché (s), à cette vitesse (points/s).</summary>
        public const float RecoverAfter = 6f, RecoverPerSecond = 25f;
        /// <summary>Elle ne remonte seule que jusque-là : un bandage fait le reste.</summary>
        public const float RecoverTo = 60f;
        /// <summary>Points qu'arrête une plaque, au buste seulement ; deux au plus.</summary>
        public const float PlateArmor = 40f, MaxArmor = 2 * PlateArmor;

        public float Health { get; private set; } = Max;
        public float Armor { get; private set; }
        public bool Out => Health <= 0f;
        float _lastHit = float.NegativeInfinity;

        public static float Damage(float weaponDamage, HitZone zone) =>
            weaponDamage * (zone == HitZone.Head ? HeadFactor : zone == HitZone.Legs ? LegsFactor : 1f);

        /// <summary>Vrai si ce coup met hors de combat (une seule fois).</summary>
        /// <param name="vest">Coup au buste : les plaques en prennent leur part.</param>
        public bool Hit(float damage, float now, bool vest = false)
        {
            if (Out || damage <= 0f) return false;
            if (vest)
            {
                float stopped = Mathf.Min(Armor, damage);
                Armor -= stopped;
                damage -= stopped;
            }
            Health = Mathf.Max(0f, Health - damage);
            _lastHit = now;
            return Out;
        }

        public void Recover(float now, float dt)
        {
            if (!Out && Health < RecoverTo && now - _lastHit >= RecoverAfter) Health = Mathf.Min(RecoverTo, Health + RecoverPerSecond * dt);
        }

        /// <summary>Retour en jeu, sans plaque.</summary>
        public void Restore() => (Health, Armor) = (Max, 0f);

        /// <summary>Relevé par un allié : il garde ses plaques.</summary>
        public void Raise(float health) => Health = Mathf.Clamp(health, 1f, Max);

        public bool Heal()
        {
            if (Out || Health >= Max) return false;
            Health = Max;
            return true;
        }

        public bool AddPlate()
        {
            if (Out || Armor >= MaxArmor) return false;
            Armor = Mathf.Min(MaxArmor, Armor + PlateArmor);
            return true;
        }
    }
}
