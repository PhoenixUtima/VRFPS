using System;
using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    public static class WeaponCatalog
    {
        /// <summary>Tous les viseurs se montent sur toutes les armes (choix de l'utilisateur).</summary>
        static readonly Optic[] AllOptics = { Optic.RedDot, Optic.Holo, Optic.Scope4x, Optic.Scope8x, Optic.NightVision, Optic.Thermal };

        /// <summary>SÉCU en premier cran du sélecteur A ; une arme démarre en coup par coup (WeaponState, FireControl).</summary>
        static readonly FireMode[] SafeSemi = { FireMode.Safe, FireMode.Semi };

        static readonly WeaponSpec[] Specs =
        {
            new WeaponSpec(WeaponId.Pistol, "Pistolet", false, 15, AmmoType.Pistol9, FeedKind.DetachableMag, 45, 400f, 1.6f,
                SafeSemi, 1, 25f, 0f,
                AllOptics, 0f, 0.02f, 0.01f),
            new WeaponSpec(WeaponId.Rifle, "Fusil d'assaut", true, 30, AmmoType.Rifle556, FeedKind.DetachableMag, 90, 700f, 2.2f,
                new[] { FireMode.Safe, FireMode.Semi, FireMode.Burst, FireMode.Auto }, 1, 30f, 0f,
                AllOptics, 0f, 0.18f, 0.08f),
            new WeaponSpec(WeaponId.Shotgun, "Fusil à pompe", true, 8, AmmoType.Shell12, FeedKind.TubeShells, 24, 70f, 2.8f,
                SafeSemi, 8, 12f, 4f,
                AllOptics, 0f, 0.12f, 0.05f),
            new WeaponSpec(WeaponId.Sniper, "Fusil de précision", true, 5, AmmoType.Sniper308, FeedKind.DetachableMag, 20, 40f, 2.5f,
                SafeSemi, 1, 75f, 0f, // tête : une balle ; ailleurs, même aux jambes : deux
                AllOptics, 0f, 0.20f, 0.06f),
        };

        public static IReadOnlyList<WeaponSpec> All => Specs;

        // Boucles simples : lues des dizaines de fois par image, LINQ y allouait à chaque appel.
        public static WeaponSpec Get(WeaponId id)
        {
            foreach (var s in Specs) if (s.Id == id) return s;
            throw new ArgumentOutOfRangeException(nameof(id));
        }

        /// <summary>Balles d'un chargeur plein (ou d'un tube) de ce type : celui de la première arme qui l'utilise.</summary>
        public static int MagazineCapacity(AmmoType type)
        {
            foreach (var s in Specs) if (s.Ammo == type) return s.MagazineSize;
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        /// <summary>Les mires (Optic.None) sont toujours compatibles.</summary>
        public static string OpticName(Optic o) => o switch
        {
            Optic.RedDot => "Point rouge",
            Optic.Holo => "Holo",
            Optic.Scope4x => "Lunette ×4",
            Optic.Scope8x => "Lunette ×8",
            Optic.NightVision => "Vision nocturne",
            Optic.Thermal => "Thermique",
            _ => "Mire",
        };

        public static bool IsCompatible(WeaponId id, Optic optic) =>
            optic == Optic.None || Get(id).CompatibleOptics.Contains(optic);
    }
}
