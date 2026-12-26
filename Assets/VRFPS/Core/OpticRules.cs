using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Monter et démonter un viseur (R3). Plus d'inventaire de viseurs rangés : un viseur est monté (dans le
    /// <see cref="WeaponState"/> de son arme), tenu en main, ou au sol.
    /// </summary>
    public static class OpticRules
    {
        public static MountPlace PlaceOf(Optic optic) =>
            optic == Optic.Suppressor ? MountPlace.Muzzle : optic == Optic.Flashlight || optic == Optic.Laser ? MountPlace.Side : MountPlace.Rail;

        /// <summary>Ce qui occupe cette place de l'arme ; None : rien.</summary>
        public static Optic On(WeaponState weapon, MountPlace place) => weapon == null ? Optic.None
            : place == MountPlace.Rail ? weapon.Optic : place == MountPlace.Side ? weapon.Side : weapon.Suppressed ? Optic.Suppressor : Optic.None;

        /// <summary>L'accessoire va sur cette arme, et sa place est libre.</summary>
        public static bool Fits(WeaponState weapon, Optic optic) => weapon != null && optic != Optic.None
            && WeaponCatalog.IsCompatible(weapon.Model, optic) && On(weapon, PlaceOf(optic)) == Optic.None;

        /// <summary>Libère cette place de l'arme et renvoie ce qui y était (None : rien).</summary>
        public static Optic TakeOff(WeaponState weapon, MountPlace place)
        {
            var was = On(weapon, place);
            if (was == Optic.None) return was;
            if (place == MountPlace.Rail) weapon.Optic = Optic.None;
            else if (place == MountPlace.Muzzle) weapon.Suppressed = false;
            else (weapon.Side, weapon.Lit) = (Optic.None, false);
            return was;
        }

        /// <summary>Allume ou éteint la lampe ou le laser ; faux sans l'un ni l'autre.</summary>
        public static bool Switch(WeaponState weapon)
        {
            if (weapon == null || weapon.Side == Optic.None) return false;
            weapon.Lit = !weapon.Lit;
            return true;
        }

        /// <summary>Monte le viseur (il remplace celui qui y était) ; position bornée au rail. Refuse None et l'incompatible.</summary>
        public static bool TryAttach(WeaponState weapon, Optic optic, float railPos)
        {
            if (weapon == null || optic == Optic.None || !WeaponCatalog.IsCompatible(weapon.Model, optic)) return false;
            if (optic == Optic.Suppressor) { weapon.Suppressed = true; return true; }
            if (PlaceOf(optic) == MountPlace.Side) { (weapon.Side, weapon.Lit) = (optic, true); return true; } // allumé en le posant : on voit qu'il marche
            weapon.Optic = optic;
            var spec = WeaponCatalog.Get(weapon.Model);
            weapon.RailPos = Mathf.Clamp(railPos, spec.RailMin, spec.RailMax);
            return true;
        }

        /// <summary>Démonte le viseur et le renvoie (None s'il n'y en avait pas).</summary>
        public static Optic Detach(WeaponState weapon) => TakeOff(weapon, MountPlace.Rail);

        /// <summary>Dévisse le silencieux ; faux s'il n'y en avait pas.</summary>
        public static bool Unscrew(WeaponState weapon) => TakeOff(weapon, MountPlace.Muzzle) != Optic.None;
    }
}
