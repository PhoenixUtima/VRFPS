using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class PierceRulesTests
    {
        [Test]
        public void OnlyThinSoftWallsLetBulletsThrough()
        {
            Assert.AreEqual(ThinStuff.Plaster, PierceRules.Of(CityMat.PlasterGrey, new Vector3(0.16f, 2.75f, 5f)));
            Assert.AreEqual(ThinStuff.None, PierceRules.Of(CityMat.PlasterGrey, new Vector3(0.25f, 3f, 5f)), "mur porteur");
            Assert.AreEqual(ThinStuff.Sheet, PierceRules.Of(CityMat.MetalRust, new Vector3(6f, 2.3f, 0.08f)));
            Assert.AreEqual(ThinStuff.None, PierceRules.Of(CityMat.MetalWhite, new Vector3(1.32f, 0.64f, 1.72f)), "moteur");
            Assert.AreEqual(ThinStuff.Wood, PierceRules.Of(CityMat.Wood, Vector3.one));
            foreach (var m in new[] { CityMat.Concrete, CityMat.Brick, CityMat.Sandbag, CityMat.Bark, CityMat.Dark }) Assert.AreEqual(ThinStuff.None, PierceRules.Of(m, new Vector3(3f, 2f, 0.1f)));
        }

        [Test]
        public void ThicknessAndCartridgeCount()
        {
            float Left(AmmoType a, float path) => PierceRules.Left(ThinStuff.Plaster, 0.16f, path, a);
            Assert.Greater(Left(AmmoType.Sniper308, 0.16f), Left(AmmoType.Rifle556, 0.16f));
            Assert.Greater(Left(AmmoType.Rifle556, 0.16f), Left(AmmoType.Pistol9, 0.16f));
            Assert.Greater(Left(AmmoType.Rifle556, 0.16f), Left(AmmoType.Rifle556, 0.3f), "de biais");
            Assert.Less(Left(AmmoType.Rifle556, 3f), PierceRules.Least, "dans la longueur, elle y reste");
            Assert.AreEqual(0.65f, PierceRules.Left(0.65f, AmmoType.Rifle556), 0.001f, "comme avant pour les fusils d'assaut");
            Assert.AreEqual(0f, PierceRules.Left(0f, AmmoType.Sniper308));
        }
    }
}
