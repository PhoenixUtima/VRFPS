using Unity.Netcode;
using UnityEngine;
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
        public GameObject HeadVisual;

        public static PlayerAvatar Local { get; private set; }

        PlayerInputs _inputs;

        public Transform Hand(HandSide side) => side == HandSide.Left ? LeftHand : RightHand;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            Local = this;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (HeadVisual) HeadVisual.SetActive(false); // on ne voit pas sa propre tête
        }

        public override void OnNetworkDespawn()
        {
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
