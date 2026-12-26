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
            new WeaponSpec(WeaponId.Smg, "Pistolet-mitrailleur", true, 32, AmmoType.Smg9, FeedKind.DetachableMag, 96, 850f, 2.0f,
                new[] { FireMode.Safe, FireMode.Semi, FireMode.Auto }, 1, 20f, 0f,
                AllOptics, 0f, 0.14f, 0.05f),
            // Variantes du fusil : une autre façon de jouer, pas une meilleure arme (mêmes chargeurs que le fusil d'assaut).
            new WeaponSpec(WeaponId.Dmr, "Fusil semi-automatique", true, 30, AmmoType.Rifle556, FeedKind.DetachableMag, 60, 240f, 2.4f,
                SafeSemi, 1, 42f, 0f,
                AllOptics, 0f, 0.18f, 0.08f),
            new WeaponSpec(WeaponId.Carbine, "Carabine courte", true, 30, AmmoType.Rifle556, FeedKind.DetachableMag, 90, 780f, 2.1f,
                new[] { FireMode.Safe, FireMode.Semi, FireMode.Auto }, 1, 26f, 0f,
                AllOptics, 0f, 0.16f, 0.06f),
        };

        /// <summary>Même famille que le fusil d'assaut (culasse, chargeurs, sons) ; les autres sont leur propre famille.</summary>
        public static WeaponId Family(this WeaponId id) => id == WeaponId.Dmr || id == WeaponId.Carbine ? WeaponId.Rifle : id;

        public static IReadOnlyList<WeaponSpec> All => Specs;

        // Boucles simples : lues des dizaines de fois par image, LINQ y allouait à chaque appel.
        public static WeaponSpec Get(WeaponId id)
        {
            foreach (var s in Specs) if (s.Id == id) return s;
            throw new ArgumentOutOfRangeException(nameof(id));
        }

        /// <summary>Balles du petit chargeur et du tambour du fusil d'assaut.</summary>
        public const int ShortRounds = 10, DrumRounds = 60;

        static readonly AmmoType[] RifleMags = { AmmoType.Rifle556, AmmoType.RifleShort, AmmoType.RifleDrum };
        static readonly Dictionary<WeaponId, AmmoType[]> OneMag = Specs.ToDictionary(s => s.Id, s => new[] { s.Ammo });

        /// <summary>Chargeurs qui vont dans cette arme, le sien d'abord.</summary>
        public static IReadOnlyList<AmmoType> MagazinesFor(WeaponId id) => id.Family() == WeaponId.Rifle ? RifleMags : OneMag[id];

        public static bool Accepts(WeaponId id, AmmoType magazine)
        {
            var all = MagazinesFor(id);
            for (int i = 0; i < all.Count; i++) if (all[i] == magazine) return true;
            return false;
        }

        /// <summary>Deux chargeurs qui vont dans une même arme.</summary>
        public static bool SameWell(AmmoType a, AmmoType b) => a == b || (Accepts(WeaponId.Rifle, a) && Accepts(WeaponId.Rifle, b));

        /// <summary>La cartouche que contient ce chargeur.</summary>
        public static AmmoType RoundOf(AmmoType magazine) => magazine switch
        {
            AmmoType.Smg9 => AmmoType.Pistol9,
            AmmoType.RifleShort => AmmoType.Rifle556,
            AmmoType.RifleDrum => AmmoType.Rifle556,
            _ => magazine,
        };

        public static string MagazineName(AmmoType type) => type switch
        {
            AmmoType.Pistol9 => "Chargeur de pistolet",
            AmmoType.Rifle556 => "Chargeur de fusil d'assaut",
            AmmoType.RifleShort => "Petit chargeur de fusil d'assaut",
            AmmoType.RifleDrum => "Tambour de fusil d'assaut",
            AmmoType.Smg9 => "Chargeur de mitraillette",
            AmmoType.Shell12 => "Cartouches",
            _ => "Chargeur de précision",
        };

        /// <summary>Balles d'un chargeur plein (ou d'un tube) de ce type : celui de la première arme qui l'utilise.</summary>
        public static int MagazineCapacity(AmmoType type)
        {
            if (type == AmmoType.RifleShort) return ShortRounds;
            if (type == AmmoType.RifleDrum) return DrumRounds;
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
            Optic.Suppressor => "Silencieux",
            Optic.Flashlight => "Lampe",
            Optic.Laser => "Laser",
            _ => "Mire",
        };

        /// <summary>Le fusil à pompe n'a pas de silencieux.</summary>
        public static bool CanSuppress(WeaponId id) => id != WeaponId.Shotgun;

        /// <summary>Part de la distance d'écoute des bots, et du recul, avec un silencieux.</summary>
        public const float SuppressedHearing = 0.25f, SuppressedRecoil = 0.8f;

        public static bool IsCompatible(WeaponId id, Optic optic) =>
            optic == Optic.None || (optic == Optic.Suppressor && CanSuppress(id)) || OpticRules.PlaceOf(optic) == MountPlace.Side || Get(id).CompatibleOptics.Contains(optic);
    }
}
