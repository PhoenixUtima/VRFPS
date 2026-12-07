using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Net
{
    /// <summary>
    /// Douille dans une main : le modèle tenu, ou (main vide) la pose et la vitesse du dernier lâcher. Le passage de
    /// « tenue » à « vide » porte donc le lâcher dans la même valeur : les autres la voient partir comme chez le lanceur.
    /// </summary>
    public struct CasingHandNet : INetworkSerializable, IEquatable<CasingHandNet>
    {
        byte _held; // 0 = rien, sinon WeaponId + 1 (modèle de douille, son des rebonds)
        Vector3 _pos, _vel, _ang;
        Quaternion _rot;

        public static CasingHandNet Holding(WeaponId weapon) => new CasingHandNet { _held = (byte)((int)weapon + 1), _rot = Quaternion.identity };

        public static CasingHandNet Thrown(Pose pose, Vector3 velocity, Vector3 angular) =>
            new CasingHandNet { _pos = pose.position, _rot = pose.rotation, _vel = velocity, _ang = angular };

        public WeaponId? Held => _held == 0 ? null : (WeaponId)(_held - 1);
        public Pose ThrowPose => new Pose(_pos, _rot.Equals(default(Quaternion)) ? Quaternion.identity : _rot);
        public Vector3 Velocity => _vel;
        public Vector3 Angular => _ang;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _held);
            if (_held != 0)
            {
                if (serializer.IsReader) { _pos = _vel = _ang = Vector3.zero; _rot = Quaternion.identity; }
                return;
            }
            serializer.SerializeValue(ref _pos);
            serializer.SerializeValue(ref _rot);
            serializer.SerializeValue(ref _vel);
            serializer.SerializeValue(ref _ang);
        }

        public bool Equals(CasingHandNet o) =>
            _held == o._held && (_held != 0 || (_pos.Equals(o._pos) && _rot.Equals(o._rot) && _vel.Equals(o._vel) && _ang.Equals(o._ang)));
        public override bool Equals(object obj) => obj is CasingHandNet o && Equals(o);
        public override int GetHashCode() => _held != 0 ? _held : HashCode.Combine(_pos, _rot, _vel, _ang);
    }

    /// <summary>Douilles tenues par un joueur (une par main). Écrit par le propriétaire.</summary>
    public struct HeldCasingNet : INetworkSerializable, IEquatable<HeldCasingNet>
    {
        public CasingHandNet Left, Right;

        public CasingHandNet Hand(HandSide side) => side == HandSide.Left ? Left : Right;

        public HeldCasingNet With(HandSide side, CasingHandNet hand)
        {
            var r = this;
            if (side == HandSide.Left) r.Left = hand; else r.Right = hand;
            return r;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            Left.NetworkSerialize(serializer);
            Right.NetworkSerialize(serializer);
        }

        public bool Equals(HeldCasingNet o) => Left.Equals(o.Left) && Right.Equals(o.Right);
        public override bool Equals(object obj) => obj is HeldCasingNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Left, Right);
    }
}
