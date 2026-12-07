using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Range
{
    /// <summary>
    /// Bac à munitions posé sur l'établi : une main qui plonge dedans remplit chargeurs et réserves de toutes
    /// les armes de ce joueur (en attendant le rechargement manuel). Détecté par l'hôte, une fois par geste.
    /// </summary>
    public class AmmoCrate : NetworkBehaviour
    {
        /// <summary>Demi-dimensions de la zone de prise, au-dessus du bac (origine = fond du bac).</summary>
        /// <summary>Demi-tailles de la zone, au-dessus du bac (un peu plus large que lui).</summary>
        public static readonly Vector3 Reach = new Vector3(0.22f, 0.15f, 0.15f);
        /// <summary>Bas de la zone au-dessus du dessus de l'établi : main posée à côté ou dessous = rien.</summary>
        public const float ReachBottom = 0.02f;
        static readonly HandSide[] Sides = { HandSide.Left, HandSide.Right };
        public const float ReleaseMargin = 0.08f;

        /// <summary>Nombre de remplissages faits par l'hôte (tests, diagnostic).</summary>
        public int Refills { get; private set; }

        readonly System.Collections.Generic.HashSet<ulong> _inside = new System.Collections.Generic.HashSet<ulong>();

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (!player) continue;
                var avatar = player.GetComponent<PlayerAvatar>();
                var loadout = player.GetComponent<PlayerLoadout>();
                if (!avatar || !loadout) continue;
                bool inReach = false, nearby = false;
                foreach (HandSide side in Sides)
                {
                    var hand = avatar.Hand(side);
                    if (!hand) continue;
                    inReach |= Inside(hand.position, 0f);
                    nearby |= Inside(hand.position, ReleaseMargin);
                }
                if (inReach && _inside.Add(client.ClientId))
                {
                    loadout.Ammo.Value = AmmoNet.Default;
                    Refills++;
                    RefilledRpc(RpcTarget.Single(client.ClientId, RpcTargetUse.Temp));
                }
                else if (!nearby) _inside.Remove(client.ClientId);
            }
        }

        bool Inside(Vector3 world, float margin)
        {
            var l = transform.InverseTransformPoint(world) - new Vector3(0f, ReachBottom + Reach.y, 0f);
            return Mathf.Abs(l.x) <= Reach.x + margin && Mathf.Abs(l.y) <= Reach.y + margin && Mathf.Abs(l.z) <= Reach.z + margin;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void RefilledRpc(RpcParams _ = default)
        {
            Haptics.Pulse(HandSide.Left, 0.4f, 0.06f);
            Haptics.Pulse(HandSide.Right, 0.4f, 0.06f);
        }
    }
}
