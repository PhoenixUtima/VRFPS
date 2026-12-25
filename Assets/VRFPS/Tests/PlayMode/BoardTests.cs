using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Barricades et nouvelles habitudes des bots, dans une vraie ville avec un joueur au clavier.</summary>
    public class BoardTests : CityPlay
    {
        static MatchGame Game => (MatchGame)typeof(MatchDirector).GetField("_game", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(MatchDirector.Current);
        static Vector3 World(CityPassage p, float x, float y, float z) => City.Center + p.At(x, y, z);

        /// <summary>Porte ouverte de plain-pied, dégagée des deux côtés, où un bot passe.</summary>
        static int OpenDoor(out Vector3 outside, out Vector3 inside)
        {
            var path = new NavMeshPath();
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (p.Kind != OpeningKind.Door || p.Bare || CityOpenings.StateOf(i) != LeafState.Open || p.Sill > 0.1f || !BoardRules.Takes(p)) continue;
                outside = inside = default;
                if (Physics.CheckCapsule(World(p, 0f, 0.7f, 0.6f), World(p, 0f, 1.6f, 2f), 0.4f) || Physics.CheckCapsule(World(p, 0f, 0.7f, -0.8f), World(p, 0f, 1.5f, -1.4f), 0.35f)) continue;
                if (!NavMesh.SamplePosition(World(p, 0f, 0.1f, 2f), out var a, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(World(p, 0f, 0.1f, -1.5f), out var b, 0.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Zip(path.corners.Skip(1), Vector3.Distance).Sum() > 5f) continue;
                (outside, inside) = (a.position, b.position);
                return i;
            }
            Assert.Fail("pas de porte");
            throw new System.Exception();
        }

        [UnityTest]
        public IEnumerator Keyboard_NailsADoorShut_InThreeSecondsAPlank()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var boards = PlayerAvatar.Local.GetComponent<PlayerBoards>();
            int door = OpenDoor(out _, out _);
            var p = CityOpenings.Get(door);
            Physics.Raycast(World(p, 0f, 1f, 1.1f), Vector3.down, out var ground, 3f);
            Stand(ground.point);
            _p.LookAt(World(p, 0f, 1.1f, 0f));
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(_p.CanNail, "sans planche, rien à clouer");
            Assert.IsTrue(boards.ServerGive(BoardRules.Pile));
            yield return Wait(() => _p.CanNail, 1f, "de quoi clouer");
            float start = Time.time;
            for (float t = 0f; t < 8f && Barricades.At(door).Middle < BoardRules.Whole; t += Time.deltaTime)
            {
                _p.Nailing = true;
                if (t > 1.6f && t - Time.deltaTime <= 1.6f) Shoot("clouer-1");
                yield return null;
            }
            float took = Time.time - start;
            Assert.AreEqual(BoardRules.Whole, Barricades.At(door).Middle, "clouée");
            Assert.That(took, Is.InRange(2.2f, 3.8f), "temps d'une planche");
            Assert.AreEqual(2, boards.Left);
            for (float t = 0f; t < 9f && _p.CanNail; t += Time.deltaTime) { _p.Nailing = true; yield return null; }
            _p.Nailing = false;
            yield return Wait(() => !_p.Busy, 3f, "mains reprises");
            var set = Barricades.At(door);
            Assert.AreEqual((BoardRules.Whole, BoardRules.Whole, 0), (set.Low, set.High, boards.Left));
            Shoot("clouer-2");

            // Un corps ne passe plus ; le regard, si, entre deux planches.
            Assert.IsTrue(Physics.CapsuleCast(World(p, 0f, 0.6f, 1.2f), World(p, 0f, 1.4f, 1.2f), 0.25f, -p.Out, 1.6f), "barré");
            float gap = (p.Local(Barricades.Place(door, 0, out _).position - City.Center).y + p.Local(Barricades.Place(door, 1, out _).position - City.Center).y) * 0.5f;
            Assert.IsFalse(Physics.Raycast(World(p, 0f, gap, 1.2f), -p.Out, 1.4f), "on voit au travers");
            // La main du casque : la planche se cale près de sa place, le marteau la touche.
            var middle = Barricades.Place(door, 1, out _).position;
            Assert.IsTrue(Barricades.Touched(middle + p.Out * 0.05f, BoardRules.StrikeReach, out int hit, out int slot));
            Assert.AreEqual((door, 1), (hit, slot));
            Assert.IsFalse(Barricades.Touched(middle + p.Out * 0.3f, BoardRules.StrikeReach, out _, out _));
            Assert.IsFalse(Barricades.FreeSlot(middle, out _, out _), "tout est pris");

            // Une balle la traverse et l'abîme ; une grenade l'arrache.
            var points = new List<Vector3>();
            Ballistics.Pellet(WeaponCatalog.Get(WeaponId.Rifle), World(p, 0.1f, p.Local(middle - City.Center).y, 0.7f), -p.Out, null, ulong.MaxValue, points, new List<Vector3>(), new List<byte>());
            yield return null; yield return null;
            Assert.Less(Barricades.At(door).Middle, BoardRules.Whole);
            Assert.Greater(points.Count, 1, "elle continue derrière");
            Barricades.ServerBlast(middle, 3f);
            yield return null; yield return null;
            Assert.AreEqual(0, Barricades.At(door).Middle);
            Barricades.ServerRenew();
            yield return null; yield return null;
            Assert.IsFalse(Barricades.Blocks(door), "nouvelle manche");
        }

        [UnityTest]
        public IEnumerator Bot_StopsAtThePlanks_ThenKicksThrough([Values(false, true)] bool slow)
        {
            yield return Open(MatchMode.LastStanding, 1);
            int door = OpenDoor(out var outside, out var inside);
            var p = CityOpenings.Get(door);
            var set = typeof(Barricades).GetMethod("Set", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (int s in new[] { 0, 1 }) set.Invoke(Barricades.Current, new object[] { door, s, BoardRules.Whole });
            var bot = Bots[0];
            var agent = bot.GetComponent<NavMeshAgent>();
            bot.ServerPlace(outside, 0f);
            float Side() => p.Local(bot.transform.position - City.Center).z;
            float start = Time.time, broke = 0f;
            bool photo = false;
            for (; Time.time < start + 20f && Side() > -0.8f;)
            {
                if (slow && Barricades.Blocks(door)) System.Threading.Thread.Sleep(320); // trois images par seconde
                if ((agent.destination - inside).sqrMagnitude > 0.1f && !agent.pathPending) agent.SetDestination(inside);
                if (Barricades.Blocks(door)) Assert.Greater(Side(), 0f, "personne ne passe au travers");
                else if (broke == 0f) broke = Time.time - start;
                if (!photo && Barricades.At(door).Low == 0)
                {
                    photo = true;
                    Stand(outside + p.Out * 2.5f);
                    _p.LookAt(World(p, 0f, 1.1f, 0f));
                    yield return null; yield return null;
                    Shoot("bot-planches");
                }
                yield return null;
            }
            // À trois images par seconde, sa balade et nos ordres se gênent : seul compte que personne ne soit passé.
            if (slow) yield break;
            Assert.That(broke, Is.InRange(4f, 12f), "six coups de pied");
            Assert.Less(Side(), -0.5f, "il est entré");
        }

        [UnityTest]
        public IEnumerator Bot_RaisesAFallenPlayer()
        {
            yield return Open(MatchMode.BattleRoyale, 3);
            var me = Game.Find(_health.Id);
            var ally = Bots.First(b => Game.Find(b.Id).Side == me.Side);
            Clearing(8f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(0.3f);
            ally.ServerPlace(at + way * 6f, 0f);
            ally.Blind = false;
            _health.ServerHit(500f, at - way * 5f + Vector3.up);
            yield return null;
            Assert.IsTrue(_health.Out);
            Assert.Greater(me.Rescue, 0f, "un bot peut le relever");
            yield return Wait(() => !_health.Out, 20f, "relevé par le bot");
            Assert.AreEqual(RescueRules.Health, _health.Health, 1f);
        }

        [UnityTest]
        public IEnumerator Survival_LaterWaves_BringOtherKinds()
        {
            yield return Open(MatchMode.Survival, 4);
            var bots = Bots;
            Clearing(8f, out var at, out var way);
            Stand(at);
            var side = Vector3.Cross(Vector3.up, way);
            int i = 0;
            foreach (BotKind k in System.Enum.GetValues(typeof(BotKind)))
            {
                var b = bots[i];
                b.ServerBecome(k);
                b.ServerReturn(new Pose(at + way * 4f + side * (i * 1.1f - 1.6f), Quaternion.LookRotation(-way)));
                b.enabled = false; // pour la photo : qu'il ne bouge plus
                Assert.AreEqual(BotKinds.Health(k), b.Health);
                Assert.AreEqual(BotKinds.Arm(k), b.Weapon);
                i++;
            }
            _p.LookAt(at + way * 4f + Vector3.up * 1.2f);
            yield return null; yield return null; yield return null;
            Shoot("sortes");
        }
    }
}
