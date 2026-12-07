using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Viseurs rangés. Un viseur est soit dans l'inventaire, soit monté sur une arme.</summary>
    public sealed class OpticInventory
    {
        readonly List<Optic> _stored;

        /// <summary>Départ : lunette ×4, vision nocturne, thermique (les autres viseurs sont montés sur les armes par défaut).</summary>
        public OpticInventory() : this(new[] { Optic.Scope4x, Optic.NightVision, Optic.Thermal }) { }
        public OpticInventory(IEnumerable<Optic> stored) { _stored = new List<Optic>(stored); }

        public IReadOnlyList<Optic> Stored => _stored;
        public bool Contains(Optic optic) => _stored.Contains(optic);

        public bool Detach(WeaponState weapon)
        {
            if (weapon.Optic == Optic.None) return false;
            Store(weapon.Optic);
            weapon.Optic = Optic.None;
            return true;
        }

        public bool TryAttach(WeaponState weapon, Optic optic, float railPos)
        {
            if (optic == Optic.None || !Contains(optic) || !WeaponCatalog.IsCompatible(weapon.Model, optic))
                return false;
            Detach(weapon);
            _stored.Remove(optic);
            weapon.Optic = optic;
            var spec = WeaponCatalog.Get(weapon.Model);
            weapon.RailPos = Mathf.Clamp(railPos, spec.RailMin, spec.RailMax);
            return true;
        }

        void Store(Optic optic)
        {
            _stored.Add(optic);
            _stored.Sort();
        }
    }
}
