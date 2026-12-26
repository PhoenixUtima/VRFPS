using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Le feu brûle qui est dedans, un peu encore en sortant ; les bots en sortent ; à l'écran, le bord de la vue rougeoie.</summary>
    public class FireTests : CityPlay
    {
        static List<Vector3> Pool(Vector3 at) => FireRules.Spread(at, 2.5f, p => p, (a, b) => true);

        [UnityTest]
        public IEnumerator Fire_Burns_WhoStaysInside_AndTheBotRunsOut()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(24f, out var at, out var way);
            var bot = Bots[0];
            bot.ServerPlace(at + way * 20f, 0f);
            Stand(at);
            _p.LookAt(at + way * 6f + Vector3.up * 0.6f);
            Fire.Light(Pool(at + way * 5f), 60f, null, true);
            yield return new WaitForSeconds(1f);
            Shoot("feu-loin");
            Assert.AreEqual(0f, Fires.Warmth, "trop loin pour la sentir");
            Stand(at + way * 1.6f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(Fires.Warmth, Is.InRange(0.1f, 0.9f), "la chaleur se sent avant de toucher");
            Assert.AreEqual(Vitality.Max, _health.Health);
            Shoot("feu-pres");
            Stand(at + way * 4f);
            yield return new WaitForSeconds(1f);
            float after = _health.Health;
            Assert.That(after, Is.InRange(65f, 95f), "il brûle");
            Shoot("feu-dedans");
            Stand(at);
            yield return new WaitForSeconds(0.7f);
            Assert.Less(_health.Health, after, "il brûle encore un instant");
            Assert.IsTrue(Fires.JustBurnt);
            yield return new WaitForSeconds(1.2f);
            float still = _health.Health;
            yield return new WaitForSeconds(0.8f);
            Assert.GreaterOrEqual(_health.Health, still, "puis plus rien");
            // Un bot pris dedans en sort, vivant, et n'y retourne pas.
            var fire = Object.FindAnyObjectByType<Fire>();
            bot.ServerPlace(at + way * 5.5f, 0f);
            yield return Wait(() => FireRules.Away(fire.Cells, bot.transform.position) > 0.2f, 4f, "le bot sort du feu");
            Assert.IsTrue(bot.Alive);
            yield return new WaitForSeconds(3f);
            Assert.Greater(FireRules.Away(fire.Cells, bot.transform.position), 0f, "il n'y retourne pas");
        }

        [UnityTest]
        public IEnumerator Wreck_BurnsWhoGoesIn()
        {
            yield return Open(MatchMode.LastStanding, 1);
            CitySky.Current.Launch(SkyEventKind.Duel, SkyPlan.CrashAt - 1f);
            yield return Wait(() => Fires.Count == 1, 6f, "épave en feu");
            var fire = Object.FindAnyObjectByType<Fire>();
            Assert.IsTrue(fire.Cells.All(c => Vector3.Distance(c, CitySky.Current.Site) < 6f));
            yield return new WaitForSeconds(1f);
            float before = _health.Health;
            Assert.IsTrue(_health.Alive);
            var side = Vector3.ProjectOnPlane(_rig.position - CitySky.Current.Site, Vector3.up).normalized;
            Stand(CitySky.Current.Site + side * 9f + Vector3.up * 0.3f);
            _p.LookAt(CitySky.Current.Site + Vector3.up);
            yield return new WaitForSeconds(0.5f);
            Shoot("feu-epave");
            var edge = fire.Cells.OrderBy(c => Vector3.Distance(c, _rig.position)).First();
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { Stand(edge + Vector3.up * 0.2f); yield return null; }
            Assert.Less(_health.Health, before, "l'épave brûle");
        }
    }
}
