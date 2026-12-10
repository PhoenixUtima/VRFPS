using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Chaîne à deux os de l'avatar (bras, jambes) : portée, étirement borné, coude du côté du pôle.</summary>
    public class TwoBoneIKTests
    {
        const float A = 0.30f, B = 0.27f;
        static readonly Vector3 Shoulder = new Vector3(0.19f, 1.40f, -0.10f);
        /// <summary>Pôle du coude droit : bas, dehors, un peu en arrière (celui de <see cref="BodySolver"/>).</summary>
        static readonly Vector3 Pole = new Vector3(0.35f, -1f, -0.45f);

        static readonly Vector3[] InReach =
        {
            new Vector3(0.10f, -0.05f, 0.40f),  // devant (prise crosse)
            new Vector3(-0.15f, 0.00f, 0.45f),  // devant, vers l'autre côté (soutien sur le canon)
            new Vector3(0.05f, 0.35f, 0.10f),   // au-dessus de l'épaule
            new Vector3(0.00f, -0.50f, 0.05f),  // bras le long du corps
            new Vector3(0.20f, 0.10f, 0.00f),   // sur le côté
            new Vector3(-0.05f, -0.15f, -0.25f),// derrière (étui du dos, sac)
        };

        [Test]
        public void Solve_TargetInReach_IsReached_BonesKeepTheirLength()
        {
            foreach (var off in InReach)
            {
                var target = Shoulder + off;
                var r = TwoBoneIK.Solve(Shoulder, target, A, B, Pole);
                Assert.Less(Vector3.Distance(r.End, target), 0.001f, $"cible {off}");
                Assert.AreEqual(1f, r.Stretch, 1e-5f, $"pas d'étirement {off}");
                Assert.AreEqual(A, Vector3.Distance(Shoulder, r.Joint), 0.001f, $"bras {off}");
                Assert.AreEqual(B, Vector3.Distance(r.Joint, r.End), 0.001f, $"avant-bras {off}");
            }
        }

        [Test]
        public void Solve_SlightlyOutOfReach_StretchesUpToFivePercent()
        {
            var dir = new Vector3(0.1f, -0.2f, 1f).normalized;
            var target = Shoulder + dir * (A + B) * 1.03f;
            var r = TwoBoneIK.Solve(Shoulder, target, A, B, Pole);
            Assert.Less(Vector3.Distance(r.End, target), 0.001f, "atteinte en s'étirant de 3 %");
            Assert.AreEqual(1.03f, r.Stretch, 0.001f);
        }

        [Test]
        public void Solve_FarOutOfReach_StopsAtStretchedReach_TowardTarget()
        {
            var dir = new Vector3(-0.2f, 0.1f, 1f).normalized;
            var target = Shoulder + dir * 1.2f;
            var r = TwoBoneIK.Solve(Shoulder, target, A, B, Pole);
            Assert.AreEqual(TwoBoneIK.MaxStretch, r.Stretch, 1e-5f);
            Assert.AreEqual((A + B) * TwoBoneIK.MaxStretch, Vector3.Distance(Shoulder, r.End), 0.001f, "s'arrête à la portée");
            Assert.Greater(Vector3.Dot((r.End - Shoulder).normalized, dir), 0.9999f, "dans la direction de la cible");
        }

        [Test]
        public void Solve_ElbowAlwaysOnPoleSide()
        {
            foreach (var off in InReach)
            {
                var target = Shoulder + off;
                var r = TwoBoneIK.Solve(Shoulder, target, A, B, Pole);
                var axis = (target - Shoulder).normalized;
                var bend = Vector3.ProjectOnPlane(r.Joint - Shoulder, axis);
                var side = Vector3.ProjectOnPlane(Pole, axis);
                Assert.Greater(bend.magnitude, 0.01f, $"coude plié {off}");
                Assert.Greater(Vector3.Dot(bend.normalized, side.normalized), 0.999f, $"coude du côté du pôle {off}");
            }
            // Devant et au-dessus de l'épaule : le coude reste plus bas que la ligne épaule-poignet, jamais en l'air.
            var front = TwoBoneIK.Solve(Shoulder, Shoulder + new Vector3(0f, 0f, 0.4f), A, B, Pole);
            Assert.Less(front.Joint.y, Shoulder.y - 0.05f, "cible devant : coude en bas");
            Assert.Greater(front.Joint.x, Shoulder.x, "cible devant : coude dehors");
            var above = TwoBoneIK.Solve(Shoulder, Shoulder + new Vector3(0f, 0.4f, 0f), A, B, Pole);
            Assert.Greater(above.Joint.x, Shoulder.x + 0.05f, "cible au-dessus : coude dehors");
            Assert.Less(above.Joint.z, Shoulder.z, "cible au-dessus : coude en arrière");
        }

        [Test]
        public void Solve_TargetOnRootOrPoleAlongAxis_StaysFinite()
        {
            foreach (var (target, pole) in new[]
            {
                (Shoulder, Pole),
                (Shoulder + Vector3.down * 0.3f, Vector3.down),
                (Shoulder + Vector3.forward * 0.01f, Vector3.zero),
            })
            {
                var r = TwoBoneIK.Solve(Shoulder, target, A, B, pole);
                Assert.IsFalse(float.IsNaN(r.Joint.x + r.Joint.y + r.Joint.z + r.End.x + r.End.y + r.End.z), "pas de NaN");
                Assert.AreEqual(A, Vector3.Distance(Shoulder, r.Joint), 0.001f);
            }
        }
    }
}
