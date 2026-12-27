using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Décor vivant de l'accueil : rondes des gardes, dehors qui change.</summary>
    public class HideoutTests
    {
        static GuardStop[] Round => new[] { new GuardStop(1.6f, 3f, 222f, 6f), new GuardStop(1.5f, 2.3f, 200f, 5f), new GuardStop(1.3f, 3.2f, 8f, 8f, 1f) };

        [Test]
        public void Guard_GoesEverywhere_NeverJumps_AimsOnlyStandingStill()
        {
            var g = new GuardWalk(Round, 3);
            var seen = new bool[3];
            bool aimed = false;
            var at = g.At;
            float yaw = g.Yaw;
            for (int i = 0; i < 60 * 240; i++)
            {
                g.Step(1f / 60f);
                Assert.LessOrEqual(Vector2.Distance(at, g.At), GuardWalk.Pace / 60f + 1e-4f, "il marche, il ne saute pas");
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(yaw, g.Yaw)), GuardWalk.TurnSpeed / 60f + 1e-3f, "il se tourne, il ne pivote pas d'un coup");
                if (Vector2.Distance(at, g.At) > 1e-5f) Assert.Less(g.Aim, 0.31f, "l'arme est redescendue avant de marcher");
                (at, yaw) = (g.At, g.Yaw);
                if (!g.Walking) seen[g.Stop] = true;
                aimed |= g.Aim >= 1f;
            }
            CollectionAssert.DoesNotContain(seen, false, "tous ses postes");
            Assert.IsTrue(aimed, "il finit par épauler");
        }

        [Test]
        public void Outside_StartsElsewhere_ThenFades_NeverToTheSame()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var c = new OutsideClock(5, seed % 5, seed);
                Assert.AreNotEqual(seed % 5, c.From, "pas la vue du dernier lancement");
                float mix = 0f;
                int from = c.From;
                for (int i = 0; i < 30 * 200; i++)
                {
                    c.Step(1f / 30f);
                    Assert.AreNotEqual(c.From, c.To);
                    if (c.From == from) Assert.Less(Mathf.Abs(c.Mix - mix), 0.01f, "un fondu lent, jamais un éclat");
                    else Assert.AreEqual(0f, c.Mix, 0.001f);
                    (mix, from) = (c.Mix, c.From);
                }
            }
            var first = new OutsideClock(5, -1, 1);
            for (int i = 0; i < 100; i++) first.Step(0.5f);
            Assert.AreEqual(0f, first.Mix, "on a le temps de la voir");
        }
    }
}
