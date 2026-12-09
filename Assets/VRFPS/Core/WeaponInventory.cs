using System;
using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    /// <summary>
    /// Armes que porte le joueur (main, étuis du dos et de la cuisse) et leur état. Chaque arme est un exemplaire
    /// désigné par son numéro (<see cref="ItemId"/>) ; son modèle (<see cref="WeaponId"/>) dit ce que c'est.
    /// On porte au plus <see cref="MaxLongGuns"/> armes longues (dos ou main) et <see cref="MaxPistols"/> pistolet
    /// (cuisse ou main) : autant que d'étuis, donc l'arme tenue trouve toujours un étui libre. Une arme lâchée au sol
    /// ou reposée au râtelier sort de l'inventaire (<see cref="Remove"/>) ; ramassée ou prise, elle y entre
    /// (<see cref="TryAdd"/>).
    /// </summary>
    public sealed class WeaponInventory
    {
        public const int MaxLongGuns = 2, MaxPistols = 1;

        /// <summary>Ordre de recherche d'un étui libre.</summary>
        static readonly WeaponLocation[] Holsters = { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh };

        readonly List<ItemId> _all = new List<ItemId>();
        readonly Dictionary<ItemId, WeaponState> _states = new Dictionary<ItemId, WeaponState>();
        readonly Dictionary<ItemId, WeaponLocation> _loc = new Dictionary<ItemId, WeaponLocation>();

        /// <summary>Numéro de l'arme de départ de ce modèle (Pistol 1, Rifle 2, Shotgun 3 réservé, Sniper 4).</summary>
        public static ItemId StarterItem(ulong owner, WeaponId model) => ItemId.Make(owner, ItemCreator.Owner, (uint)model + 1);

        public WeaponInventory() : this(0) { }

        /// <summary>Armes de départ du joueur <paramref name="owner"/> : pistolet, fusil d'assaut, précision (la pompe est au râtelier).</summary>
        public WeaponInventory(ulong owner)
        {
            Owner = owner;
            foreach (var spec in WeaponCatalog.All)
            {
                var at = StartLocation(spec.Id);
                if (!at.HasValue) continue;
                var item = StarterItem(owner, spec.Id);
                _all.Add(item);
                _states[item] = WeaponState.CreateDefault(item, spec);
                _loc[item] = at.Value;
            }
        }

        static WeaponLocation? StartLocation(WeaponId model) => model switch
        {
            WeaponId.Pistol => WeaponLocation.Thigh,
            WeaponId.Rifle => WeaponLocation.BackRight,
            WeaponId.Sniper => WeaponLocation.BackLeft,
            _ => null,
        };

        public ulong Owner { get; }
        /// <summary>Armes portées, dans l'ordre d'arrivée.</summary>
        public IReadOnlyList<ItemId> All => _all;
        public bool Contains(ItemId item) => _states.ContainsKey(item);
        public WeaponState Get(ItemId item) => _states[item];
        public WeaponLocation Location(ItemId item) => _loc[item];

        public static bool IsHand(WeaponLocation l) => l == WeaponLocation.HandLeft || l == WeaponLocation.HandRight;
        public static WeaponLocation HandLocation(HandSide hand) => hand == HandSide.Left ? WeaponLocation.HandLeft : WeaponLocation.HandRight;
        public static HandSide? HandOf(WeaponLocation l) =>
            l == WeaponLocation.HandLeft ? HandSide.Left : l == WeaponLocation.HandRight ? HandSide.Right : (HandSide?)null;

        /// <summary>Arme dont cette main est la main principale (poignée, sinon la main qui la porte), ou null.</summary>
        public ItemId? InHand(HandSide hand)
        {
            var at = HandLocation(hand);
            foreach (var item in _all) if (_loc[item] == at) return item;
            return null;
        }

        /// <summary>Armes tenues : main gauche puis main droite.</summary>
        public IReadOnlyList<ItemId> Held
        {
            get
            {
                var held = new List<ItemId>(2);
                if (InHand(HandSide.Left) is ItemId l) held.Add(l);
                if (InHand(HandSide.Right) is ItemId r) held.Add(r);
                return held;
            }
        }

        public bool IsHeld(ItemId item) => _loc.TryGetValue(item, out var l) && IsHand(l);

        /// <summary>L'arme tenue s'il n'y en a qu'une, sinon null (code qui ne connaît qu'une arme en main).</summary>
        public ItemId? Sole
        {
            get
            {
                var held = Held;
                return held.Count == 1 ? held[0] : (ItemId?)null;
            }
        }

        public WeaponId? SoleModel => Sole is ItemId i ? _states[i].Model : (WeaponId?)null;

        /// <summary>Armes rangées dans les étuis, triées par modèle puis numéro.</summary>
        public IReadOnlyList<ItemId> Stored =>
            _all.Where(i => IsHolster(_loc[i])).OrderBy(i => _states[i].Model).ThenBy(i => i).ToList();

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

        /// <summary>Exemplaires de ce modèle portés.</summary>
        public int CountOf(WeaponId model) => _all.Count(i => _states[i].Model == model);

        /// <summary>Reste-t-il une place pour une arme de ce modèle (armes longues ou pistolet) ?</summary>
        public bool CanCarry(WeaponId model)
        {
            bool longGun = WeaponCatalog.Get(model).LongGun;
            int n = _all.Count(i => WeaponCatalog.Get(_states[i].Model).LongGun == longGun);
            return n < (longGun ? MaxLongGuns : MaxPistols);
        }

        public static bool IsHolster(WeaponLocation l) =>
            l == WeaponLocation.BackLeft || l == WeaponLocation.BackRight || l == WeaponLocation.Thigh;

        public static bool Accepts(WeaponLocation holster, WeaponId model)
        {
            bool longGun = WeaponCatalog.Get(model).LongGun;
            return holster == WeaponLocation.Thigh ? !longGun
                 : IsHolster(holster) && longGun;
        }

        /// <summary>Prend en main une arme rangée. Une main tient au plus une arme : main prise → refus.</summary>
        public bool TryTake(ItemId item, HandSide hand)
        {
            if (!Contains(item) || IsHand(_loc[item]) || InHand(hand).HasValue) return false;
            _loc[item] = HandLocation(hand);
            return true;
        }

        /// <summary>Main dans un étui : dégaine l'arme qui s'y trouve (main libre).</summary>
        public bool TryDraw(WeaponLocation holster, HandSide hand, out ItemId item)
        {
            item = default;
            var at = At(holster);
            if (!IsHolster(holster) || !at.HasValue) return false;
            item = at.Value;
            return TryTake(item, hand);
        }

        /// <summary>Arme tenue lâchée dans un étui libre qui l'accepte : elle y est rangée.</summary>
        public bool TryHolster(ItemId item, WeaponLocation holster)
        {
            if (!IsHeld(item) || !IsHolster(holster) || !Accepts(holster, _states[item].Model) || At(holster).HasValue) return false;
            _loc[item] = holster;
            return true;
        }

        /// <summary>
        /// Une arme arrive dans cette main (ramassée au sol, prise au râtelier ou au sac) : main libre, une place dans sa
        /// catégorie (armes en main comprises) et un numéro pas encore porté.
        /// </summary>
        public bool TryAdd(WeaponState state, HandSide hand)
        {
            if (state == null || Contains(state.Item) || !CanCarry(state.Model) || InHand(hand).HasValue) return false;
            _all.Add(state.Item);
            _states[state.Item] = state;
            _loc[state.Item] = HandLocation(hand);
            return true;
        }

        /// <summary>Arme tenue : sa main principale devient <paramref name="hand"/> (faux si l'autre arme l'occupe).</summary>
        public bool SetHand(ItemId item, HandSide hand)
        {
            if (!IsHeld(item)) return false;
            var other = InHand(hand);
            if (other.HasValue && other.Value != item) return false;
            _loc[item] = HandLocation(hand);
            return true;
        }

        /// <summary>Une arme arrive rangée (rappel) : dans un étui libre qui l'accepte, sinon refus.</summary>
        public bool TryStore(WeaponState state)
        {
            if (state == null || Contains(state.Item) || !CanCarry(state.Model)) return false;
            var h = FreeHolster(state.Model);
            if (!h.HasValue) return false;
            _all.Add(state.Item);
            _states[state.Item] = state;
            _loc[state.Item] = h.Value;
            return true;
        }

        /// <summary>L'arme sort de l'inventaire (lâchée, reposée, prise refusée) : son état, ou null si absente.</summary>
        public WeaponState Remove(ItemId item)
        {
            if (!_states.TryGetValue(item, out var state)) return null;
            _all.Remove(item);
            _states.Remove(item);
            _loc.Remove(item);
            return state;
        }

        /// <summary>
        /// Range cette arme tenue sans la lâcher au sol (perte de suivi) : dans <paramref name="preferred"/> s'il est libre
        /// et l'accepte, sinon dans un étui libre.
        /// </summary>
        public bool Stow(ItemId item, WeaponLocation? preferred = null) => IsHeld(item) && PutAway(item, preferred);

        WeaponLocation? FreeHolster(WeaponId model)
        {
            foreach (var h in Holsters)
                if (Accepts(h, model) && !At(h).HasValue) return h;
            return null;
        }

        bool PutAway(ItemId item, WeaponLocation? vacated)
        {
            var model = _states[item].Model;
            if (vacated.HasValue && IsHolster(vacated.Value) && Accepts(vacated.Value, model) && !At(vacated.Value).HasValue)
            {
                _loc[item] = vacated.Value;
                return true;
            }
            var h = FreeHolster(model);
            if (!h.HasValue) return false;
            _loc[item] = h.Value;
            return true;
        }
    }
}
