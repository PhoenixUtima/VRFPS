using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class VideoTapeTests
    {
        static TapeShot Shot(int camera, float worth, int frames = 6)
        {
            var s = new TapeShot { Camera = camera, At = new DateTime(2026, 12, 27, 21, 0, camera), Rate = 2f, Worth = worth };
            for (int i = 0; i < frames; i++) s.Frames.Add(new[] { (byte)camera, (byte)i, (byte)7 });
            return s;
        }

        static VideoTape Tape(int minute)
        {
            var t = new VideoTape { Map = MatchMap.Dense, Mode = MatchMode.Teams, Played = new DateTime(2026, 12, 27, 21, minute, 0) };
            t.Keep(Shot(4, 1f));
            return t;
        }

        [Test]
        public void KeepsTheBestShots_InOrder()
        {
            var t = new VideoTape();
            Assert.IsTrue(t.Keep(Shot(1, 5f)));
            Assert.IsTrue(t.Keep(Shot(2, 1f)));
            Assert.IsTrue(t.Keep(Shot(3, 4f)));
            Assert.IsTrue(t.Keep(Shot(4, 3f)));
            Assert.IsFalse(t.Keep(Shot(5, 2f)), "le moins intéressant");
            Assert.IsFalse(t.Keep(Shot(6, 9f, 0)), "vide");
            CollectionAssert.AreEqual(new[] { 1, 3, 4 }, t.Shots.Select(s => s.Camera));
            Assert.AreEqual(9f, t.Seconds);
            Assert.IsTrue(t.At(3.6f, out var shot, out int frame));
            Assert.AreEqual((3, 1), (shot.Camera, frame));
            Assert.IsFalse(t.At(9f, out _, out _), "fini");
        }

        [Test]
        public void File_RoundTrips_AndBadOnesAreIgnored()
        {
            var t = Tape(3);
            t.Shots[0].Cut = true;
            var data = t.Pack();
            var back = VideoTape.Unpack(data);
            Assert.AreEqual((t.Map, t.Mode, t.Played), (back.Map, back.Mode, back.Played));
            Assert.AreEqual((4, 2f, true, t.Shots[0].At), (back.Shots[0].Camera, back.Shots[0].Rate, back.Shots[0].Cut, back.Shots[0].At));
            CollectionAssert.AreEqual(t.Shots[0].Frames[5], back.Shots[0].Frames[5]);
            for (int n = 0; n < data.Length; n++) Assert.IsNull(VideoTape.Unpack(data.Take(n).ToArray()), "coupée à " + n);
            data[4]++;
            Assert.IsNull(VideoTape.Unpack(data), "autre version");
        }

        [Test]
        public void Shelf_KeepsTheFiveNewest()
        {
            string folder = Path.Combine(Application.temporaryCachePath, "Etagere");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Assert.IsEmpty(VideoTape.Load(folder), "aucune partie jouée");
            for (int i = 0; i < 7; i++) Tape(i).Save(folder);
            Tape(6).Save(folder); // la même, réécrite
            File.WriteAllBytes(Path.Combine(folder, "2026-12-27_21-05-00" + VideoTape.Ending), new byte[] { 1, 2, 3 });
            CollectionAssert.AreEqual(new[] { 6, 4, 3, 2 }, VideoTape.Load(folder).Select(t => t.Played.Minute));
            Directory.Delete(folder, true);
        }

        [Test]
        public void Cameras_AreTheSameEverywhere_AndWatchTheStreet([Values(1, 4, 9)] int seed)
        {
            var plan = new CityPlan(seed, CityStyle.Dense);
            var a = StreetCameras.Of(plan);
            var b = StreetCameras.Of(new CityPlan(seed, CityStyle.Dense));
            CollectionAssert.AreEqual(a.Select(c => (c.Number, c.Post, c.Yaw)), b.Select(c => (c.Number, c.Post, c.Yaw)));
            Assert.That(a.Count, Is.InRange(4, StreetCameras.Most));
            foreach (var c in a)
            {
                foreach (var o in a) if (o.Number != c.Number) Assert.Greater(Vector3.Distance(c.Post, o.Post), 20f);
                for (float t = 0f; t < 20f; t += 0.5f)
                {
                    var look = c.Look(t);
                    Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(look.eulerAngles.y, c.Yaw)), StreetCamera.Sweep + 0.01f);
                    // Ce qu'elle regarde au sol est plus près du centre que son pied, ou juste à côté.
                    var eye = c.Eye(look);
                    Assert.AreEqual(3.58f, eye.y - c.Post.y + 3.75f, 0.1f);
                }
            }
            Assert.IsEmpty(StreetCameras.Of(new CityPlan(seed, CityStyle.Hamlet)), "pas de lampadaire : pas de caméra");
        }
    }
}
