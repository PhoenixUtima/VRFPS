using System;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class GrenadeRulesTests
    {
        static (float, Vector3)? Floor(Vector3 at, Vector3 way, float far)
        {
            if (way.y >= 0f) return null;
            float d = (at.y - GrenadeRules.Radius) / -way.y;
            return d <= far ? (Mathf.Max(0f, d), Vector3.up) : ((float, Vector3)?)null;
        }

        static GrenadeFlight Throw(Vector3 speed, float seconds, Func<Vector3, Vector3, float, (float, Vector3)?> cast)
        {
            var f = new GrenadeFlight { At = new Vector3(0f, 1.6f, 0f), Speed = speed };
            for (float t = 0f; t < seconds; t += GrenadeFlight.Step) f.Move(cast);
            return f;
        }

        /// <summary>L'aveuglante : de face elle aveugle, de dos presque pas ; un seul éclat, plus doux au casque.</summary>
        [Test]
        public void Flash_DependsOnWhereYouLook_AndRisesOnlyOnce()
        {
            Assert.AreEqual(1f, GrenadeRules.Flash(3f, 0f), 1e-4f);
            Assert.Less(GrenadeRules.Flash(6f, 170f), 0.3f, "dos tourné");
            Assert.AreEqual(0f, GrenadeRules.Flash(18f, 0f), "trop loin");
            foreach (bool headset in new[] { false, true })
                foreach (float force in new[] { 0.3f, 1f })
                {
                    float before = 0f, most = 0f;
                    bool falling = false;
                    for (float t = 0f; t < 6f; t += 0.01f)
                    {
                        float w = GrenadeRules.White(t, force, headset);
                        if (w < before - 1e-5f) falling = true;
                        Assert.IsFalse(falling && w > before + 1e-5f, "il ne remonte jamais");
                        (before, most) = (w, Mathf.Max(most, w));
                    }
                    Assert.AreEqual(0f, before, "la vue revient");
                    if (headset) Assert.LessOrEqual(most, 0.7f);
                    else if (force == 1f) Assert.AreEqual(1f, most, 0.01f);
                }
        }

        [Test]
        public void Ears_ComeBack_AndAWallHelps()
        {
            Assert.Greater(GrenadeRules.Deafens(2f, GrenadeRules.EarsBlast, true), GrenadeRules.Deafens(2f, GrenadeRules.EarsBlast, false));
            Assert.AreEqual(0f, GrenadeRules.Deafens(8f, GrenadeRules.EarsBlast, true));
            Assert.AreEqual(0f, GrenadeRules.DeafAt(GrenadeRules.DeafMost + 0.1f, 1f));
            Assert.Less(GrenadeRules.DeafCutoff(1f), 1000f);
            Assert.AreEqual(22000f, GrenadeRules.DeafCutoff(0f), 1f);
        }

        /// <summary>La même touche : la grenade, puis celle à impact, puis rien.</summary>
        [Test]
        public void OneKey_GoesThroughBoth()
        {
            var have = new System.Collections.Generic.Dictionary<GrenadeKind, int> { [GrenadeKind.Frag] = 1, [GrenadeKind.Impact] = 1 };
            int Left(GrenadeKind k) => have.TryGetValue(k, out int n) ? n : 0;
            Assert.AreEqual(GrenadeKind.Frag, GrenadeRules.Next(GrenadeKind.Frag, null, Left));
            Assert.AreEqual(GrenadeKind.Impact, GrenadeRules.Next(GrenadeKind.Frag, GrenadeKind.Frag, Left));
            Assert.IsNull(GrenadeRules.Next(GrenadeKind.Frag, GrenadeKind.Impact, Left), "rangée");
            Assert.IsNull(GrenadeRules.Next(GrenadeKind.Smoke, null, Left));
            have.Remove(GrenadeKind.Frag);
            Assert.AreEqual(GrenadeKind.Impact, GrenadeRules.Next(GrenadeKind.Frag, null, Left), "plus de grenade : l'autre tout de suite");
            Assert.AreEqual(GrenadeKind.Impact, GrenadeRules.Next(GrenadeKind.Frag, GrenadeKind.Molotov, Left));
        }

        [Test]
        public void Impact_IsWeaker()
        {
            for (float d = 0.5f; d < 11f; d += 0.5f) Assert.LessOrEqual(GrenadeRules.Damage(d, 1f, GrenadeRules.ImpactPower), GrenadeRules.Damage(d, 1f));
            Assert.Greater(GrenadeRules.Damage(1f, 1f, GrenadeRules.ImpactPower), 90f);
            Assert.AreEqual(0f, GrenadeRules.Damage(7f, 1f, GrenadeRules.ImpactPower));
        }

        [Test]
        public void ScreenThrow_LandsAtAUsefulDistance_AndStops()
        {
            float lift = GrenadeRules.ScreenLift * Mathf.Deg2Rad;
            var f = Throw(new Vector3(0f, Mathf.Sin(lift), Mathf.Cos(lift)) * GrenadeRules.ScreenThrow, 6f, Floor);
            Assert.That(f.At.z, Is.InRange(14f, 28f));
            Assert.AreEqual(GrenadeRules.Radius, f.At.y, 0.02f);
            Assert.IsTrue(f.Resting);
            Assert.Greater(f.Hit, 2f, "on l'entend tomber");
        }

        [Test]
        public void Throw_KeepsTheRunOfTheThrower()
        {
            var arm = new Vector3(0f, 3f, 13f);
            float Far(Vector3 body) => Throw(GrenadeRules.WithBody(arm, body), 6f, Floor).At.z;
            Assert.Greater(Far(Vector3.forward * 4f), Far(Vector3.zero) + 3f, "en courant");
            Assert.Less(Far(Vector3.back * 2f), Far(Vector3.zero) - 1f, "en reculant");
            Assert.Greater(Throw(GrenadeRules.WithBody(arm, Vector3.right * 2f), 6f, Floor).At.x, 1f, "de côté");
            // Au casque, la course n'est pas comptée deux fois.
            var run = Vector3.forward * 4f;
            Assert.AreEqual(4f, GrenadeRules.HandThrow(run, run).z, 0.01f, "bras immobile");
        }

        [Test]
        public void Wall_SendsItBack()
        {
            var f = Throw(new Vector3(0f, 2f, 10f), 4f, (at, way, far) =>
            {
                float d = way.z > 0f ? (5f - GrenadeRules.Radius - at.z) / way.z : 99f;
                return d >= 0f && d <= far ? (d, Vector3.back) : Floor(at, way, far);
            });
            Assert.That(f.At.z, Is.InRange(0f, 4.97f));
        }

        [Test]
        public void HandThrow_IsBoosted_AndBounded()
        {
            Assert.AreEqual(2f * GrenadeRules.HandBoost, GrenadeRules.HandThrow(Vector3.forward * 2f, Vector3.zero).z, 1e-3f);
            Assert.AreEqual(GrenadeRules.Fastest, GrenadeRules.HandThrow(Vector3.forward * 30f, Vector3.zero).magnitude, 1e-3f);
        }

        [Test]
        public void Damage_KillsNear_FadesFar_AndCoverProtects()
        {
            Assert.Greater(GrenadeRules.Damage(2f, 1f), Vitality.Max);
            Assert.AreEqual(0f, GrenadeRules.Damage(2f, 0f));
            Assert.AreEqual(0f, GrenadeRules.Damage(10.5f, 1f));
            float near = GrenadeRules.Damage(4f, 1f), far = GrenadeRules.Damage(8f, 1f);
            Assert.Greater(near, far);
            Assert.Greater(far, 5f);
            Assert.Less(near, Vitality.Max);
        }

        [Test]
        public void Cloud_Grows_Holds_AndGoes()
        {
            Assert.AreEqual(0f, GrenadeRules.CloudAt(0f));
            Assert.Greater(GrenadeRules.CloudAt(1f), 1.5f);
            Assert.AreEqual(GrenadeRules.CloudRadius, GrenadeRules.CloudAt(10f), 1e-3f);
            Assert.Less(GrenadeRules.CloudAt(GrenadeRules.CloudLasts + 3f), 2f);
            Assert.AreEqual(0f, GrenadeRules.CloudAt(60f));
        }

        [Test]
        public void Smoke_CountsOnlyWhatIsInsideTheLook()
        {
            var m = new Vector3(0f, 0f, 10f);
            Assert.AreEqual(8f, GrenadeRules.Through(Vector3.zero, new Vector3(0f, 0f, 30f), m, 4f), 1e-3f);
            Assert.AreEqual(4f, GrenadeRules.Through(Vector3.zero, m, m, 4f), 1e-3f, "dedans");
            Assert.AreEqual(0f, GrenadeRules.Through(Vector3.zero, new Vector3(0f, 0f, 5f), m, 4f), "devant le nuage");
            Assert.AreEqual(0f, GrenadeRules.Through(Vector3.zero, new Vector3(0f, 0f, 30f), m + Vector3.right * 5f, 4f), "à côté");
            Assert.AreEqual(0f, GrenadeRules.Through(new Vector3(0f, 0f, 20f), new Vector3(0f, 0f, 30f), m, 4f), "derrière soi");
        }
    }

    public class BreathTests
    {
        static Breath After(float seconds)
        {
            var b = new Breath();
            for (float t = 0f; t < seconds; t += 0.1f) b.Tick(RunRules.Run, 0.1f);
            return b;
        }

        static float Recovery(Breath b, float speed = 0f)
        {
            float t = 0f;
            for (; b.Loud > 0f && t < 200f; t += 0.1f) b.Tick(speed, 0.1f);
            return t;
        }

        [Test]
        public void Running_IsHeardMoreAndMore_UpToACeiling()
        {
            Assert.AreEqual(0f, After(2f).Reach, "quelques pas : rien");
            Assert.Greater(After(10f).Loud, After(6f).Loud);
            Assert.AreEqual(After(20f).Loud, After(80f).Loud, 1e-4f);
            Assert.AreEqual(Breath.Farthest, After(80f).Reach, 1e-3f);
            Assert.Less(After(20f).Cycle, After(5f).Cycle, "plus vite");
        }

        [Test]
        public void PastTheCeiling_RecoveryGetsLonger()
        {
            float early = Recovery(After(17f)), late = Recovery(After(40f)), last = Recovery(After(120f));
            Assert.Greater(late, early + 4f);
            Assert.Greater(last, late);
            Assert.Less(last, 25f);
        }

        [Test]
        public void Walking_RecoversToo_ButSlower() => Assert.Greater(Recovery(After(20f), RunRules.Walk), Recovery(After(20f)) + 3f);
    }
}
