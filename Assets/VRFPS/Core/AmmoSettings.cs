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
        public GameMode Mode = GameMode.Real;

        /// <summary>Chargeurs au plastron au départ, en plus de celui inséré dans l'arme (mode réel).</summary>
        public int PistolMags = 2, RifleMags = 3, SniperMags = 3;

        /// <summary>Cartouches de fusil à pompe sur la cartouchière au départ.</summary>
        public int StartShells = 8;

        /// <summary>Chargeurs de ce type au départ. Créatif : un par type (infini). Cartouches : voir StartShells.</summary>
        public int StartMags(AmmoType type)
        {
            if (type == AmmoType.Shell12) return 0;
            if (Mode == GameMode.Creative) return 1;
            int n = type switch
            {
                AmmoType.Pistol9 => PistolMags,
                AmmoType.Rifle556 => RifleMags,
                AmmoType.Sniper308 => SniperMags,
                _ => 0,
            };
            return Math.Max(0, n);
        }
    }
}
