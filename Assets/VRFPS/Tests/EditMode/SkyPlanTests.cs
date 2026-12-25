using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class SkyPlanTests
    {
        static readonly Vector3 Site = new Vector3(30f, 2f, -40f);
        static readonly Vector3[] Sites = { Site, new Vector3(-110f, 0f, 95f), new Vector3(2f, 4f, 3f) };

        [Test]
        public void Planes_FlySmoothly_AboveTheTown([Values(3, 71, 9001)] int seed)
        {
            foreach (var site in Sites)
            foreach (var kind in new[] { SkyEventKind.Patrol, SkyEventKind.Cargo, SkyEventKind.Duel })
                for (int plane = 0; plane < SkyPlan.Planes(kind); plane++)
                {
                    float end = kind == SkyEventKind.Duel && plane == 0 ? SkyPlan.CrashAt : SkyPlan.Seconds(kind);
                    var last = SkyPlan.At(kind, seed, plane, 0f, site);
                    for (float t = 0.02f; t < end - 0.02f; t += 0.02f)
                    {
                        var now = SkyPlan.At(kind, seed, plane, t, site);
                        float speed = (now.position - last.position).magnitude / 0.02f;
                        Assert.That(speed, Is.InRange(kind == SkyEventKind.Duel && plane == 0 && t > SkyPlan.HitAt ? 50f : 40f, 330f),  $"{kind} {plane} à {t:0.00} s");
                        Assert.Less(Vector3.Angle(now.forward, last.forward), 6f, $"{kind} {plane} tourne d'un coup à {t:0.00} s");
                        if (!(kind == SkyEventKind.Duel && plane == 0 && t > SkyPlan.HitAt)) Assert.Greater(now.position.y, 70f, $"{kind} {plane} trop bas");
                        last = now;
                    }
                }
        }

        [Test]
        public void Loser_EndsAtTheCrashSite_ComingDown()
        {
            Assert.Less(Vector3.Distance(SkyPlan.Position(SkyEventKind.Duel, 5, 0, SkyPlan.CrashAt, Site), Site), 0.1f);
            Assert.Greater(SkyPlan.Position(SkyEventKind.Duel, 5, 0, SkyPlan.CrashAt - 1f, Site).y, Site.y + 20f);
        }

        [Test]
        public void CrashSite_IsClear_AndTheSameForAll([Values(CityStyle.Clearing, CityStyle.Hamlet, CityStyle.Town, CityStyle.Dense)] CityStyle style)
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                var plan = new CityPlan(seed, style);
                Assert.IsTrue(SkyPlan.CrashSite(plan, seed * 31, out var at), "une place existe");
                Assert.IsTrue(SkyPlan.CrashSite(new CityPlan(seed, style), seed * 31, out var again));
                Assert.AreEqual(at, again);
                foreach (var b in plan.Buildings) Assert.Greater(b.Ground.Distance(new Vector2(at.x, at.z)), 5f);
                foreach (var s in plan.Spawns) Assert.Greater(Vector3.Distance(s.Position, at), SkyPlan.Blast, "jamais sur un départ");
            }
        }

        [Test]
        public void Duel_ComesEarly_OncePerTown()
        {
            for (int s = 1; s < 60; s++)
            {
                Assert.AreNotEqual(SkyEventKind.Duel, SkyPlan.Next(0, false, new CityRandom(s)), "pas d'entrée de jeu");
                Assert.AreEqual(SkyEventKind.Duel, SkyPlan.Next(2, false, new CityRandom(s)));
                Assert.AreNotEqual(SkyEventKind.Duel, SkyPlan.Next(6, true, new CityRandom(s)));
            }
        }

        [Test]
        public void Blast_KillsNear_FadesFar()
        {
            Assert.GreaterOrEqual(SkyPlan.Damage(3f), 100f);
            Assert.That(SkyPlan.Damage(12f), Is.InRange(20f, 80f));
            Assert.AreEqual(0f, SkyPlan.Damage(30f));
        }

        [Test]
        public void Launch_CanAskForAnEvent()
        {
            Assert.AreEqual(SkyEventKind.Duel, LaunchOptions.Parse(new[] { "-heberger", "-ville", "5", "-ciel", "combat" }, false, null).Sky);
            Assert.AreEqual(SkyEventKind.None, LaunchOptions.Parse(new[] { "-heberger" }, false, null).Sky);
        }
    }
}
