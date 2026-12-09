using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Tirs prédits par le propriétaire que l'hôte n'a pas encore traités : rejoués sur chaque miroir reconstruit,
    /// oubliés dès que l'hôte publie un numéro de tir traité au moins égal (accepté ou refusé).
    /// </summary>
    public class PendingShotsTests
    {
        static readonly ItemId Rifle = MagazineLedgerTests.W(WeaponId.Rifle);

        [Test]
        public void Replay_ReappliesShotsNotYetAcked()
        {
            var pending = new PendingShots();
            pending.Add(1, Rifle); pending.Add(2, Rifle); pending.Add(3, Rifle);
            var rebuilt = MagazineLedgerTests.New();
            rebuilt.ConsumeShot(Rifle);          // l'hôte a traité le tir 1
            pending.Ack(1);
            pending.Replay(rebuilt);
            Assert.AreEqual(2, pending.Count);
            Assert.AreEqual(26, rebuilt.LoadedRounds(Rifle), "29 − tir 1 (hôte) − tirs 2 et 3 (rejoués)");
            Assert.IsTrue(rebuilt.Chamber(Rifle).Chambered);
        }

        /// <summary>Manœuvres prédites (bug mineur : culasse et arrêtoir attendaient l'hôte) : rejouées dans l'ordre avec les tirs.</summary>
        [Test]
        public void Replay_ManeuversInOrder_WithShots()
        {
            var pending = new PendingShots();
            pending.Add(1, Rifle, PendingOp.LockOpen);   // balle chambrée éjectée, culasse bloquée
            pending.Add(2, Rifle, PendingOp.ReleaseLock); // reprend une balle
            pending.Add(3, Rifle);                        // tir
            pending.Add(4, Rifle, PendingOp.Rack);        // balle rechambrée par le tir éjectée, balle suivante
            var rebuilt = MagazineLedgerTests.New();
            pending.Replay(rebuilt);
            Assert.AreEqual(26, rebuilt.LoadedRounds(Rifle), "29 − reprise − tir − rack");
            Assert.IsTrue(rebuilt.Chamber(Rifle).Chambered);
            Assert.IsFalse(rebuilt.Chamber(Rifle).Spent);
            Assert.IsFalse(rebuilt.Chamber(Rifle).BoltLocked);
        }

        [Test]
        public void Ack_ForgetsEveryShotUpToTheNumber_AcceptedOrRefused()
        {
            var pending = new PendingShots();
            pending.Add(4, Rifle); pending.Add(5, Rifle); pending.Add(9, Rifle);
            pending.Ack(5);
            Assert.AreEqual(1, pending.Count);
            pending.Ack(9);
            Assert.AreEqual(0, pending.Count);
        }

        [Test]
        public void Replay_StopsAtEmptyChamber()
        {
            var pending = new PendingShots();
            pending.Add(1, Rifle); pending.Add(2, Rifle);
            var rebuilt = MagazineLedgerTests.New();
            rebuilt.ForceState(Rifle, 0, true);
            pending.Replay(rebuilt);
            Assert.IsFalse(rebuilt.Chamber(Rifle).Chambered);
            Assert.IsTrue(rebuilt.Chamber(Rifle).BoltLocked);
        }
    }
}
