using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class HeartRulesTests
    {
        static (int beats, float high) Run(float health, HeartState state, float effort = 0f)
        {
            var t = new HeartTrace();
            for (int i = 0; i < 60 * 60; i++) t.Tick(1f / 60f, health, effort, state);
            return (t.Beats, t.Points.Max());
        }

        [Test]
        public void Hurt_BeatsFaster_AndWeakerNearDeath()
        {
            var fine = Run(1f, HeartState.Beats); var half = Run(0.5f, HeartState.Beats); var dying = Run(0.08f, HeartState.Beats);
            Assert.That(fine.beats, Is.InRange(58, 66));
            Assert.That(half.beats, Is.InRange(90, 110));
            Assert.Greater(dying.beats, 140);
            Assert.Less(dying.high, fine.high * 0.6f);
        }

        [Test]
        public void Down_IsAlmostFlat_Dead_IsFlat()
        {
            Assert.That(Run(0f, HeartState.Down).high, Is.InRange(0.05f, 0.2f));
            Assert.AreEqual((0, 0f), (Run(0f, HeartState.Dead).beats, Run(0f, HeartState.Dead).high));
        }

        [Test]
        public void Running_NeverLooksLikeAWound() => Assert.Less(Run(1f, HeartState.Beats, 1f).beats, Run(0.5f, HeartState.Beats).beats);

        [Test]
        public void Names_AreTheOnesEngraved() =>
            CollectionAssert.AreEquivalent(new[] { "PHENIX 1911", "PHX-15", "PHX-5 K", "PHX-14 T", "PHX-9 K", "PHX-12", "PHX-762" }, WeaponCatalog.All.Select(w => w.DisplayName));
    }
}
