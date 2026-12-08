using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Emboîtement d'un chargeur dans le puits (distance, angle) et surbrillance à l'approche.</summary>
    public class MagWellLayoutTests
    {
        [Test]
        public void CanSeat_WithinReachAndAngle()
        {
            Assert.IsTrue(MagWellLayout.CanSeat(new Vector3(0, -0.04f, 0), Vector3.up, Vector3.zero, Vector3.up));
            Assert.IsFalse(MagWellLayout.CanSeat(new Vector3(0, -0.06f, 0), Vector3.up, Vector3.zero, Vector3.up), "6 cm");
            Assert.IsTrue(MagWellLayout.CanSeat(Vector3.zero, Quaternion.Euler(30, 0, 0) * Vector3.up, Vector3.zero, Vector3.up));
            Assert.IsFalse(MagWellLayout.CanSeat(Vector3.zero, Quaternion.Euler(40, 0, 0) * Vector3.up, Vector3.zero, Vector3.up), "40°");
        }

        [Test]
        public void Glows_Within10cm()
        {
            Assert.IsTrue(MagWellLayout.Glows(new Vector3(0.09f, 0, 0), Vector3.zero));
            Assert.IsFalse(MagWellLayout.Glows(new Vector3(0.11f, 0, 0), Vector3.zero));
        }
    }
}
