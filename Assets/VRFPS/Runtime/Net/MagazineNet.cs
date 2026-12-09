using System;
using Unity.Netcode;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>Un chargeur vu par tous : numéro, type, balles, emplacement (arme, poche, main, sol).</summary>
    public struct MagazineNet : INetworkSerializable, IEquatable<MagazineNet>
    {
        ItemId _id, _weapon;
        byte _type, _rounds, _where, _slot;

        public ItemId Id => _id;

        public static MagazineNet From(MagazineState m) => new MagazineNet
        {
            _id = m.Id, _weapon = m.Weapon, _type = (byte)m.Type, _rounds = (byte)m.Rounds,
            _where = (byte)m.Where, _slot = (byte)m.Slot,
        };

        public MagazineState ToState() => new MagazineState(_id, (AmmoType)_type, _rounds)
        {
            Where = (MagLocation)_where, Weapon = _weapon, Slot = _slot,
        };

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            NetIds.Serialize(s, ref _id);
            NetIds.Serialize(s, ref _weapon);
            s.SerializeValue(ref _type);
            s.SerializeValue(ref _rounds);
            s.SerializeValue(ref _where);
            s.SerializeValue(ref _slot);
        }

        public bool Equals(MagazineNet o) => _id == o._id && _weapon == o._weapon && _type == o._type
            && _rounds == o._rounds && _where == o._where && _slot == o._slot;
        public override bool Equals(object obj) => obj is MagazineNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_id, _weapon, _type, _rounds, _where, _slot);
    }

    /// <summary>État d'une arme vu par tous : chargeur inséré ou tube, chambre, culasse bloquée, douille en chambre.</summary>
    public struct ChamberNet : INetworkSerializable, IEquatable<ChamberNet>
    {
        const byte ChamberedBit = 1, BoltLockedBit = 2, SpentBit = 4;

        ItemId _weapon, _inserted;
        byte _model, _tube, _flags;

        public ItemId Weapon => _weapon;

        public static ChamberNet From(ChamberState c) => new ChamberNet
        {
            _weapon = c.Weapon, _inserted = c.Inserted, _model = (byte)c.Model, _tube = (byte)c.TubeRounds,
            _flags = (byte)((c.Chambered ? ChamberedBit : 0) | (c.BoltLocked ? BoltLockedBit : 0) | (c.Spent ? SpentBit : 0)),
        };

        public ChamberState ToState() => new ChamberState(_weapon, (WeaponId)_model)
        {
            Inserted = _inserted, TubeRounds = _tube,
            Chambered = (_flags & ChamberedBit) != 0, BoltLocked = (_flags & BoltLockedBit) != 0,
            Spent = (_flags & SpentBit) != 0,
        };

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            NetIds.Serialize(s, ref _weapon);
            NetIds.Serialize(s, ref _inserted);
            s.SerializeValue(ref _model);
            s.SerializeValue(ref _tube);
            s.SerializeValue(ref _flags);
        }

        public bool Equals(ChamberNet o) => _weapon == o._weapon && _inserted == o._inserted && _model == o._model
            && _tube == o._tube && _flags == o._flags;
        public override bool Equals(object obj) => obj is ChamberNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_weapon, _inserted, _model, _tube, _flags);
    }
}
