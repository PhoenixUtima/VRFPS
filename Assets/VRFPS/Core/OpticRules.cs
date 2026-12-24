using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Monter et démonter un viseur (R3). Plus d'inventaire de viseurs rangés : un viseur est monté (dans le
    /// <see cref="WeaponState"/> de son arme), tenu en main, ou au sol.
    /// </summary>
    public static class OpticRules
    {
        /// <summary>L'accessoire va sur cette arme, et sa place (rail, ou bout du canon) est libre.</summary>
        public static bool Fits(WeaponState weapon, Optic optic) => weapon != null && optic != Optic.None
            && WeaponCatalog.IsCompatible(weapon.Model, optic) && (optic == Optic.Suppressor ? !weapon.Suppressed : weapon.Optic == Optic.None);

        /// <summary>Monte le viseur (il remplace celui qui y était) ; position bornée au rail. Refuse None et l'incompatible.</summary>
        public static bool TryAttach(WeaponState weapon, Optic optic, float railPos)
        {
            if (weapon == null || optic == Optic.None || !WeaponCatalog.IsCompatible(weapon.Model, optic)) return false;
            if (optic == Optic.Suppressor) { weapon.Suppressed = true; return true; }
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

        /// <summary>Dévisse le silencieux ; faux s'il n'y en avait pas.</summary>
        public static bool Unscrew(WeaponState weapon)
        {
            if (weapon == null || !weapon.Suppressed) return false;
            weapon.Suppressed = false;
            return true;
        }
    }
}
