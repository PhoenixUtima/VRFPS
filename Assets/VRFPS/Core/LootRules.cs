using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    public enum LootKind : byte { Weapon, Magazine, Shells, Optic, Rounds, Grenade, Care, Planks }

    /// <summary>Un objet à trouver : sorte, et modèle (arme, munition ou viseur selon la sorte).</summary>
    public readonly struct LootItem
    {
        public readonly LootKind Kind;
        public readonly byte What;
        public LootItem(LootKind kind, byte what) { Kind = kind; What = what; }
        public static LootItem Of(WeaponId w) => new LootItem(LootKind.Weapon, (byte)w);
        public static LootItem Of(Optic o) => new LootItem(LootKind.Optic, (byte)o);
        public static LootItem Of(AmmoType a) => a == AmmoType.Shell12 ? new LootItem(LootKind.Shells, (byte)a) : new LootItem(LootKind.Magazine, (byte)a);

        public static LootItem Of(GrenadeKind g) => new LootItem(LootKind.Grenade, (byte)g);

        public static LootItem Of(CareKind c) => new LootItem(LootKind.Care, (byte)c);

        public static LootItem PlankPile => new LootItem(LootKind.Planks, 0);

        /// <summary>Boîte ouverte de cartouches à l'unité.</summary>
        public static LootItem Box(AmmoType round) => new LootItem(LootKind.Rounds, (byte)round);

        public string Name
        {
            get
            {
                switch (Kind)
                {
                    case LootKind.Weapon: return WeaponCatalog.Get((WeaponId)What).DisplayName;
                    case LootKind.Shells: return "Cartouches";
                    case LootKind.Rounds: return "Boîte de cartouches";
                    case LootKind.Grenade: return GrenadeRules.Name((GrenadeKind)What);
                    case LootKind.Planks: return "Planches";
                    case LootKind.Care: return CareRules.Name((CareKind)What);
                    case LootKind.Magazine: return WeaponCatalog.MagazineName((AmmoType)What);
                    default: return OpticRules.PlaceOf((Optic)What) == MountPlace.Rail ? "Viseur" : WeaponCatalog.OpticName((Optic)What);
                }
            }
        }
    }

    /// <summary>Quoi et combien : armes à l'intérieur, le reste réparti sur toute la carte (calculs purs).</summary>
    public static class LootRules
    {
        public const int Grid = 6, Indoor = 24;
        /// <summary>Un objet pris revient (s), si aucun joueur n'est à moins de <see cref="Alone"/> (m).</summary>
        public const float BackAfter = 75f, Alone = 12f;
        public const int ShellsPerBox = 8;

        /// <summary>Survie : le cercle d'armes du centre. Un objet pris y revient vite : chacun a le choix.</summary>
        public const float ArmoryRadius = 4.2f, ArmoryBack = 1.5f, ArmoryStand = 1.7f;

        /// <summary>Ce qu'on y trouve, dans l'ordre du cercle : chaque arme a ses munitions à côté.</summary>
        public static readonly LootItem[] Armory =
        {
            LootItem.Of(WeaponId.Rifle), LootItem.Of(AmmoType.Rifle556), LootItem.Of(Optic.RedDot), LootItem.Of(WeaponId.Shotgun), LootItem.Of(AmmoType.Shell12), LootItem.Of(Optic.Holo),
            LootItem.Of(WeaponId.Sniper), LootItem.Of(AmmoType.Sniper308), LootItem.Of(Optic.Scope4x), LootItem.Of(WeaponId.Smg), LootItem.Of(AmmoType.Smg9), LootItem.Of(Optic.Suppressor), LootItem.Of(Optic.Flashlight), LootItem.Of(Optic.Laser), LootItem.Of(AmmoType.Pistol9),
            LootItem.Of(GrenadeKind.Frag), LootItem.Of(GrenadeKind.Smoke), LootItem.PlankPile, LootItem.Of(CareKind.Bandage), LootItem.Of(CareKind.Plate), // les planches loin des armes : deux longues caisses côte à côte se toucheraient
        };

        /// <summary>Voitures où une arme attend sur la banquette : une sur trois, six au plus.</summary>
        public const float CarShare = 0.34f;
        public const int CarsMax = 6;

        /// <summary>Armes à poser dans une ville de tant d'étages (toutes maisons réunies).</summary>
        public static int Weapons(int floors) => Mathf.Clamp(Mathf.RoundToInt(floors * 0.4f), 14, 40);

        /// <summary>Paquet mélangé de <paramref name="count"/> objets aux proportions de <paramref name="shares"/> : jamais de longue série sans rien d'utile.</summary>
        static List<LootItem> Deck(int count, CityRandom rng, params (LootItem item, int share)[] shares)
        {
            var round = new List<LootItem>();
            foreach (var (item, share) in shares) for (int i = 0; i < share; i++) round.Add(item);
            var deck = new List<LootItem>(count);
            while (deck.Count < count)
            {
                rng.Shuffle(round);
                for (int i = 0; i < round.Count && deck.Count < count; i++) deck.Add(round[i]);
            }
            return deck;
        }

        public static List<LootItem> WeaponDeck(int count, CityRandom rng) => Deck(count, rng,
            (LootItem.Of(WeaponId.Rifle), 5), (LootItem.Of(WeaponId.Shotgun), 4), (LootItem.Of(WeaponId.Sniper), 2), (LootItem.Of(WeaponId.Pistol), 2), (LootItem.Of(WeaponId.Smg), 4));

        /// <summary>Cartouches dans une boîte neuve.</summary>
        public static int BoxRounds(AmmoType round) => round == AmmoType.Sniper308 ? 12 : 30;

        /// <summary>Boîtes, et chargeurs qui traînent sur les meubles, dans une ville de tant d'étages.</summary>
        public static int Boxes(int floors) => Mathf.Clamp(Mathf.RoundToInt(floors * 0.3f), 10, 26);
        public static int Litter(int floors) => Mathf.Clamp(Mathf.RoundToInt(floors * 0.8f), 18, 60);

        public static List<LootItem> BoxDeck(int count, CityRandom rng) => Deck(count, rng,
            (LootItem.Box(AmmoType.Rifle556), 4), (LootItem.Box(AmmoType.Pistol9), 4), (LootItem.Box(AmmoType.Sniper308), 1));

        public static List<LootItem> LitterDeck(int count, CityRandom rng) => Deck(count, rng,
            (LootItem.Of(AmmoType.Rifle556), 5), (LootItem.Of(AmmoType.Pistol9), 4), (LootItem.Of(AmmoType.Smg9), 3), (LootItem.Of(AmmoType.Sniper308), 1), (LootItem.Of(AmmoType.RifleShort), 1),
            (LootItem.Of(AmmoType.RifleDrum), 1));

        /// <summary>Balles d'un chargeur laissé là : un sur trois est vide, les autres sont entamés, jamais pleins.</summary>
        public static int LeftIn(AmmoType magazine, CityRandom rng)
        {
            int whole = WeaponCatalog.MagazineCapacity(magazine);
            return rng.Range(0f, 1f) < 0.34f ? 0 : Mathf.Clamp(Mathf.RoundToInt(rng.Range(0.1f, 0.8f) * whole), 1, whole - 1);
        }

        public static List<LootItem> OtherDeck(int count, CityRandom rng) => Deck(count, rng,
            (LootItem.Of(AmmoType.Rifle556), 5), (LootItem.Of(AmmoType.Shell12), 4), (LootItem.Of(AmmoType.Pistol9), 4), (LootItem.Of(AmmoType.Sniper308), 2),
            (LootItem.Of(Optic.RedDot), 1), (LootItem.Of(Optic.Holo), 1), (LootItem.Of(Optic.Scope4x), 1), (LootItem.Of(Optic.Scope8x), 1),
            (LootItem.Of(Optic.NightVision), 1), (LootItem.Of(Optic.Thermal), 1), (LootItem.Of(Optic.Suppressor), 2), (LootItem.Of(Optic.Flashlight), 2), (LootItem.Of(Optic.Laser), 2),
            (LootItem.Of(AmmoType.Smg9), 3), (LootItem.Of(AmmoType.RifleShort), 1), (LootItem.Of(AmmoType.RifleDrum), 2),
            (LootItem.Of(GrenadeKind.Frag), 4), (LootItem.Of(GrenadeKind.Smoke), 3), (LootItem.Of(GrenadeKind.Molotov), 3), (LootItem.Of(GrenadeKind.Flash), 3), (LootItem.Of(GrenadeKind.Impact), 2),
            (LootItem.Of(CareKind.Bandage), 5), (LootItem.Of(CareKind.Plate), 4), (LootItem.PlankPile, 6));
    }
}
