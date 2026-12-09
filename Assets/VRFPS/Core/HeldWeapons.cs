using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Armes tenues (au plus deux) : une prise (<see cref="GripModel"/>) par arme, une arme au plus par main. Une arme
    /// tenue à deux mains occupe les deux ; deux armes tenues laissent chaque main sur la sienne.
    /// </summary>
    public sealed class HeldWeapons
    {
        readonly List<ItemId> _items = new List<ItemId>(2);
        readonly Dictionary<ItemId, GripModel> _grips = new Dictionary<ItemId, GripModel>();

        public IReadOnlyList<ItemId> Items => _items;
        public bool Holds(ItemId item) => _grips.ContainsKey(item);

        /// <summary>Prise de cette arme (KeyNotFoundException si elle n'est pas tenue).</summary>
        public GripModel For(ItemId item) => _grips[item];

        /// <summary>Arme que cette main touche (poignée, canon ou prise libre), ou null.</summary>
        public ItemId? ItemAt(HandSide hand)
        {
            foreach (var item in _items) if (_grips[item].PartOf(hand) != GripPart.None) return item;
            return null;
        }

        public bool HandFree(HandSide hand) => !ItemAt(hand).HasValue;

        /// <summary>Main qui porte l'arme : la poignée, sinon la main de soutien.</summary>
        public HandSide? PrincipalHand(ItemId item) =>
            _grips.TryGetValue(item, out var g) ? g.GripHand ?? g.SupportHand : null;

        /// <summary>Une arme arrive dans une main libre, par cette pièce (faux si la main est prise ou l'arme déjà tenue).</summary>
        public bool TryTake(ItemId item, HandSide hand, GripPart part, Pose anchor)
        {
            if (part == GripPart.None || Holds(item) || !HandFree(hand)) return false;
            var g = new GripModel();
            switch (part)
            {
                case GripPart.Grip: g.ForceGrip(hand); break;
                case GripPart.Barrel: g.ForceBarrel(hand); break;
                default: g.ForceFree(hand, anchor); break;
            }
            _items.Add(item);
            _grips[item] = g;
            return true;
        }

        /// <summary>Une main libre attrape une arme déjà tenue par l'autre main (deux mains).</summary>
        public GrabResult TryGrab(ItemId item, HandSide hand, float gripDist, float barrelDist, float bodyDist, Pose anchor) =>
            Holds(item) && HandFree(hand) ? _grips[item].TryGrab(hand, gripDist, barrelDist, bodyDist, anchor) : GrabResult.None;

        /// <summary>Cette main lâche ce qu'elle tient ; la dernière main d'une arme la fait sortir des armes tenues.</summary>
        public ReleaseResult Release(HandSide hand, out ItemId? item)
        {
            item = ItemAt(hand);
            if (!item.HasValue) return ReleaseResult.None;
            var r = _grips[item.Value].Release(hand);
            if (r == ReleaseResult.ReturnedToInventory) Remove(item.Value);
            return r;
        }

        public void Remove(ItemId item)
        {
            if (_grips.Remove(item)) _items.Remove(item);
        }

        public void Clear()
        {
            _items.Clear();
            _grips.Clear();
        }

        /// <summary>Gâchettes : chaque arme tenue par la poignée, avec la main de la poignée.</summary>
        public IEnumerable<(ItemId item, HandSide hand)> Triggers
        {
            get
            {
                foreach (var item in _items)
                    if (_grips[item].GripHand is HandSide h) yield return (item, h);
            }
        }

        /// <summary>Arme dont cette main tient la poignée (bouton de mode A / X), ou null.</summary>
        public ItemId? GrippedBy(HandSide hand)
        {
            foreach (var item in _items) if (_grips[item].GripHand == hand) return item;
            return null;
        }

        /// <summary>Deux armes tenues, une par main.</summary>
        public bool BothHandsArmed => _items.Count == 2;
    }
}
