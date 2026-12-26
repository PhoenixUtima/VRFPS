namespace VRFPS.Core
{
    /// <summary>État d'une arme du joueur (un exemplaire, désigné par son numéro), conservé quand elle est rangée.</summary>
    public sealed class WeaponState
    {
        /// <summary>Numéro unique de cet exemplaire.</summary>
        public ItemId Item { get; }
        /// <summary>Modèle (catalogue, prefab, sons).</summary>
        public WeaponId Model { get; }
        public AmmoState Ammo;
        public FireMode Mode;
        public Optic Optic;
        public float RailPos;
        /// <summary>Silencieux vissé au bout du canon (en plus du viseur).</summary>
        public bool Suppressed;
        /// <summary>Lampe ou laser sur le côté du garde-main (<see cref="Optic.None"/> : rien), et s'il est allumé.</summary>
        public Optic Side;
        public bool Lit;
        /// <summary>Volet de la fenêtre d'éjection ouvert : elle a tiré, ou sa culasse a été tirée.</summary>
        public bool PortOpen;

        public WeaponState(ItemId item, WeaponId model) { Item = item; Model = model; }

        public static WeaponState CreateDefault(ItemId item, WeaponSpec spec) => new WeaponState(item, spec.Id)
        {
            Ammo = new AmmoState(spec.MagazineSize - 1, true, 0), // vue provisoire avant le premier miroir
            Mode = FireMode.Semi,
            Optic = DefaultOptic(spec.Id),
            RailPos = spec.RailDefault,
        };

        public static Optic DefaultOptic(WeaponId id) => id switch
        {
            WeaponId.Rifle => Optic.RedDot,
            WeaponId.Shotgun => Optic.Holo,
            WeaponId.Sniper => Optic.Scope8x,
            WeaponId.Dmr => Optic.Scope4x,
            _ => Optic.None,
        };
    }
}
