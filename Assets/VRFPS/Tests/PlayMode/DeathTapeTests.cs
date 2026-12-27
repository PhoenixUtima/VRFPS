using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Après sa mort, on revoit ses dernières secondes par une autre caméra, puis il s'écroule, puis tout redevient normal.</summary>
    public class DeathTapeTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Death_ShowsTheLastSeconds_ThenTheFall_ThenLetsGo()
        {
            yield return Open(MatchMode.LastStanding, 2);
            Assert.AreEqual(7, CameraTag.Now);
            Clearing(26f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            bot.ServerPlace(at + way * 14f, Quaternion.LookRotation(-way).eulerAngles.y);
            _p.LookAt(at + way * 14f + Vector3.up * 1.3f);
            yield return new WaitForSeconds(0.5f);
            var from = _p.transform.position;
            _p.Move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(1.4f);
            _p.Fire = true;
            yield return new WaitForSeconds(0.4f);
            _p.Fire = false;
            _p.Move = Vector2.zero;
            yield return new WaitForSeconds(0.5f);
            var feet = new Vector3(_health.Eyes.position.x, _health.FeetY, _health.Eyes.position.z);
            Assert.Greater(Vector3.Distance(from, feet), 1.5f, "il a marché");
            _health.ServerHit(500f, bot.Eyes.position, bot);
            yield return null;
            Assert.IsTrue(_health.Out && CameraBreak.Active && !_health.Tape.Playing, "sa caméra tombe d'abord");
            Assert.AreEqual(7, CameraTag.Now, "encore la sienne");
            yield return Wait(() => _health.Tape.Playing, BreakRules.Whole + 0.5f, "le passage tourne");
            Assert.AreNotEqual(7, CameraTag.Now, "une autre caméra");
            Assert.That(DeathTape.Behind, Is.InRange(DeathRules.ReplayLeast, DeathRules.ReplayShort + BreakRules.Whole + 0.4f));
            yield return new WaitForFixedUpdate(); // la physique prend sa posture
            yield return null;
            float before = Vector3.ProjectOnPlane(_health.Fallen.Torso.position - feet, Vector3.up).magnitude;
            Assert.Greater(before, 0.8f, "il est là où il était");
            var eye = Camera.main.transform.position;
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(i == 0 ? 0.45f : 0.5f);
                Shoot("mort-" + i);
                Assert.Less(Vector3.Distance(eye, Camera.main.transform.position), 0.05f, "la caméra ne se déplace pas");
            }
            Assert.GreaterOrEqual(_health.Tape.Others, 1, "le tireur aussi");
            yield return Wait(() => !_health.Tape.Playing, 2f, "la fin du passage");
            Assert.Less(Vector3.ProjectOnPlane(_health.Fallen.Torso.position - feet, Vector3.up).magnitude, 0.6f, "à sa place");
            yield return new WaitForSeconds(0.35f);
            Shoot("mort-5");
            yield return new WaitForSeconds(1f);
            Shoot("mort-6");
            Assert.Less(_health.Fallen.Torso.position.y - feet.y, 0.8f, "à terre");
            foreach (var r in bot.GetComponentsInChildren<Renderer>()) Assert.IsFalse(r.forceRenderingOff, "le bot se revoit : " + r.name);
            yield return Wait(() => !_health.Out, 12f, "revenu");
            yield return null;
            Assert.AreEqual(0f, DeathTape.Behind);
            int seen = CameraTag.Now;
            // Mort aussitôt revenu : trop peu à revoir, la vue d'avant.
            _health.ServerHit(500f, bot.Eyes.position, bot);
            yield return Wait(() => _health.View, BreakRules.Whole + 0.5f, "la vue de dehors");
            yield return null;
            Assert.IsFalse(_health.Tape.Playing);
            Assert.AreNotEqual(seen, CameraTag.Now, "jamais deux fois la même");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<FallenBody>(FindObjectsSortMode.None).Length > 3 ? 1 : 0);
        }
    }
}
