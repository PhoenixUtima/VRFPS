using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Radio « ennemi abattu » : chaque voix choisie existe, phrases alternées, réglage des sous-titres.</summary>
    public class RadioRulesTests
    {
        [Test]
        public void EveryVoice_HasItsRecordings()
        {
            for (byte camp = 0; camp < 2; camp++)
                for (int figure = 0; figure < 2; figure++)
                    for (ulong id = 0; id < 40; id++)
                        foreach (float height in new[] { 0f, 1.4f, 1.62f, 1.8f, 2.2f })
                            for (int k = 1; k <= RadioRules.Phrases; k++)
                            {
                                string file = "VRFPS/Radio/" + RadioRules.Voice(camp, figure, id, height) + "-" + k;
                                var clip = Resources.Load<AudioClip>(file);
                                Assert.IsNotNull(clip, file);
                                Assert.That(clip.length, Is.InRange(0.8f, 3f), file);
                            }
        }

        [Test]
        public void Camps_NeverShareAVoice()
        {
            for (ulong id = 0; id < 20; id++) Assert.AreNotEqual(RadioRules.Voice(0, 0, id), RadioRules.Voice(1, 0, id));
        }

        [Test]
        public void Phrases_NeverRepeat_AndAllCome()
        {
            var said = new HashSet<int>();
            int last = -1;
            for (int i = 0; i < 60; i++)
            {
                int next = RadioRules.Next(last, i * 0.37f % 1f);
                Assert.That(next, Is.InRange(0, RadioRules.Phrases - 1));
                Assert.AreNotEqual(last, next);
                said.Add(last = next);
            }
            Assert.AreEqual(RadioRules.Phrases, said.Count);
        }

        [Test]
        public void DownedLine_TurnOnAndOff_AndLeaveTheRest()
        {
            var c = new MenuChoices(7, 5, 2, true, true, false, 1, false);
            Assert.IsTrue(MenuChoices.Default.Words, "allumé au départ");
            var on = MachineRules.Step(MachineSetting.Words, c, 1);
            Assert.IsTrue(on.Words);
            Assert.AreEqual(1, on.Ears);
            Assert.IsTrue(MachineRules.Step(MachineSetting.Ears, on, 1).Words, "les autres réglages le gardent");
            Assert.AreEqual(c, MachineRules.Step(MachineSetting.Words, on, 1));
        }
    }
}
