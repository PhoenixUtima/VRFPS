using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class LampRulesTests
    {
        static float Power(DayPreset p, float open, float sun) => LampRules.Power(LampRules.Level(LampRules.Day(SunMath.Get(p).Darkness), open, sun));

        [Test]
        public void Nights_AreUntouched([Values(DayPreset.MoonNight, DayPreset.DarkNight)] DayPreset p) => Assert.AreEqual(LampRules.Night, Power(p, 1f, 1f), 0.01f);

        [Test]
        public void ByDay_SunDrownsIt_ShadeLess_ADarkRoomLeast()
        {
            float sun = Power(DayPreset.Noon, 1f, 1f), shade = Power(DayPreset.Noon, 0.8f, 0f), room = Power(DayPreset.Noon, 0f, 0f);
            Assert.Less(sun, 1f);
            Assert.That(shade, Is.InRange(3f, 20f));
            Assert.That(room, Is.InRange(40f, 120f));
            Assert.That(Power(DayPreset.Dusk, 1f, 0f), Is.InRange(shade, LampRules.Night), "le soir, entre les deux");
        }

        [Test]
        public void Dazzle_InTheAxis_Close_AndInTheDark()
        {
            Assert.AreEqual(1f, LampRules.Dazzle(0f, 0f, 5f, 0f), 1e-3f);
            Assert.AreEqual(0f, LampRules.Dazzle(25f, 0f, 5f, 0f), "faisceau ailleurs");
            Assert.AreEqual(0f, LampRules.Dazzle(0f, 90f, 5f, 0f), "de dos ou de côté");
            Assert.Less(LampRules.Dazzle(0f, 0f, 25f, 0f), 0.6f);
            Assert.Less(LampRules.Dazzle(0f, 0f, 5f, 1f), 0.01f, "en plein soleil");
        }

        [Test]
        public void HardBots_SufferLess() =>
            Assert.Less(BotKinds.Skill(BotKind.Soldier, BotLevel.Hard).Glare, BotKinds.Skill(BotKind.Soldier, BotLevel.Easy).Glare);
    }
}
