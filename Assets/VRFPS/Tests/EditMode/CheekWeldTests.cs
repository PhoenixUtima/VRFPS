using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class CheekWeldTests
    {
        [Test]
        public void GunFirst_ThenTheHead()
        {
            Assert.AreEqual(0f, CheekWeld.Head(0.3f), "la tête attend l'arme");
            Assert.Greater(CheekWeld.Gun(0.3f), 0.3f);
            Assert.AreEqual(1f, CheekWeld.Gun(0.75f));
            Assert.Less(CheekWeld.Head(0.75f), 0.8f);
            Assert.AreEqual(1f, CheekWeld.Head(1f));
        }

        [Test]
        public void Head_GoesToTheGunSide_Pistol_StaysCentered()
        {
            Assert.Greater(CheekWeld.Eye(true, true).x, 0.05f);
            Assert.AreEqual(-CheekWeld.Eye(true, true).x, CheekWeld.Eye(true, false).x);
            Assert.AreEqual(0f, CheekWeld.Eye(false, true).x);
        }

        /// <summary>Crosse derrière l'œil, comme en joue : elle touche le devant de l'épaule qui tire, à droite comme à gauche.</summary>
        [Test]
        public void Stock_SitsInTheShoulder([Values(HandSide.Left, HandSide.Right)] HandSide hand, [Values(-0.06f, 0f, 0.03f)] float length)
        {
            var dims = BodyDims.Reference;
            float side = hand == HandSide.Left ? -1f : 1f;
            var head = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            var stock = new StockInput(head.position + new Vector3(0f, -0.085f, length), Vector3.forward, 0.06f, hand);
            var seat = BodySolver.SeatStock(head, Quaternion.identity, 1.6f, dims, Vector3.zero, stock, 1f, side * 0.07f);
            var pose = BodySolver.Solve(head, Quaternion.identity, 1.6f, dims, head.position + new Vector3(-0.1f, -0.15f, 0.5f), head.position + new Vector3(0.1f, -0.15f, 0.3f),
                default, null, 0f, side * 0.07f, default, seat);
            var at = Quaternion.Inverse(pose.Torso.rotation) * (stock.Butt - pose.Torso.position);
            Assert.That(at.x * side, Is.InRange(0.07f, 0.17f), "devant l'épaule, pas au milieu");
            Assert.That(at.y, Is.InRange(-0.06f, 0.08f));
            Assert.That(at.z - dims.TorsoDepth * 0.5f, Is.InRange(-0.03f, 0.04f), "contre la veste");
            Assert.Less((pose.Head.position.x - head.position.x) * side, -0.02f, "l'œil fort derrière le viseur");
        }

        [Test]
        public void NoSeat_ChangesNothing()
        {
            var head = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            var stock = new StockInput(head.position, Vector3.forward, 0.06f, HandSide.Right);
            Assert.AreEqual(0f, BodySolver.SeatStock(head, Quaternion.identity, 1.6f, BodyDims.Reference, Vector3.zero, stock, 0f).Amount);
        }
    }
}
