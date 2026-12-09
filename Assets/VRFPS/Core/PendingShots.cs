using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>Opération prédite chez le propriétaire : tir, ou manœuvre (culasse, arrêtoir).</summary>
    public enum PendingOp : byte { Shot, Rack, LockOpen, ReleaseLock }

    /// <summary>
    /// Chez le propriétaire : tirs et manœuvres prédits que l'hôte n'a pas encore traités, par numéro de tir croissant. Chaque
    /// miroir reconstruit depuis l'hôte les rejoue ; l'hôte publie le dernier numéro traité (accepté ou refusé), et
    /// tout ce qui est en dessous est oublié.
    /// </summary>
    public sealed class PendingShots
    {
        readonly List<(uint seq, ItemId weapon, PendingOp op)> _shots = new List<(uint, ItemId, PendingOp)>();

        public int Count => _shots.Count;

        public void Add(uint seq, ItemId weapon, PendingOp op = PendingOp.Shot) => _shots.Add((seq, weapon, op));

        /// <summary>L'hôte a traité tous les tirs jusqu'à <paramref name="ackedSeq"/> inclus.</summary>
        public void Ack(uint ackedSeq) => _shots.RemoveAll(s => s.seq <= ackedSeq);

        /// <summary>Rejoue les tirs restants sur un miroir qui vient d'être reconstruit.</summary>
        public void Replay(MagazineLedger mirror)
        {
            foreach (var s in _shots) Apply(mirror, s.weapon, s.op);
        }

        /// <summary>Joue une opération sur un registre (prédiction, puis rejeu).</summary>
        public static void Apply(MagazineLedger ledger, ItemId weapon, PendingOp op)
        {
            switch (op)
            {
                case PendingOp.Shot: ledger.ConsumeShot(weapon); break;
                case PendingOp.Rack: ledger.Rack(weapon); break;
                case PendingOp.LockOpen: ledger.LockOpen(weapon); break;
                case PendingOp.ReleaseLock: ledger.ReleaseLock(weapon); break;
            }
        }
    }
}
