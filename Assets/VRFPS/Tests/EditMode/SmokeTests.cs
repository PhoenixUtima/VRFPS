using NUnit.Framework;

namespace VRFPS.Tests
{
    public class SmokeTests
    {
        [Test]
        public void Core_Assembly_Loads()
        {
            Assert.AreEqual("VRFPS.Core", typeof(VRFPS.Core.WeaponId).Assembly.GetName().Name);
        }
    }
}
