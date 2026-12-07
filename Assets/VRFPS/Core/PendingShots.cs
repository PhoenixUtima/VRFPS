using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>
    /// Chez le propriétaire : tirs prédits que l'hôte n'a pas encore traités, par numéro de tir croissant. Chaque
    /// miroir reconstruit depuis l'hôte les rejoue ; l'hôte publie le dernier numéro traité (accepté ou refusé), et
    /// tout ce qui est en dessous est oublié.
    /// </summary>
    public sealed class PendingShots
    {
        readonly List<(uint seq, ItemId weapon)> _shots = new List<(uint, ItemId)>();

        public int Count => _shots.Count;

        public void Add(uint seq, ItemId weapon) => _shots.Add((seq, weapon));

        /// <summary>L'hôte a traité tous les tirs jusqu'à <paramref name="ackedSeq"/> inclus.</summary>
        public void Ack(uint ackedSeq) => _shots.RemoveAll(s => s.seq <= ackedSeq);

        /// <summary>Rejoue les tirs restants sur un miroir qui vient d'être reconstruit.</summary>
        public void Replay(MagazineLedger mirror)
        {
            foreach (var s in _shots) mirror.ConsumeShot(s.weapon);
        }
    }
}
