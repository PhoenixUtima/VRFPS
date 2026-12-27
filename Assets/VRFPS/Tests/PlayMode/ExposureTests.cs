using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    public class ExposureTests
    {
        sealed class Someone : ICombatant
        {
            public Vector3 At = new Vector3(0f, 0.42f, 0f);
            public Pose Eyes => new Pose(At, Quaternion.identity);
            public float FeetY => 0f;
            public Vector3 Lying => Vector3.back;
            public bool Alive => true;
            public bool IsBot => false;
            public ulong Id => 1234;
            public void ServerHit(float damage, Vector3 from, ICombatant shooter = null, bool vest = false) { }
            public void ServerReturn(Pose at, float health = Vitality.Max) { }
        }

        [UnityTest]
        public IEnumerator Crawling_AndShooting_GiveHimAway()
        {
            var s = new BotSkill();
            var c = new Someone();
            Assert.AreEqual(BotSkill.LyingInTheOpen, Exposure.Share(s, c, false, out float heard), 1e-4f);
            Assert.AreEqual(0f, heard);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) { c.At += Vector3.forward * (0.9f * Time.deltaTime); Exposure.Share(s, c, false, out heard); yield return null; }
            Assert.AreEqual(BotSkill.Crawling, Exposure.Share(s, c, false, out heard), 1e-4f, "il rampe");
            Assert.AreEqual(BotSkill.HearCrawl, heard);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) { Exposure.Share(s, c, false, out heard); yield return null; }
            Assert.AreEqual(BotSkill.LyingInTheOpen, Exposure.Share(s, c, false, out heard), 1e-4f, "arrêté");
            Exposure.Fired(c, 1f);
            Assert.AreEqual(1f, Exposure.Share(s, c, false, out heard), 1e-4f, "vu comme debout");
            yield return new WaitForSeconds(BotSkill.ShotShows + 0.1f);
            Assert.AreEqual(BotSkill.LyingInTheOpen, Exposure.Share(s, c, false, out heard), 1e-4f, "puis oublié");
            Exposure.Forget(c);
        }

        [Test]
        public void Grass_HidesOffTheRoads([Values(1561293967, 11, 13)] int seed)
        {
            var plan = new CityPlan(seed);
            var cells = CityGrass.Cells(CityGrass.Places(plan));
            int lawn = 0, tried = 0;
            for (float x = -90f; x < 90f; x += 3f)
                for (float z = -90f; z < 90f; z += 3f)
                {
                    bool thick = CityGrass.Thick(cells, x, z);
                    if (!plan.StreetEnds(new Vector2(x, z)) && plan.Streets.Any(s => s.Distance(new Vector2(x, z)) < 1.5f)) Assert.IsFalse(thick, "au milieu de la rue");
                    else { tried++; if (thick) lawn++; }
                }
            Assert.That(lawn / (float)tried, Is.InRange(0.15f, 0.9f));
        }
    }
}
