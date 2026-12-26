using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CompassTests
    {
        [Test]
        public void Heading_NorthIsForward_AndTurnsRight()
        {
            Assert.AreEqual(0f, CompassRules.Heading(Vector3.forward), 1e-3f);
            Assert.AreEqual(90f, CompassRules.Heading(Vector3.right), 1e-3f);
            Assert.AreEqual(180f, CompassRules.Heading(Vector3.back), 1e-3f);
            Assert.AreEqual(270f, CompassRules.Heading(Vector3.left + Vector3.up), 1e-3f);
            Assert.AreEqual(0f, CompassRules.Heading(Vector3.up));
        }

        /// <summary>Le soleil de midi est au sud, celui du soir à l'ouest : la boussole dit vrai.</summary>
        [Test]
        public void Sun_NoonIsSouth_EveningIsWest()
        {
            float Sun(float hour) => CompassRules.Heading(-(SunMath.SunRotation(hour) * Vector3.forward));
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(180f, Sun(12f))), 30f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(270f, Sun(18f))), 45f);
        }

        [Test]
        public void Text_PointsAndNumbers_AllAround()
        {
            Assert.AreEqual("N", CompassRules.Text(0));
            Assert.AreEqual("N", CompassRules.Text(360));
            Assert.AreEqual("O", CompassRules.Text(-90));
            Assert.AreEqual("SE", CompassRules.Text(135));
            Assert.AreEqual("345", CompassRules.Text(-15));
            Assert.AreEqual("15", CompassRules.Text(375));
            Assert.IsNull(CompassRules.Text(5));
        }

        [Test]
        public void Place_CrossesNorth_AndGoalsWaitAtTheEdge()
        {
            Assert.AreEqual(0f, CompassRules.Place(350f, 350f), 1e-3f);
            Assert.AreEqual(20f / 55f, CompassRules.Place(10f, 350f), 1e-3f);
            Assert.AreEqual(-20f / 55f, CompassRules.Place(350f, 10f), 1e-3f);
            Assert.AreEqual(1f, CompassRules.Held(CompassRules.Place(100f, 0f)));
            Assert.AreEqual(-1f, CompassRules.Held(CompassRules.Place(260f, 0f)));
            Assert.AreEqual(0f, CompassRules.Strength(1f));
            Assert.AreEqual(1f, CompassRules.Strength(0f));
        }
    }
}
