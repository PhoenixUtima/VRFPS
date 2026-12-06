using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    /// <summary>L'arme en main et les armes rangées. Chaque arme garde son état.</summary>
    public sealed class WeaponInventory
    {
        readonly Dictionary<WeaponId, WeaponState> _states;
        readonly List<WeaponId> _stored;

        public WeaponInventory()
        {
            _states = WeaponCatalog.All.ToDictionary(s => s.Id, WeaponState.CreateDefault);
            _stored = WeaponCatalog.All.Select(s => s.Id).ToList();
        }

        public WeaponId? InHand { get; private set; }
        public IReadOnlyList<WeaponId> Stored => _stored;
        public WeaponState Get(WeaponId id) => _states[id];

        /// <summary>Prend une arme rangée ; l'arme qu'on tenait retourne dans l'inventaire.</summary>
        public bool TryTake(WeaponId id, out WeaponId? previous)
        {
            previous = InHand;
            if (!_stored.Remove(id)) return false;
            if (previous.HasValue) Store(previous.Value);
            InHand = id;
            return true;
        }

        public void Stow()
        {
            if (!InHand.HasValue) return;
            Store(InHand.Value);
            InHand = null;
        }

        void Store(WeaponId id)
        {
            _stored.Add(id);
            _stored.Sort();
        }
    }
}
