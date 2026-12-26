using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>Viseur monté, position sur le rail et mode de tir d'une arme.</summary>
    public struct WeaponSlotNet : INetworkSerializable, IEquatable<WeaponSlotNet>
    {
        byte _optic; float _railPos; byte _mode; bool _suppressed; byte _side; bool _lit; bool _portOpen;

        public WeaponSlotNet(Optic optic, float railPos, FireMode mode, bool suppressed = false, Optic side = Optic.None, bool lit = false, bool portOpen = false)
        { _optic = (byte)optic; _railPos = railPos; _mode = (byte)mode; _suppressed = suppressed; _side = (byte)side; _lit = lit; _portOpen = portOpen; }

        public Optic Optic => (Optic)_optic;
        public float RailPos => _railPos;
        public FireMode Mode => (FireMode)_mode;
        public bool Suppressed => _suppressed;
        public Optic Side => (Optic)_side;
        public bool Lit => _lit;
        public bool PortOpen => _portOpen;

        public static WeaponSlotNet From(WeaponState s) => new WeaponSlotNet(s.Optic, s.RailPos, s.Mode, s.Suppressed, s.Side, s.Lit, s.PortOpen);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _optic);
            serializer.SerializeValue(ref _railPos);
            serializer.SerializeValue(ref _mode);
            serializer.SerializeValue(ref _suppressed);
            serializer.SerializeValue(ref _side);
            serializer.SerializeValue(ref _lit);
            serializer.SerializeValue(ref _portOpen);
        }

        public bool Equals(WeaponSlotNet o) => _optic == o._optic && _railPos.Equals(o._railPos) && _mode == o._mode && _suppressed == o._suppressed && _side == o._side && _lit == o._lit && _portOpen == o._portOpen;
        public override bool Equals(object obj) => obj is WeaponSlotNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_optic, _railPos, _mode, _suppressed, _side, _lit, _portOpen);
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

        /// <summary>Arme dont cette main est la main principale, ou null.</summary>
        public ItemId? InHand(HandSide hand)
        {
            var at = WeaponInventory.HandLocation(hand);
            for (int i = 0; i < _count; i++) if (Raw(i).Location == at) return Raw(i).Item;
            return null;
        }

        public bool IsHeld(ItemId item) => Location(item) is WeaponLocation l && WeaponInventory.IsHand(l);

        public bool HoldsModel(WeaponId model)
        {
            for (int i = 0; i < _count; i++) if (Raw(i).Model == model && WeaponInventory.IsHand(Raw(i).Location)) return true;
            return false;
        }

        /// <summary>L'arme tenue s'il n'y en a qu'une, sinon null (code qui ne connaît qu'une arme en main).</summary>
        public ItemId? Sole
        {
            get
            {
                var l = InHand(HandSide.Left);
                var r = InHand(HandSide.Right);
                return l.HasValue == r.HasValue ? null : l ?? r;
            }
        }

        public bool TryFind(ItemId item, out WeaponEntryNet entry)
        {
            int i = IndexOf(item);
            entry = i >= 0 ? Raw(i) : default;
            return i >= 0;
        }

        /// <summary>Emplacement de cette arme, ou null si le joueur ne la porte pas.</summary>
        public WeaponLocation? Location(ItemId item) => TryFind(item, out var e) ? e.Location : (WeaponLocation?)null;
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

        /// <summary>
        /// Met cette arme dans cette main (null : vide la main) ; l'arme qui occupait cette main va dans l'étui libéré
        /// s'il l'accepte, sinon dans un étui libre (aucun : rien ne change). L'autre main garde son arme. Un numéro
        /// inconnu ne change rien.
        /// </summary>
        public LoadoutNet WithHand(ItemId? item, HandSide hand)
        {
            if (item.HasValue && IndexOf(item.Value) < 0) return this;
            var at = WeaponInventory.HandLocation(hand);
            var vacated = item.HasValue ? Raw(IndexOf(item.Value)).Location : (WeaponLocation?)null;
            var l = item.HasValue ? WithLocation(item.Value, at) : this;
            for (int i = 0; i < l._count; i++)
            {
                var e = l.Raw(i);
                if (e.Location != at || (item.HasValue && e.Item == item.Value)) continue;
                var to = l.FreeHolster(e.Model, vacated);
                if (!to.HasValue) return this;
                l.SetRaw(i, e.WithLocation(to.Value));
            }
            return l;
        }

        WeaponLocation? FreeHolster(WeaponId model, WeaponLocation? preferred)
        {
            var self = this;
            bool Free(WeaponLocation h)
            {
                if (!WeaponInventory.Accepts(h, model)) return false;
                for (int i = 0; i < self._count; i++) if (self.Raw(i).Location == h) return false;
                return true;
            }
            if (preferred.HasValue && WeaponInventory.IsHolster(preferred.Value) && Free(preferred.Value)) return preferred;
            foreach (var h in new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh })
                if (Free(h)) return h;
            return null;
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

    /// <summary>Réglages de la partie : un octet par réglage dans l'ordre de <see cref="SettingId"/>, bornés à la lecture.</summary>
    public struct SessionSettingsNet : INetworkSerializable, IEquatable<SessionSettingsNet>
    {
        SessionValues _values;

        public SessionSettingsNet(SessionValues values) => _values = values;

        public SessionValues Values => _values;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            if (s.IsReader)
            {
                var raw = new byte[SessionValues.Count];
                for (int i = 0; i < raw.Length; i++) s.SerializeValue(ref raw[i]);
                _values = SessionValues.FromRaw(id => raw[(int)id]);
            }
            else
            {
                for (int i = 0; i < SessionValues.Count; i++)
                {
                    byte b = (byte)_values.Get((SettingId)i);
                    s.SerializeValue(ref b);
                }
            }
        }

        public bool Equals(SessionSettingsNet o) => _values == o._values;
        public override bool Equals(object obj) => obj is SessionSettingsNet o && Equals(o);
        public override int GetHashCode() => _values.GetHashCode();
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
            _free = free.HasValue && free != barrel && free != grip ? Side(free) : (sbyte)-1;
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
        /// <summary>Main de soutien qui porte : prise libre, sinon canon.</summary>
        public HandSide? SupportHand => FreeHand ?? BarrelHand;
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

    /// <summary>
    /// Prises des armes tenues, chacune rangée sous sa main principale (poignée, sinon soutien) — la même main que
    /// l'emplacement HandLeft / HandRight de l'arme dans <see cref="LoadoutNet"/>.
    /// </summary>
    public struct HandsNet : INetworkSerializable, IEquatable<HandsNet>
    {
        GripNet _left, _right;

        public static HandsNet None => new HandsNet { _left = GripNet.None, _right = GripNet.None };

        public static HandsNet From(HeldWeapons held)
        {
            var n = None;
            foreach (var item in held.Items)
                if (held.PrincipalHand(item) is HandSide p) n = n.With(p, GripNet.From(held.For(item)));
            return n;
        }

        /// <summary>Prise de l'arme dont cette main est la main principale (None : aucune).</summary>
        public GripNet For(HandSide principal) => principal == HandSide.Left ? _left : _right;

        public HandsNet With(HandSide principal, GripNet grip)
        {
            var n = this;
            if (principal == HandSide.Left) n._left = grip;
            else n._right = grip;
            return n;
        }

        /// <summary>Cette main tient une arme (n'importe laquelle, n'importe quelle pièce).</summary>
        public bool Holds(HandSide hand) => _left.Holds(hand) || _right.Holds(hand);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _left);
            serializer.SerializeValue(ref _right);
        }

        public bool Equals(HandsNet o) => _left.Equals(o._left) && _right.Equals(o._right);
        public override bool Equals(object obj) => obj is HandsNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_left, _right);
    }
}
