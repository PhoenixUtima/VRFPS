using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.UI;

namespace VRFPS.Tests
{
    /// <summary>Éliminé, on voit par la caméra de ses coéquipiers, jamais par celle d'un adversaire.</summary>
    public class RideAlongTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Eliminated_SeesThroughTeammates_NeverFoes()
        {
            yield return Open(MatchMode.BattleRoyale, 5);
            var d = MatchDirector.Current;
            byte mine = d.Game.Find(_health.Id).Side;
            var mates = Bots.Where(b => d.Game.Find(b.Id).Side == mine).ToList();
            var foes = Bots.Where(b => d.Game.Find(b.Id).Side != mine).ToList();
            Assert.AreEqual(2, mates.Count);
            Clearing(30f, out var at, out var way);
            Stand(at);
            mates[0].ServerPlace(at + way * 6f, Quaternion.LookRotation(way).eulerAngles.y);
            mates[1].ServerPlace(at + way * 12f, Quaternion.LookRotation(way).eulerAngles.y);
            yield return new WaitForSeconds(0.3f);
            _health.ServerHit(500f, foes[0].Eyes.position, foes[0]);
            yield return Wait(() => _health.View && _health.View.Riding, 9f, "la caméra d'un coéquipier");
            yield return new WaitForSeconds(1f);
            var first = _health.View.Watched as Bot;
            Assert.Contains(first, mates);
            Assert.Less(Vector3.Distance(Camera.main.transform.position, first.Eyes.position), 0.6f);
            Assert.Less(Quaternion.Angle(Camera.main.transform.rotation, first.Eyes.rotation), 25f);
            Assert.AreEqual(ShadowCastingMode.ShadowsOnly, first.Body.HeadSkin.shadowCastingMode, "sa tête ne bouche pas la vue");
            StringAssert.Contains("Avec Bot", MatchHud.Current.Under);
            Assert.AreEqual(CameraTag.Of(d.Game.Find(first.Id).Seat), CameraTag.Now);
            Shoot("coequipier-0");
            PlayerHealth.NextAsked = true;
            yield return new WaitForSeconds(0.8f);
            var second = _health.View.Watched as Bot;
            Assert.AreNotSame(first, second);
            Assert.Contains(second, mates);
            Assert.AreEqual(ShadowCastingMode.On, first.Body.HeadSkin.shadowCastingMode, "tête rendue");
            Shoot("coequipier-1");
            second.ServerHit(500f, foes[0].Eyes.position, foes[0]);
            yield return new WaitForSeconds(1f);
            Assert.AreSame(first, _health.View.Watched, "l'autre");
            first.ServerHit(500f, foes[0].Eyes.position, foes[0]);
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(_health.View && _health.View.Watching, "plus personne : son propre corps, jamais un adversaire");
            foreach (var f in foes) Assert.Greater(Vector3.Distance(Camera.main.transform.position, f.Eyes.position), 1f);
        }
    }
}
