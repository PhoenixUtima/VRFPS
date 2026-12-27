using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Fx;

namespace VRFPS.Tests
{
    /// <summary>Un bot tire à côté de la tête du joueur : ça claque du bon côté et la vue tremble un instant.</summary>
    public class NearMissTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Bullet_PassingTheHead_CracksOnItsSide()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(8f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(1f);
            var heard = new List<Vector3>();
            void Note(SoundId id, Vector3 p) { if (id == SoundId.BulletCrack) heard.Add(p); }
            Sfx.Played += Note;
            try
            {
                var eye = Camera.main.transform.position;
                var right = Vector3.Cross(Vector3.up, way);
                var from = eye + way * 20f + right * 0.5f;
                NearMiss.Shot(WeaponId.Rifle, from, -way, new[] { from - way * 50f });
                Assert.AreEqual(1, heard.Count);
                Assert.Greater(Vector3.Dot(heard[0] - eye, right), 0.4f);
                Assert.That(Shake.Now, Is.InRange(0.05f, 0.2f));
                for (int i = 0; i < 10; i++) NearMiss.Shot(WeaponId.Rifle, from, -way, new Vector3[0]);
                Assert.Less(Shake.Now, 0.2f, "une rafale ne secoue pas dix fois plus");
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(0f, Shake.Now);
                heard.Clear();
                NearMiss.Shot(WeaponId.Rifle, from + right * 4f, -way, new Vector3[0]);
                Assert.AreEqual(0, heard.Count, "trop loin");
                _health.ServerHit(500f, from);
                yield return Wait(() => _health.Out, 2f, "à terre");
                NearMiss.Shot(WeaponId.Rifle, from, -way, new Vector3[0]);
                Assert.AreEqual(0, heard.Count, "à terre, plus rien");
            }
            finally { Sfx.Played -= Note; }
        }
    }
}
