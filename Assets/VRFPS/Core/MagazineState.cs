namespace VRFPS.Core
{
    /// <summary>Un chargeur numéroté : il garde ses balles où qu'il soit (arme, plastron, main, sol).</summary>
    public sealed class MagazineState
    {
        public ItemId Id { get; }
        public AmmoType Type { get; }
        /// <summary>Balles d'un chargeur plein de ce type (catalogue).</summary>
        public int Capacity { get; }
        public int Rounds;
        public MagLocation Where;
        /// <summary>Arme qui le contient (si <see cref="Where"/> = InWeapon).</summary>
        public ItemId Weapon;
        /// <summary>Rang dans la poche (Chest) ou main (Hand, valeur de HandSide).</summary>
        public int Slot;

        public MagazineState(ItemId id, AmmoType type, int rounds)
        {
            Id = id;
            Type = type;
            Capacity = WeaponCatalog.MagazineCapacity(type);
            Rounds = rounds;
        }
    }

    /// <summary>État d'une arme : chargeur inséré (ou tube du fusil à pompe), cartouche chambrée, culasse bloquée.</summary>
    public sealed class ChamberState
    {
        public ItemId Weapon { get; }
        public WeaponId Model { get; }
        public ItemId Inserted;
        public int TubeRounds;
        public bool Chambered;
        public bool BoltLocked;
        /// <summary>Douille vide restée dans la chambre (arme à manœuvrer après chaque tir) : éjectée à la manœuvre.</summary>
        public bool Spent;
        /// <summary>Prête à tirer : balle chambrée, culasse fermée (une balle posée à la main culasse bloquée ne part pas).</summary>
        public bool ReadyToFire => Chambered && !BoltLocked;

        public ChamberState(ItemId weapon, WeaponId model)
        {
            Weapon = weapon;
            Model = model;
        }
    }

    /// <summary>Ce qu'une manœuvre a fait : balle éjectée (perdue) ou douille éjectée, nouvelle balle chambrée.</summary>
    public readonly struct RackResult
    {
        public readonly bool EjectedLive, EjectedSpent, Chambered;

        public RackResult(bool ejectedLive, bool ejectedSpent, bool chambered)
        {
            EjectedLive = ejectedLive;
            EjectedSpent = ejectedSpent;
            Chambered = chambered;
        }
    }
}
