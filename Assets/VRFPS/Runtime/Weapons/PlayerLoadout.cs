using System;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// État des armes du joueur. Le propriétaire tient le modèle complet (inventaires, prise) et publie
    /// l'état visible ; les munitions font foi côté hôte.
    /// </summary>
    public class PlayerLoadout : NetworkBehaviour
    {
        public readonly NetworkVariable<LoadoutNet> Loadout = new NetworkVariable<LoadoutNet>(
            LoadoutNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<GripNet> Grip = new NetworkVariable<GripNet>(
            GripNet.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<AmmoNet> Ammo = new NetworkVariable<AmmoNet>(
            AmmoNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Modèle local du propriétaire.</summary>
        public WeaponInventory Inventory { get; } = new WeaponInventory();
        public OpticInventory Optics { get; } = new OpticInventory();
        public GripModel GripModel { get; } = new GripModel();

        /// <summary>Arme en main d'après l'état partagé (valable chez tous les clients).</summary>
        public WeaponId? InHand => Loadout.Value.InHandWeapon;

        public event Action Changed;

        public override void OnNetworkSpawn()
        {
            Loadout.OnValueChanged += OnAnyChanged;
            Grip.OnValueChanged += OnAnyChanged;
            Ammo.OnValueChanged += OnAmmoChanged;
        }

        public override void OnNetworkDespawn()
        {
            Loadout.OnValueChanged -= OnAnyChanged;
            Grip.OnValueChanged -= OnAnyChanged;
            Ammo.OnValueChanged -= OnAmmoChanged;
        }

        void OnAnyChanged<T>(T _, T __) => Changed?.Invoke();

        void OnAmmoChanged(AmmoNet _, AmmoNet now)
        {
            AdoptServerAmmo();
            Changed?.Invoke();
        }

        /// <summary>Propriétaire : reprend les munitions de l'hôte (qui font foi) dans le modèle local.</summary>
        public void AdoptServerAmmo()
        {
            if (!IsOwner) return;
            var now = Ammo.Value;
            foreach (var spec in WeaponCatalog.All)
                Inventory.Get(spec.Id).Ammo = now.Get(spec.Id);
        }

        /// <summary>Propriétaire : sort une arme de l'inventaire dans cette main (par la poignée).</summary>
        public bool Equip(WeaponId id, HandSide hand)
        {
            if (!IsOwner || !Inventory.TryTake(id, out _)) return false;
            GripModel.ForceGrip(hand);
            Publish();
            return true;
        }

        /// <summary>Propriétaire : range l'arme en main.</summary>
        public void Stow()
        {
            if (!IsOwner) return;
            Inventory.Stow();
            GripModel.Clear();
            Publish();
        }

        /// <summary>Propriétaire : publie l'état local (arme en main, viseurs, modes, prise).</summary>
        public void Publish()
        {
            if (!IsOwner) return;
            Loadout.Value = LoadoutNet.FromInventory(Inventory);
            Grip.Value = GripNet.From(GripModel);
        }
    }
}
