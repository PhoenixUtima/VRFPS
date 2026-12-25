using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class WeaponWeightTests
    {
        static readonly Pose Eye = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);

        static float Peak(WeaponWeight w, float seconds, System.Func<float, (Vector2 look, Vector3 velocity)> at, WeaponId id = WeaponId.Rifle, bool crouched = false, float dt = 1f / 60f)
        {
            float peak = 0f;
            for (float t = 0f; t < seconds; t += dt)
            {
                var (look, velocity) = at(t);
                w.Step(look, velocity, Vector2.zero, id, crouched, dt);
                peak = Mathf.Max(peak, w.Offset.magnitude);
            }
            return peak;
        }

        /// <summary>Départ sur le côté, vitesse atteinte en 0,2 s comme celle que donnent les pieds.</summary>
        static float Start(WeaponId id, bool crouched = false, float dt = 1f / 60f)
        {
            var w = new WeaponWeight();
            return Peak(w, 0.6f, t => (Vector2.zero, Vector3.right * 2f * Mathf.Clamp01(t / 0.2f)), id, crouched, dt);
        }

        [Test]
        public void Starting_LagsBehind_ThenComesBack()
        {
            var w = new WeaponWeight();
            w.Step(Vector2.zero, Vector3.zero, Vector2.zero, WeaponId.Rifle, false, 1f / 60f);
            for (int i = 0; i < 6; i++) w.Step(Vector2.zero, Vector3.right * (i / 3f), Vector2.zero, WeaponId.Rifle, false, 1f / 60f);
            Assert.Less(w.Offset.x, -0.3f, "on part à droite : l'arme traîne à gauche");
            Peak(w, 0.7f, _ => (Vector2.zero, Vector3.right * 5f / 3f));
            Assert.Less(w.Offset.magnitude, 0.05f, "allure constante : revenue");
        }

        [Test]
        public void Turning_Slowly_StaysAligned_Fast_LagsBehind()
        {
            Assert.Less(Peak(new WeaponWeight(), 1f, t => (new Vector2(15f * t, 0f), Vector3.zero)), 0.01f, "ajuster son tir");
            var w = new WeaponWeight();
            Assert.That(Peak(w, 0.5f, t => (new Vector2(200f * t, 0f), Vector3.zero)), Is.InRange(1f, WeaponWeight.MaxAngle));
            Assert.Less(w.Offset.x, 0f, "on tourne à droite : le canon arrive après");
        }

        /// <summary>Rotation rapide : le canon sort de plus de cinq degrés, le réticule quitte le viseur ; il revient dès qu'on s'arrête.</summary>
        [Test]
        public void Turning_VeryFast_LosesTheReticle_ThenItComesBack([Values(WeaponId.Rifle, WeaponId.Sniper)] WeaponId id)
        {
            var w = new WeaponWeight();
            Assert.That(Peak(w, 0.5f, t => (new Vector2(250f * t, 0f), Vector3.zero), id), Is.InRange(6f, WeaponWeight.MaxAngle));
            Peak(w, 0.6f, _ => (new Vector2(125f, 0f), Vector3.zero), id);
            Assert.Less(w.Offset.magnitude, 0.2f);
        }

        [Test]
        public void HeavierWeapon_LagsMore_Crouched_Less()
        {
            Assert.Less(Start(WeaponId.Pistol), Start(WeaponId.Rifle));
            Assert.Less(Start(WeaponId.Rifle), Start(WeaponId.Sniper));
            Assert.Less(Start(WeaponId.Rifle, true), Start(WeaponId.Rifle));
        }

        [Test]
        public void SameOnAPhone_AsOnAFastScreen() =>
            Assert.AreEqual(Start(WeaponId.Rifle, false, 1f / 144f), Start(WeaponId.Rifle, false, 1f / 30f), 0.25f);

        [Test]
        public void PointAt_TheBarrelReallyPointsThere()
        {
            var w = new WeaponWeight();
            var way = Quaternion.Euler(-1.5f, 2f, 0f) * Vector3.forward;
            w.PointAt(Eye, way);
            var gun = w.Apply(Eye, new Pose(new Vector3(0f, 1.55f, 0.3f), Quaternion.identity), true);
            Assert.Less(Vector3.Angle(way, gun.rotation * Vector3.forward), 0.05f);
        }

        [Test]
        public void Shouldering_StartsAndEndsInPlace()
        {
            var gun = new Pose(new Vector3(0.1f, 1.4f, 0.3f), Quaternion.identity);
            foreach (var k in new[] { 0f, 1f }) Assert.AreEqual(gun, WeaponWeight.Shouldering(Eye, gun, Vector3.zero, true, k));
            var mid = WeaponWeight.Shouldering(Eye, gun, Vector3.zero, true, 0.5f);
            Assert.That(Quaternion.Angle(gun.rotation, mid.rotation), Is.InRange(5f, 15f));
        }

        [Test]
        public void Seat_ShakesALittle_ThenSettles()
        {
            var w = new WeaponWeight();
            w.Step(Vector2.zero, Vector3.zero, Vector2.zero, WeaponId.Rifle, false, 1f / 60f);
            w.Seat(WeaponId.Rifle);
            Assert.That(Peak(w, 0.4f, _ => (Vector2.zero, Vector3.zero)), Is.InRange(0.3f, 1.5f));
            Assert.Less(w.Offset.magnitude, 0.1f);
        }
    }
}
