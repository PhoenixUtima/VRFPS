using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Raccourcis « par modèle » pour les tests : le code de jeu désigne chaque arme par son numéro (ItemId),
    /// les tests visent le premier exemplaire d'un modèle.
    /// </summary>
    public static class ModelShortcuts
    {
        public static ItemId Item(this PlayerLoadout l, WeaponId model) =>
            l.Inventory.FindModel(model) ?? throw new AssertionException($"aucun {model} dans l'inventaire");

        public static bool Equip(this PlayerLoadout l, WeaponId model, HandSide hand) => l.Equip(l.Item(model), hand);

        static ItemId Item(this LoadoutNet n, WeaponId model) =>
            n.FindModel(model) ?? throw new AssertionException($"aucun {model} dans l'état partagé");

        /// <summary>Met en main le premier exemplaire de ce modèle (null : mains vides).</summary>
        public static LoadoutNet WithInHand(this LoadoutNet n, WeaponId? model) =>
            n.WithInHandItem(model.HasValue ? n.Item(model.Value) : (ItemId?)null);

        public static LoadoutNet With(this LoadoutNet n, WeaponId model, WeaponSlotNet slot) => n.WithSlot(n.Item(model), slot);
        public static WeaponSlotNet Get(this LoadoutNet n, WeaponId model) => n.Get(n.Item(model));
        public static WeaponLocation Location(this LoadoutNet n, WeaponId model) => n.Location(n.Item(model));

        static ItemId ItemOf(WeaponFiring f, WeaponId model) =>
            f.GetComponent<PlayerLoadout>().Loadout.Value.Item(model);

        public static void RequestFire(this WeaponFiring f, WeaponId model, Vector3 origin, Vector3 direction) =>
            f.RequestFire(ItemOf(f, model), origin, direction);

        public static void RequestReload(this WeaponFiring f, WeaponId model) => f.RequestReload(ItemOf(f, model));

        /// <summary>Copie rangée du premier exemplaire de ce modèle (d'après l'état partagé du joueur).</summary>
        public static WeaponView ViewFor(this HolsterRig h, WeaponId model) =>
            h.ViewFor(h.GetComponent<PlayerLoadout>().Loadout.Value.Item(model));
    }
}
