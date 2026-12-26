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

        /// <summary>Molotov au clavier : trouvé, allumé, lancé ; il casse au premier choc, brûle, puis s'éteint. Jamais en feu dans la main.</summary>
        [UnityTest]
        public IEnumerator Molotov_LitThenThrown_BurnsAndDies()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Assert.AreEqual(0, _g.Left(GrenadeKind.Molotov), "pas dans l'équipement de départ");
            Assert.IsTrue(_g.ServerGive(GrenadeKind.Molotov));
            yield return null;
            Clearing(24f, out var at, out var way);
            Stand(at);
            Bots[0].ServerPlace(at + way * 22f, 0f);
            _p.LookAt(at + way * 0.5f);
            yield return new WaitForSeconds(0.8f);
            Shoot("molotov-plastron");
            _p.LookAt(at + way * 9f + Vector3.up * 0.5f);
            _p.Grenade(GrenadeKind.Molotov);
            yield return Wait(() => _g.Holds(HandSide.Left), 3f, "sorti (" + _p.Toast + ")");
            yield return new WaitForSeconds(0.5f);
            _p.Aim = true;
            yield return Wait(() => _p.PinOut, 3f, "allumé");
            _p.Aim = false;
            yield return new WaitForSeconds(0.4f);
            Shoot("molotov-main");
            Assert.AreEqual(Vitality.Max, _health.Health);
            Assert.AreEqual(0, Fires.Count, "rien ne brûle avant de le lancer");
            _p.Fire = true;
            yield return Wait(() => ThrownGrenade.All.Count == 1, 2f, "parti");
            _p.Fire = false;
            yield return Wait(() => Fires.Count == 1, 3f, "cassé, en feu");
            Assert.AreEqual(0, _g.Left(GrenadeKind.Molotov));
            var fire = Object.FindAnyObjectByType<Fire>();
            Assert.That(fire.Left, Is.InRange(7f, 8.1f));
            Assert.That(fire.Cells.Count, Is.InRange(25, 60));
            yield return new WaitForSeconds(1.2f);
            _p.LookAt(fire.transform.position + Vector3.up * 0.5f);
            Stand(fire.transform.position - way * 6f);
            yield return new WaitForSeconds(0.3f);
            Shoot("molotov-feu");
            yield return Wait(() => Fires.Count == 0, 9f, "éteint");
            yield return new WaitForSeconds(0.3f);
            Shoot("molotov-trace");
        }

        [UnityTest]
        public IEnumerator Molotov_OnAWall_BurnsTheFloorOnThatSideOnly()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var p = CityOpenings.Get(Enumerable.Range(0, CityOpenings.Count).First(i => CityOpenings.Get(i).Kind == OpeningKind.Window && CityOpenings.Get(i).Foot.y < 2f));
            // À côté de la fenêtre : le mur plein, de l'extérieur.
            var wall = City.Center + p.At(p.Width * 0.5f + 0.35f, 1f, 1.5f);
            ThrownGrenade.Launch(GrenadeKind.Molotov, wall, -p.Out * 9f, _health);
            yield return Wait(() => Fires.Count == 1, 4f, "en feu");
            var fire = Object.FindAnyObjectByType<Fire>();
            // Il peut contourner le coin de la maison, jamais y entrer.
            foreach (var c in fire.Cells)
                foreach (var b in City.Current.Plan.Buildings)
                {
                    var gap = Quaternion.Inverse(Quaternion.Euler(0f, b.Ground.Yaw, 0f)) * (new Vector3(c.x - City.Center.x - b.Ground.Center.x, 0f, c.z - City.Center.z - b.Ground.Center.y));
                    Assert.IsFalse(Mathf.Abs(gap.x) < b.Ground.Half.x - 0.3f && Mathf.Abs(gap.z) < b.Ground.Half.y - 0.3f, "le feu ne passe pas le mur : " + gap);
                }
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
