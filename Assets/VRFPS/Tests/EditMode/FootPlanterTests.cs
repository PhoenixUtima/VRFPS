using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Pieds plantés (plan avatar, étape 3b, tâche C) : un pied reste au sol tant que sa place idéale s'en éloigne de
    /// moins de 25 cm et que le corps a tourné de moins de 40° ; au-delà, un pas en arc, un seul pied à la fois.
    /// </summary>
    public class FootPlanterTests
    {
        const float Dt = 1f / 72f;
        const float Ankle = 0.08f;
        /// <summary>Un pied posé ne traîne jamais plus loin de sa place (m) : jambe tendue, talon levé.</summary>
        const float Reach = 0.56f;
        static readonly Vector3 HipL = new Vector3(-0.10f, 0f, 0f), HipR = new Vector3(0.10f, 0f, 0f);

        /// <summary>Places idéales des chevilles pour un bassin en <paramref name="at"/> (au sol), corps tourné de <paramref name="yaw"/>.</summary>
        static (Vector3 l, Vector3 r) Ideal(Vector3 at, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            var fwd = new Vector3(0f, Ankle, BodySolver.FootForward);
            return (at + q * (HipL + fwd), at + q * (HipR + fwd));
        }

        static FeetState Run(FeetState s, Vector3 at, float yaw, float seconds = Dt)
        {
            for (float t = 0f; t < seconds - 1e-5f; t += Dt)
            {
                var (l, r) = Ideal(at, yaw);
                s = FootPlanter.Update(s, l, r, yaw, Dt, 1f);
            }
            return s;
        }

        [Test]
        public void FirstUpdate_PlantsBothFeet_AtTheirIdealPlace()
        {
            var s = Run(default, Vector3.zero, 0f);
            var (l, r) = Ideal(Vector3.zero, 0f);
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Left, 1f), l), 1e-4f);
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Right, 1f), r), 1e-4f);
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping);
        }

        [Test]
        public void Foot_StaysPlanted_WhilePelvisMovesLittle_StepsBeyond()
        {
            var s = Run(default, Vector3.zero, 0f);
            var start = FootPlanter.Ankle(s.Left, 1f);
            // 20 cm de côté puis 15° de rotation : rien ne bouge.
            s = Run(s, new Vector3(0.20f, 0f, 0f), 0f, 0.5f);
            s = Run(s, new Vector3(0.20f, 0f, 0f), 15f, 0.5f);
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping, "pas de pas en dessous de 25 cm et 40°");
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Left, 1f), start), 1e-5f, "pied gauche planté, sans glisser");
            // 30 cm : un pas, puis les deux pieds reviennent sous les hanches.
            s = Run(s, new Vector3(0.30f, 0f, 0f), 0f, Dt);
            Assert.IsTrue(s.Left.Stepping || s.Right.Stepping, "au-delà de 25 cm : un pas");
            s = Run(s, new Vector3(0.30f, 0f, 0f), 0f, 1.5f);
            var (l, r) = Ideal(new Vector3(0.30f, 0f, 0f), 0f);
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Left, 1f), l), 0.01f, "pied gauche reposé");
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Right, 1f), r), 0.01f, "pied droit reposé");
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping);
        }

        [Test]
        public void TurningBeyond40Degrees_Steps_AndTheFootTakesTheNewHeading()
        {
            var s = Run(default, Vector3.zero, 0f);
            s = Run(s, Vector3.zero, 38f, 0.3f);
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping, "38° : planté");
            Assert.AreEqual(0f, s.Left.Yaw, 1e-4f);
            s = Run(s, Vector3.zero, 45f, 1.5f);
            Assert.AreEqual(45f, Mathf.Repeat(s.Left.Yaw, 360f), 0.5f, "pied gauche tourné");
            Assert.AreEqual(45f, Mathf.Repeat(s.Right.Yaw, 360f), 0.5f, "pied droit tourné");
        }

        [Test]
        public void Step_IsAnArc_Of6cm_OneStepTime()
        {
            var s = Run(default, Vector3.zero, 0f);
            var to = new Vector3(0.40f, 0f, 0f);
            float maxLift = 0f, airTime = 0f;
            for (int i = 0; i < 40; i++)
            {
                s = Run(s, to, 0f);
                foreach (var f in new[] { s.Left, s.Right })
                    if (f.Stepping) maxLift = Mathf.Max(maxLift, FootPlanter.Ankle(f, 1f).y - Ankle);
                if (s.Left.Stepping) airTime += Dt;
            }
            Assert.AreEqual(FootPlanter.StepLift, maxLift, 0.005f, "levée de 6 cm");
            Assert.AreEqual(FootPlanter.StepTime, airTime, 2f * Dt, "durée d'un pas");
        }

        /// <summary>
        /// Un seul pied en l'air à la fois, même en marche rapide ; seul le départ brusque laisse brièvement les deux pieds
        /// en l'air (pas de rattrapage, voir <see cref="SuddenStart_PlantedFeet_StayWithinLegReach"/>).
        /// </summary>
        [Test]
        public void OnlyOneFootInTheAir_AtATime_EvenWalkingFast()
        {
            var s = Run(default, Vector3.zero, 0f);
            int steps = 0;
            bool wasStepping = false;
            float both = 0f;
            for (float t = 0f; t < 3f; t += Dt)
            {
                var at = new Vector3(0f, 0f, 2f * t); // locomotion au stick, 2 m/s
                s = Run(s, at, 0f);
                if (s.Left.Stepping && s.Right.Stepping) both += Dt;
                if (t >= 0.6f) Assert.IsFalse(s.Left.Stepping && s.Right.Stepping, $"deux pieds en l'air à {t:0.00} s");
                bool stepping = s.Left.Stepping || s.Right.Stepping;
                if (stepping && !wasStepping) steps++;
                wasStepping = stepping;
            }
            Assert.Greater(steps, 0);
            Assert.LessOrEqual(both, 0.2f, "deux pieds en l'air brièvement au départ, pas plus");
        }

        /// <summary>
        /// Stick poussé d'un coup à fond depuis l'arrêt (ou en courant de côté) : aucun pied posé ne reste au-delà de la
        /// portée de la jambe (<see cref="Reach"/>, talon levé), dès le premier pas.
        /// </summary>
        [Test]
        public void SuddenStart_PlantedFeet_StayWithinLegReach([Values(0.5f, 1f, 2f, 3f, RunRules.Run)] float speed, [Values(0f, 90f)] float heading)
        {
            var s = Run(default, Vector3.zero, 0f, 0.2f);
            var dir = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            for (float t = 0f; t < 2.5f; t += Dt)
            {
                var at = dir * (speed * t);
                s = Run(s, at, 0f);
                var (l, r) = Ideal(at, 0f);
                if (!s.Left.Stepping) Assert.Less(Flat(s.Left.Planted - l), Reach, $"pied gauche posé trop loin à {t:0.00} s");
                if (!s.Right.Stepping) Assert.Less(Flat(s.Right.Planted - r), Reach, $"pied droit posé trop loin à {t:0.00} s");
            }
        }

        [Test]
        public void WalkingFast_PlantedFeet_NeverSlide_AndStayWithinLegReach()
        {
            var s = Run(default, Vector3.zero, 0f);
            Vector3? plantedL = null;
            for (float t = 0f; t < 3f; t += Dt)
            {
                var at = new Vector3(0f, 0f, 2f * t);
                s = Run(s, at, 0f);
                var (l, r) = Ideal(at, 0f);
                // En marche établie (après le démarrage), chaque pied posé reste à portée de jambe (<see cref="Reach"/>, talon levé).
                if (t < 0.6f) { plantedL = s.Left.Stepping ? (Vector3?)null : s.Left.Planted; continue; }
                if (!s.Left.Stepping) Assert.Less(Flat(s.Left.Planted - l), Reach, $"pied gauche trop loin à {t:0.00} s");
                if (!s.Right.Stepping) Assert.Less(Flat(s.Right.Planted - r), Reach, $"pied droit trop loin à {t:0.00} s");
                // Un pied posé ne glisse pas : il garde sa place jusqu'à son pas suivant.
                if (s.Left.Stepping) plantedL = null;
                else
                {
                    var p = s.Left.Planted;
                    if (plantedL.HasValue) Assert.Less(Vector3.Distance(p, plantedL.Value), 1e-5f, "pied gauche qui glisse");
                    plantedL = p;
                }
            }
        }

        [Test]
        public void Steps_TheFarthestFootFirst()
        {
            var s = Run(default, Vector3.zero, 0f);
            // Bassin parti à droite en tournant de 30° vers la droite : les deux pieds doivent bouger, le gauche est le plus loin.
            s = Run(s, new Vector3(0.25f, 0f, 0.10f), 30f);
            Assert.IsTrue(s.Left.Stepping && !s.Right.Stepping, "le pied gauche part le premier");
        }

        [Test]
        public void Teleport_SnapsBothFeet()
        {
            var s = Run(default, Vector3.zero, 0f);
            s = Run(s, new Vector3(5f, 0f, 3f), 90f);
            var (l, r) = Ideal(new Vector3(5f, 0f, 3f), 90f);
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Left, 1f), l), 1e-4f);
            Assert.Less(Vector3.Distance(FootPlanter.Ankle(s.Right, 1f), r), 1e-4f);
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping);
        }

        /// <summary>De vraies foulées, pas des petits pas : longues, alternées, talon levé derrière et pointe levée devant.</summary>
        [TestCase(2f, 0.55f, 0.85f)]
        [TestCase(RunRules.Run, 0.75f, 1.2f)]
        public void Strides_AreLong_Alternate_AndRollTheFoot(float speed, float least, float most)
        {
            var s = Run(default, Vector3.zero, 0f);
            float maxPitch = 0f, minPitch = 0f, up = 0f, down = 0f;
            var landed = new System.Collections.Generic.List<(bool left, float z)>();
            bool l = false, r = false;
            for (float t = 0f; t < 5f; t += Dt)
            {
                s = Run(s, new Vector3(0f, 0f, speed * t), 0f);
                if (t > 1.5f)
                {
                    if (l && !s.Left.Stepping) landed.Add((true, s.Left.Planted.z));
                    if (r && !s.Right.Stepping) landed.Add((false, s.Right.Planted.z));
                    maxPitch = Mathf.Max(maxPitch, s.Left.Pitch);
                    minPitch = Mathf.Min(minPitch, s.Left.Pitch);
                    up = Mathf.Max(up, s.Bob.y);
                    down = Mathf.Min(down, s.Bob.y);
                }
                (l, r) = (s.Left.Stepping, s.Right.Stepping);
            }
            Assert.Greater(landed.Count, 6);
            for (int i = 1; i < landed.Count; i++)
            {
                Assert.AreNotEqual(landed[i - 1].left, landed[i].left, "un pied puis l'autre");
                Assert.That(landed[i].z - landed[i - 1].z, Is.InRange(least, most), "longueur du pas");
            }
            Assert.Greater(maxPitch, 20f, "talon levé en poussant");
            Assert.Less(minPitch, -8f, "pose du talon");
            Assert.That(up - down, Is.InRange(0.02f, 0.08f), "le corps monte et descend");
        }

        [Test]
        public void Bob_StopsWithTheWalk()
        {
            var s = Run(default, Vector3.zero, 0f);
            for (float t = 0f; t < 2f; t += Dt) s = Run(s, new Vector3(0f, 0f, 2f * t), 0f);
            s = Run(s, new Vector3(0f, 0f, 4f), 0f, 1.5f);
            Assert.Less(s.Bob.magnitude, 0.002f);
        }

        /// <summary>Avance à cette vitesse (m/s) pendant ce temps ; <paramref name="each"/> voit chaque image de la seconde moitié.</summary>
        static FeetState Go(Vector3 speed, float seconds, System.Action<FeetState> each = null, bool hurt = false, float trunk = 1f)
        {
            var s = Run(default, Vector3.zero, 0f);
            for (float t = 0f; t < seconds; t += Dt)
            {
                var (l, r) = Ideal(speed * t, 0f);
                s = FootPlanter.Update(s, l, r, 0f, Dt, 1f, trunk, hurt);
                if (t > seconds * 0.5f) each?.Invoke(s);
            }
            return s;
        }

        [Test]
        public void Running_HasFlight_WalkingHasNot()
        {
            int air = 0, all = 0;
            Go(Vector3.forward * RunRules.Run, 4f, s => { all++; if (s.Left.Stepping && s.Right.Stepping) air++; });
            Assert.That(air / (float)all, Is.InRange(0.08f, 0.6f), "les deux pieds en l'air à chaque foulée de course");
            Go(Vector3.forward * RunRules.Walk, 4f, s => Assert.IsFalse(s.Left.Stepping && s.Right.Stepping, "en marchant, toujours un pied au sol"));
        }

        [Test]
        public void HeavyWeapon_ShowsInTheWalk_LightDoesNot()
        {
            float bob = 0f;
            FeetState Carry(float load)
            {
                bob = 0f;
                var s = Run(default, Vector3.zero, 0f);
                for (float t = 0f; t < 2f; t += Dt)
                {
                    var (l, r) = Ideal(Vector3.forward * RunRules.Walk * t, 0f);
                    s = FootPlanter.Update(s, l, r, 0f, Dt, 1f, load: load);
                    bob = Mathf.Max(bob, Mathf.Abs(s.Bob.y));
                }
                return s;
            }
            Assert.AreEqual(0f, WeaponWeight.Load(WeaponId.Pistol));
            Assert.AreEqual(1f, WeaponWeight.Load(WeaponId.Sniper), 1e-3f);
            var none = Carry(0f);
            float before = bob;
            var heavy = Carry(1f);
            Assert.Less(heavy.Gait.Lean, none.Gait.Lean - 3f, "le buste recule pour porter");
            Assert.AreEqual(before, bob, before * 0.1f, "la vue ne balance pas plus");
        }

        [Test]
        public void Trunk_LeansIntoTheRun_TwistsBothWays_AndComesBack()
        {
            float most = 0f, least = 0f;
            var run = Go(Vector3.forward * RunRules.Run, 4f, s =>
            {
                most = Mathf.Max(most, s.Gait.Hips);
                least = Mathf.Min(least, s.Gait.Hips);
                Assert.LessOrEqual(s.Gait.Hips * s.Gait.Shoulders, 0f, "épaules et bassin en sens contraire");
            });
            Assert.That(run.Gait.Lean, Is.InRange(8f, 14f), "buste penché en courant");
            Assert.Greater(most, 2f);
            Assert.Less(least, -2f);
            var walk = Go(Vector3.forward * RunRules.Walk, 4f);
            Assert.That(walk.Gait.Lean, Is.InRange(0.5f, 5f), "presque droit en marchant");
            // L'arrêt net : il freine en arrière, puis se redresse.
            float back = 0f;
            var s2 = run;
            for (int i = 0; i < 144; i++) { s2 = Run(s2, Vector3.forward * (RunRules.Run * 4f), 0f); back = Mathf.Min(back, s2.Gait.Lean); }
            Assert.Less(back, -1f, "freine");
            Assert.Less(Mathf.Abs(s2.Gait.Lean), 0.3f, "puis se redresse");
        }

        [Test]
        public void InTheHeadset_TheOwnTrunkKeepsStill()
        {
            Go(Vector3.forward * RunRules.Run, 3f, s => Assert.AreEqual(0f, Mathf.Abs(s.Gait.Lean) + Mathf.Abs(s.Gait.Hips) + Mathf.Abs(s.Gait.Roll), 1e-5f), trunk: 0f);
        }

        [Test]
        public void SideSteps_NeverCrossTheFeet([Values(-1.8f, 1.8f)] float speed)
        {
            Go(Vector3.right * speed, 4f, s => Assert.Greater(FootPlanter.Ankle(s.Right, 1f).x - FootPlanter.Ankle(s.Left, 1f).x, 0.03f, "les pieds se croisent"));
        }

        [Test]
        public void EachLanding_IsHeardOnce_AndNotWhenStanding()
        {
            var s = Go(Vector3.forward * RunRules.Walk, 5f);
            Assert.That(s.Landed, Is.InRange(11, 20), "un bruit par pas");
            int before = s.Landed;
            s = Run(s, Vector3.forward * (RunRules.Walk * 5f), 0f, 1.5f);
            Assert.LessOrEqual(s.Landed - before, 2, "à l'arrêt, plus de bruit");
        }

        [Test]
        public void Hurt_HeLimps()
        {
            float Uneven(bool hurt)
            {
                float left = 0f, right = 0f;
                bool l = false, r = false;
                Go(Vector3.forward * 1.8f, 6f, s =>
                {
                    float gap = s.Left.Planted.z - s.Right.Planted.z;
                    if (l && !s.Left.Stepping) left = gap;
                    if (r && !s.Right.Stepping) right = -gap;
                    (l, r) = (s.Left.Stepping, s.Right.Stepping);
                }, hurt);
                return left - right;
            }
            Assert.Less(Mathf.Abs(Uneven(false)), 0.06f, "bien portant : pas égaux");
            Assert.Greater(Uneven(true), 0.10f, "blessé : un grand pas, un petit");
        }

        /// <summary>Escalier : marches de 17 cm tous les 29 cm. Le corps monte une pente lisse ; chaque pied se pose sur une vraie marche.</summary>
        [Test]
        public void OnStairs_EachFootLandsOnATread([Values(1f, -1f)] float way)
        {
            float Step(float z) => Mathf.Floor(z / 0.29f) * 0.17f;
            var s = default(FeetState);
            int landed = 0;
            bool was = false;
            for (float t = 0f; t < 4f; t += Dt)
            {
                float z = way * 1.4f * t;
                var (l, r) = Ideal(new Vector3(0f, z / 0.29f * 0.17f, z), 0f);
                s = FootPlanter.Update(s, l, r, 0f, Dt, 1f, ground: at => Step(at.z));
                Assert.AreEqual(0f, s.Air, 1e-5f, "dans l'escalier, il n'est pas en l'air");
                if (was && !s.Left.Stepping && t > 0.5f)
                {
                    landed++;
                    Assert.AreEqual(Step(s.Left.Planted.z) + Ankle, s.Left.Planted.y, 0.002f, "pied posé dans le vide ou dans la marche");
                }
                was = s.Left.Stepping;
            }
            Assert.Greater(landed, 3);
        }

        [Test]
        public void InTheAir_LegsTuck_ThenComeBackToTheGround()
        {
            var s = Run(default, Vector3.zero, 0f);
            float Fly(float t) => 1.4f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.7f));
            float low = 1f;
            for (float t = 0f; t < 1.6f; t += Dt)
            {
                var at = new Vector3(0f, Fly(t), 3f * Mathf.Min(t, 0.7f));
                var (l, r) = Ideal(at, 0f);
                s = FootPlanter.Update(s, l, r, 0f, Dt, 1f, ground: p => p.y < 1f ? 0f : (float?)null);
                if (Mathf.Abs(t - 0.4f) < Dt) low = Mathf.Min(FootPlanter.Ankle(s.Left, 1f).y, FootPlanter.Ankle(s.Right, 1f).y) - at.y;
            }
            Assert.Greater(low, Ankle + 0.1f, "jambes repliées en l'air");
            Assert.AreEqual(0f, s.Air, 1e-5f);
            Assert.AreEqual(Ankle, s.Left.Planted.y, 0.002f);
            Assert.AreEqual(Ankle, s.Right.Planted.y, 0.002f);
            Assert.IsFalse(s.Left.Stepping || s.Right.Stepping);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
