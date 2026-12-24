using System;

namespace VRFPS.Core
{
    /// <summary>
    /// Réglages des munitions fixés par l'hôte (les mêmes pour tous les joueurs) : mode et dotation de départ.
    /// Modifiables dans l'inspecteur en attendant le menu ; rejoindront SessionSettings à l'étape 6.
    /// </summary>
    [Serializable]
    public sealed class AmmoSettings
    {
        /// <summary>Chargeurs au plus par poche du plastron, donc dotation de départ maximale par type.</summary>
        public const int MaxMagsPerType = 5;

        /// <summary>Chargeurs au sol au plus par joueur : au-delà, le plus ancien disparaît.</summary>
        public const int MaxDroppedPerPlayer = 12;

        public GameMode Mode = GameMode.Real;

        /// <summary>Chargeurs au plastron au départ, en plus de celui inséré dans l'arme (mode réel).</summary>
        public int PistolMags = 2, RifleMags = 3, SniperMags = 3, SmgMags = 2;

        /// <summary>Cartouches de fusil à pompe sur la cartouchière au départ.</summary>
        public int StartShells = 8;

        /// <summary>Sort des chargeurs lâchés au sol.</summary>
        public DroppedMagRule DroppedMags = DroppedMagRule.Stay;

        /// <summary>Délai avant disparition (règle <see cref="DroppedMagRule.VanishAfter"/>), en secondes.</summary>
        public float DroppedVanishSeconds = 60f;

        /// <summary>Copie indépendante (chaque ledger d'hôte a la sienne).</summary>
        public AmmoSettings Clone() => (AmmoSettings)MemberwiseClone();

        /// <summary>Reprend tous les réglages de <paramref name="o"/> (le ledger garde sa propre instance).</summary>
        public void CopyFrom(AmmoSettings o)
        {
            Mode = o.Mode; PistolMags = o.PistolMags; RifleMags = o.RifleMags; SniperMags = o.SniperMags; SmgMags = o.SmgMags;
            StartShells = o.StartShells; DroppedMags = o.DroppedMags; DroppedVanishSeconds = o.DroppedVanishSeconds;
        }

        /// <summary>Chargeurs de ce type au départ (0 à <see cref="MaxMagsPerType"/>). Créatif : un par type (infini). Cartouches : voir StartShells.</summary>
        public int StartMags(AmmoType type)
        {
            if (type == AmmoType.Shell12) return 0;
            if (Mode == GameMode.Creative) return 1;
            int n = type switch
            {
                AmmoType.Pistol9 => PistolMags,
                AmmoType.Rifle556 => RifleMags,
                AmmoType.Sniper308 => SniperMags,
                AmmoType.Smg9 => SmgMags, // petit chargeur et tambour : à trouver
                _ => 0,
            };
            return Math.Min(MaxMagsPerType, Math.Max(0, n));
        }
    }
}
