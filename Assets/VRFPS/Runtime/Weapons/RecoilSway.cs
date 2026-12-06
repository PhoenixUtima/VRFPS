using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>Recul visuel et balancement, plus forts pour une arme longue tenue à une main.</summary>
    public class RecoilSway
    {
        public const float ReturnRate = 25f; // ~0,12 s pour revenir
        public const float OneHandLongGunFactor = 2f;
        public const float SwayOneHandLongDeg = 0.8f;
        public const float SwayDefaultDeg = 0.15f;

        float _kickDeg;
        float _kickBack;

        public static float KickDeg(WeaponId id) => id switch
        {
            WeaponId.Pistol => 4f, WeaponId.Rifle => 3f, WeaponId.Shotgun => 8f, _ => 6f,
        };

        public static float Factor(WeaponSpec spec, bool twoHanded) =>
            spec.LongGun && !twoHanded ? OneHandLongGunFactor : 1f;

        public void Kick(WeaponSpec spec, bool twoHanded)
        {
            float f = Factor(spec, twoHanded);
            _kickDeg += KickDeg(spec.Id) * f;
            _kickBack += 0.015f * f;
        }

        /// <summary>Applique recul + balancement à la pose de l'arme, pivot sur la poignée.</summary>
        public void Apply(ref Vector3 pos, ref Quaternion rot, Vector3 gripWorld, WeaponSpec spec, bool twoHanded, float time, float dt)
        {
            float decay = Mathf.Exp(-ReturnRate * dt);
            _kickDeg *= decay;
            _kickBack *= decay;

            float sway = spec.LongGun && !twoHanded ? SwayOneHandLongDeg : SwayDefaultDeg;
            float sx = (Mathf.PerlinNoise(time * 0.7f, 0.1f) - 0.5f) * 2f * sway;
            float sy = (Mathf.PerlinNoise(0.3f, time * 0.7f) - 0.5f) * 2f * sway;

            var right = rot * Vector3.right;
            var up = rot * Vector3.up;
            var extra = Quaternion.AngleAxis(-_kickDeg + sx, right) * Quaternion.AngleAxis(sy, up);
            pos = gripWorld + extra * (pos - gripWorld) - (rot * Vector3.forward) * _kickBack;
            rot = extra * rot;
        }
    }
}
