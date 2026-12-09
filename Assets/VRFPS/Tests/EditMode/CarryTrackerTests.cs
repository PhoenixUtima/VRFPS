using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Hôte : armes portées par un joueur, avec un délai de grâce (le lâcher et l'état partagé arrivent dans n'importe quel ordre).</summary>
    public class CarryTrackerTests
    {
        static readonly ItemId A = WeaponInventory.StarterItem(1, WeaponId.Rifle);

        [Test]
        public void CarriedNow_True()
        {
            var t = new CarryTracker();
            t.Observe(new[] { A }, 10f);
            Assert.IsTrue(t.Carried(A, 100f));
        }

        [Test]
        public void RecentlyCarried_StillAccepted()
        {
            var t = new CarryTracker();
            t.Observe(new[] { A }, 10f);
            t.Observe(new ItemId[0], 10f);
            Assert.IsTrue(t.Carried(A, 11.9f));
        }

        [Test]
        public void GoneLongAgo_False()
        {
            var t = new CarryTracker();
            t.Observe(new[] { A }, 10f);
            t.Observe(new ItemId[0], 10f);
            Assert.IsFalse(t.Carried(A, 12.1f));
        }

        [Test]
        public void NeverCarried_False() => Assert.IsFalse(new CarryTracker().Carried(A, 0f));

        [Test]
        public void Forget_RemovesImmediately()
        {
            var t = new CarryTracker();
            t.Observe(new[] { A }, 10f);
            t.Forget(A);
            Assert.IsFalse(t.Carried(A, 10f));
        }
    }
}
