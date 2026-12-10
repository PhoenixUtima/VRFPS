using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Cap du joueur lu sur le casque : seule une vraie rotation à l'horizontale le change.</summary>
    public class HeadHeadingTests
    {
        const float Dt = 1f / 72f;

        static Quaternion Head(float yaw, float pitchDown, float roll = 0f) =>
            Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitchDown, 0f, 0f) * Quaternion.Euler(0f, 0f, roll);

        static void AssertYaw(float expected, float actual, float tolerance, string what) =>
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(expected, actual)), Is.LessThanOrEqualTo(tolerance),
                $"{what} : attendu {expected}, lu {actual}");

        [Test]
        public void HeadYaw_PitchedPast90_DoesNotFlip([Values(0f, 50f, 200f)] float yaw, [Values(-60f, 0f, 60f, 89f, 91f, 120f, 170f)] float pitch) =>
            AssertYaw(yaw, HolsterLayout.HeadYaw(Head(yaw, pitch)), 0.5f, $"tête baissée de {pitch}°");

        [Test]
        public void BendingAllTheWayDown_KeepsHeading([Values(0f, 12f, -15f)] float roll)
        {
            var h = new HeadHeading();
            h.Update(Head(50f, 0f), Dt);
            for (int p = 0; p <= 180; p += 2)
                AssertYaw(50f, h.Update(Head(50f, p, roll * p / 180f), Dt), 20f, $"baissée {p}°, penchée");
            for (int p = 180; p >= 0; p -= 2) h.Update(Head(50f, p, roll * p / 180f), Dt);
            AssertYaw(50f, h.Yaw, 1f, "revenu droit");
        }

        [Test]
        public void CurledUpUpsideDown_WobblingHead_NeverTurnsTheBody()
        {
            var h = new HeadHeading();
            float body = 30f;
            for (int p = 0; p <= 170; p += 2) body = HolsterLayout.FollowYaw(body, h.Update(Head(30f, p), Dt));
            for (int i = 0; i < 720; i++)
            {
                float t = i * Dt;
                var head = Head(30f, 170f + 15f * Mathf.Sin(2f * t), 12f * Mathf.Sin(3.1f * t));
                body = HolsterLayout.FollowYaw(body, h.Update(head, Dt));
                AssertYaw(30f, body, 1f, $"en boule, t = {t:0.00} s");
            }
        }

        [Test]
        public void RealHorizontalTurn_IsFollowed([Values(0f, 60f, 120f, 180f)] float pitch)
        {
            var h = new HeadHeading();
            for (int p = 0; p <= pitch; p += 2) h.Update(Head(0f, p), Dt);
            for (int y = 0; y <= 90; y++) h.Update(Head(y, pitch), Dt);
            AssertYaw(90f, h.Yaw, 2f, $"quart de tour, tête baissée de {pitch}°");
        }

        [Test]
        public void FirstReading_IsTakenAtOnce()
        {
            AssertYaw(140f, new HeadHeading().Update(Head(140f, 30f), Dt), 0.5f, "première lecture");
        }

        [Test]
        public void BackUpright_HeadingIsTheHeadsAgain_WithoutJump()
        {
            var h = new HeadHeading();
            h.Update(Head(0f, 0f), Dt);
            // Boucle en biais, tête à l'envers : l'intégration dérive, le retour à l'endroit recale en douceur.
            for (int i = 0; i <= 90; i++) h.Update(Head(0f, 2f * i, i * 0.5f), Dt);
            for (int i = 0; i <= 90; i++) h.Update(Head(0.5f * i, 180f - 2f * i, 45f - 0.5f * i), Dt);
            float before = h.Yaw;
            for (int i = 0; i < 144; i++)
            {
                float yaw = h.Update(Head(45f, 0f), Dt);
                AssertYaw(before, yaw, 6f, "pas de saut");
                before = yaw;
            }
            AssertYaw(45f, h.Yaw, 0.5f, "recalé");
        }
    }
}
