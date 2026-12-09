using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>Données immuables d'une arme. Positions de rail en mètres depuis l'arrière du rail.</summary>
    public sealed class WeaponSpec
    {
        public WeaponId Id { get; }
        public string DisplayName { get; }
        public bool LongGun { get; }
        public int MagazineSize { get; }
        public AmmoType Ammo { get; }
        public FeedKind Feed { get; }
        public int ReserveAmmo { get; }
        public float RoundsPerMinute { get; }
        public float ReloadSeconds { get; }
        public IReadOnlyList<FireMode> FireModes { get; }
        public int Pellets { get; }
        public float DamagePerPellet { get; }
        public float SpreadDeg { get; }
        public IReadOnlyList<Optic> CompatibleOptics { get; }
        public float RailMin { get; }
        public float RailMax { get; }
        public float RailDefault { get; }

        public float ShotInterval => 60f / RoundsPerMinute;

        /// <summary>
        /// Délai imposé entre deux tirs : la cadence, sauf pour les armes manœuvrées à la main (pompe, verrou), où la
        /// manœuvre fait la cadence (tir possible dès la cartouche rechambrée).
        /// </summary>
        public float CycleInterval => ActionRules.CyclesByHand(Id) ? 0f : ShotInterval;

        public WeaponSpec(WeaponId id, string displayName, bool longGun, int magazineSize, AmmoType ammo, FeedKind feed, int reserveAmmo,
            float roundsPerMinute, float reloadSeconds, FireMode[] fireModes, int pellets, float damagePerPellet,
            float spreadDeg, Optic[] compatibleOptics, float railMin, float railMax, float railDefault)
        {
            Id = id; DisplayName = displayName; LongGun = longGun; MagazineSize = magazineSize;
            Ammo = ammo; Feed = feed;
            ReserveAmmo = reserveAmmo; RoundsPerMinute = roundsPerMinute; ReloadSeconds = reloadSeconds;
            FireModes = fireModes; Pellets = pellets; DamagePerPellet = damagePerPellet; SpreadDeg = spreadDeg;
            CompatibleOptics = compatibleOptics; RailMin = railMin; RailMax = railMax; RailDefault = railDefault;
        }
    }
}
