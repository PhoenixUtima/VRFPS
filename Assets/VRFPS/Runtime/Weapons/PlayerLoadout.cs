using Unity.Netcode;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>État partagé des armes du joueur (complété en Task 8).</summary>
    public class PlayerLoadout : NetworkBehaviour
    {
        public readonly NetworkVariable<LoadoutNet> Loadout = new NetworkVariable<LoadoutNet>(
            LoadoutNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<GripNet> Grip = new NetworkVariable<GripNet>(
            GripNet.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<AmmoNet> Ammo = new NetworkVariable<AmmoNet>(
            AmmoNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    }
}
