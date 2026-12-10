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
            // Bassin au même rapport que les yeux (1,05 / 1,65) de sa hauteur debout.
            var stand = Rest(Head(), Yaw(0f), dims);
            float standPelvis = stand.Pelvis.position.y - (Eyes.y - Standing);
            Assert.AreEqual(standPelvis * eyeHeight / Standing, p.Pelvis.position.y, 0.01f, "bassin descendu");
            Assert.Greater(p.LeftLeg.Knee.z, p.LeftLeg.Hip.z + 0.05f, "genou vers l'avant");
        }

        [Test]
        public void Crouching_PelvisAndThighHolster_LowerByTheSameRatio([Values(1.65f, 1.80f)] float standing)
        {
            var dims = BodyDims.Scale(standing);
            float? pelvis0 = null, holster0 = null;
            foreach (float ratio in new[] { 1f, 0.9f, 0.8f, 0.7f })
            {
                float eyeHeight = Standing * ratio;           // hauteur ramenée au joueur de référence (HolsterRig.EyeHeight)
                var head = new Pose(new Vector3(0f, standing * ratio, 0f), Quaternion.identity); // sol à y 0
                var p = Rest(head, Yaw(0f), dims, eyeHeight);
                float pelvis = p.Pelvis.position.y;
                float holster = HolsterLayout.GrabPoint(WeaponLocation.Thigh, head.position, Yaw(0f), eyeHeight).y;
                pelvis0 ??= pelvis;
                holster0 ??= holster;
                Assert.AreEqual(ratio, pelvis / pelvis0.Value, 0.01f, $"bassin au rapport {ratio} ({standing} m)");
                Assert.AreEqual(ratio, holster / holster0.Value, 0.01f, $"étui au rapport {ratio} ({standing} m)");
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
            Assert.AreEqual(level, Rest(Head(-60f), Yaw(0f), BodyDims.Reference).Lean, 0.01f, "tête levée : pas penché");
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
        public void Eyes_NeverInsideTorso([Values(0f, 60f, 85f)] float pitch, [Values(1f, 0.7f, 0.55f)] float crouch)
        {
            var dims = BodyDims.Reference;
            var p = Rest(Head(pitch, 40f), Yaw(0f), dims, Standing * crouch);
            var local = Quaternion.Inverse(p.Torso.rotation) * (Eyes - p.Torso.position);
            bool inside = Mathf.Abs(local.x) < dims.TorsoWidth * 0.5f && local.y < 0.03f && local.y > -dims.TorsoLength
                && Mathf.Abs(local.z) < dims.TorsoDepth * 0.5f;
            Assert.IsFalse(inside, "la caméra n'est pas dans le torse");
            Assert.Greater(local.y, 0.08f, "base du cou nettement sous les yeux");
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
            var plate = BodyFit.Default.ChestOffset + ChestLayout.PlateCenter;
            float back = plate.z - ChestLayout.PlateThickness * 0.5f;
            float yt = plate.y + ChestLayout.PlateHeight * 0.5f, yb = plate.y - ChestLayout.PlateHeight * 0.5f;
            var p = Shouldered(yaw, dims, Stock(yaw, dims, new Vector3(0.10f, -0.26f, -0.20f)), out float turn);
            Assert.Greater(turn, 10f, "buste nettement tourné");
            foreach (float side in new[] { -0.15f, 0f, 0.15f })
            {
                var edge = new Pose(p.Torso.position + p.Torso.rotation * new Vector3(side, 0f, 0f), p.Torso.rotation);
                if (FrontInPlateBand(edge, dims.TorsoLength, dims.TorsoDepth * 0.5f, yawDeg, yb, yt) is float z)
                    Assert.LessOrEqual(z, back + 1e-4f, $"torse derrière la plaque (bord {side})");
            }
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
