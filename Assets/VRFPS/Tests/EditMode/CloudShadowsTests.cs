using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    public class CloudShadowsTests
    {
        [Test]
        public void Shadows_OnlyUnderAClearDaySky()
        {
            Assert.IsTrue(CloudShadows.Shades(WeatherKind.Clear, 0f));
            Assert.IsFalse(CloudShadows.Shades(WeatherKind.Clear, 1f));
            Assert.IsFalse(CloudShadows.Shades(WeatherKind.Rain, 0f));
        }

        [Test]
        public void Shade_HasSunAndClouds_AndNoSeam([Values(5, 1204, 987654)] int seed)
        {
            float[] v = CloudShadows.Shade(seed);
            int n = CloudShadows.Side, lit = 0, dark = 0;
            float seam = 0f, inside = 0f;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = v[j * n + i];
                    if (x > 0.95f) lit++; else if (x < CloudShadows.Under + 0.1f) dark++;
                    float step = Mathf.Abs(x - v[j * n + (i + 1) % n]);
                    if (i == n - 1) seam = Mathf.Max(seam, step); else inside = Mathf.Max(inside, step);
                }
            Assert.Greater(lit, n * n / 8);
            Assert.Greater(dark, n * n / 12);
            Assert.LessOrEqual(seam, inside * 1.5f);
        }
    }
}
