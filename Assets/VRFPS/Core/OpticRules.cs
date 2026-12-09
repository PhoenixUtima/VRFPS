using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Monter et démonter un viseur (R3). Plus d'inventaire de viseurs rangés : un viseur est monté (dans le
    /// <see cref="WeaponState"/> de son arme), tenu en main, ou au sol.
    /// </summary>
    public static class OpticRules
    {
        /// <summary>Monte le viseur (il remplace celui qui y était) ; position bornée au rail. Refuse None et l'incompatible.</summary>
        public static bool TryAttach(WeaponState weapon, Optic optic, float railPos)
        {
            if (weapon == null || optic == Optic.None || !WeaponCatalog.IsCompatible(weapon.Model, optic)) return false;
            weapon.Optic = optic;
            var spec = WeaponCatalog.Get(weapon.Model);
            weapon.RailPos = Mathf.Clamp(railPos, spec.RailMin, spec.RailMax);
            return true;
        }

        /// <summary>Démonte le viseur et le renvoie (None s'il n'y en avait pas).</summary>
        public static Optic Detach(WeaponState weapon)
        {
            if (weapon == null) return Optic.None;
            var o = weapon.Optic;
            weapon.Optic = Optic.None;
            return o;
        }
    }
}
