using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>Viseur monté, position sur le rail et mode de tir d'une arme.</summary>
    public struct WeaponSlotNet : INetworkSerializable, IEquatable<WeaponSlotNet>
    {
        byte _optic; float _railPos; byte _mode;

        public WeaponSlotNet(Optic optic, float railPos, FireMode mode)
        { _optic = (byte)optic; _railPos = railPos; _mode = (byte)mode; }

        public Optic Optic => (Optic)_optic;
        public float RailPos => _railPos;
        public FireMode Mode => (FireMode)_mode;

        public static WeaponSlotNet From(WeaponState s) => new WeaponSlotNet(s.Optic, s.RailPos, s.Mode);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _optic);
            serializer.SerializeValue(ref _railPos);
            serializer.SerializeValue(ref _mode);
        }

        public bool Equals(WeaponSlotNet o) => _optic == o._optic && _railPos.Equals(o._railPos) && _mode == o._mode;
        public override bool Equals(object obj) => obj is WeaponSlotNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_optic, _railPos, _mode);
    }

    /// <summary>Sérialisation d'un numéro d'objet (son entier de 32 bits).</summary>
    public static class NetIds
    {
        public static void Serialize<T>(BufferSerializer<T> s, ref ItemId id) where T : IReaderWriter
        {
            uint v = id.Value;
            s.SerializeValue(ref v);
            if (s.IsReader) id = new ItemId(v);
        }
    }

    /// <summary>Une arme du joueur vue par tous : numéro, modèle, emplacement, viseur, rail et mode.</summary>
    public struct WeaponEntryNet : INetworkSerializable, IEquatable<WeaponEntryNet>
    {
        ItemId _item; byte _model; byte _location; WeaponSlotNet _slot;

        public WeaponEntryNet(ItemId item, WeaponId model, WeaponLocation location, WeaponSlotNet slot)
        { _item = item; _model = (byte)model; _location = (byte)location; _slot = slot; }

        public ItemId Item => _item;
        public WeaponId Model => (WeaponId)_model;
        public WeaponLocation Location => (WeaponLocation)_location;
        public WeaponSlotNet Slot => _slot;

        internal WeaponEntryNet WithLocation(WeaponLocation l) => new WeaponEntryNet(_item, Model, l, _slot);
        internal WeaponEntryNet WithSlot(WeaponSlotNet slot) => new WeaponEntryNet(_item, Model, Location, slot);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            NetIds.Serialize(serializer, ref _item);
            serializer.SerializeValue(ref _model);
            serializer.SerializeValue(ref _location);
            _slot.NetworkSerialize(serializer);
        }

        public bool Equals(WeaponEntryNet o) => _item == o._item && _model == o._model && _location == o._location && _slot.Equals(o._slot);
        public override bool Equals(object obj) => obj is WeaponEntryNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_item, _model, _location, _slot);
        public override string ToString() => $"{_item} {Model} {Location}";
    }

    /// <summary>
    /// Arme en main et état visible des armes du joueur (au plus <see cref="Capacity"/>), chacune désignée par son
    /// numéro. Écrit par le propriétaire. Seuls les <see cref="Count"/> premiers emplacements sont envoyés.
    /// L'arme en main est l'entrée dont l'emplacement est Hand (pas de champ séparé : deux mains plus tard
    /// = deux valeurs d'emplacement, sans changer la forme).
    /// </summary>
    public struct LoadoutNet : INetworkSerializable, IEquatable<LoadoutNet>
    {
        public const int Capacity = 8;

        byte _count;
        WeaponEntryNet _e0, _e1, _e2, _e3, _e4, _e5, _e6, _e7;

        public static LoadoutNet Default => FromInventory(new WeaponInventory());

        public static LoadoutNet FromInventory(WeaponInventory inv)
        {
            if (inv.All.Count > Capacity) throw new InvalidOperationException($"plus de {Capacity} armes à publier");
            var l = new LoadoutNet { _count = (byte)inv.All.Count };
            for (int i = 0; i < inv.All.Count; i++)
            {
                var item = inv.All[i];
                var state = inv.Get(item);
                l.SetRaw(i, new WeaponEntryNet(item, state.Model, inv.Location(item), WeaponSlotNet.From(state)));
            }
            return l;
        }

        public int Count => _count;

        public WeaponEntryNet Entry(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
            return Raw(index);
        }

        public ItemId? InHandItem
        {
            get
            {
                for (int i = 0; i < _count; i++) if (Raw(i).Location == WeaponLocation.Hand) return Raw(i).Item;
                return null;
            }
        }
        /// <summary>Modèle de l'arme en main.</summary>
        public WeaponId? InHandWeapon => InHandItem is ItemId i && TryFind(i, out var e) ? e.Model : (WeaponId?)null;

        public bool TryFind(ItemId item, out WeaponEntryNet entry)
        {
            int i = IndexOf(item);
            entry = i >= 0 ? Raw(i) : default;
            return i >= 0;
        }

        /// <summary>Emplacement de cette arme (Reserve si inconnue).</summary>
        public WeaponLocation Location(ItemId item) => TryFind(item, out var e) ? e.Location : WeaponLocation.Reserve;
        /// <summary>Viseur, rail et mode de cette arme (valeurs par défaut si inconnue).</summary>
        public WeaponSlotNet Get(ItemId item) => TryFind(item, out var e) ? e.Slot : default;

        public WeaponId ModelOf(ItemId item) =>
            TryFind(item, out var e) ? e.Model : throw new System.Collections.Generic.KeyNotFoundException(item.ToString());

        /// <summary>Premier exemplaire de ce modèle (tests et ponts par modèle seulement).</summary>
        public ItemId? FindModel(WeaponId model)
        {
            for (int i = 0; i < _count; i++) if (Raw(i).Model == model) return Raw(i).Item;
            return null;
        }

        /// <summary>Met cette arme en main (l'arme tenue avant passe en réserve) ; un numéro inconnu ne change rien.</summary>
        public LoadoutNet WithInHandItem(ItemId? item)
        {
            if (item.HasValue && IndexOf(item.Value) < 0) return this;
            var l = this;
            for (int i = 0; i < l._count; i++)
                if (l.Raw(i).Location == WeaponLocation.Hand) l.SetRaw(i, l.Raw(i).WithLocation(WeaponLocation.Reserve));
            if (item.HasValue) l = l.WithLocation(item.Value, WeaponLocation.Hand);
            return l;
        }

        public LoadoutNet WithSlot(ItemId item, WeaponSlotNet slot)
        {
            int i = IndexOf(item);
            if (i < 0) return this;
            var l = this;
            l.SetRaw(i, Raw(i).WithSlot(slot));
            return l;
        }

        public LoadoutNet WithLocation(ItemId item, WeaponLocation location)
        {
            int i = IndexOf(item);
            if (i < 0) return this;
            var l = this;
            l.SetRaw(i, Raw(i).WithLocation(location));
            return l;
        }

        int IndexOf(ItemId item)
        {
            if (item.IsNone) return -1;
            for (int i = 0; i < _count; i++) if (Raw(i).Item == item) return i;
            return -1;
        }

        WeaponEntryNet Raw(int i) => i switch
        {
            0 => _e0, 1 => _e1, 2 => _e2, 3 => _e3, 4 => _e4, 5 => _e5, 6 => _e6, _ => _e7,
        };

        void SetRaw(int i, WeaponEntryNet e)
        {
            switch (i)
            {
                case 0: _e0 = e; break; case 1: _e1 = e; break; case 2: _e2 = e; break; case 3: _e3 = e; break;
                case 4: _e4 = e; break; case 5: _e5 = e; break; case 6: _e6 = e; break; default: _e7 = e; break;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _count);
            if (serializer.IsReader && _count > Capacity) _count = Capacity;
            for (int i = 0; i < Capacity; i++)
            {
                var e = i < _count ? Raw(i) : default;
                if (i < _count) e.NetworkSerialize(serializer);
                if (serializer.IsReader) SetRaw(i, e);
            }
        }

        public bool Equals(LoadoutNet o)
        {
            if (_count != o._count) return false;
            for (int i = 0; i < _count; i++) if (!Raw(i).Equals(o.Raw(i))) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is LoadoutNet o && Equals(o);

        public override int GetHashCode()
        {
            var h = _count.GetHashCode();
            for (int i = 0; i < _count; i++) h = HashCode.Combine(h, Raw(i));
            return h;
        }
    }

    /// <summary>
    /// Quelle main tient la poignée, le canon, ou l'arme ailleurs (prise libre) (-1 = aucune), et l'ancre de la main
    /// de soutien (pose de l'arme dans son repère de prise) pour que tous les clients posent l'arme pareil.
    /// </summary>
    public struct GripNet : INetworkSerializable, IEquatable<GripNet>
    {
        sbyte _grip, _barrel, _free;
        bool _hasAnchor;
        Vector3 _anchorPos;
        Quaternion _anchorRot;

        public GripNet(HandSide? grip, HandSide? barrel) : this(grip, barrel, null, null) { }

        public GripNet(HandSide? grip, HandSide? barrel, HandSide? free, Pose? anchor)
        {
            _grip = Side(grip);
            _barrel = Side(barrel);
            _free = barrel.HasValue ? (sbyte)-1 : Side(free);
            _hasAnchor = anchor.HasValue;
            _anchorPos = anchor.HasValue ? anchor.Value.position : Vector3.zero;
            _anchorRot = anchor.HasValue ? anchor.Value.rotation : Quaternion.identity;
        }

        static sbyte Side(HandSide? h) => h.HasValue ? (sbyte)h.Value : (sbyte)-1;

        public static GripNet None => new GripNet(null, null);
        public static GripNet From(GripModel g) => new GripNet(g.GripHand, g.BarrelHand, g.FreeHand, g.Anchor);

        public HandSide? GripHand => _grip < 0 ? null : (HandSide)_grip;
        public HandSide? BarrelHand => _barrel < 0 ? null : (HandSide)_barrel;
        public HandSide? FreeHand => _free < 0 ? null : (HandSide)_free;
        /// <summary>Main de soutien : canon ou prise libre.</summary>
        public HandSide? SupportHand => BarrelHand ?? FreeHand;
        public Pose? Anchor => _hasAnchor ? new Pose(_anchorPos, _anchorRot) : null;
        public bool IsHeld => _grip >= 0 || _barrel >= 0 || _free >= 0;

        /// <summary>Cette main tient l'arme (n'importe quelle pièce).</summary>
        public bool Holds(HandSide side) => GripHand == side || BarrelHand == side || FreeHand == side;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _grip);
            serializer.SerializeValue(ref _barrel);
            serializer.SerializeValue(ref _free);
            serializer.SerializeValue(ref _hasAnchor);
            if (!_hasAnchor)
            {
                if (serializer.IsReader) { _anchorPos = Vector3.zero; _anchorRot = Quaternion.identity; }
                return;
            }
            serializer.SerializeValue(ref _anchorPos);
            serializer.SerializeValue(ref _anchorRot);
        }

        public bool Equals(GripNet o) =>
            _grip == o._grip && _barrel == o._barrel && _free == o._free && _hasAnchor == o._hasAnchor
            && (!_hasAnchor || (_anchorPos.Equals(o._anchorPos) && _anchorRot.Equals(o._anchorRot)));
        public override bool Equals(object obj) => obj is GripNet o && Equals(o);
        public override int GetHashCode() =>
            HashCode.Combine(_grip, _barrel, _free, _hasAnchor, _hasAnchor ? _anchorPos : Vector3.zero, _hasAnchor ? _anchorRot : Quaternion.identity);
    }

    /// <summary>Munitions des 4 armes. Écrit par l'hôte (autorité).</summary>
    public struct AmmoNet : INetworkSerializable, IEquatable<AmmoNet>
    {
        short _m0, _r0, _m1, _r1, _m2, _r2, _m3, _r3;

        public static AmmoNet Default
        {
            get
            {
                var a = new AmmoNet();
                foreach (var spec in WeaponCatalog.All) a = a.With(spec.Id, AmmoState.Full(spec));
                return a;
            }
        }

        public AmmoState Get(WeaponId id) => id switch
        {
            WeaponId.Pistol => new AmmoState(_m0, _r0), WeaponId.Rifle => new AmmoState(_m1, _r1),
            WeaponId.Shotgun => new AmmoState(_m2, _r2), _ => new AmmoState(_m3, _r3),
        };

        public AmmoNet With(WeaponId id, AmmoState s)
        {
            var a = this; short m = (short)s.Magazine, r = (short)s.Reserve;
            switch (id)
            {
                case WeaponId.Pistol: a._m0 = m; a._r0 = r; break;
                case WeaponId.Rifle: a._m1 = m; a._r1 = r; break;
                case WeaponId.Shotgun: a._m2 = m; a._r2 = r; break;
                default: a._m3 = m; a._r3 = r; break;
            }
            return a;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _m0); serializer.SerializeValue(ref _r0);
            serializer.SerializeValue(ref _m1); serializer.SerializeValue(ref _r1);
            serializer.SerializeValue(ref _m2); serializer.SerializeValue(ref _r2);
            serializer.SerializeValue(ref _m3); serializer.SerializeValue(ref _r3);
        }

        public bool Equals(AmmoNet o) =>
            _m0 == o._m0 && _r0 == o._r0 && _m1 == o._m1 && _r1 == o._r1 &&
            _m2 == o._m2 && _r2 == o._r2 && _m3 == o._m3 && _r3 == o._r3;
        public override bool Equals(object obj) => obj is AmmoNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_m0, _r0, _m1, _r1, _m2, _r2, _m3, _r3);
    }
}
