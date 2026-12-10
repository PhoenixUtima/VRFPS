using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Corps de l'avatar déduit de la tête, du lacet des étuis, de la hauteur des yeux et des poignets des gants :
    /// épaules, torse sous la tête, torse calé derrière le plastron, bras qui atteignent les gants.
    /// </summary>
    public class BodySolverTests
    {
        static readonly Vector3 Eyes = new Vector3(0.4f, 1.65f, -0.3f);
        const float Standing = BodyDims.ReferenceEye;

        static Pose Head(float pitchDown = 0f, float yaw = 0f) =>
            new Pose(Eyes, Quaternion.Euler(pitchDown, yaw, 0f));

        static Quaternion Yaw(float deg) => Quaternion.Euler(0f, deg, 0f);

        /// <summary>Poignets au repos, bras le long du corps (en repère du corps).</summary>
        static BodyPose Rest(Pose head, Quaternion yaw, BodyDims dims, float eyeHeight = Standing) =>
            BodySolver.Solve(head, yaw, eyeHeight, dims,
                head.position + yaw * new Vector3(-0.22f, -0.75f, -0.12f) * dims.Factor,
                head.position + yaw * new Vector3(0.22f, -0.75f, -0.12f) * dims.Factor);

        [Test]
        public void Shoulders_TurnWithBodyYaw()
        {
            foreach (float deg in new[] { 0f, 50f, 135f, -90f })
            {
                var yaw = Yaw(deg);
                var p = Rest(Head(0f, deg), yaw, BodyDims.Reference);
                var across = p.Right.Shoulder - p.Left.Shoulder;
                Assert.AreEqual(0.38f, across.magnitude, 0.01f, $"largeur d'épaules ({deg}°)");
                Assert.Greater(Vector3.Dot(across.normalized, yaw * Vector3.right), 0.999f, $"épaules dans l'axe du corps ({deg}°)");
                Assert.Greater(Vector3.Dot(p.Torso.rotation * Vector3.right, yaw * Vector3.right), 0.999f, $"torse tourné ({deg}°)");
            }
            // La tête tourne dans la zone morte, le corps (lacet des étuis) reste : les épaules aussi.
            var still = Rest(Head(0f, 30f), Yaw(0f), BodyDims.Reference);
            Assert.Greater(Vector3.Dot((still.Right.Shoulder - still.Left.Shoulder).normalized, Vector3.right), 0.999f);
        }

        [Test]
        public void Torso_UnderHead_AtHeight_ScalesWithBody()
        {
            float? refDrop = null;
            foreach (float standing in new[] { 1.48f, 1.65f, 1.82f })
            {
                var dims = BodyDims.Scale(standing);
                var p = Rest(Head(), Yaw(0f), dims);
                float drop = Eyes.y - p.Torso.position.y;
                Assert.That(drop / dims.Factor, Is.InRange(0.19f, 0.30f), $"base du cou sous les yeux ({standing} m)");
                var flat = Vector3.ProjectOnPlane(p.Torso.position - Eyes, Vector3.up);
                Assert.Less(flat.magnitude, 0.25f, $"torse sous la tête ({standing} m)");
                Assert.Less(Vector3.Dot(flat, Vector3.forward), 0f, $"base du cou derrière les yeux ({standing} m)");
                refDrop ??= drop / dims.Factor;
                Assert.AreEqual(refDrop.Value, drop / dims.Factor, 0.002f, $"hauteur du torse proportionnelle ({standing} m)");
                // Debout : pieds au sol (sol = yeux − hauteur des yeux), jambes sous le bassin.
                float floor = Eyes.y - Standing * dims.Factor;
                Assert.AreEqual(floor + dims.AnkleHeight, p.LeftLeg.Ankle.y, 0.002f, $"cheville au sol ({standing} m)");
                Assert.AreEqual(floor + dims.AnkleHeight, p.RightLeg.Ankle.y, 0.002f);
                float knee = Vector3.Angle(p.LeftLeg.Hip - p.LeftLeg.Knee, p.LeftLeg.Ankle - p.LeftLeg.Knee);
                Assert.Greater(knee, 150f, $"debout : jambes presque tendues ({standing} m)");
                Assert.Greater(p.LeftLeg.Knee.z, (p.LeftLeg.Hip.z + p.LeftLeg.Ankle.z) * 0.5f, "genou vers l'avant");
            }
        }

        [Test]
        public void Crouched_PelvisLowers_FeetStayOnFloor_KneesForward()
        {
            var dims = BodyDims.Reference;
            float eyeHeight = 1.05f; // accroupi
            var head = new Pose(new Vector3(0f, eyeHeight, 0f), Quaternion.identity);
            var p = Rest(head, Yaw(0f), dims, eyeHeight);
            Assert.AreEqual(dims.AnkleHeight, p.LeftLeg.Ankle.y, 0.002f, "pied au sol");
            Assert.Less(p.Pelvis.position.y, 1.05f - 0.4f, "bassin descendu");
            Assert.Greater(p.LeftLeg.Knee.z, p.LeftLeg.Hip.z + 0.05f, "genou vers l'avant");
        }

        [Test]
        public void Arms_ReachWristTargets_InReach()
        {
            var yaw = Yaw(20f);
            var head = Head(10f, 20f);
            var left = Eyes + yaw * new Vector3(-0.08f, -0.24f, 0.32f);  // soutien sur le canon (bras pas tendu)
            var right = Eyes + yaw * new Vector3(0.12f, -0.30f, 0.12f);  // poignée
            var p = BodySolver.Solve(head, yaw, Standing, BodyDims.Reference, left, right);
            Assert.Less(Vector3.Distance(p.Left.Wrist, left), 0.001f, "poignet gauche");
            Assert.Less(Vector3.Distance(p.Right.Wrist, right), 0.001f, "poignet droit");
            Assert.Less(p.Left.Elbow.y, Vector3.Lerp(p.Left.Shoulder, left, 0.5f).y, "coude gauche en bas");
            Assert.Less(p.Right.Elbow.y, Vector3.Lerp(p.Right.Shoulder, right, 0.5f).y, "coude droit en bas");
            // Les segments pointent de l'articulation du haut vers celle du bas (−y local).
            Assert.Greater(Vector3.Dot(p.Left.Upper * Vector3.down, (p.Left.Elbow - p.Left.Shoulder).normalized), 0.999f);
            Assert.Greater(Vector3.Dot(p.Left.Lower * Vector3.down, (p.Left.Wrist - p.Left.Elbow).normalized), 0.999f);
        }

        [Test]
        public void ElbowPole_DownOutsideAndBack()
        {
            var p = Rest(Head(), Yaw(0f), BodyDims.Reference);
            // Bras le long du corps : coudes en arrière et dehors, jamais devant.
            Assert.Less(p.Right.Elbow.z, (p.Right.Shoulder.z + p.Right.Wrist.z) * 0.5f);
            Assert.Less(p.Left.Elbow.z, (p.Left.Shoulder.z + p.Left.Wrist.z) * 0.5f);
            Assert.Greater(p.Right.Elbow.x, (p.Right.Shoulder.x + p.Right.Wrist.x) * 0.5f, "coude droit dehors");
            Assert.Less(p.Left.Elbow.x, (p.Left.Shoulder.x + p.Left.Wrist.x) * 0.5f, "coude gauche dehors");
            // Poignet au-dessus de l'épaule (étui du dos) : coude dehors.
            var up = BodySolver.Solve(Head(), Yaw(0f), Standing, BodyDims.Reference,
                Eyes + new Vector3(-0.16f, 0.05f, -0.10f), Eyes + new Vector3(0.16f, 0.05f, -0.10f));
            Assert.Greater(up.Right.Elbow.x, up.Right.Shoulder.x, "coude droit dehors");
            Assert.Less(up.Left.Elbow.x, up.Left.Shoulder.x, "coude gauche dehors");
        }

        [Test]
        public void Torso_LeansALittle_WhenHeadBendsFar()
        {
            var straight = Rest(Head(0f), Yaw(0f), BodyDims.Reference);
            var down = Rest(Head(60f), Yaw(0f), BodyDims.Reference);
            float lean0 = Vector3.Angle(straight.Torso.rotation * Vector3.up, Vector3.up);
            float lean60 = Vector3.Angle(down.Torso.rotation * Vector3.up, Vector3.up);
            Assert.Greater(lean60, lean0 + 3f, "le torse s'incline");
            Assert.Less(lean60, lean0 + 20f, "un peu seulement");
            Assert.Greater(Vector3.Dot(down.Torso.rotation * Vector3.up, Vector3.forward), 0f, "vers l'avant");
        }

        /// <summary>Plus grand z (repère du corps, origine aux yeux) d'une face avant dans la bande de hauteur de la plaque.</summary>
        static float? FrontInPlateBand(Pose seg, float length, float halfDepth, float yaw, float yb, float yt)
        {
            float? best = null;
            var inv = Quaternion.Inverse(Yaw(yaw));
            for (int i = 0; i <= 200; i++)
            {
                var world = seg.position + seg.rotation * new Vector3(0f, -length * i / 200f, halfDepth);
                var local = inv * (world - Eyes);
                if (local.y < yb || local.y > yt) continue;
                best = best.HasValue ? Mathf.Max(best.Value, local.z) : local.z;
            }
            return best;
        }

        [Test]
        public void TorsoFront_RightBehindChestPlate_NeverThrough([Values(0f, 60f)] float pitch, [Values(1.65f, 1.80f)] float standing)
        {
            const float yawDeg = 35f;
            var dims = BodyDims.Scale(standing);
            var fit = BodyFit.Default;
            var plate = fit.ChestOffset + ChestLayout.PlateCenter;
            float back = plate.z - ChestLayout.PlateThickness * 0.5f;
            float yt = plate.y + ChestLayout.PlateHeight * 0.5f, yb = plate.y - ChestLayout.PlateHeight * 0.5f;
            var p = BodySolver.Solve(Head(pitch, yawDeg), Yaw(yawDeg), Standing, dims,
                Eyes + Yaw(yawDeg) * new Vector3(-0.22f, -0.75f, -0.12f), Eyes + Yaw(yawDeg) * new Vector3(0.22f, -0.75f, -0.12f),
                fit.ChestOffset);
            var torso = FrontInPlateBand(p.Torso, dims.TorsoLength, dims.TorsoDepth * 0.5f, yawDeg, yb, yt);
            var pelvis = FrontInPlateBand(p.Pelvis, dims.PelvisHeight, dims.PelvisDepth * 0.5f, yawDeg, yb, yt);
            Assert.IsTrue(torso.HasValue || pelvis.HasValue, "le tronc est à la hauteur de la plaque");
            float front = Mathf.Max(torso ?? float.MinValue, pelvis ?? float.MinValue);
            Assert.LessOrEqual(front, back + 1e-4f, "le devant ne traverse pas la plaque");
            Assert.GreaterOrEqual(front, back - 0.03f, "à 3 cm au plus derrière la plaque");
        }

        [Test]
        public void Eyes_NeverInsideTorso([Values(0f, 60f, 85f)] float pitch)
        {
            var dims = BodyDims.Reference;
            var p = Rest(Head(pitch, 40f), Yaw(0f), dims);
            var local = Quaternion.Inverse(p.Torso.rotation) * (Eyes - p.Torso.position);
            bool inside = Mathf.Abs(local.x) < dims.TorsoWidth * 0.5f && local.y < 0.03f && local.y > -dims.TorsoLength
                && Mathf.Abs(local.z) < dims.TorsoDepth * 0.5f;
            Assert.IsFalse(inside, "la caméra n'est pas dans le torse");
            Assert.Greater(local.y, 0.08f, "base du cou nettement sous les yeux");
        }

        [Test]
        public void Backpack_OnLowerBack()
        {
            var p = Rest(Head(), Yaw(90f), BodyDims.Reference);
            var expected = p.Torso.position + p.Torso.rotation * BodyDims.RefBackpackOnTorso;
            Assert.Less(Vector3.Distance(p.Backpack.position, expected), 0.001f);
            Assert.Greater(Vector3.Dot(p.Backpack.position - p.Torso.position, Yaw(90f) * Vector3.back), 0f, "dans le dos");
        }
    }
}
