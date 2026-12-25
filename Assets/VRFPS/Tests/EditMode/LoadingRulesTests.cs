using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Video;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class LoadingRulesTests
    {
        [Test]
        public void Pick_NeverRepeats_AndReachesAll()
        {
            for (int count = 2; count < 6; count++)
                for (int last = -1; last < count; last++)
                {
                    var seen = new HashSet<int>();
                    for (float r = 0f; r <= 1f; r += 0.01f)
                    {
                        int n = LoadingRules.Pick(count, last, r);
                        Assert.That(n, Is.InRange(0, count - 1));
                        Assert.AreNotEqual(last, n);
                        seen.Add(n);
                    }
                    Assert.AreEqual(last < 0 ? count : count - 1, seen.Count);
                }
            Assert.AreEqual(0, LoadingRules.Pick(1, 0, 0.9f));
        }

        [Test]
        public void EveryMap_HasSeveralFilms([Values(MatchMap.Range, MatchMap.Clearing, MatchMap.Hamlet, MatchMap.Town, MatchMap.Dense)] MatchMap map)
        {
            for (int n = 0; n < (map == MatchMap.Range ? 2 : 3); n++)
                Assert.IsNotNull(Resources.Load<VideoClip>("VRFPS/Cinema/" + LoadingRules.Film(map, n)), LoadingRules.Film(map, n));
        }
    }
}
