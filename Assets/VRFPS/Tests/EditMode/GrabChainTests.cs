using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>
    /// Liste ordonnée des prises de la gâchette latérale : chaque fonctionnalité s'y inscrit avec sa priorité
    /// (<see cref="GrabOrder"/>), sans toucher aux autres. Presser essaie les prises par priorité croissante ;
    /// relâcher demande à chacune, dans le même ordre, si elle tenait quelque chose dans cette main.
    /// </summary>
    public class GrabChainTests
    {
        sealed class Probe : IHandGrab
        {
            readonly string _name; readonly List<string> _log; readonly bool _grabs, _holds;
            public Vector3 LastVelocity;
            public Probe(string name, List<string> log, bool grabs = false, bool holds = false)
            { _name = name; _log = log; _grabs = grabs; _holds = holds; }
            public bool TryGrab(HandSide hand, Vector3 palm) { _log.Add("grab " + _name); return _grabs; }
            public bool Release(HandSide hand, Vector3 velocity) { _log.Add("release " + _name); LastVelocity = velocity; return _holds; }
        }

        [Test]
        public void TryGrab_ByAscendingOrder_StopsAtFirstSuccess()
        {
            var log = new List<string>(); var chain = new GrabChain();
            chain.Register(GrabOrder.Casing, new Probe("douille", log, grabs: true));
            chain.Register(GrabOrder.WeaponGrip, new Probe("arme", log, grabs: true));
            chain.Register(GrabOrder.Action, new Probe("levier", log));
            Assert.IsTrue(chain.TryGrab(HandSide.Left, Vector3.zero));
            CollectionAssert.AreEqual(new[] { "grab levier", "grab arme" }, log);
        }

        [Test]
        public void TryGrab_NothingTakes_False()
        {
            var log = new List<string>(); var chain = new GrabChain();
            chain.Register(GrabOrder.Chest, new Probe("plastron", log));
            Assert.IsFalse(chain.TryGrab(HandSide.Right, Vector3.zero));
        }

        [Test]
        public void SameOrder_KeepsRegistrationOrder()
        {
            var log = new List<string>(); var chain = new GrabChain();
            chain.Register(GrabOrder.Chest, new Probe("a", log));
            chain.Register(GrabOrder.Chest, new Probe("b", log));
            chain.TryGrab(HandSide.Right, Vector3.zero);
            CollectionAssert.AreEqual(new[] { "grab a", "grab b" }, log);
        }

        [Test]
        public void Release_SameOrder_FirstHolderWins_WithHandVelocity()
        {
            var log = new List<string>(); var chain = new GrabChain();
            var optic = new Probe("viseur", log);
            var weapon = new Probe("arme", log, holds: true);
            chain.Register(GrabOrder.Casing, new Probe("douille", log, holds: true));
            chain.Register(GrabOrder.WeaponGrip, weapon);
            chain.Register(GrabOrder.MountedOptic, optic);
            Assert.IsTrue(chain.Release(HandSide.Left, new Vector3(0f, 0f, 2f)));
            CollectionAssert.AreEqual(new[] { "release viseur", "release arme" }, log);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), weapon.LastVelocity);
        }

        [Test]
        public void Register_Null_Ignored()
        {
            var chain = new GrabChain();
            chain.Register(GrabOrder.Chest, null);
            Assert.IsFalse(chain.TryGrab(HandSide.Left, Vector3.zero));
        }

        [Test]
        public void HandGrab_FromDelegates()
        {
            int grabs = 0;
            var g = HandGrab.Of((h, p) => { grabs++; return true; });
            Assert.IsTrue(g.TryGrab(HandSide.Left, Vector3.zero));
            Assert.IsFalse(g.Release(HandSide.Left, Vector3.zero), "sans lâcher : ne tient rien");
            Assert.AreEqual(1, grabs);
        }

        [Test]
        public void Orders_AreAgreedPriorities()
        {
            var expected = new[] { GrabOrder.Action, GrabOrder.MountedOptic, GrabOrder.MagWell,
                GrabOrder.Chest, GrabOrder.Shells, GrabOrder.WeaponGrip, GrabOrder.Rack, GrabOrder.Holster, GrabOrder.DroppedOptic,
                GrabOrder.DroppedMag, GrabOrder.DroppedWeapon, GrabOrder.Casing };
            for (int i = 1; i < expected.Length; i++) Assert.Less(expected[i - 1], expected[i], i.ToString());
        }
    }
}
