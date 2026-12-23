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
        public const float ReleaseMargin = 0.08f;

        /// <summary>Nombre de remplissages faits par l'hôte (tests, diagnostic).</summary>
        public int Refills { get; private set; }

        readonly System.Collections.Generic.HashSet<ulong> _inside = new System.Collections.Generic.HashSet<ulong>();

        readonly System.Collections.Generic.List<Transform> _copies = new System.Collections.Generic.List<Transform>();

        /// <summary>Même bac à un autre endroit (abris de la ville) ; l'objet réseau reste unique, chaque machine fait la même copie.</summary>
        public void AddCopy(Pose at)
        {
            var copy = new GameObject(name + " (copie)").transform;
            copy.SetParent(transform.parent, false);
            copy.SetPositionAndRotation(at.position, at.rotation);
            foreach (Transform part in transform) Instantiate(part.gameObject, copy).name = part.name;
            if (TryGetComponent<BoxCollider>(out var box))
            {
                var mine = copy.gameObject.AddComponent<BoxCollider>();
                mine.center = box.center;
                mine.size = box.size;
            }
            _copies.Add(copy);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var client = clients[i];
                var player = client.PlayerObject;
                if (!player) continue;
                var avatar = player.GetComponent<PlayerAvatar>();
                var mags = player.GetComponent<PlayerMagazines>();
                if (!avatar || !mags) continue;
                bool inReach = false, nearby = false;
                foreach (HandSide side in BothHands.Sides)
                {
                    var hand = avatar.Hand(side);
                    if (!hand) continue;
                    inReach |= Inside(hand.position, 0f);
                    nearby |= Inside(hand.position, ReleaseMargin);
                }
                if (inReach && _inside.Add(client.ClientId))
                {
                    mags.ServerRefillAll();
                    Refills++;
                    RefilledRpc(RpcTarget.Single(client.ClientId, RpcTargetUse.Temp));
                }
                else if (!nearby) _inside.Remove(client.ClientId);
            }
        }

        bool Inside(Vector3 world, float margin)
        {
            if (Inside(transform, world, margin)) return true;
            for (int i = 0; i < _copies.Count; i++) if (Inside(_copies[i], world, margin)) return true;
            return false;
        }

        static bool Inside(Transform crate, Vector3 world, float margin)
        {
            var l = crate.InverseTransformPoint(world) - new Vector3(0f, ReachBottom + Reach.y, 0f);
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
