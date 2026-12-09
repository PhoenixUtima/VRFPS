using System.Linq;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Session;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Viseurs au sol d'un joueur (R3). Propriétaire : lâcher un viseur tenu, ramasser les siens (prise prédite).
    /// Hôte : fait apparaître le viseur, garde au plus <see cref="GroundLimit"/> viseurs au sol par joueur (le plus
    /// ancien posé disparaît), sert le premier ramassage et refuse celui d'un autre joueur.
    /// </summary>
    public class OpticDrops : NetworkBehaviour
    {
        /// <summary>Portée de la main pour ramasser un viseur au sol (surface de sa boîte).</summary>
        public const float GrabReach = 0.05f;
        /// <summary>Vitesse de lancer bornée par l'hôte (main mal suivie, client truqué).</summary>
        public const float MaxThrowSpeed = 8f;
        const float MaxSpin = 20f;

        public DroppedOptic DroppedPrefab;

        RailMount _rail;
        PlayerLoadout _loadout;

        /// <summary>Hôte : viseurs au sol par joueur (réglage « Viseurs détachés »).</summary>
        public static int GroundLimit => SessionSettings.CurrentValues.Get(SettingId.DetachedOptics);

        void Awake()
        {
            _rail = GetComponent<RailMount>();
            _loadout = GetComponent<PlayerLoadout>();
        }

        /// <summary>Propriétaire : le viseur tenu tombe, à cette pose, avec cette vitesse.</summary>
        public void Drop(Optic type, Pose pose, Vector3 velocity, Vector3 angular)
        {
            if (!IsOwner || type == Optic.None) return;
            DropRpc((byte)type, pose.position, pose.rotation, velocity, angular);
        }

        [Rpc(SendTo.Server)]
        void DropRpc(byte type, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId || !DroppedPrefab) return;
            if (type == (byte)Optic.None || type >= System.Enum.GetValues(typeof(Optic)).Length) return;
            var d = Instantiate(DroppedPrefab, position, rotation);
            d.Init((Optic)type, OwnerClientId, Vector3.ClampMagnitude(velocity, MaxThrowSpeed), Vector3.ClampMagnitude(angular, MaxSpin));
            d.NetworkObject.Spawn(true);
            var mine = DroppedOptic.On(NetworkManager).Where(o => o.OwnerPlayer == OwnerClientId)
                .OrderBy(o => o.DroppedOrder).ToList();
            for (int i = 0; i < mine.Count - GroundLimit; i++) mine[i].NetworkObject.Despawn(true);
        }

        /// <summary>Propriétaire : son viseur au sol le plus proche de la paume, à portée, ou null.</summary>
        public DroppedOptic Nearest(Vector3 palm)
        {
            DroppedOptic best = null;
            float bestD = GrabReach;
            foreach (var o in DroppedOptic.On(NetworkManager))
            {
                if (o.OwnerPlayer != OwnerClientId) continue;
                float d = o.Distance(palm);
                if (d <= bestD) { best = o; bestD = d; }
            }
            return best;
        }

        /// <summary>Prise de la chaîne (<see cref="GrabOrder.DroppedOptic"/>).</summary>
        public bool TryPickUp(HandSide hand, Vector3 palm)
        {
            var o = Nearest(palm);
            if (!o || !PickUp(o, hand)) return false;
            Haptics.Pulse(hand, 0.3f, 0.03f);
            return true;
        }

        /// <summary>
        /// Propriétaire : ramasse un de ses viseurs au sol (la main doit être libre) ; il est tenu tout de suite, la
        /// copie se cache, l'hôte confirme (<see cref="ClaimRpc"/>).
        /// </summary>
        public bool PickUp(DroppedOptic optic, HandSide hand)
        {
            if (!IsOwner || !optic || !optic.IsSpawned || optic.OwnerPlayer != OwnerClientId || !_rail) return false;
            if (_rail.Busy(hand) || (_loadout && _loadout.GripModel.PartOf(hand) != GripPart.None)) return false;
            _rail.BeginCarry(hand, optic.Type);
            optic.Hide();
            _pending[(int)hand] = optic.NetworkObjectId;
            ClaimRpc(optic.NetworkObjectId);
            return true;
        }

        readonly ulong[] _pending = new ulong[2];

        /// <summary>Hôte : le viseur disparaît du sol s'il est encore là et au demandeur ; sinon refus.</summary>
        [Rpc(SendTo.Server)]
        void ClaimRpc(ulong networkObjectId, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            DroppedOptic o = null;
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no))
                o = no.GetComponent<DroppedOptic>();
            if (!o || o.OwnerPlayer != OwnerClientId)
            {
                ClaimRefusedRpc(networkObjectId);
                return;
            }
            no.Despawn(true);
        }

        /// <summary>Propriétaire : ramassage refusé — la main qui le tenait se vide, la copie réapparaît si elle existe.</summary>
        [Rpc(SendTo.Owner)]
        void ClaimRefusedRpc(ulong networkObjectId)
        {
            for (int h = 0; h < 2; h++)
                if (_pending[h] == networkObjectId)
                {
                    _pending[h] = 0;
                    _rail.CancelCarry((HandSide)h);
                }
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no)
                && no.TryGetComponent<DroppedOptic>(out var o)) o.Show();
        }
    }
}
