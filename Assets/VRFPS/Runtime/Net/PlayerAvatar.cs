using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Net
{
    /// <summary>
    /// Représentation réseau du joueur : tête et mains. Chez le propriétaire, elles suivent le rig XR local ;
    /// leurs NetworkTransform (autorité propriétaire) les diffusent aux autres.
    /// </summary>
    public class PlayerAvatar : NetworkBehaviour
    {
        public Transform Head;
        public Transform LeftHand;
        public Transform RightHand;
        /// <summary>Repère de prise de chaque main (enfant de la main) : avant = direction du tir, haut = dessus de l'arme.</summary>
        public Transform LeftGrip;
        public Transform RightGrip;

        /// <summary>
        /// Rotation de la pose « grip » OpenXR vers le repère de prise. La pose grip a son avant dans l'axe du poing
        /// fermé (vertical quand on tient une crosse) : on la bascule de 90° pour que l'avant suive le canon.
        /// </summary>
        public static readonly Vector3 GripEuler = new Vector3(90f, 0f, 0f);

        public static PlayerAvatar Local { get; private set; }

        static readonly List<PlayerAvatar> s_all = new List<PlayerAvatar>();
        public static ReadList<PlayerAvatar> All => s_all;
        readonly NetworkVariable<byte> _spot = new NetworkVariable<byte>();
        /// <summary>Sa place à l'apparition, donnée par l'hôte (<see cref="SpawnSpots"/>).</summary>
        public int Spot => _spot.Value;

        PlayerInputs _inputs;

        public Transform Hand(HandSide side) => side == HandSide.Left ? LeftHand : RightHand;
        public Transform GripFrame(HandSide side) => (side == HandSide.Left ? LeftGrip : RightGrip) ?? Hand(side);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                _spot.Value = (byte)SpawnSpots.FirstFree(i => s_all.Exists(a => a && a.NetworkManager == NetworkManager && a.Spot == i));
            s_all.Add(this);
            BodyNoise.Attach(this);
            if (IsOwner) { Combat.Rescuer.Attach(this); Combat.PlaceMarks.Attach(this); Combat.HeartBeat.Attach(this); UI.WristGauge.Attach(this); Desktop.HeadsetLook.Attach(this); Shop.MatchEarnings.Attach(this); }
            if (!IsOwner)
            {
                var legs = GetComponent<PlayerBody>();
                FootstepSound.Attach(gameObject, () => legs.Feet);
                return;
            }
            Local = this;
            _inputs = FindAnyObjectByType<PlayerInputs>();
        }

        public override void OnNetworkDespawn()
        {
            s_all.Remove(this);
            if (Local == this) Local = null;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || _inputs == null) return;
            Copy(_inputs.Head, Head);
            Copy(_inputs.Hand(HandSide.Left), LeftHand);
            Copy(_inputs.Hand(HandSide.Right), RightHand);
        }

        static void Copy(Transform from, Transform to)
        {
            if (from && to) to.SetPositionAndRotation(from.position, from.rotation);
        }
    }
}
