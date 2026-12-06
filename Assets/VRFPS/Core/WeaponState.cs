namespace VRFPS.Core
{
    /// <summary>État d'une arme du joueur, conservé quand elle est rangée.</summary>
    public sealed class WeaponState
    {
        public WeaponId Id { get; }
        public AmmoState Ammo;
        public FireMode Mode;
        public Optic Optic;
        public float RailPos;

        public WeaponState(WeaponId id) { Id = id; }

        public static WeaponState CreateDefault(WeaponSpec spec) => new WeaponState(spec.Id)
        {
            Ammo = AmmoState.Full(spec),
            Mode = spec.FireModes[0],
            Optic = DefaultOptic(spec.Id),
            RailPos = spec.RailDefault,
        };

        public static Optic DefaultOptic(WeaponId id) => id switch
        {
            WeaponId.Rifle => Optic.RedDot,
            WeaponId.Shotgun => Optic.Holo,
            WeaponId.Sniper => Optic.Scope8x,
            _ => Optic.None,
        };
    }
}
