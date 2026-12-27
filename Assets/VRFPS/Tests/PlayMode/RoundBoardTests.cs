using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Fin de manche : le tableau dit qui a fait quoi, et disparaît à la suivante.</summary>
    public class RoundBoardTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Board_CountsKillsShotsAndTheBestMoment()
        {
            yield return Open(MatchMode.BattleRoyale, 3);
            var d = MatchDirector.Current;
            var hud = MatchHud.Current;
            byte mine = d.Game.Find(_health.Id).Side;
            var foes = Bots.Where(b => d.Game.Find(b.Id).Side != mine).ToList();
            Assert.AreEqual(2, foes.Count);
            Clearing(30f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            foes[0].ServerPlace(at + way * 28f, 0f);
            foes[1].ServerPlace(at + way * 12f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, hud.Board.Count, "rien pendant qu'on se bat");
            MatchDirector.ServerShot(_health, new System.Collections.Generic.List<byte> { (byte)Weapons.ImpactSurface.Ground });
            MatchDirector.ServerShot(_health, new System.Collections.Generic.List<byte> { (byte)Weapons.ImpactSurface.Body, (byte)Weapons.ImpactSurface.Body });
            foes[0].ServerHit(500f, _health.Eyes.position, _health);
            yield return new WaitForSeconds(1.5f);
            foes[1].ServerHit(500f, _health.Eyes.position, _health);
            yield return Wait(() => d.State.Phase == GamePhase.Over && hud.Board.Count > 0, 5f, "fin de manche");
            Assert.AreEqual(4, hud.Board.Count);
            var me = hud.Board[0];
            Assert.IsTrue(me.Mine);
            Assert.AreEqual((2, 0, 2, 1), (me.Kills, me.Deaths, me.Shots, me.Hits));
            Assert.AreEqual("50 %", me.Accuracy);
            Assert.AreEqual(28f, me.Longest, 1.5f);
            Assert.AreEqual("Toi : 2 abattus en 2 s", hud.Best);
            MatchHud.Always = true;
            yield return new WaitForSeconds(0.5f);
            Shoot("tableau");
            MatchHud.Always = false;
            yield return Wait(() => d.State.Phase == GamePhase.Prepare, 15f, "manche suivante");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0, hud.Board.Count, "effacé");
        }
    }
}
