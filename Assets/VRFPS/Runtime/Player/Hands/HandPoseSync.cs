using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Player.Hands
{
    /// <summary>Flexion des deux mains quantifiée sur 6 octets (pouce, index, prise ; gauche puis droite).</summary>
    public struct HandFlexNet : INetworkSerializable, IEquatable<HandFlexNet>
    {
        byte _lt, _li, _lg, _lc, _rt, _ri, _rg, _rc;

        public static HandFlexNet From(HandFlex left, HandFlex right) => new HandFlexNet
        {
            _lt = HandPoseInput.Quantize(left.Thumb), _li = HandPoseInput.Quantize(left.Index), _lg = HandPoseInput.Quantize(left.Grip),
            _rt = HandPoseInput.Quantize(right.Thumb), _ri = HandPoseInput.Quantize(right.Index), _rg = HandPoseInput.Quantize(right.Grip),
            _lc = HandPoseInput.Quantize(left.Touch), _rc = HandPoseInput.Quantize(right.Touch),
        };

        public HandFlex Get(HandSide side) => side == HandSide.Left
            ? new HandFlex(HandPoseInput.Dequantize(_lt), HandPoseInput.Dequantize(_li), HandPoseInput.Dequantize(_lg), HandPoseInput.Dequantize(_lc))
            : new HandFlex(HandPoseInput.Dequantize(_rt), HandPoseInput.Dequantize(_ri), HandPoseInput.Dequantize(_rg), HandPoseInput.Dequantize(_rc));

        /// <summary>Vrai si l'une des valeurs a changé assez pour valoir un envoi.</summary>
        public static bool Significant(HandFlexNet last, HandFlexNet now) =>
            HandPoseInput.ShouldSend(last._lt, now._lt) || HandPoseInput.ShouldSend(last._li, now._li) ||
            HandPoseInput.ShouldSend(last._lg, now._lg) || HandPoseInput.ShouldSend(last._rt, now._rt) ||
            HandPoseInput.ShouldSend(last._ri, now._ri) || HandPoseInput.ShouldSend(last._rg, now._rg) ||
            last._lc != now._lc || last._rc != now._rc;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref _lt); serializer.SerializeValue(ref _li); serializer.SerializeValue(ref _lg);
            serializer.SerializeValue(ref _rt); serializer.SerializeValue(ref _ri); serializer.SerializeValue(ref _rg);
            serializer.SerializeValue(ref _lc); serializer.SerializeValue(ref _rc);
        }

        public bool Equals(HandFlexNet o) =>
            _lt == o._lt && _li == o._li && _lg == o._lg && _lc == o._lc && _rt == o._rt && _ri == o._ri && _rg == o._rg && _rc == o._rc;
        public override bool Equals(object obj) => obj is HandFlexNet o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(_lt, _li, _lg, _lc, _rt, _ri, _rg, _rc);
    }

    /// <summary>
    /// Synchronise la flexion des doigts : le propriétaire lit ses manettes et publie au plus 20 fois par seconde,
    /// seulement quand une valeur change assez ; les autres joueurs lisent la valeur reçue.
    /// </summary>
    public class HandPoseSync : NetworkBehaviour
    {
        public const float SendInterval = 0.05f;

        public readonly NetworkVariable<HandFlexNet> Flex = new NetworkVariable<HandFlexNet>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerInputs _inputs;
        readonly HandFlex[] _local = new HandFlex[2];
        float _nextSend;

        /// <summary>Flexion à afficher : locale chez le propriétaire, reçue chez les autres.</summary>
        public HandFlex Get(HandSide side) => !IsSpawned || IsOwner ? _local[(int)side] : Flex.Value.Get(side);

        /// <summary>Propriétaire : impose une flexion (tests, entrées simulées). Remplacée par les manettes si elles existent.</summary>
        public void SetLocal(HandSide side, HandFlex flex) => _local[(int)side] = flex;

        public override void OnNetworkSpawn()
        {
            if (IsOwner) _inputs = FindAnyObjectByType<PlayerInputs>();
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            if (_inputs)
            {
                for (int i = 0; i < 2; i++)
                {
                    var h = (HandSide)i;
                    _local[i] = HandPoseInput.FromController(_inputs.GripValue(h), _inputs.TriggerValue(h),
                        _inputs.ThumbTouched(h), _inputs.HasThumbTouch(h), _inputs.TriggerTouched(h));
                }
            }
            if (Time.unscaledTime < _nextSend) return;
            var now = HandFlexNet.From(_local[0], _local[1]);
            if (!HandFlexNet.Significant(Flex.Value, now)) return;
            Flex.Value = now;
            _nextSend = Time.unscaledTime + SendInterval;
        }
    }
}
