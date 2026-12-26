using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Recul et balancement, les mêmes au casque, au clavier et au téléphone. Chaque tir lève le canon et le pousse un peu de côté ;
    /// l'arme redescend seule en un tiers de seconde. En rafale les coups arrivent avant : le canon monte, il faut tirer vers le bas ou
    /// lâcher la détente. Les balles partent où pointe vraiment le canon. Tenue à une main, l'arme se lève bien plus.
    /// </summary>
    public class RecoilSway
    {
        /// <summary>Vivacité du retour (1/s) : sommet du mouvement après 1/14 s, presque fini en 0,35 s.</summary>
        public const float ReturnRate = 14f;
        public const float OneHandLongGunFactor = 2.2f, OneHandFactor = 1.4f;
        public const float SwayOneHandLongDeg = 0.8f;
        public const float SwayDefaultDeg = 0.15f;
        /// <summary>Écart de côté, en part de la levée : au hasard, un peu plus souvent à droite.</summary>
        public const float SideShare = 0.45f;

        /// <summary>Ressort amorti juste ce qu'il faut : un choc le lance, il revient sans osciller, pareil quelle que soit la cadence d'images.</summary>
        struct Spring
        {
            float _at, _speed;
            public float At => _at;
            /// <summary>Lancé pour culminer à <paramref name="peak"/> depuis le repos.</summary>
            public void Push(float peak) => _speed += peak * ReturnRate * 2.7182818f;
            public void Step(float dt)
            {
                float c = _speed + ReturnRate * _at, e = Mathf.Exp(-ReturnRate * dt);
                float at = (_at + c * dt) * e;
                _speed = (_speed - ReturnRate * c * dt) * e;
                _at = at;
            }
        }

        Spring _rise, _side, _back;
        uint _shots;

        /// <summary>Levée du canon en ce moment (degrés).</summary>
        public float Rise => _rise.At;

        /// <summary>Levée d'un coup isolé, arme tenue à deux mains (degrés).</summary>
        public static float KickDeg(WeaponId id) => id switch
        {
            WeaponId.Pistol => 2.6f, WeaponId.Rifle => 1.1f, WeaponId.Shotgun => 7f, WeaponId.Smg => 0.75f, WeaponId.Carbine => 1.2f, WeaponId.Dmr => 2.1f, _ => 5.5f,
        };

        /// <summary>Recul de l'arme vers l'épaule pour un coup (m).</summary>
        static float BackM(WeaponId id) => id switch { WeaponId.Pistol => 0.012f, WeaponId.Rifle => 0.010f, WeaponId.Smg => 0.007f, WeaponId.Carbine => 0.010f, WeaponId.Dmr => 0.014f, _ => 0.030f };

        public static float Factor(WeaponSpec spec, bool twoHanded) =>
            twoHanded ? 1f : spec.LongGun && spec.Id != WeaponId.Smg ? OneHandLongGunFactor : OneHandFactor;

        public void Kick(WeaponSpec spec, bool twoHanded, bool suppressed = false)
        {
            float f = Factor(spec, twoHanded) * (suppressed ? WeaponCatalog.SuppressedRecoil : 1f), rise = KickDeg(spec.Id) * f;
            _rise.Push(rise);
            // Suite fixe, la même à chaque rafale de cette arme : on peut l'apprendre.
            _side.Push(rise * SideShare * (Mathf.PerlinNoise(_shots++ * 0.73f, 0.5f + (int)spec.Id) * 2.4f - 1f));
            _back.Push(BackM(spec.Id) * f);
        }

        /// <summary>Le temps passe ; <see cref="Apply"/> l'appelle.</summary>
        public void Step(float dt)
        {
            _rise.Step(dt);
            _side.Step(dt);
            _back.Step(dt);
        }

        /// <summary>Applique recul + balancement à la pose de l'arme, pivot sur la poignée.</summary>
        public void Apply(ref Vector3 pos, ref Quaternion rot, Vector3 gripWorld, WeaponSpec spec, bool twoHanded, float time, float dt)
        {
            Step(dt);

            float sway = spec.LongGun && !twoHanded ? SwayOneHandLongDeg : SwayDefaultDeg;
            float sx = (Mathf.PerlinNoise(time * 0.7f, 0.1f) - 0.5f) * 2f * sway;
            float sy = (Mathf.PerlinNoise(0.3f, time * 0.7f) - 0.5f) * 2f * sway;

            var right = rot * Vector3.right;
            var up = rot * Vector3.up;
            var extra = Quaternion.AngleAxis(-_rise.At + sx, right) * Quaternion.AngleAxis(_side.At + sy, up);
            pos = gripWorld + extra * (pos - gripWorld) - (rot * Vector3.forward) * _back.At;
            rot = extra * rot;
        }
    }
}
