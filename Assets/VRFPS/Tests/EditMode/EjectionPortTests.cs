using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Fenêtre d'éjection du fusil à pompe : la culasse recule avec la pompe et découvre la fenêtre par l'avant.</summary>
    public class EjectionPortTests
    {
        [Test]
        public void BoltCover_ClosedCoversWholePort() => Assert.AreEqual(1f, EjectionPort.BoltCover(0f, 0.05f));

        [Test]
        public void BoltCover_HalfPumped_PartlyOpen() => Assert.AreEqual(0.4f, EjectionPort.BoltCover(0.03f, 0.05f), 1e-5f);

        [Test]
        public void BoltCover_FullStroke_FullyOpen() => Assert.AreEqual(0f, EjectionPort.BoltCover(0.085f, 0.05f));

        [Test]
        public void BoltCover_NoPortOrNegativeTravel_Closed()
        {
            Assert.AreEqual(1f, EjectionPort.BoltCover(-0.01f, 0.05f));
            Assert.AreEqual(1f, EjectionPort.BoltCover(0.03f, 0f));
        }
    }
}
