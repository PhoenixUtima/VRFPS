using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    public class RecoilTests
    {
        /// <summary>Tire <paramref name="shots"/> coups à la cadence de l'arme ; rend la levée la plus haute, puis celle d'après une demi-seconde.</summary>
        static (float top, float after) Fire(WeaponId id, int shots, bool twoHanded, float dt)
        {
            var spec = WeaponCatalog.Get(id);
            var r = new RecoilSway();
            float top = 0f, next = 0f;
            for (float t = 0f; shots > 0 || t < next + 0.1f; t += dt)
            {
                if (shots > 0 && t >= next) { r.Kick(spec, twoHanded); next += spec.ShotInterval; shots--; }
                r.Step(dt);
                top = Mathf.Max(top, r.Rise);
            }
            for (float t = 0f; t < 0.5f; t += dt) r.Step(dt);
            return (top, r.Rise);
        }

        [Test]
        public void OneShot_RisesThenComesBackAlone([Values] WeaponId id)
        {
            var (top, after) = Fire(id, 1, true, 0.005f);
            Assert.AreEqual(RecoilSway.KickDeg(id), top, RecoilSway.KickDeg(id) * 0.05f);
            Assert.Less(after, 0.1f, "revenue en place");
        }

        [Test]
        public void Burst_Climbs_SoItMustBeHeldDown()
        {
            float one = Fire(WeaponId.Rifle, 1, true, 0.005f).top, ten = Fire(WeaponId.Rifle, 10, true, 0.005f).top;
            Assert.Greater(ten, one * 2f);
            Assert.Less(ten, 5f, "encore tenable");
        }

        [Test]
        public void OneHand_KicksMuchMore([Values(WeaponId.Pistol, WeaponId.Rifle)] WeaponId id) =>
            Assert.Greater(Fire(id, 1, false, 0.005f).top, Fire(id, 1, true, 0.005f).top * 1.3f);

        [Test]
        public void SameAtAnyFrameRate() => // téléphone à 40 images, casque à 120
            Assert.AreEqual(Fire(WeaponId.Rifle, 10, true, 1f / 120f).top, Fire(WeaponId.Rifle, 10, true, 1f / 40f).top, 0.5f);

        [Test]
        public void Sniper_OnlyTheHeadIsOneShot()
        {
            float d = WeaponCatalog.Get(WeaponId.Sniper).DamagePerPellet;
            Assert.GreaterOrEqual(Vitality.Damage(d, HitZone.Head), Vitality.Max);
            foreach (var zone in new[] { HitZone.Torso, HitZone.Legs })
            {
                Assert.Less(Vitality.Damage(d, zone), Vitality.Max, zone.ToString());
                Assert.GreaterOrEqual(2f * Vitality.Damage(d, zone), Vitality.Max, zone + " : deux balles");
            }
        }
    }
}
