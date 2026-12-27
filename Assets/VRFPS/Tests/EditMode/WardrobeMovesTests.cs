using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class WardrobeMovesTests
    {
        const float Dt = 1f / 72f;
        WardrobeMoves _m;
        readonly List<(WardrobeCue cue, OutfitPiece piece, float at)> _heard = new List<(WardrobeCue, OutfitPiece, float)>();
        float _now;

        [SetUp]
        public void Open()
        {
            _heard.Clear();
            _now = 0f;
            _m = new WardrobeMoves(Wardrobe.Default);
            _m.Cue += (c, p) => _heard.Add((c, p, _now));
        }

        /// <summary>Avance image par image ; à chacune, le bras n'est jamais dehors pendant qu'un rail bouge.</summary>
        void Run(float seconds, float dt = Dt)
        {
            for (float end = _now + seconds; _now < end - 1e-4f;)
            {
                _now += dt;
                _m.Step(dt);
                foreach (var p in new[] { OutfitPiece.Top, OutfitPiece.Legs })
                {
                    var s = _m.Of(p);
                    if (s.Running && s.Time < WardrobeMoves.Rail) Assert.AreEqual(ArmPhase.In, _m.Arm, $"bras rentré tant que le rail bouge ({_now:0.00} s)");
                }
            }
        }

        float At(WardrobeCue cue) => _heard.Find(h => h.cue == cue).at;
        int Count(WardrobeCue cue) => _heard.FindAll(h => h.cue == cue).Count;

        [Test]
        public void Jacket_WaitsForTheArm_ThenArmWaitsForTheRail()
        {
            int want = Wardrobe.Turn(Wardrobe.Default, OutfitPiece.Top);
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            Assert.IsTrue(_m.Moving);
            Run(7f);
            Assert.AreEqual(0.5f, At(WardrobeCue.RailRuns), 0.06f);
            Assert.AreEqual(3.0f, At(WardrobeCue.RailStops), 0.08f);
            Assert.AreEqual(3.5f, At(WardrobeCue.ArmLeaves), 0.10f);
            Assert.AreEqual(want, _m.Worn);
            Assert.AreEqual(want, _m.Of(OutfitPiece.Top).Now);
            Assert.IsFalse(_m.Moving, "gyrophare vert");
        }

        [Test]
        public void Helmet_IsSwappedBehindClosedHatch()
        {
            int was = _m.Helmet;
            _m.Press(OutfitPiece.Helmet, WardrobeMoves.Left);
            Run(0.45f);
            Assert.AreEqual(was, _m.Helmet, "encore le même, à la vue du joueur");
            Run(0.12f);
            Assert.AreEqual(ArmPhase.In, _m.Arm);
            Assert.AreNotEqual(was, _m.Helmet);
            Assert.AreEqual(_m.Wanted, _m.Worn);
            Run(1.1f);
            Assert.IsFalse(_m.Moving);
            Assert.AreEqual(0, Count(WardrobeCue.RailRuns));
        }

        [Test]
        public void Mirror_ChangesWhenThePiecePassesIt_NotWhenPressed()
        {
            foreach (int way in new[] { WardrobeMoves.Left, WardrobeMoves.Right })
            {
                Open();
                int was = _m.Worn;
                float seen = -1f;
                _m.Arrived += () => seen = _m.Of(OutfitPiece.Legs).Time;
                _m.Press(OutfitPiece.Legs, way);
                Assert.AreEqual(was, _m.Worn);
                Run(7f);
                float along = WardrobeMoves.LegsRun * WardrobeMoves.Travel(seen);
                Assert.AreEqual(WardrobeMoves.Mirror, way == WardrobeMoves.Left ? along : WardrobeMoves.LegsRun - along, 0.08f, "un vêtement est devant la glace");
            }
        }

        [Test]
        public void ArrowsDuringAMove_KeepOnlyTheLast()
        {
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            Run(1f);
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            _m.Press(OutfitPiece.Top, WardrobeMoves.Left);
            Run(5f);
            Assert.AreEqual(WardrobeMoves.Left, _m.Of(OutfitPiece.Top).Way);
            Run(10f);
            Assert.AreEqual(2, Count(WardrobeCue.RailRuns), "deux mouvements, pas trois");
            Assert.AreEqual(Wardrobe.Default, _m.Worn, "retour à la première teinte");
        }

        [Test]
        public void Helmet_DuringASlide_ChangesInside_AndArmComesOutOnce()
        {
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            Run(1f);
            _m.Press(OutfitPiece.Helmet, WardrobeMoves.Right);
            Run(0.3f);
            Assert.AreEqual(_m.Wanted, _m.Helmet);
            Run(6f);
            Assert.AreEqual(1, Count(WardrobeCue.ArmLeaves));
            Assert.AreEqual(_m.Wanted, _m.Worn);
        }

        [Test]
        public void SecondGarment_WhileTheArmComesOut_WaitsForItToGoBack()
        {
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            Run(3.7f);
            Assert.AreEqual(ArmPhase.Leaving, _m.Arm);
            _m.Press(OutfitPiece.Legs, WardrobeMoves.Left);
            Run(0.3f);
            Assert.IsFalse(_m.Of(OutfitPiece.Legs).Running);
            Run(9f);
            Assert.IsFalse(_m.Moving);
            Assert.AreEqual(2, Count(WardrobeCue.ArmLeaves));
        }

        [Test]
        public void Camp_ChangesTheThreePieces_AndTheMirrorNeverMixesCamps()
        {
            int want = Wardrobe.WithCamp(Wardrobe.Default, Camps.Garde), arrivals = 0;
            _m.Arrived += () => arrivals++;
            _m.Camp(Camps.Garde);
            Run(1f);
            Assert.AreEqual(want, _m.Helmet);
            Assert.AreEqual(Wardrobe.Default, _m.Worn);
            Run(7f);
            Assert.AreEqual(want, _m.Worn);
            Assert.AreEqual(1, arrivals, "tout le camp d'un coup, avec la veste");
            Assert.AreEqual(WardrobeMoves.Left, _m.Of(OutfitPiece.Top).Way);
            _m.Camp(Camps.Garde);
            Assert.IsFalse(_m.Moving, "déjà ce camp");
        }

        [Test]
        public void Camp_DuringAMove_IsKept_AndCanBeTakenBack()
        {
            _m.Press(OutfitPiece.Legs, WardrobeMoves.Right);
            _m.Camp(Camps.Garde);
            Run(16f);
            Assert.AreEqual(Camps.Garde, Wardrobe.Camp(_m.Worn));
            _m.Press(OutfitPiece.Legs, WardrobeMoves.Right);
            _m.Camp(Camps.Veilleurs);
            _m.Camp(Camps.Garde);
            Run(16f);
            Assert.AreEqual(Camps.Garde, Wardrobe.Camp(_m.Worn));
        }

        [Test]
        public void Leaving_WearsWhatWasAsked()
        {
            int want = Wardrobe.Turn(Wardrobe.Turn(Wardrobe.Default, OutfitPiece.Top), OutfitPiece.Helmet), told = 0;
            _m.Arrived += () => told++;
            _m.Press(OutfitPiece.Top, WardrobeMoves.Right);
            _m.Press(OutfitPiece.Helmet, WardrobeMoves.Right);
            Run(0.2f);
            _m.Settle();
            Assert.AreEqual(want, _m.Worn);
            Assert.AreEqual(1, told);
            Assert.IsFalse(_m.Moving);
        }

        /// <summary>Une image d'une seconde (chargement) ne casse pas l'ordre.</summary>
        [Test]
        public void SlowFrames_KeepTheOrder()
        {
            _m.Press(OutfitPiece.Top, WardrobeMoves.Left);
            Run(9f, 1f);
            CollectionAssert.AreEqual(new[] { WardrobeCue.ArmEnters, WardrobeCue.HatchShuts, WardrobeCue.RailRuns, WardrobeCue.RailStops, WardrobeCue.ArmLeaves }, _heard.ConvertAll(h => h.cue));
        }

        /// <summary>Au hasard, longtemps : jamais de bras dehors devant un rail qui bouge, et tout finit en place.</summary>
        [Test]
        public void AnyPresses_EndUpStillAndConsistent()
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 300; i++)
            {
                int what = rng.Next(5), way = rng.Next(2) * 2 - 1;
                if (what < 3) _m.Press((OutfitPiece)what, way); else _m.Camp(what - 3);
                Run((float)rng.NextDouble() * 2f, 0.05f);
            }
            Run(40f, 0.05f);
            Assert.IsFalse(_m.Moving);
            Assert.AreEqual(_m.Wanted, _m.Worn);
            foreach (var (kit, piece) in new[] { (_m.Helmet, OutfitPiece.Helmet), (_m.Of(OutfitPiece.Top).Now, OutfitPiece.Top), (_m.Of(OutfitPiece.Legs).Now, OutfitPiece.Legs) })
                Assert.AreEqual(Wardrobe.Color(_m.Worn, Wardrobe.Camp(_m.Worn), piece), Wardrobe.Color(kit, Wardrobe.Camp(kit), piece), piece + " : la même au mur et dans la glace");
        }
    }
}
