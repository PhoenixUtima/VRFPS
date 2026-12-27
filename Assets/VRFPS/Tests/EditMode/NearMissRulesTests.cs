using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class NearMissRulesTests
    {
        static readonly Vector3 Eye = new Vector3(0f, 1.7f, 20f);

        [Test]
        public void OnlyWhatPassesCloseCracks_FromItsSide()
        {
            Vector3 A(float x) => new Vector3(x, 1.7f, 0f);
            Vector3 B(float x) => new Vector3(x, 1.7f, 60f);
            Assert.Greater(NearMissRules.Pass(A(0.1f), B(0.1f), Eye, out var at), 0.9f);
            Assert.AreEqual(NearMissRules.Aside, at.x, 0.01f, "à droite, hors de la tête");
            Assert.Greater(NearMissRules.Pass(A(0.1f), B(0.1f), Eye, out _), NearMissRules.Pass(A(-1.5f), B(-1.5f), Eye, out at));
            Assert.Less(at.x, -1f, "à gauche");
            Assert.AreEqual(0f, NearMissRules.Pass(A(3f), B(3f), Eye, out _));
            Assert.AreEqual(0f, NearMissRules.Pass(A(0f), new Vector3(0f, 1.7f, 12f), Eye, out _), "arrêtée avant");
            Assert.AreEqual(0f, NearMissRules.Pass(A(0f), new Vector3(0f, 1.4f, 20f), Eye, out _), "reçue");
            Assert.AreEqual(0f, NearMissRules.Pass(new Vector3(0.5f, 1.7f, 18f), B(0.5f), Eye, out _), "à bout portant, le coup couvre tout");
            Assert.AreEqual(0f, NearMissRules.Pass(new Vector3(0.5f, 1.7f, 40f), B(0.5f), Eye, out _), "tirée de devant vers l'avant");
        }
    }
}
