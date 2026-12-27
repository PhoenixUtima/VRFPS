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

        /// <summary>Penché de côté : le buste s'incline vers la tête, les pieds restent où ils étaient, les jambes les touchent.</summary>
        [Test]
        public void Aside_TiltsTheTorso_FeetStay([Values(-0.28f, 0.28f)] float aside)
        {
            var dims = BodyDims.Reference;
            var head = new Pose(Eyes + new Vector3(aside, -0.03f, 0f), Quaternion.Euler(0f, 0f, -Mathf.Sign(aside) * 13f));
            var (l0, r0) = BodySolver.IdealAnkles(Head(), Yaw(0f), Standing, dims, Vector3.zero);
            var (l1, r1) = BodySolver.IdealAnkles(head, Yaw(0f), Standing - 0.03f, dims, Vector3.zero, aside);
            Assert.Less(Vector3.ProjectOnPlane(l1 - l0, Vector3.up).magnitude, 0.05f, "pied gauche");
            Assert.Less(Vector3.ProjectOnPlane(r1 - r0, Vector3.up).magnitude, 0.05f, "pied droit");
            var p = BodySolver.Solve(head, Yaw(0f), Standing - 0.03f, dims, Eyes, Eyes, aside: aside);
            float toward = Mathf.Sign(aside);
            Assert.Greater((p.Torso.position.x - p.Pelvis.position.x) * toward, 0.12f, "épaules du côté où l'on se penche");
            Assert.Less(Mathf.Abs(p.Pelvis.position.x - Eyes.x), 0.16f, "hanches presque sur place");
            Assert.Less(Vector3.Distance(p.LeftLeg.Ankle, l1), 0.02f);
            Assert.Less(Vector3.Distance(p.RightLeg.Ankle, r1), 0.02f);
        }

        /// <summary>Allongé : tout au sol et rien dessous, le corps derrière la tête, jambes à leur longueur ; sur une pente, il la suit.</summary>
        [Test]
        public void Lying_FlatBehindTheHead([Values(-20f, 0f, 20f)] float slope)
        {
            var dims = BodyDims.Reference;
            var head = new Pose(new Vector3(0f, 0.42f, 0f), Quaternion.identity);
            var p = BodySolver.Solve(head, Yaw(0f), 0.42f, dims, new Vector3(-0.12f, 0.2f, 0.35f), new Vector3(0.12f, 0.2f, 0.3f), lying: new Lying(1f, slope));
            float Ground(Vector3 at) => at.z * Mathf.Tan(slope * Mathf.Deg2Rad); // plus bas derrière quand la pente est positive
            foreach (var (at, room) in new[] { (p.Torso.position, 0.10f), (p.Pelvis.position, 0.08f), (p.LeftLeg.Knee, 0.03f), (p.RightLeg.Knee, 0.03f), (p.LeftLeg.Ankle, 0.03f), (p.RightLeg.Ankle, 0.03f), (p.Left.Elbow, -0.02f), (p.Right.Elbow, -0.02f) })
            {
                Assert.Greater(at.y - Ground(at), room, "au-dessus du sol : " + at);
                Assert.Less(at.y - Ground(at), 0.36f, "près du sol : " + at);
            }
            Assert.Less(p.Pelvis.position.z, -0.35f);
            Assert.Less(p.LeftLeg.Ankle.z, -1.1f);
            Assert.AreEqual(dims.Thigh, Vector3.Distance(p.LeftLeg.Hip, p.LeftLeg.Knee), 0.01f);
            Assert.AreEqual(dims.Shin, Vector3.Distance(p.LeftLeg.Knee, p.LeftLeg.Ankle), 0.01f);
            Assert.Greater(Vector3.Dot(p.Torso.rotation * Vector3.forward, Vector3.down), 0.7f, "sur le ventre");
        }

        [Test]
        public void CrouchWalk_RaisesTheHips_CrawlPushesOneLegAtATime()
        {
            var dims = BodyDims.Reference;
            var head = new Pose(new Vector3(0f, 1.05f, 0f), Quaternion.identity);
            Vector3 l = new Vector3(-0.12f, 0.6f, 0.35f), r = new Vector3(0.12f, 0.6f, 0.3f);
            var (al, ar) = BodySolver.IdealAnkles(head, Yaw(0f), 1.05f, dims, Vector3.zero);
            BodyPose Low(float pace) => BodySolver.Solve(head, Yaw(0f), 1.05f, dims, l, r, feet: new FeetInput(al, ar, 0f, 0f, gait: new GaitPose(0f, 0f, 0f, 0f, 0f, pace)));
            Assert.Greater(Low(1f).Pelvis.position.y, Low(0f).Pelvis.position.y + 0.02f, "accroupi en marche : hanches plus hautes");
            var flat = new Pose(new Vector3(0f, 0.42f, 0f), Quaternion.identity);
            BodyPose Crawl(float way) => BodySolver.Solve(flat, Yaw(0f), 0.42f, dims, l * 0.3f, r * 0.3f, lying: new Lying(1f, 0f, way));
            BodyPose one = Crawl(0.225f), two = Crawl(0.675f);
            Assert.Greater(one.RightLeg.Ankle.z, one.LeftLeg.Ankle.z + 0.2f, "une jambe pousse");
            Assert.Greater(two.LeftLeg.Ankle.z, two.RightLeg.Ankle.z + 0.2f, "puis l'autre");
            foreach (var p in new[] { one, two })
                foreach (var at in new[] { p.Pelvis.position, p.LeftLeg.Knee, p.RightLeg.Knee, p.LeftLeg.Ankle, p.RightLeg.Ankle }) Assert.Greater(at.y, 0.02f, "rien sous le sol");
        }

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
            // Bassin au rapport des yeux (1,05 / 1,65) de sa hauteur debout, un peu plus bas si le torse ne tient pas sous la tête.
            var stand = Rest(Head(), Yaw(0f), dims);
            float standPelvis = stand.Pelvis.position.y - (Eyes.y - Standing);
            Assert.That(p.Pelvis.position.y - standPelvis * eyeHeight / Standing, Is.InRange(-0.08f, 0.01f), "bassin descendu");
            Assert.Greater(p.LeftLeg.Knee.z, p.LeftLeg.Hip.z + 0.05f, "genou vers l'avant");
        }

        [Test]
        public void Crouching_ThighHolsterGoesDownWithThePelvis([Values(1.65f, 1.80f)] float standing)
        {
            var dims = BodyDims.Scale(standing);
            float? pelvis0 = null, holster0 = null;
            foreach (float ratio in new[] { 1f, 0.9f, 0.8f, 0.7f })
            {
                float eyeHeight = Standing * ratio;           // hauteur ramenée au joueur de référence (HolsterRig.EyeHeight)
                var head = new Pose(new Vector3(0f, standing * ratio, 0f), Quaternion.identity); // sol à y 0
                var p = Rest(head, Yaw(0f), dims, eyeHeight);
                float pelvis = p.Pelvis.position.y;
                var hips = BodySolver.Anchors(head, Yaw(0f), eyeHeight, dims).Hips;
                float holster = HolsterLayout.GrabPoint(WeaponLocation.Thigh, head.position, Yaw(0f), hips).y;
                pelvis0 ??= pelvis;
                holster0 ??= holster;
                Assert.That(pelvis / pelvis0.Value - ratio, Is.InRange(-0.05f, 0.01f), $"bassin au rapport {ratio} ({standing} m)");
                Assert.AreEqual(holster0.Value - pelvis0.Value, holster - pelvis, 0.03f, $"étui attaché au bassin ({ratio}, {standing} m)");
                Assert.Less(p.LeftLeg.Knee.y, p.LeftLeg.Hip.y, "genou sous la hanche");
                Assert.AreEqual(dims.AnkleHeight, p.LeftLeg.Ankle.y, 0.002f, $"pied au sol ({ratio})");
                Assert.Less(Mathf.Abs(holster - (p.LeftLeg.Hip.y + p.LeftLeg.Knee.y) * 0.5f), 0.25f * dims.Factor, "étui sur la cuisse");
            }
        }

        [Test]
        public void Knees_NeverInverted_WithPlantedFeet([Values(1f, 0.85f, 0.7f)] float ratio)
        {
            var dims = BodyDims.Reference;
            float eyeHeight = Standing * ratio;
            var head = new Pose(new Vector3(0f, Standing * ratio, 0f), Quaternion.identity);
            var (idealL, idealR) = BodySolver.IdealAnkles(head, Yaw(0f), eyeHeight, dims, Vector3.zero);
            for (int a = 0; a < 8; a++)
                foreach (float footYaw in new[] { -40f, 0f, 40f })
                {
                    // Pied resté planté jusqu'à 25 cm de sa place, dans toutes les directions.
                    var off = Quaternion.Euler(0f, a * 45f, 0f) * new Vector3(0f, 0f, FootPlanter.MaxDrift * 0.99f);
                    var feet = new FeetInput(idealL + off, idealR + off, footYaw, footYaw);
                    var p = BodySolver.Solve(head, Yaw(0f), eyeHeight, dims,
                        head.position + new Vector3(-0.22f, -0.75f, -0.12f), head.position + new Vector3(0.22f, -0.75f, -0.12f),
                        default, feet);
                    foreach (var leg in new[] { p.LeftLeg, p.RightLeg })
                    {
                        var axis = (leg.Ankle - leg.Hip).normalized;
                        var bend = leg.Knee - (leg.Hip + axis * Vector3.Dot(leg.Knee - leg.Hip, axis));
                        Assert.Greater(Vector3.Dot(bend, Vector3.forward), -1e-4f, $"genou retourné (rapport {ratio}, pied {a * 45}°, cap {footYaw}°)");
                        Assert.Greater(Vector3.Dot(leg.Lower * Vector3.down, (leg.Ankle - leg.Knee).normalized), 0.999f, "tibia du genou à la cheville");
                    }
                    Assert.Less(Vector3.Distance(p.LeftLeg.Ankle, idealL + off), 0.02f, "cheville gauche au pied planté");
                    Assert.Less(Vector3.Distance(p.RightLeg.Ankle, idealR + off), 0.02f, "cheville droite au pied planté");
                    Assert.AreEqual(footYaw, Mathf.DeltaAngle(0f, p.LeftLeg.Foot.eulerAngles.y), 0.01f, "botte au cap du pied");
                }
        }

        [Test]
        public void IdealAnkles_UnderTheHips_8cmForward_OnTheFloor()
        {
            var dims = BodyDims.Reference;
            var p = Rest(Head(0f, 30f), Yaw(30f), dims);
            var (l, r) = BodySolver.IdealAnkles(Head(0f, 30f), Yaw(30f), Standing, dims, Vector3.zero);
            Assert.Less(Vector3.Distance(l, p.LeftLeg.Ankle), 0.001f, "sans pieds plantés, la cheville est à sa place idéale");
            Assert.Less(Vector3.Distance(r, p.RightLeg.Ankle), 0.001f);
            Assert.AreEqual(Eyes.y - Standing + dims.AnkleHeight, l.y, 1e-4f, "au sol");
            var local = Quaternion.Inverse(Yaw(30f)) * (l - p.LeftLeg.Hip);
            Assert.AreEqual(BodySolver.FootForward, local.z, 0.002f, "8 cm devant la hanche");
            Assert.AreEqual(0f, local.x, 0.002f, "sous la hanche");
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

        /// <summary>
        /// Main tendue au-delà de la portée du bras (bras 1,05 × plus l'épaule avancée de 10 cm) : l'avant-bras rejoint
        /// toujours le gant (le gant ne bouge pas, le corps s'adapte), sans s'étirer de plus de 8 % ni avancer l'épaule
        /// de plus de <see cref="BodySolver.MaxShoulderReach"/>.
        /// </summary>
        [Test]
        public void Arms_HandBeyondArmReach_NoGapBetweenForearmAndGlove([Values(1.65f, 1.80f)] float standing)
        {
            const float yawDeg = 25f;
            var dims = BodyDims.Scale(standing);
            var yaw = Yaw(yawDeg);
            var torso = Rest(Head(0f, yawDeg), yaw, dims).Torso;
            var restShoulder = torso.position + torso.rotation * dims.ShoulderFromNeck;
            float oldReach = dims.ArmReach * TwoBoneIK.MaxStretch + 0.10f * dims.Factor;
            foreach (var dir in new[] { new Vector3(0f, -0.1f, 1f), new Vector3(0.4f, 0.2f, 1f), new Vector3(-0.3f, -0.5f, 1f) })
            foreach (float extra in new[] { 0.01f, 0.03f, 0.05f })
            {
                var target = restShoulder + yaw * dir.normalized * (oldReach + extra * dims.Factor);
                var other = Eyes + yaw * new Vector3(-0.22f, -0.75f, -0.12f) * dims.Factor;
                var p = BodySolver.Solve(Head(0f, yawDeg), yaw, Standing, dims, other, target);
                string at = $"{standing} m, dir {dir}, +{extra} m";
                Assert.Less(Vector3.Distance(p.Right.Wrist, target), 0.001f, $"l'avant-bras rejoint le gant ({at})");
                Assert.LessOrEqual(Vector3.Distance(p.Right.Wrist, p.Right.Elbow), dims.Forearm * 1.08f + 1e-4f, $"avant-bras étiré de 8 % au plus ({at})");
                Assert.LessOrEqual(Vector3.Distance(p.Right.Elbow, p.Right.Shoulder), dims.UpperArm * TwoBoneIK.MaxStretch + 1e-4f, $"bras étiré de 5 % au plus ({at})");
                Assert.LessOrEqual(Vector3.Distance(p.Right.Shoulder, restShoulder), BodySolver.MaxShoulderReach * dims.Factor + 1e-4f, $"épaule avancée ({at})");
                // Les pièces dessinées suivent : avant-bras et bras mis à l'échelle de leur étirement.
                Assert.AreEqual(Vector3.Distance(p.Right.Wrist, p.Right.Elbow) / dims.Forearm, p.Right.ForearmStretch, 1e-3f, $"étirement de l'avant-bras ({at})");
                Assert.AreEqual(Vector3.Distance(p.Right.Elbow, p.Right.Shoulder) / dims.UpperArm, p.Right.Stretch, 1e-3f, $"étirement du bras ({at})");
            }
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

        [Test]
        public void Torso_DoesNotStraightenUp_WhenHeadGoesPast90()
        {
            float at85 = Rest(Head(85f), Yaw(0f), BodyDims.Reference).Lean;
            foreach (float pitch in new[] { 95f, 120f, 150f, 180f })
                Assert.AreEqual(at85, Rest(Head(pitch), Yaw(0f), BodyDims.Reference).Lean, 0.01f, $"tête baissée de {pitch}°");
            float level = Rest(Head(0f), Yaw(0f), BodyDims.Reference).Lean;
            Assert.AreEqual(level, Rest(Head(-60f), Yaw(0f), BodyDims.Reference).Lean, 1f, "tête levée : pas penché");
        }

        /// <summary>
        /// Pire place du devant du tronc par rapport au dos de la plaque, dans le repère de la plaque : positif, il la traverse.
        /// </summary>
        static float TrunkThroughPlate(Pose chest, Vector3 offset, BodyPose p, BodyDims dims)
        {
            float worst = float.MinValue, half = ChestLayout.PlateHeight * 0.5f;
            var center = chest.position + chest.rotation * (offset + ChestLayout.PlateCenter);
            void Line(Pose seg, float length, float halfDepth)
            {
                for (int i = 0; i <= 200; i++)
                    foreach (float x in new[] { -0.15f, 0f, 0.15f })
                    {
                        var q = Quaternion.Inverse(chest.rotation) * (seg.position + seg.rotation * new Vector3(x, -length * i / 200f, halfDepth) - center);
                        if (Mathf.Abs(q.y) <= half) worst = Mathf.Max(worst, q.z + ChestLayout.PlateThickness * 0.5f);
                    }
            }
            Line(p.Torso, dims.TorsoLength, dims.TorsoDepth * 0.5f);
            Line(p.Pelvis, dims.PelvisHeight, dims.PelvisDepth * 0.5f);
            return worst;
        }

        /// <summary>Plastron contre le corps dans toutes les postures : le corps ne le traverse pas, il ne flotte pas devant.</summary>
        [Test]
        public void ChestPlate_LiesOnTheBody_NeverThrough([Values(0f, 60f, 120f)] float pitch, [Values(1f, 0.85f, 0.65f, 0.5f)] float ratio,
            [Values(-30f, 0f, 30f)] float turn, [Values(1.50f, 1.80f)] float standing)
        {
            var dims = BodyDims.Scale(standing);
            var yaw = Yaw(35f);
            foreach (float offset in new[] { 0f, -0.01f, -0.08f })
            {
                var chest = new Vector3(0f, 0f, offset);
                var head = Head(pitch, 35f);
                var p = BodySolver.Solve(head, yaw, Standing * ratio, dims, Eyes, Eyes, chest, null, turn);
                float through = TrunkThroughPlate(BodySolver.Anchors(head, yaw, Standing * ratio, dims, chest, turn).Chest, chest, p, dims);
                Assert.LessOrEqual(through, 1e-3f, $"le corps ne traverse pas la plaque (réglage {offset})");
                Assert.GreaterOrEqual(through, -0.03f, $"contre le corps (réglage {offset})");
            }
        }

        [Test]
        public void Upright_EquipmentWhereThePlayerPutIt([Values(1.50f, 1.65f, 1.80f)] float standing)
        {
            var a = BodySolver.Anchors(Head(0f, 50f), Yaw(50f), Standing, BodyDims.Scale(standing));
            Assert.Less(Vector3.Distance(a.Hips.position, Eyes), 1e-3f, "bassin : repère aux yeux");
            Assert.Less(Quaternion.Angle(a.Hips.rotation, Yaw(50f)), 0.1f);
            Assert.AreEqual(Eyes.y, a.Chest.position.y, 1e-3f, "plastron : à la hauteur réglée sous les yeux");
            Assert.Less(Vector3.Distance(a.Chest.position, Eyes), 0.03f, "plastron : à l'épaisseur du corps près");
            Assert.Less(Quaternion.Angle(a.Chest.rotation, Yaw(50f)), 0.1f);
        }

        /// <summary>Hocher la tête sans bouger le corps : les yeux tournent autour du bas du crâne, l'équipement reste sur le corps.</summary>
        [Test]
        public void Nodding_MovesTheEyes_NotTheEquipment()
        {
            var dims = BodyDims.Reference;
            var skull = Eyes + dims.NeckTopFromEyes;
            Pose Nod(float pitch, float yaw, float roll)
            {
                var rot = Quaternion.Euler(pitch, yaw, roll);
                return new Pose(skull - rot * dims.NeckTopFromEyes, rot);
            }
            var rest = BodySolver.Anchors(Head(), Yaw(0f), Standing, dims);
            var holster0 = HolsterLayout.GrabPoint(WeaponLocation.Thigh, Eyes, Yaw(0f), rest.Hips);
            var pouch = new Vector3(0f, -ChestLayout.PlateDrop, ChestLayout.PlateForward);
            var pouch0 = rest.Chest.position + rest.Chest.rotation * pouch;
            foreach (var (pitch, yaw, roll) in new[] { (-30f, 0f, 0f), (30f, 0f, 0f), (60f, 0f, 0f), (80f, 0f, 0f), (45f, 30f, 0f), (0f, 0f, 25f) })
            {
                var head = Nod(pitch, yaw, roll);
                float eye = Standing + head.position.y - Eyes.y;
                var a = BodySolver.Anchors(head, Yaw(0f), eye, dims);
                Assert.Less(Vector3.Distance(holster0, HolsterLayout.GrabPoint(WeaponLocation.Thigh, head.position, Yaw(0f), a.Hips)), 0.08f,
                    $"étui, tête {pitch}/{yaw}/{roll}");
                Assert.Less(Vector3.Distance(pouch0, a.Chest.position + a.Chest.rotation * pouch), 0.08f, $"poche, tête {pitch}/{yaw}/{roll}");
            }
        }

        [Test]
        public void ThighHolster_BesideTheThigh_NotInFront([Values(1f, 0.8f, 0.65f)] float ratio)
        {
            var dims = BodyDims.Reference;
            var head = Head();
            var p = Rest(head, Yaw(0f), dims, Standing * ratio);
            var grab = HolsterLayout.GrabPoint(WeaponLocation.Thigh, Eyes, Yaw(0f), BodySolver.Anchors(head, Yaw(0f), Standing * ratio, dims).Hips);
            float t = Mathf.Clamp01(Vector3.Dot(grab - p.RightLeg.Hip, p.RightLeg.Knee - p.RightLeg.Hip) / (dims.Thigh * dims.Thigh));
            var onThigh = Vector3.Lerp(p.RightLeg.Hip, p.RightLeg.Knee, t);
            Assert.Less(Mathf.Abs(grab.z - onThigh.z), 0.10f, "à côté de la cuisse, pas devant");
            Assert.That(grab.x - onThigh.x, Is.InRange(0.06f, 0.14f), "contre le côté de la cuisse");
        }

        /// <summary>Arme portée dans le dos : elle suit le torse, ni dedans ni dans la musette.</summary>
        [Test]
        public void BackWeapon_OnTheBack_NotInside([Values(1f, 0.8f, 0.65f)] float ratio, [Values(0f, 60f)] float pitch,
            [Values(WeaponLocation.BackLeft, WeaponLocation.BackRight)] WeaponLocation holster, [Values(1.50f, 1.80f)] float standing)
        {
            var dims = BodyDims.Scale(standing);
            var head = Head(pitch, 35f);
            var yaw = Yaw(35f);
            var a = BodySolver.Anchors(head, yaw, Standing * ratio, dims);
            var p = BodySolver.Solve(head, yaw, Standing * ratio, dims, Eyes, Eyes);
            var w = HolsterLayout.WeaponPose(holster, Vector3.zero, Eyes, yaw, a.Hips, null, a.Torso);
            float back = dims.TorsoDepth * 0.5f, pack = back + 0.12f * dims.Factor; // musette : 12 cm derrière le dos
            for (float d = -0.2f; d <= 0.5f; d += 0.02f)
            {
                var q = Quaternion.Inverse(p.Torso.rotation) * (w.position + w.rotation * new Vector3(0f, 0f, d) - p.Torso.position);
                bool onTorso = q.y < 0f && q.y > -dims.TorsoLength && Mathf.Abs(q.x) < dims.TorsoWidth * 0.5f;
                bool onPack = q.y < -0.24f * dims.Factor && q.y > -0.40f * dims.Factor && Mathf.Abs(q.x) < 0.13f * dims.Factor;
                if (onTorso) Assert.Less(q.z, -back - 0.02f, $"hors du torse ({d:0.00} m de la poignée)");
                if (onTorso) Assert.Greater(q.z, -back - 0.22f, "sur le dos, pas loin derrière");
                if (onPack) Assert.Less(q.z, -pack, $"hors de la musette ({d:0.00} m de la poignée)");
            }
        }

        [Test]
        public void Silhouette_StandsStraight()
        {
            var p = Rest(Head(), Yaw(0f), BodyDims.Reference);
            Assert.Less(p.Lean, 8f, "torse presque droit");
            Assert.Less(Vector3.Angle(p.Neck.rotation * Vector3.down, Vector3.down), 35f, "cou presque droit");
        }

        [Test]
        public void Eyes_NeverInsideTorso([Values(0f, 60f, 85f, 130f, 180f)] float pitch, [Values(1f, 0.7f, 0.55f)] float crouch)
        {
            var dims = BodyDims.Reference;
            var p = Rest(Head(pitch, 40f), Yaw(0f), dims, Standing * crouch);
            var local = Quaternion.Inverse(p.Torso.rotation) * (Eyes - p.Torso.position);
            bool inside = Mathf.Abs(local.x) < dims.TorsoWidth * 0.5f && local.y < 0.03f && local.y > -dims.TorsoLength
                && Mathf.Abs(local.z) < dims.TorsoDepth * 0.5f;
            Assert.IsFalse(inside, "la caméra n'est pas dans le torse");
            if (pitch <= 85f) Assert.Greater(local.y, 0.08f, "base du cou nettement sous les yeux");
        }

        // ---------- Crosse épaulée ----------

        const float ButtHalf = 0.065f; // plaque de couche du fusil et de la pompe

        static StockInput Stock(Quaternion yaw, BodyDims dims, Vector3 butt, HandSide side = HandSide.Right, Vector3? forward = null) =>
            new StockInput(Eyes + yaw * butt * dims.Factor, yaw * (forward ?? Vector3.forward), ButtHalf, side);

        static BodyPose Shouldered(Quaternion yaw, BodyDims dims, StockInput stock, out float turn)
        {
            var head = new Pose(Eyes, yaw);
            var chest = BodyFit.Default.ChestOffset;
            turn = BodySolver.ShoulderTurn(head, yaw, Standing, dims, chest, stock);
            float s = stock.Side == HandSide.Left ? -1f : 1f;
            var support = Eyes + yaw * new Vector3(-0.05f * s, -0.30f, 0.45f) * dims.Factor;
            var strong = Eyes + yaw * new Vector3(0.10f * s, -0.36f, 0.12f) * dims.Factor;
            return BodySolver.Solve(head, yaw, Standing, dims, s > 0f ? support : strong, s > 0f ? strong : support, chest, null, turn);
        }

        /// <summary>De combien la plaque de couche entre dans le haut du torse ou l'épaule (m, 0 si elle reste devant).</summary>
        static float StockDepth(BodyPose p, BodyDims dims, StockInput stock)
        {
            var q = Quaternion.Inverse(p.Torso.rotation) * (stock.Butt - p.Torso.position);
            float depth = Mathf.Max(0f, dims.TorsoDepth * 0.5f - q.z);
            // Calotte de l'épaule (rayon 5 cm) : même règle, le long de l'arme.
            var toButt = p.Arm(stock.Side).Shoulder - stock.Butt;
            float ahead = Vector3.Dot(toButt, stock.Forward);
            float aside = (toButt - stock.Forward * ahead).magnitude;
            float r = 0.05f * dims.Factor;
            return Mathf.Max(depth, aside < r ? ahead + Mathf.Sqrt(r * r - aside * aside) : 0f);
        }

        [Test]
        public void ShoulderedStock_ShoulderAndChestMakeRoom([Values(0.08f, 0.12f, 0.16f)] float x,
            [Values(HandSide.Left, HandSide.Right)] HandSide side, [Values(1.50f, 1.65f, 1.80f)] float standing)
        {
            var dims = BodyDims.Scale(standing);
            var yaw = Yaw(35f);
            float s = side == HandSide.Left ? -1f : 1f;
            var stock = Stock(yaw, dims, new Vector3(s * x, -0.26f, -0.11f), side);
            var without = BodySolver.Solve(new Pose(Eyes, yaw), yaw, Standing, dims, Eyes, Eyes, BodyFit.Default.ChestOffset);
            Assert.Greater(StockDepth(without, dims, stock), 0.03f, "sans s'effacer, la crosse entrerait dans le torse");
            var p = Shouldered(yaw, dims, stock, out float turn);
            // Au plus l'épaisseur de l'épaulette rembourrée (1,4 cm) : la crosse s'y cale, elle n'entre plus dans le corps.
            Assert.Less(StockDepth(p, dims, stock), 0.014f, $"la crosse reste devant (buste tourné de {turn:0}°)");
            Assert.Greater(turn * s, 0f, "l'épaule forte recule");
            Assert.LessOrEqual(Mathf.Abs(turn), BodySolver.MaxShoulderTurn + 1e-3f, "légèrement");
        }

        /// <summary>Buste tourné : aucun coin du devant du torse ne passe devant le dos du plastron, et les bras tiennent toujours l'arme.</summary>
        [Test]
        public void ShoulderedStock_TorsoStaysBehindChestPlate_WristsReached()
        {
            const float yawDeg = 35f;
            var dims = BodyDims.Reference;
            var yaw = Yaw(yawDeg);
            var p = Shouldered(yaw, dims, Stock(yaw, dims, new Vector3(0.10f, -0.26f, -0.20f)), out float turn);
            Assert.Greater(turn, 10f, "buste nettement tourné");
            var chest = BodyFit.Default.ChestOffset;
            Assert.LessOrEqual(TrunkThroughPlate(BodySolver.Anchors(new Pose(Eyes, yaw), yaw, Standing, dims, chest, turn).Chest, chest, p, dims), 1e-3f,
                "torse derrière la plaque");
            Assert.Less(Vector3.Distance(p.Right.Wrist, Eyes + yaw * new Vector3(0.10f, -0.36f, 0.12f)), 0.001f, "main forte");
            Assert.Less(Vector3.Distance(p.Left.Wrist, Eyes + yaw * new Vector3(-0.05f, -0.30f, 0.45f)), 0.001f, "main de soutien");
        }

        [Test]
        public void Stock_NotAtShoulder_BodyDoesNotTurn()
        {
            var dims = BodyDims.Reference;
            var yaw = Yaw(35f);
            float Turn(Vector3 butt, Vector3? forward = null) => BodySolver.ShoulderTurn(new Pose(Eyes, yaw), yaw, Standing, dims,
                BodyFit.Default.ChestOffset, Stock(yaw, dims, butt, HandSide.Right, forward));
            Assert.AreEqual(0f, Turn(new Vector3(0.10f, -0.26f, 0.15f)), 1e-3f, "arme tendue devant");
            Assert.AreEqual(0f, Turn(new Vector3(0.03f, -0.08f, -0.15f)), 1e-3f, "crosse au-dessus de l'épaule");
            Assert.AreEqual(0f, Turn(new Vector3(0.40f, -0.26f, -0.15f)), 1e-3f, "crosse à côté du corps");
            Assert.AreEqual(0f, Turn(new Vector3(0.15f, -0.70f, -0.25f)), 1e-3f, "arme à la hanche");
            Assert.AreEqual(0f, Turn(new Vector3(0.10f, -0.26f, -0.15f), Vector3.down), 1e-3f, "canon vers le bas");
        }

        /// <summary>Le buste suit la crosse sans à-coup : 5 mm de crosse ne le tournent jamais de plus de 4°.</summary>
        [Test]
        public void ShoulderTurn_IsContinuous()
        {
            var dims = BodyDims.Reference;
            var yaw = Yaw(0f);
            float At(Vector3 b) => BodySolver.ShoulderTurn(new Pose(Eyes, yaw), yaw, Standing, dims, BodyFit.Default.ChestOffset, Stock(yaw, dims, b));
            foreach (var (from, to) in new[]
            {
                (new Vector3(0.10f, -0.26f, 0.20f), new Vector3(0.10f, -0.26f, -0.30f)),
                (new Vector3(0.10f, -0.05f, -0.12f), new Vector3(0.10f, -0.80f, -0.12f)),
                (new Vector3(-0.30f, -0.26f, -0.12f), new Vector3(0.50f, -0.26f, -0.12f)),
            })
            {
                int n = Mathf.CeilToInt(Vector3.Distance(from, to) / 0.005f);
                float prev = At(from), max = 0f;
                for (int i = 1; i <= n; i++)
                {
                    float turn = At(Vector3.Lerp(from, to, (float)i / n));
                    Assert.Less(Mathf.Abs(turn - prev), 4f, $"à-coup de {from} à {to}, pas {i}");
                    max = Mathf.Max(max, turn);
                    prev = turn;
                }
                Assert.Greater(max, 1f, "le buste tourne sur ce trajet");
            }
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
