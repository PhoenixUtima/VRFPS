using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    /// <summary>
    /// Où est chaque arme (main, étuis du dos et de la cuisse, réserve, sol) et son état.
    /// Dos : armes longues, une par épaule. Cuisse : le pistolet. Réserve : l'arme en trop, accessible par le menu X.
    /// Une arme au sol ne revient qu'en la ramassant à la main.
    /// </summary>
    public sealed class WeaponInventory
    {
        /// <summary>Ordre de recherche d'un étui libre.</summary>
        static readonly WeaponLocation[] Holsters = { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh };

        readonly Dictionary<WeaponId, WeaponState> _states;
        readonly Dictionary<WeaponId, WeaponLocation> _loc;

        public WeaponInventory()
        {
            _states = WeaponCatalog.All.ToDictionary(s => s.Id, WeaponState.CreateDefault);
            _loc = new Dictionary<WeaponId, WeaponLocation>
            {
                [WeaponId.Pistol] = WeaponLocation.Thigh,
                [WeaponId.Rifle] = WeaponLocation.BackRight,
                [WeaponId.Sniper] = WeaponLocation.BackLeft,
                [WeaponId.Shotgun] = WeaponLocation.Reserve,
            };
        }

        public WeaponState Get(WeaponId id) => _states[id];
        public WeaponLocation Location(WeaponId id) => _loc[id];

        public WeaponId? InHand
        {
            get
            {
                foreach (var kv in _loc) if (kv.Value == WeaponLocation.Hand) return kv.Key;
                return null;
            }
        }

        /// <summary>Armes rangées sur soi (étuis et réserve), triées.</summary>
        public IReadOnlyList<WeaponId> Stored =>
            _loc.Where(kv => IsHolster(kv.Value) || kv.Value == WeaponLocation.Reserve).Select(kv => kv.Key).OrderBy(id => id).ToList();

        /// <summary>Arme dans cet étui, ou null.</summary>
        public WeaponId? At(WeaponLocation holster)
        {
            foreach (var kv in _loc) if (kv.Value == holster) return kv.Key;
            return null;
        }

        public static bool IsHolster(WeaponLocation l) =>
            l == WeaponLocation.BackLeft || l == WeaponLocation.BackRight || l == WeaponLocation.Thigh;

        public static bool Accepts(WeaponLocation holster, WeaponId id)
        {
            bool longGun = WeaponCatalog.Get(id).LongGun;
            return holster == WeaponLocation.Thigh ? !longGun
                 : IsHolster(holster) && longGun;
        }

        /// <summary>Menu X : prend une arme rangée (étui ou réserve). L'arme tenue va dans un étui libre, sinon en réserve.</summary>
        public bool TryTake(WeaponId id, out WeaponId? previous)
        {
            previous = InHand;
            var from = _loc[id];
            if (from == WeaponLocation.Hand || from == WeaponLocation.Dropped) return false;
            _loc[id] = WeaponLocation.Hand;
            if (previous.HasValue) PutAway(previous.Value, from);
            return true;
        }

        /// <summary>Main dans un étui : dégaine l'arme qui s'y trouve.</summary>
        public bool TryDraw(WeaponLocation holster, out WeaponId id)
        {
            id = default;
            var at = At(holster);
            if (!IsHolster(holster) || !at.HasValue) return false;
            id = at.Value;
            return TryTake(id, out _);
        }

        /// <summary>Lâchée dans un étui libre qui l'accepte : l'arme tenue y est rangée.</summary>
        public bool TryHolster(WeaponLocation holster)
        {
            var id = InHand;
            if (!id.HasValue || !IsHolster(holster) || !Accepts(holster, id.Value) || At(holster).HasValue) return false;
            _loc[id.Value] = holster;
            return true;
        }

        /// <summary>Lâchée ailleurs : l'arme tenue tombe au sol. Renvoie l'arme lâchée.</summary>
        public WeaponId? Drop()
        {
            var id = InHand;
            if (id.HasValue) _loc[id.Value] = WeaponLocation.Dropped;
            return id;
        }

        /// <summary>Ramasse une arme au sol ; l'arme tenue va dans un étui libre, sinon en réserve.</summary>
        public bool TryPickUp(WeaponId id)
        {
            if (_loc[id] != WeaponLocation.Dropped) return false;
            var previous = InHand;
            _loc[id] = WeaponLocation.Hand;
            if (previous.HasValue) PutAway(previous.Value, null);
            return true;
        }

        /// <summary>Range l'arme tenue sans la lâcher au sol (perte de suivi de la manette).</summary>
        public void Stow()
        {
            var id = InHand;
            if (id.HasValue) PutAway(id.Value, null);
        }

        /// <summary>Arme au sol perdue (tombée hors du monde) : revient dans un étui libre, sinon en réserve.</summary>
        public bool Recover(WeaponId id)
        {
            if (_loc[id] != WeaponLocation.Dropped) return false;
            PutAway(id, null);
            return true;
        }

        void PutAway(WeaponId id, WeaponLocation? vacated)
        {
            if (vacated.HasValue && IsHolster(vacated.Value) && Accepts(vacated.Value, id) && !At(vacated.Value).HasValue)
            {
                _loc[id] = vacated.Value;
                return;
            }
            foreach (var h in Holsters)
            {
                if (Accepts(h, id) && !At(h).HasValue) { _loc[id] = h; return; }
            }
            _loc[id] = WeaponLocation.Reserve;
        }
    }
}
