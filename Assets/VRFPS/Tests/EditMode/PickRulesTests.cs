using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class PickRulesTests
    {
        [Test]
        public void Off_AnywhereAlongTheGun_IsOnIt()
        {
            Vector3 a = new Vector3(-0.4f, 0f, 1.5f), b = new Vector3(0.5f, 0f, 1.5f);
            foreach (float x in new[] { -0.4f, 0f, 0.5f })
            {
                var at = new Vector3(x, 0f, 1.5f);
                Assert.AreEqual(0f, PickRules.Off(Vector3.zero, at.normalized, a, b, out float along), 1e-4f);
                Assert.AreEqual(at.magnitude, along, 1e-3f);
            }
        }

        [Test]
        public void Off_PastTheEnd_AndAbove_IsTheGap()
        {
            Vector3 a = new Vector3(-0.4f, 0f, 1.5f), b = new Vector3(0.5f, 0f, 1.5f);
            Assert.AreEqual(0.2f, PickRules.Off(new Vector3(0.7f, 0f, 0f), Vector3.forward, a, b, out _), 1e-4f);
            Assert.AreEqual(0.1f, PickRules.Off(new Vector3(0.1f, 0.1f, 0f), Vector3.forward, a, b, out _), 1e-4f);
            Assert.AreEqual(0.4f, PickRules.Off(Vector3.zero, Vector3.forward, a, a, out _), 1e-4f, "un point");
            PickRules.Off(new Vector3(0f, 0f, 3f), Vector3.forward, a, b, out float behind);
            Assert.Less(behind, 0f, "derrière");
        }

        [Test]
        public void InSentence_KeepsAcronyms()
        {
            Assert.AreEqual("fusil à pompe", PickRules.InSentence("Fusil à pompe"));
            Assert.AreEqual("PM court", PickRules.InSentence("PM court"));
        }
    }
}
