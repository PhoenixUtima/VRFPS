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

    /// <summary>Arme en main + emplacement et état visible des 4 armes. Écrit par le propriétaire.</summary>
    public struct LoadoutNet : INetworkSerializable, IEquatable<LoadoutNet>
    {
        public const byte NoWeapon = 255;
        byte _inHand;
        WeaponSlotNet _s0, _s1, _s2, _s3;
        byte _l0, _l1, _l2, _l3;

        public WeaponId? InHandWeapon => _inHand == NoWeapon ? null : (WeaponId)_inHand;

        public WeaponLocation Location(WeaponId id) => (WeaponLocation)(id switch
        {
            WeaponId.Pistol => _l0, WeaponId.Rifle => _l1, WeaponId.Shotgun => _l2, _ => _l3,
        });

        public LoadoutNet WithLocation(WeaponId id, WeaponLocation loc)
        {
            var l = this;
            switch (id)
            {
                case WeaponId.Pistol: l._l0 = (byte)loc; break;
                case WeaponId.Rifle: l._l1 = (byte)loc; break;
                case WeaponId.Shotgun: l._l2 = (byte)loc; break;
                default: l._l3 = (byte)loc; break;
            }
            return l;
        }

        public static LoadoutNet Default => FromInventory(new WeaponInventory());

        public static LoadoutNet FromInventory(WeaponInventory inv)
        {
            var l = new LoadoutNet { _inHand = inv.InHandModel.HasValue ? (byte)inv.InHandModel.Value : NoWeapon };
            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
                l = l.With(id, WeaponSlotNet.From(inv.Get(id))).WithLocation(id, inv.Location(id));
            return l;
        }

        /// <summary>Met cette arme en main (l'arme tenue avant passe en réserve). Pour les tests et l'état initial.</summary>
        public LoadoutNet WithInHand(WeaponId? id)
        {
            var l = this;
            if (l.InHandWeapon is WeaponId prev) l = l.WithLocation(prev, WeaponLocation.Reserve);
            l._inHand = id.HasValue ? (byte)id.Value : NoWeapon;
            if (id.HasValue) l = l.WithLocation(id.Value, WeaponLocation.Hand);
            return l;
        }

        public WeaponSlotNet Get(WeaponId id) => id switch
        {
            WeaponId.Pistol => _s0, WeaponId.Rifle => _s1, WeaponId.Shotgun => _s2, _ => _s3,
        };

        public LoadoutNet With(WeaponId id, WeaponSlotNet slot)
        {
            var l = this;
            switch (id)
            {
                case WeaponId.Pistol: l._s0 = slot; break;
                case WeaponId.Rifle: l._s1 = slot; break;
                case WeaponId.Shotgun: l._s2 = slot; break;
                default: l._s3 = slot; break;
            }
            return l;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _inHand);
            _s0.NetworkSerialize(serializer); _s1.NetworkSerialize(serializer);
            _s2.NetworkSerialize(serializer); _s3.NetworkSerialize(serializer);
            serializer.SerializeValue(ref _l0); serializer.SerializeValue(ref _l1);
            serializer.SerializeValue(ref _l2); serializer.SerializeValue(ref _l3);
        }

        public bool Equals(LoadoutNet o) =>
            _inHand == o._inHand && _s0.Equals(o._s0) && _s1.Equals(o._s1) && _s2.Equals(o._s2) && _s3.Equals(o._s3)
            && _l0 == o._l0 && _l1 == o._l1 && _l2 == o._l2 && _l3 == o._l3;
        public override bool Equals(object obj) => obj is LoadoutNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_inHand, _s0, _s1, _s2, _s3, _l0 | _l1 << 8 | _l2 << 16 | _l3 << 24);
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
