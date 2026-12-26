using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Sélecteur de tir de chaque arme : où il se trouve pour chaque mode, dans l'ordre de <see cref="WeaponSpec.FireModes"/>. Les modes gravés
    /// sur l'arme (tools/blender/armes.py, « modes ») sont là où sa pointe s'arrête.
    /// </summary>
    public static class SelectorRules
    {
        /// <summary>Course du bouton en travers du fusil à pompe, de part et d'autre du milieu (m).</summary>
        public const float ButtonTravel = 0.0024f;
        /// <summary>Sûreté du pistolet, relevée (degrés).</summary>
        public const float PistolSafe = -16f;

        public static int IndexOf(WeaponId id, FireMode mode)
        {
            var modes = WeaponCatalog.Get(id).FireModes;
            for (int i = 0; i < modes.Count; i++) if (modes[i] == mode) return i;
            return 0;
        }

        /// <summary>Angle autour de l'axe (degrés), entre deux crans aussi : 0, levier vers l'avant ; 90, vers le bas ; 180, vers l'arrière.</summary>
        public static float Degrees(WeaponId id, float at)
        {
            if (id == WeaponId.Shotgun) return 0f;
            if (id == WeaponId.Pistol) return Mathf.Lerp(PistolSafe, 0f, at);
            return 180f * at / Mathf.Max(WeaponCatalog.Get(id).FireModes.Count - 1, 2);
        }

        /// <summary>Glissement en travers de l'arme (m) : le bouton du fusil à pompe sort à gauche quand elle peut tirer.</summary>
        public static float Slide(WeaponId id, float at) => id == WeaponId.Shotgun ? Mathf.Lerp(ButtonTravel, -ButtonTravel, at) : 0f;
    }
}
