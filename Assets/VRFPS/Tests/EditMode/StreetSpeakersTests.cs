using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    public class StreetSpeakersTests
    {
        [Test]
        public void SameEverywhere_FarApart_NeverOnACameraPost()
        {
            foreach (int seed in new[] { 1561293967, 7, 4242 })
            {
                var plan = new CityPlan(seed);
                if (!plan.Paved) continue;
                var a = StreetSpeakers.Of(plan);
                var b = StreetSpeakers.Of(new CityPlan(seed));
                Assert.That(a.Count, Is.InRange(2, StreetSpeakers.Most));
                Assert.AreEqual(a.Count, b.Count);
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.AreEqual(a[i].Post, b[i].Post);
                    for (int k = 0; k < i; k++) Assert.Greater(Vector2.Distance(new Vector2(a[i].Post.x, a[i].Post.z), new Vector2(a[k].Post.x, a[k].Post.z)), 45f);
                    foreach (var w in StreetCameras.Of(plan)) Assert.Greater(Vector2.Distance(new Vector2(a[i].Post.x, a[i].Post.z), new Vector2(w.Post.x, w.Post.z)), 1f);
                }
            }
        }

        [Test]
        public void Next_NeverRepeatsBeforeAllAreSaid()
        {
            var rng = new System.Random(3);
            foreach (var mood in new[] { SpeakerMood.Day, SpeakerMood.Night, SpeakerMood.Dark, SpeakerMood.Fight })
            {
                var said = new List<int>();
                var all = StreetSpeakers.Of(mood);
                for (int i = 0; i < all.Count; i++) StreetSpeakers.Next(mood, said, () => 0.06f + 0.9f * (float)rng.NextDouble());
                Assert.AreEqual(all.Count, new HashSet<int>(said).Count, mood.ToString());
                int last = said[said.Count - 1];
                for (int i = 0; i < 60; i++)
                {
                    int now = StreetSpeakers.Next(mood, said, () => (float)rng.NextDouble());
                    Assert.AreNotEqual(last, now);
                    last = now;
                }
            }
        }

        [Test]
        public void EveryMessageIsThere_ShortAndLight()
        {
            var used = new HashSet<int>(StreetSpeakers.DamagedLines);
            foreach (var mood in new[] { SpeakerMood.Day, SpeakerMood.Night, SpeakerMood.Dark, SpeakerMood.Fight }) used.UnionWith(StreetSpeakers.Of(mood));
            for (int i = 1; i <= StreetSpeakers.Lines; i++)
            {
                Assert.IsTrue(used.Contains(i), "jamais dit : " + i);
                var clip = Resources.Load<AudioClip>(StreetVoice.Lines + i.ToString("00"));
                Assert.IsTrue(clip, "absent : " + i);
                Assert.That(clip.length, Is.InRange(4f, 20f), i.ToString());
                Assert.AreEqual(1, clip.channels);
                Assert.AreEqual(AudioClipLoadType.CompressedInMemory, clip.loadType, "gardé compressé");
            }
        }
    }
}
