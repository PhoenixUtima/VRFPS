using System.Linq;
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

        /// <summary>
        /// Garantit qu'un exemplaire de ce modèle est porté (la pompe est au râtelier) : sinon en range un dans un
        /// étui libre, en reposant au besoin une autre arme de la même catégorie (le fusil de précision d'abord,
        /// jamais celle en main). Propriétaire seulement.
        /// </summary>
        public static ItemId Carry(this PlayerLoadout l, WeaponId model)
        {
            var inv = l.Inventory;
            if (inv.FindModel(model) is ItemId carried) return carried;
            if (!inv.CanCarry(model))
            {
                bool longGun = WeaponCatalog.Get(model).LongGun;
                var spare = inv.All.Where(i => i != inv.InHand && WeaponCatalog.Get(inv.Get(i).Model).LongGun == longGun)
                    .OrderByDescending(i => inv.Get(i).Model == WeaponId.Sniper).FirstOrDefault();
                if (!spare.IsNone) inv.Remove(spare);
            }
            var state = WeaponState.CreateDefault(WeaponInventory.StarterItem(l.OwnerClientId, model), WeaponCatalog.Get(model));
            if (!inv.TryStore(state)) throw new AssertionException($"{model} : aucun étui libre");
            l.Publish();
            return state.Item;
        }

        /// <summary>Met en main le premier exemplaire de ce modèle (porté au besoin, voir <see cref="Carry"/>).</summary>
        public static bool Equip(this PlayerLoadout l, WeaponId model, HandSide hand) => l.Equip(l.Carry(model), hand);

        static ItemId Item(this LoadoutNet n, WeaponId model) =>
            n.FindModel(model) ?? throw new AssertionException($"aucun {model} dans l'état partagé");

        /// <summary>Met en main le premier exemplaire de ce modèle (null : mains vides).</summary>
        public static LoadoutNet WithInHand(this LoadoutNet n, WeaponId? model) =>
            n.WithInHandItem(model.HasValue ? n.Item(model.Value) : (ItemId?)null);

        public static LoadoutNet With(this LoadoutNet n, WeaponId model, WeaponSlotNet slot) => n.WithSlot(n.Item(model), slot);
        public static WeaponSlotNet Get(this LoadoutNet n, WeaponId model) => n.Get(n.Item(model));
        public static WeaponLocation? Location(this LoadoutNet n, WeaponId model) => n.Location(n.Item(model));

        static ItemId ItemOf(WeaponFiring f, WeaponId model) =>
            f.GetComponent<PlayerLoadout>().Loadout.Value.Item(model);

        public static void RequestFire(this WeaponFiring f, WeaponId model, Vector3 origin, Vector3 direction) =>
            f.RequestFire(ItemOf(f, model), origin, direction);

        public static WeaponState Get(this WeaponInventory inv, WeaponId model) =>
            inv.Get(inv.FindModel(model) ?? throw new AssertionException($"aucun {model} dans l'inventaire"));
        public static WeaponLocation Location(this WeaponInventory inv, WeaponId model) =>
            inv.Location(inv.FindModel(model) ?? throw new AssertionException($"aucun {model} dans l'inventaire"));

        /// <summary>Copie rangée du premier exemplaire de ce modèle (d'après l'état partagé du joueur).</summary>
        public static WeaponView ViewFor(this HolsterRig h, WeaponId model) =>
            h.ViewFor(h.GetComponent<PlayerLoadout>().Loadout.Value.Item(model));
    }
}
