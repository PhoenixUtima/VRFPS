using System;
using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    /// <summary>
    /// Où est chaque arme du joueur (main, étuis du dos et de la cuisse, réserve, sol) et son état. Chaque arme est un
    /// exemplaire désigné par son numéro (<see cref="ItemId"/>) ; son modèle (<see cref="WeaponId"/>) dit ce que c'est.
    /// Dos : armes longues, une par épaule. Cuisse : le pistolet. Réserve : l'arme en trop, accessible par le menu X.
    /// Une arme au sol ne revient qu'en la ramassant à la main.
    /// </summary>
    public sealed class WeaponInventory
    {
        /// <summary>Ordre de recherche d'un étui libre.</summary>
        static readonly WeaponLocation[] Holsters = { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh };

        readonly List<ItemId> _all = new List<ItemId>();
        readonly Dictionary<ItemId, WeaponState> _states = new Dictionary<ItemId, WeaponState>();
        readonly Dictionary<ItemId, WeaponLocation> _loc = new Dictionary<ItemId, WeaponLocation>();

        /// <summary>Numéro de l'arme de départ de ce modèle (Pistol 1, Rifle 2, Shotgun 3, Sniper 4).</summary>
        public static ItemId StarterItem(ulong owner, WeaponId model) => ItemId.Make(owner, ItemCreator.Owner, (uint)model + 1);

        public WeaponInventory() : this(0) { }

        /// <summary>Les 4 armes de départ du joueur <paramref name="owner"/>, à leurs emplacements de départ.</summary>
        public WeaponInventory(ulong owner)
        {
            Owner = owner;
            foreach (var spec in WeaponCatalog.All)
            {
                var item = StarterItem(owner, spec.Id);
                _all.Add(item);
                _states[item] = WeaponState.CreateDefault(item, spec);
                _loc[item] = StartLocation(spec.Id);
            }
        }

        static WeaponLocation StartLocation(WeaponId model) => model switch
        {
            WeaponId.Pistol => WeaponLocation.Thigh,
            WeaponId.Rifle => WeaponLocation.BackRight,
            WeaponId.Sniper => WeaponLocation.BackLeft,
            _ => WeaponLocation.Reserve,
        };

        public ulong Owner { get; }
        /// <summary>Toutes les armes, dans l'ordre du catalogue.</summary>
        public IReadOnlyList<ItemId> All => _all;
        public bool Contains(ItemId item) => _states.ContainsKey(item);
        public WeaponState Get(ItemId item) => _states[item];
        public WeaponLocation Location(ItemId item) => _loc[item];

        public ItemId? InHand
        {
            get
            {
                foreach (var item in _all) if (_loc[item] == WeaponLocation.Hand) return item;
                return null;
            }
        }

        public WeaponId? InHandModel => InHand is ItemId i ? _states[i].Model : (WeaponId?)null;

        /// <summary>Armes rangées sur soi (étuis et réserve), triées par modèle puis numéro.</summary>
        public IReadOnlyList<ItemId> Stored =>
            _all.Where(i => IsHolster(_loc[i]) || _loc[i] == WeaponLocation.Reserve)
                .OrderBy(i => _states[i].Model).ThenBy(i => i).ToList();

        /// <summary>Arme dans cet étui, ou null.</summary>
        public ItemId? At(WeaponLocation holster)
        {
            foreach (var item in _all) if (_loc[item] == holster) return item;
            return null;
        }

        /// <summary>Premier exemplaire de ce modèle (tests et ponts par modèle seulement).</summary>
        public ItemId? FindModel(WeaponId model)
        {
            foreach (var item in _all) if (_states[item].Model == model) return item;
            return null;
        }

        public static bool IsHolster(WeaponLocation l) =>
            l == WeaponLocation.BackLeft || l == WeaponLocation.BackRight || l == WeaponLocation.Thigh;

        public static bool Accepts(WeaponLocation holster, WeaponId model)
        {
            bool longGun = WeaponCatalog.Get(model).LongGun;
            return holster == WeaponLocation.Thigh ? !longGun
                 : IsHolster(holster) && longGun;
        }

        /// <summary>Menu X : prend une arme rangée (étui ou réserve). L'arme tenue va dans un étui libre, sinon en réserve.</summary>
        public bool TryTake(ItemId item, out ItemId? previous)
        {
            previous = InHand;
            if (!Contains(item)) return false;
            var from = _loc[item];
            if (from == WeaponLocation.Hand || from == WeaponLocation.Dropped) return false;
            _loc[item] = WeaponLocation.Hand;
            if (previous.HasValue) PutAway(previous.Value, from);
            return true;
        }

        /// <summary>Main dans un étui : dégaine l'arme qui s'y trouve.</summary>
        public bool TryDraw(WeaponLocation holster, out ItemId item)
        {
            item = default;
            var at = At(holster);
            if (!IsHolster(holster) || !at.HasValue) return false;
            item = at.Value;
            return TryTake(item, out _);
        }

        /// <summary>Lâchée dans un étui libre qui l'accepte : l'arme tenue y est rangée.</summary>
        public bool TryHolster(WeaponLocation holster)
        {
            var item = InHand;
            if (!item.HasValue || !IsHolster(holster) || !Accepts(holster, _states[item.Value].Model) || At(holster).HasValue) return false;
            _loc[item.Value] = holster;
            return true;
        }

        /// <summary>Lâchée ailleurs : l'arme tenue tombe au sol. Renvoie l'arme lâchée.</summary>
        public ItemId? Drop()
        {
            var item = InHand;
            if (item.HasValue) _loc[item.Value] = WeaponLocation.Dropped;
            return item;
        }

        /// <summary>Ramasse une arme au sol ; l'arme tenue va dans un étui libre, sinon en réserve.</summary>
        public bool TryPickUp(ItemId item)
        {
            if (!Contains(item) || _loc[item] != WeaponLocation.Dropped) return false;
            var previous = InHand;
            _loc[item] = WeaponLocation.Hand;
            if (previous.HasValue) PutAway(previous.Value, null);
            return true;
        }

        /// <summary>Range l'arme tenue sans la lâcher au sol (perte de suivi de la manette).</summary>
        public void Stow()
        {
            var item = InHand;
            if (item.HasValue) PutAway(item.Value, null);
        }

        /// <summary>Arme au sol perdue (tombée hors du monde) : revient dans un étui libre, sinon en réserve.</summary>
        public bool Recover(ItemId item)
        {
            if (!Contains(item) || _loc[item] != WeaponLocation.Dropped) return false;
            PutAway(item, null);
            return true;
        }

        // Ponts temporaires par modèle (étape 1, retirés à la fin de l'étape).
        [Obsolete("Étape 1 : passer par ItemId")] public WeaponState Get(WeaponId model) => _states[FindModel(model).Value];
        [Obsolete("Étape 1 : passer par ItemId")] public WeaponLocation Location(WeaponId model) => _loc[FindModel(model).Value];
        [Obsolete("Étape 1 : passer par ItemId")]
        public bool TryTake(WeaponId model, out WeaponId? previous)
        {
            bool ok = TryTake(FindModel(model).Value, out ItemId? prev);
            previous = prev.HasValue ? _states[prev.Value].Model : (WeaponId?)null;
            return ok;
        }
        [Obsolete("Étape 1 : passer par ItemId")] public bool TryPickUp(WeaponId model) => TryPickUp(FindModel(model).Value);
        [Obsolete("Étape 1 : passer par ItemId")] public bool Recover(WeaponId model) => Recover(FindModel(model).Value);

        void PutAway(ItemId item, WeaponLocation? vacated)
        {
            var model = _states[item].Model;
            if (vacated.HasValue && IsHolster(vacated.Value) && Accepts(vacated.Value, model) && !At(vacated.Value).HasValue)
            {
                _loc[item] = vacated.Value;
                return;
            }
            foreach (var h in Holsters)
            {
                if (Accepts(h, model) && !At(h).HasValue) { _loc[item] = h; return; }
            }
            _loc[item] = WeaponLocation.Reserve;
        }
    }
}
