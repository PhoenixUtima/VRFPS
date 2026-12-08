using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Logique pure des mains : courbes de flexion, lissage, quantification, poses de prise, point collé.</summary>
    public class HandPoseTests
    {
        static float[] Angles() => new float[HandJoint.Count];

        // ---------- Entrées des manettes ----------

        [Test]
        public void FromController_GripCurlsLastThreeFingers_TriggerCurlsIndex()
        {
            var f = HandPoseInput.FromController(grip: 0.8f, trigger: 0.3f, thumbTouched: false, hasThumbTouch: true);
            Assert.AreEqual(0.8f, f.Grip, 1e-5f);
            Assert.AreEqual(0.3f, f.Index, 1e-5f);
        }

        [Test]
        public void FromController_ThumbDownWhenTouching()
        {
            var f = HandPoseInput.FromController(0f, 0f, thumbTouched: true, hasThumbTouch: true);
            Assert.AreEqual(1f, f.Thumb, 1e-5f);
        }

        [Test]
        public void FromController_NoTouchSensor_ThumbFollowsGrip()
        {
            var f = HandPoseInput.FromController(0.6f, 0f, thumbTouched: false, hasThumbTouch: false);
            Assert.AreEqual(0.6f, f.Thumb, 1e-5f);
        }

        [Test]
        public void FromController_TouchSensorButNotTouching_ThumbRaisedMore()
        {
            var lifted = HandPoseInput.FromController(1f, 0f, thumbTouched: false, hasThumbTouch: true);
            var touching = HandPoseInput.FromController(1f, 0f, thumbTouched: true, hasThumbTouch: true);
            Assert.Less(lifted.Thumb, touching.Thumb);
        }

        [Test]
        public void FromController_ClampsOutOfRange()
        {
            var f = HandPoseInput.FromController(1.4f, -0.2f, false, false);
            Assert.AreEqual(1f, f.Grip, 1e-5f);
            Assert.AreEqual(0f, f.Index, 1e-5f);
        }

        // ---------- Courbes de flexion ----------

        [Test]
        public void Free_AtRest_HandSlightlyFlexed()
        {
            var a = Angles();
            HandPoses.Free(HandFlex.Open, a);
            for (int finger = 0; finger < 4; finger++)
                for (int j = 0; j < 3; j++)
                {
                    float v = a[HandJoint.Finger(finger, j)];
                    Assert.Greater(v, 2f, $"doigt {finger} jointure {j} : un peu fléchi au repos");
                    Assert.Less(v, 30f, $"doigt {finger} jointure {j} : pas fermé au repos");
                }
        }

        [Test]
        public void Free_RestCascade_PinkyMoreFlexedThanIndex()
        {
            var a = Angles();
            HandPoses.Free(HandFlex.Open, a);
            Assert.Greater(a[HandJoint.Finger(3, 1)], a[HandJoint.Finger(0, 1)]);
        }

        [Test]
        public void Free_GripCurlsMiddleRingPinky_NotIndex()
        {
            var open = Angles(); var closed = Angles();
            HandPoses.Free(new HandFlex(0f, 0f, 0f), open);
            HandPoses.Free(new HandFlex(0f, 0f, 1f), closed);
            for (int finger = 1; finger < 4; finger++)
                for (int j = 0; j < 3; j++)
                    Assert.Greater(closed[HandJoint.Finger(finger, j)], open[HandJoint.Finger(finger, j)] + 30f);
            for (int j = 0; j < 3; j++)
                Assert.AreEqual(open[HandJoint.Finger(0, j)], closed[HandJoint.Finger(0, j)], 1e-4f, "l'index ne suit pas la gâchette latérale");
        }

        [Test]
        public void Free_TriggerCurlsIndexOnly()
        {
            var open = Angles(); var pulled = Angles();
            HandPoses.Free(new HandFlex(0f, 0f, 0f), open);
            HandPoses.Free(new HandFlex(0f, 1f, 0f), pulled);
            for (int j = 0; j < 3; j++)
                Assert.Greater(pulled[HandJoint.Finger(0, j)], open[HandJoint.Finger(0, j)] + 20f);
            Assert.AreEqual(open[HandJoint.Finger(1, 1)], pulled[HandJoint.Finger(1, 1)], 1e-4f);
        }

        [Test]
        public void Free_FlexCurveIsMonotonic()
        {
            var prev = Angles(); var cur = Angles();
            HandPoses.Free(new HandFlex(0f, 0f, 0f), prev);
            for (int i = 1; i <= 20; i++)
            {
                float v = i / 20f;
                HandPoses.Free(new HandFlex(v, v, v), cur);
                for (int k = HandJoint.ThumbCmc; k < HandJoint.Count; k++)
                    Assert.GreaterOrEqual(cur[k], prev[k] - 1e-4f, $"jointure {k} à {v}");
                System.Array.Copy(cur, prev, cur.Length);
            }
        }

        [Test]
        public void Free_ThumbLowersWithThumbFlex()
        {
            var up = Angles(); var down = Angles();
            HandPoses.Free(new HandFlex(0f, 0f, 0f), up);
            HandPoses.Free(new HandFlex(1f, 0f, 0f), down);
            Assert.Greater(down[HandJoint.ThumbCmc], up[HandJoint.ThumbCmc]);
            Assert.Greater(down[HandJoint.ThumbMcp], up[HandJoint.ThumbMcp]);
        }

        // ---------- Lissage ----------

        [Test]
        public void Smooth_MovesTowardTarget_WithoutOvershoot()
        {
            float v = HandPoseInput.Smooth(0f, 1f, 0.01f, HandPoseInput.SmoothTime);
            Assert.Greater(v, 0f);
            Assert.Less(v, 1f);
            Assert.AreEqual(1f, HandPoseInput.Smooth(0f, 1f, 10f, HandPoseInput.SmoothTime), 1e-4f);
        }

        [Test]
        public void Smooth_IsFrameRateIndependent()
        {
            float a = 0f, b = 0f;
            for (int i = 0; i < 9; i++) a = HandPoseInput.Smooth(a, 1f, 1f / 90f, 0.05f);
            for (int i = 0; i < 3; i++) b = HandPoseInput.Smooth(b, 1f, 1f / 30f, 0.05f);
            Assert.AreEqual(a, b, 1e-4f);
        }

        [Test]
        public void Smooth_ZeroDelta_NoChange()
        {
            Assert.AreEqual(0.3f, HandPoseInput.Smooth(0.3f, 1f, 0f, 0.05f), 1e-6f);
        }

        [Test]
        public void HandFlexSmooth_SmoothsEachValue()
        {
            var s = HandFlex.Smooth(new HandFlex(0f, 0f, 0f), new HandFlex(1f, 1f, 1f), 0.02f, 0.05f);
            Assert.Greater(s.Thumb, 0f); Assert.Less(s.Thumb, 1f);
            Assert.AreEqual(s.Thumb, s.Index, 1e-6f);
            Assert.AreEqual(s.Index, s.Grip, 1e-6f);
        }

        // ---------- Quantification ----------

        [Test]
        public void Quantize_RoundTrip_WithinHalfStep()
        {
            for (int i = 0; i <= 100; i++)
            {
                float v = i / 100f;
                Assert.AreEqual(v, HandPoseInput.Dequantize(HandPoseInput.Quantize(v)), 0.5f / 255f + 1e-6f);
            }
        }

        [Test]
        public void Quantize_Extremes_AndClamp()
        {
            Assert.AreEqual(0, HandPoseInput.Quantize(0f));
            Assert.AreEqual(255, HandPoseInput.Quantize(1f));
            Assert.AreEqual(255, HandPoseInput.Quantize(3f));
            Assert.AreEqual(0, HandPoseInput.Quantize(-1f));
            Assert.AreEqual(1f, HandPoseInput.Dequantize(255), 1e-6f);
        }

        [Test]
        public void ShouldSend_IgnoresOneStepNoise_ButSendsEndStops()
        {
            Assert.IsFalse(HandPoseInput.ShouldSend(100, 100));
            Assert.IsFalse(HandPoseInput.ShouldSend(100, 101), "bruit d'un cran");
            Assert.IsTrue(HandPoseInput.ShouldSend(100, 102));
            Assert.IsTrue(HandPoseInput.ShouldSend(1, 0), "retour exact à la main ouverte");
            Assert.IsTrue(HandPoseInput.ShouldSend(254, 255), "main fermée");
        }

        // ---------- Pose « crosse » ----------

        [Test]
        public void Crosse_IndexFollowsTrigger()
        {
            var rest = Angles(); var pulled = Angles();
            HandPoses.Crosse(0f, 1f, rest);
            HandPoses.Crosse(1f, 1f, pulled);
            Assert.Greater(pulled[HandJoint.Finger(0, 1)], rest[HandJoint.Finger(0, 1)] + 20f, "l'index presse la détente");
            Assert.Greater(pulled[HandJoint.Finger(0, 0)], rest[HandJoint.Finger(0, 0)]);
            // Les autres doigts restent enroulés quelle que soit la gâchette.
            for (int finger = 1; finger < 4; finger++)
                for (int j = 0; j < 3; j++)
                    Assert.AreEqual(rest[HandJoint.Finger(finger, j)], pulled[HandJoint.Finger(finger, j)], 1e-4f);
        }

        [Test]
        public void Crosse_IndexLessCurledThanWrappedFingers()
        {
            var a = Angles();
            HandPoses.Crosse(0f, 1f, a);
            Assert.Less(a[HandJoint.Finger(0, 1)], a[HandJoint.Finger(1, 1)], "l'index sur la queue de détente, pas enroulé");
            Assert.Greater(a[HandJoint.Finger(1, 0)], 50f, "majeur enroulé sur la poignée");
            Assert.Greater(a[HandJoint.Finger(1, 1)], 60f);
        }

        [Test]
        public void Crosse_TriggerNotTouched_IndexStraightAlongTheGuard()
        {
            var safe = Angles(); var onTrigger = Angles();
            HandPoses.Crosse(0f, 0f, safe);
            HandPoses.Crosse(0f, 1f, onTrigger);
            for (int j = 0; j < 3; j++) Assert.LessOrEqual(safe[HandJoint.Finger(0, j)], 15f, $"index tendu (jointure {j})");
            Assert.Greater(onTrigger[HandJoint.Finger(0, 0)], safe[HandJoint.Finger(0, 0)] + 20f, "le doigt entre dans le pontet");
            for (int finger = 1; finger < 4; finger++)
                for (int j = 0; j < 3; j++)
                    Assert.AreEqual(onTrigger[HandJoint.Finger(finger, j)], safe[HandJoint.Finger(finger, j)], 1e-4f);
        }

        [Test]
        public void Crosse_SafeIndex_IsRaisedTowardTheThumb_OnlyWhenOffTrigger()
        {
            var safe = Angles(); var onTrigger = Angles(); var free = Angles();
            HandPoses.Crosse(0f, 0f, safe);
            HandPoses.Crosse(0f, 1f, onTrigger);
            HandPoses.Free(HandFlex.Open, free);
            Assert.Greater(safe[HandJoint.IndexSpread], 10f, "index relevé le long de la carcasse");
            Assert.AreEqual(0f, onTrigger[HandJoint.IndexSpread], 1e-4f);
            Assert.AreEqual(0f, free[HandJoint.IndexSpread], 1e-4f);
        }

        [Test]
        public void Crosse_WithAFit_UsesItsAngles_AndBlendsTheIndexSpread()
        {
            var fit = new CrosseFit
            {
                Wrap = new[] { 70f, 80f, 40f, 71f, 81f, 41f, 72f, 82f, 42f },
                Thumb = new[] { 5f, 50f, 10f, 3f },
                IndexSafe = new[] { 8f, 2f, 1f }, IndexSafeSpread = 15f,
                IndexRest = new[] { 30f, 70f, 60f }, IndexRestSpread = 12f,
                IndexPulled = new[] { 32f, 76f, 64f },
            };
            var safe = Angles(); var half = Angles(); var onTrigger = Angles();
            HandPoses.Crosse(0f, 0f, safe, fit);
            HandPoses.Crosse(0f, 0.5f, half, fit);
            HandPoses.Crosse(0f, 1f, onTrigger, fit);
            Assert.AreEqual(15f, safe[HandJoint.IndexSpread], 1e-4f);
            Assert.AreEqual(13.5f, half[HandJoint.IndexSpread], 1e-4f);
            Assert.AreEqual(12f, onTrigger[HandJoint.IndexSpread], 1e-4f, "écart pour passer dans le pontet");
            Assert.AreEqual(30f, onTrigger[HandJoint.Finger(0, 0)], 1e-4f);
            Assert.AreEqual(81f, safe[HandJoint.Finger(2, 1)], 1e-4f);
            Assert.AreEqual(50f, safe[1], 1e-4f);
            Assert.AreEqual(Vector3.zero, CrosseFit.OffsetFor(null, HandSide.Left));
            fit.Offset = new Vector3(0.002f, -0.01f, -0.02f);
            Assert.AreEqual(new Vector3(-0.002f, -0.01f, -0.02f), CrosseFit.OffsetFor(fit, HandSide.Left), "gauche en miroir");
        }

        [Test]
        public void Crosse_PressingCountsAsTouching()
        {
            Assert.AreEqual(1f, HandPoseInput.FromController(0f, 0.4f, false, true, triggerTouched: false).Touch,
                "manette sans capteur de contact : appuyer = doigt sur la détente");
            Assert.AreEqual(0f, HandPoseInput.FromController(0f, 0.005f, false, true, triggerTouched: false).Touch,
                "bruit de gâchette au repos : pas un appui");
        }

        [Test]
        public void Crosse_AfterReleasingTheTrigger_IndexReturnsToSafety_DespiteSmoothing()
        {
            // Tir puis doigt levé : la flexion lissée décroît sans jamais valoir exactement 0.
            var flex = new HandFlex(0f, 1f, 1f, 1f);
            var target = HandPoseInput.FromController(1f, 0f, false, true, triggerTouched: false);
            for (int i = 0; i < 27; i++) flex = HandFlex.Smooth(flex, target, 1f / 90f, HandPoseInput.SmoothTime);
            Assert.Greater(flex.Index, 0f, "hypothèse du test : l'index lissé n'est pas encore à 0");
            var a = Angles();
            HandPoses.Solve(HandPoseMode.Crosse, flex, a);
            Assert.Greater(a[HandJoint.IndexSpread], 10f, "0,3 s après : index revenu le long du pontet");
        }

        [Test]
        public void FromController_TriggerTouch_SetsTouch()
        {
            Assert.AreEqual(1f, HandPoseInput.FromController(0f, 0f, false, true, triggerTouched: true).Touch);
            Assert.AreEqual(0f, HandPoseInput.FromController(0f, 0f, false, true, triggerTouched: false).Touch);
            Assert.AreEqual(1f, HandPoseInput.FromController(0f, 0.2f, false, true, triggerTouched: false).Touch, "appui sans contact détecté");
        }

        [Test]
        public void FlexNet_CarriesTriggerTouch()
        {
            var net = VRFPS.Player.Hands.HandFlexNet.From(new HandFlex(0f, 0f, 0f, 1f), new HandFlex(0f, 0f, 0f, 0f));
            Assert.AreEqual(1f, net.Get(HandSide.Left).Touch, 1e-3f);
            Assert.AreEqual(0f, net.Get(HandSide.Right).Touch, 1e-3f);
            Assert.IsTrue(VRFPS.Player.Hands.HandFlexNet.Significant(VRFPS.Player.Hands.HandFlexNet.From(HandFlex.Open, HandFlex.Open), net));
        }

        [Test]
        public void Support_FingersWrapped_IndexAlmostAsOthers()
        {
            var a = Angles();
            HandPoses.Support(0f, a);
            for (int finger = 0; finger < 4; finger++)
                Assert.Greater(a[HandJoint.Finger(finger, 1)], 40f, $"doigt {finger} enroulé sur le garde-main");
        }

        [Test]
        public void Solve_DispatchesByMode()
        {
            var a = Angles(); var b = Angles();
            var f = new HandFlex(0.2f, 0.7f, 0.1f, 1f);
            HandPoses.Solve(HandPoseMode.Crosse, f, a);
            HandPoses.Crosse(0.7f, 1f, b);
            CollectionAssert.AreEqual(b, a);
            HandPoses.Solve(HandPoseMode.Free, f, a);
            HandPoses.Free(f, b);
            CollectionAssert.AreEqual(b, a);
        }

        [Test]
        public void Blend_InterpolatesEachJoint()
        {
            var a = Angles(); var b = Angles(); var r = Angles();
            for (int i = 0; i < a.Length; i++) { a[i] = 0f; b[i] = 10f * i; }
            HandPoses.Blend(a, b, 0.25f, r);
            for (int i = 0; i < a.Length; i++) Assert.AreEqual(2.5f * i, r[i], 1e-4f);
        }

        // ---------- Point collé sur le canon ----------

        [Test]
        public void ClosestOnSegment_ClampsToEnds()
        {
            var a = new Vector3(0f, 0f, 0f); var b = new Vector3(0f, 0f, 1f);
            Assert.Less(Vector3.Distance(new Vector3(0f, 0f, 0.4f), HandPoseSnap.ClosestOnSegment(a, b, new Vector3(0.3f, -0.1f, 0.4f))), 1e-5f);
            Assert.Less(Vector3.Distance(b, HandPoseSnap.ClosestOnSegment(a, b, new Vector3(0f, 0.2f, 3f))), 1e-5f);
            Assert.Less(Vector3.Distance(a, HandPoseSnap.ClosestOnSegment(a, b, new Vector3(0f, 0f, -2f))), 1e-5f);
        }

        [Test]
        public void ClosestOnSegment_DegenerateSegment_ReturnsStart()
        {
            var a = new Vector3(1f, 2f, 3f);
            Assert.Less(Vector3.Distance(a, HandPoseSnap.ClosestOnSegment(a, a, Vector3.zero)), 1e-5f);
        }

        [Test]
        public void OnBarrel_FistAxisAlongBarrel_PointNearestToHand()
        {
            var start = new Vector3(0f, 1f, 0.2f); var end = new Vector3(0f, 1f, 0.5f);
            var handRot = Quaternion.Euler(0f, 0f, 70f) * Quaternion.Euler(80f, 0f, 0f); // poing à peu près dans l'axe, roulé
            var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0.05f, 0.95f, 0.33f), handRot, radialOffset: 0f, backSign: 1f);
            Assert.Less(Vector3.Distance(new Vector3(0f, 1f, 0.33f), p.position), 1e-4f);
            Assert.Less(Vector3.Angle(p.rotation * Vector3.up, Vector3.forward), 0.01f, "axe du poing = axe du canon (vers la bouche)");
        }

        [Test]
        public void UnderGrip_PalmUp_FistAlongBarrel_FingersToOtherSide()
        {
            var weapon = Quaternion.Euler(10f, 30f, 0f);
            foreach (float back in new[] { -1f, 1f })
            {
                var r = HandPoseSnap.UnderGrip(weapon, back);
                Assert.Less(Vector3.Angle(r * Vector3.up, weapon * Vector3.forward), 0.01f, "axe du poing vers la bouche");
                Assert.Less(Vector3.Angle(r * (Vector3.right * -back), weapon * Vector3.up), 0.01f, "paume vers le haut");
                Assert.Less(Vector3.Angle(r * Vector3.forward, weapon * (Vector3.right * -back)), 0.01f,
                    "doigts vers l'autre flanc (main gauche : à droite)");
            }
        }

        [Test]
        public void OnBarrel_NearPerpendicular_KeepsPreviousSide_NoFlicker()
        {
            var start = new Vector3(0f, 1f, 0f); var end = new Vector3(0f, 1f, 0.4f);
            // Poing presque perpendiculaire au canon : le signe du produit scalaire oscille autour de 0.
            bool reversed = false;
            Quaternion? last = null;
            foreach (float tilt in new[] { 2f, -2f, 3f, -4f, 1f, -1f })
            {
                var handRot = Quaternion.Euler(90f + tilt, 0f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0.95f, 0.2f), handRot, 0f, 1f, ref reversed);
                if (last.HasValue) Assert.Less(Quaternion.Angle(last.Value, p.rotation), 20f, $"pas de bascule à {tilt}°");
                last = p.rotation;
            }
            Assert.IsFalse(reversed);
            var down = Quaternion.LookRotation(Vector3.up, Vector3.back); // poing pointé vers l'arrière du canon
            HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0.95f, 0.2f), down, 0f, 1f, ref reversed);
            Assert.IsTrue(reversed, "franchement retourné : bascule");
        }

        [Test]
        public void OnBarrel_OneShot_NearPerpendicular_FollowsTheActualSide()
        {
            var start = new Vector3(0f, 1f, 0f); var end = new Vector3(0f, 1f, 0.4f);
            var handRot = Quaternion.Euler(-6f, 0f, 0f); // poing vertical, légèrement penché vers l'arrière (cos < 0)
            var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0.95f, 0.2f), handRot, 0f, 1f);
            Assert.Less(Vector3.Dot(p.rotation * Vector3.up, (end - start).normalized), -0.9f,
                "sans mémoire : le côté de la main réelle (retourné), pas un parti pris");
        }

        [Test]
        public void OnBarrel_KeepsRollAroundBarrel()
        {
            var start = Vector3.zero; var end = new Vector3(0f, 0f, 0.3f);
            // Main dont le poing est déjà dans l'axe : aucune rotation ne doit être ajoutée.
            var handRot = Quaternion.LookRotation(new Vector3(1f, -1f, 0f).normalized, Vector3.forward);
            var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0f, 0.1f), handRot, 0f, 1f);
            Assert.Less(Quaternion.Angle(handRot, p.rotation), 0.01f);
        }

        [Test]
        public void OnBarrel_RadialOffset_AlongBackOfHand()
        {
            var start = Vector3.zero; var end = new Vector3(0f, 0f, 0.3f);
            var handRot = Quaternion.LookRotation(Vector3.down, Vector3.forward); // dos de la main droite (+X) vers +X monde
            var right = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0f, 0.1f), handRot, 0.01f, 1f);
            Assert.Less(Vector3.Distance(new Vector3(0.01f, 0f, 0.1f), right.position), 1e-4f);
            var left = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0f, 0.1f), handRot, 0.01f, -1f);
            Assert.Less(Vector3.Distance(new Vector3(-0.01f, 0f, 0.1f), left.position), 1e-4f, "main gauche : dos de la main vers -X");
        }

        [Test]
        public void OnBarrel_HandReversed_KeptReversed_WithoutNaN()
        {
            var start = Vector3.zero; var end = new Vector3(0f, 0f, 0.3f);
            var handRot = Quaternion.LookRotation(Vector3.up, Vector3.back); // poing exactement à contresens (paume vers le bas)
            var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0f, 0.1f), handRot, 0f, 1f);
            Assert.IsFalse(float.IsNaN(p.rotation.x));
            Assert.Less(Quaternion.Angle(handRot, p.rotation), 0.5f, "la main reste comme elle est");
        }

        [TestCase(0f)]
        [TestCase(35f)]
        [TestCase(-60f)]
        public void OnBarrel_PalmDown_WristRollIsKept(float roll)
        {
            // Poignet tourné de 180° (paume vers le bas) : le poing pointe vers l'arrière du canon, un peu de travers.
            var start = Vector3.zero; var end = new Vector3(0f, 0f, 0.3f);
            var fist = new Vector3(0.25f, 0.15f, -1f).normalized;
            var handRot = Quaternion.AngleAxis(roll, fist) * Quaternion.FromToRotation(Vector3.up, fist) * Quaternion.Euler(0f, 180f, 0f);
            var p = HandPoseSnap.OnBarrel(start, end, new Vector3(0f, 0f, 0.1f), handRot, 0f, 1f);
            Assert.Less(Vector3.Angle(p.rotation * Vector3.up, Vector3.back), 0.5f, "poing dans l'axe, vers l'arrière");
            Assert.Less(Quaternion.Angle(handRot, p.rotation), 20f, "rotation minimale : le dos de la main reste du même côté");
        }

        [Test]
        public void CapsuleAxis_UsesCapCenters()
        {
            HandPoseSnap.CapsuleAxis(new Vector3(0f, 0.1f, 0.3f), 2, 0.3f, 0.04f, out var a, out var b);
            Assert.Less(Vector3.Distance(new Vector3(0f, 0.1f, 0.19f), a), 1e-5f);
            Assert.Less(Vector3.Distance(new Vector3(0f, 0.1f, 0.41f), b), 1e-5f);
            HandPoseSnap.CapsuleAxis(Vector3.zero, 1, 0.05f, 0.04f, out a, out b);
            Assert.Less(Vector3.Distance(a, b), 1e-5f, "capsule plus courte que deux rayons : un point");
        }

        // ---------- Transition collée / libre ----------

        [Test]
        public void AttachBlend_ReachesOneInTransitionTime()
        {
            float w = 0f;
            for (int i = 0; i < 8; i++) w = HandPoseInput.StepAttach(w, true, 0.01f);
            Assert.AreEqual(1f, w, 1e-4f);
            Assert.AreEqual(0.08f, HandPoseInput.AttachSeconds, 1e-6f);
            w = HandPoseInput.StepAttach(w, false, 0.04f);
            Assert.AreEqual(0.5f, w, 1e-4f);
        }

        [Test]
        public void Ease_IsSmoothAndBounded()
        {
            Assert.AreEqual(0f, HandPoseInput.Ease(0f), 1e-6f);
            Assert.AreEqual(1f, HandPoseInput.Ease(1f), 1e-6f);
            Assert.AreEqual(0.5f, HandPoseInput.Ease(0.5f), 1e-6f);
            Assert.Less(HandPoseInput.Ease(0.1f), 0.1f);
        }
    }

    public class HandSizeTests
    {
        static float FingerLength(int finger)
        {
            var b = VRFPS.Player.Hands.HandSkeleton.Get(HandSide.Right);
            float sum = 0f;
            for (int j = 0; j < 3; j++) sum += b[VRFPS.Player.Hands.HandSkeleton.FingerBone(finger, j)].Length;
            return sum;
        }

        [Test]
        public void Fingers_HaveAGlovedAdultLength()
        {
            float middle = FingerLength(1);
            Assert.That(middle, Is.InRange(0.075f, 0.088f), "majeur, de l'articulation au bout");
            Assert.Less(FingerLength(0), middle);
            Assert.Less(FingerLength(3), FingerLength(2));
            var b = VRFPS.Player.Hands.HandSkeleton.Get(HandSide.Right);
            float thumb = 0f;
            for (int j = 0; j < 3; j++) thumb += b[VRFPS.Player.Hands.HandSkeleton.ThumbCmc + j].Length;
            Assert.LessOrEqual(thumb, 0.097f, "pouce");
        }

        [TestCase(HandSide.Right)]
        [TestCase(HandSide.Left)]
        public void IndexSpread_MovesTheIndexTowardTheThumb(HandSide side)
        {
            var b = VRFPS.Player.Hands.HandSkeleton.Get(side);
            int mcp = VRFPS.Player.Hands.HandSkeleton.FingerBone(0, 0);
            var a = new float[HandJoint.Count];
            var straight = VRFPS.Player.Hands.HandSkeleton.LocalRotation(b, mcp, a, side) * Vector3.forward;
            a[HandJoint.IndexSpread] = 20f;
            var spread = VRFPS.Player.Hands.HandSkeleton.LocalRotation(b, mcp, a, side) * Vector3.forward;
            Assert.AreEqual(20f, Vector3.Angle(straight, spread), 0.5f);
            Assert.Greater(spread.y, straight.y + 0.2f, "vers le pouce (+Y de la paume)");
        }
    }
}
