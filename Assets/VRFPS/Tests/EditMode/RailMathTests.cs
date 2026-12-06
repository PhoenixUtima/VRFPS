using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class RailMathTests
    {
        static readonly Vector3 Start = Vector3.zero, End = new Vector3(0f, 0f, 0.2f);

        [Test]
        public void RailSnap_Close()
        {
            Assert.IsTrue(RailMath.TrySnap(new Vector3(0f, 0.03f, 0.1f), Start, End, out var pos));
            Assert.AreEqual(0.1f, pos, 1e-5f);
        }

        [Test]
        public void RailSnap_Far()
        {
            Assert.IsFalse(RailMath.TrySnap(new Vector3(0f, 0.10f, 0.1f), Start, End, out _));
        }

        [Test]
        public void RailSnap_BeyondEnd_ClampsToEnd()
        {
            Assert.IsTrue(RailMath.TrySnap(new Vector3(0f, 0.01f, 0.23f), Start, End, out var pos));
            Assert.AreEqual(0.2f, pos, 1e-5f);
        }
    }
}
