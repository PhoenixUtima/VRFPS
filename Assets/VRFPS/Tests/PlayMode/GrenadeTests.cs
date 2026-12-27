using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Session;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Grenades, fumigènes, souffle et ouïe des bots, dans une vraie ville avec un joueur au clavier.</summary>
    public class GrenadeTests : CityPlay
    {
        /// <summary>Une explosion proche fait trembler la vue, après la lumière, puis la vue revient droite ; une lointaine, rien.</summary>
        [UnityTest]
        public IEnumerator Explosion_ShakesTheView_ThenItSettles()
        {
            yield return Open(MatchMode.LastStanding, 1);
            yield return new WaitForSeconds(0.3f);
            var head = Camera.main.transform;
            Fx.Shake.From(head.position + Vector3.forward * 200f, 14f, 190f, 1f);
            Assert.AreEqual(0f, Fx.Shake.Now, "trop loin");
            var still = head.forward;
            Fx.Shake.From(head.position + Vector3.forward * 60f, 60f, 190f, 0.8f);
            Assert.AreEqual(0f, Fx.Shake.Now, "le souffle n'est pas encore là");
            float most = 0f;
            for (float end = Time.time + 0.8f; Time.time < end;) { yield return null; most = Mathf.Max(most, Vector3.Angle(still, head.forward)); }
            Assert.That(most, Is.InRange(0.25f, 4f), "la vue a tremblé");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(Vector3.zero, Fx.Shake.Angles);
            Assert.Less(Vector3.Angle(still, head.forward), 0.2f, "revenue où il regardait");
        }

        [UnityTest]
        public IEnumerator Keyboard_ThrowsAGrenade_ItHurts_AndLeavesTraces()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Assert.AreEqual(1, _g.Left(GrenadeKind.Frag));
            Assert.AreEqual(1, _g.Left(GrenadeKind.Smoke));
            Clearing(26f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(0.3f);
            _p.LookAt(at + way * 0.5f); // vers son plastron : ce qui reste s'y voit
            yield return new WaitForSeconds(1f);
            Shoot("grenade-0");
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            var h = HandSide.Left;
            // Sans goupille ôtée : un clic ne lance rien, la même touche la range, et elle est toujours là.
            _p.Grenade(GrenadeKind.Frag);
            yield return Wait(() => _g.Holds(h), 3f, "sortie (" + _p.Toast + ")");
            yield return new WaitForSeconds(0.5f);
            Shoot("grenade-0b");
            _p.Fire = true;
            yield return new WaitForSeconds(0.3f);
            _p.Fire = false;
            yield return null;
            Assert.IsTrue(_g.Holds(h) && !_g.Armed(h), "clic sans goupille ôtée : rien");
            _p.Grenade(GrenadeKind.Frag);
            yield return Wait(() => !_p.Busy, 3f, "rangée");
            Assert.AreEqual(1, _g.Left(GrenadeKind.Frag));
            Assert.AreEqual(0, ThrownGrenade.All.Count);
            _p.Grenade(GrenadeKind.Frag);
            yield return Wait(() => _g.Holds(h), 3f, "ressortie");
            yield return new WaitForSeconds(0.5f);
            _p.Aim = true;
            yield return Wait(() => _g.Holds(h) && _g.Armed(h), 3f, "goupille ôtée (" + _p.Toast + ")");
            _p.Aim = false;
            Shoot("grenade-1");
            yield return new WaitForSeconds(0.45f);
            Shoot("grenade-1b");
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(0, ThrownGrenade.All.Count, "elle attend le clic");
            Assert.IsTrue(_g.Armed(h), "et n'explose pas en main");
            _p.Fire = true;
            yield return Wait(() => ThrownGrenade.All.Count == 1, 2f, "partie");
            _p.Fire = false;
            var flying = ThrownGrenade.All[0];
            Assert.AreEqual(0, _g.Left(GrenadeKind.Frag));
            yield return new WaitForSeconds(2.6f);
            var landed = flying.transform.position;
            Assert.That(Vector3.Dot(landed - at, way), Is.InRange(9f, 32f), "tombée devant : " + (landed - at));
            var bot = Bots[0];
            int before = Traces.Count;
            yield return Wait(() => !flying, 3f, "explosion");
            yield return null;
            Shoot("grenade-2");
            yield return new WaitForSeconds(0.25f);
            Shoot("grenade-3");
            Assert.AreEqual(before + 1, Traces.Count);
            Assert.AreEqual(Vitality.Max, _health.Health, "pas moi, au loin");
            yield return new WaitForSeconds(5f);
            Stand(landed - way * 4f);
            yield return null;
            _p.LookAt(landed);
            yield return new WaitForSeconds(0.3f);
            Shoot("grenade-4");
            Assert.AreEqual(before + 1, Traces.Count, "la trace reste");

            // Un bot tout près, à découvert ; puis un autre lancer dont il a le temps de s'éloigner.
            var open = at + way * 10f;
            bot.ServerPlace(open, 0f);
            Blast.Strike(open + way * 1.5f, _health);
            Assert.IsTrue(bot.Down, "le bot à côté tombe");
            bot.ServerReturn(new Pose(open, Quaternion.identity));
            ThrownGrenade.Launch(GrenadeKind.Frag, open + way * 1.5f + Vector3.up * 0.5f, Vector3.zero, _health);
            yield return new WaitForSeconds(3f);
            Assert.Greater(Vector3.Distance(bot.transform.position, open + way * 1.5f), 5f, "il s'est éloigné");
        }

        [UnityTest]
        public IEnumerator Grenade_InARoom_MarksTheWalls_TipsFurniture_AndWallsProtect()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var all = City.Current.Furnishing;
            int chair = Enumerable.Range(0, all.Inside).First(i => all.Get(i).Kind == FurnitureKind.DiningTable);
            var home = all.Home(chair);
            var at = home.position + home.rotation * new Vector3(0f, 0.1f, 1.2f);
            ThrownGrenade.Launch(GrenadeKind.Frag, at, Vector3.zero, _health);
            yield return Wait(() => Traces.Count > 0, 6f, "explosion");
            yield return new WaitForSeconds(4f);
            Assert.IsTrue(Enumerable.Range(0, all.Inside).Any(i => Vector3.Distance(all.Home(i).position, at) < 3.5f && FurnitureMover.Where(i).tip != FurnitureTip.Up), "un meuble renversé");
            // Regardé de l'autre bout de la pièce.
            var eye = at + Vector3.up * 1.5f;
            Vector3 best = Vector3.forward;
            float far = 0f;
            for (int k = 0; k < 16; k++)
            {
                var w = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                float d = Ballistics.Scenery(eye, w, 6f, out var hit) ? hit.distance : 0f; // 6 m sans mur : une ouverture
                if (d > far) { far = d; best = w; }
            }
            Stand(at + best * Mathf.Max(0.3f, Mathf.Min(4f, far - 0.5f)));
            yield return null;
            _p.LookAt(at + Vector3.up * 0.3f);
            yield return new WaitForSeconds(0.4f);
            Shoot("grenade-5");
            yield return new WaitForSeconds(2f);
            Shoot("grenade-6");
        }

        /// <summary>Aveuglante : écran blanc et oreilles bouchées, puis tout revient ; le bot qui la regarde ne tire plus un moment. Trouvée en ville, sortie par la touche du fumigène.</summary>
        [UnityTest]
        public IEnumerator Flash_BlindsMeAndTheBot_ThenItPasses()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Assert.AreEqual(0, _g.Left(GrenadeKind.Flash), "à trouver");
            Assert.IsTrue(_g.ServerGive(GrenadeKind.Flash) && _g.ServerGive(GrenadeKind.Impact));
            yield return null;
            _p.Grenade(GrenadeKind.Smoke);
            yield return Wait(() => _g.InHand(HandSide.Left) == GrenadeKind.Smoke, 3f, "fumigène");
            yield return new WaitForSeconds(0.5f);
            _p.Grenade(GrenadeKind.Smoke);
            yield return Wait(() => _g.InHand(HandSide.Left) == GrenadeKind.Flash, 4f, "puis l'aveuglante");
            yield return new WaitForSeconds(0.5f);
            Shoot("flash-0");
            _p.Grenade(GrenadeKind.Smoke);
            yield return Wait(() => !_p.Busy && !_g.Holds(HandSide.Left), 4f, "rangée");
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            var there = at + way * 9f;
            bot.ServerPlace(there, Quaternion.LookRotation(-way).eulerAngles.y);
            _p.LookAt(there + Vector3.up * 1.3f);
            yield return new WaitForSeconds(0.3f);
            Shoot("flash-1");
            ThrownGrenade.Launch(GrenadeKind.Flash, at + way * 4f + Vector3.up * 0.2f, Vector3.zero, null);
            yield return Wait(() => Dazed.White > 0.9f, 4f, "écran blanc");
            int shots = 0;
            bot.Fired += () => shots++;
            bot.Blind = false;
            yield return null; yield return null;
            Shoot("flash-2");
            Assert.Greater(Dazed.Deaf, 0.4f);
            var muffle = UnityEngine.Object.FindAnyObjectByType<AudioListener>().GetComponent<AudioLowPassFilter>();
            Assert.IsTrue(muffle && muffle.enabled && muffle.cutoffFrequency < 9000f, "étouffé");
            yield return new WaitForSeconds(1.6f);
            Shoot("flash-3");
            Assert.AreEqual(0, shots, "il ne voit rien");
            bot.Blind = true;
            Assert.AreEqual(Vitality.Max, _health.Health, "elle ne blesse pas");
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(0f, Dazed.White);
            Assert.AreEqual(0f, Dazed.Deaf);
            Assert.IsFalse(muffle.enabled);
            Shoot("flash-4");
        }

        /// <summary>À impact : elle éclate en touchant le sol, bien avant une mèche ; elle tue de près, pas à 7 m.</summary>
        [UnityTest]
        public IEnumerator Impact_GoesOffOnTheGround()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            bot.ServerPlace(at + way * 12f, 0f);
            _p.LookAt(at + way * 12f);
            int before = Traces.Count;
            float start = Time.time;
            var g = ThrownGrenade.Launch(GrenadeKind.Impact, at + way * 11f + Vector3.up * 1.5f, Vector3.zero, _health);
            yield return Wait(() => !g, 2f, "au choc");
            Assert.Less(Time.time - start, 1f);
            yield return null;
            Shoot("impact-1");
            Assert.AreEqual(before + 1, Traces.Count);
            Assert.IsTrue(bot.Down);
            Assert.AreEqual(Vitality.Max, _health.Health);
        }

        [UnityTest]
        public IEnumerator Smoke_HidesFromABot_ThenClears()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            var there = at + way * 22f;
            bot.ServerPlace(there, 0f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(SmokeCloud.Hides(bot.Eyes.position, _health.Eyes.position));
            ThrownGrenade.Launch(GrenadeKind.Smoke, at + way * 11f + Vector3.up, Vector3.zero, _health);
            yield return Wait(() => SmokeCloud.Count == 1, 4f, "fumée");
            yield return new WaitForSeconds(4f);
            Assert.IsTrue(SmokeCloud.Hides(there + Vector3.up * 1.6f, _health.Eyes.position), "caché");
            _p.LookAt(there + Vector3.up * 1.3f);
            yield return null;
            Shoot("fumee-1");
            Stand(at + way * 4f);
            yield return new WaitForSeconds(0.8f);
            Shoot("fumee-2");
            var burst = at + way * 12f + Vector3.Cross(way, Vector3.up) * 5f;
            _p.LookAt(burst + Vector3.up);
            yield return null;
            Blast.Show(burst);
            yield return null; yield return null;
            Shoot("feu-1");
            yield return new WaitForSeconds(0.12f);
            Shoot("feu-2");
            yield return new WaitForSeconds(0.6f);
            Shoot("feu-3");
            Stand(at);
            _p.LookAt(there + Vector3.up * 1.3f);
            // Un bot qui voit, tourné vers moi : rien tant que la fumée tient.
            float facing = Quaternion.LookRotation(-way).eulerAngles.y;
            int shots = 0;
            bot.Fired += () => shots++;
            bot.Blind = false;
            IEnumerator Watch(float seconds)
            {
                for (float t = 0f; t < seconds && shots == 0; t += Time.deltaTime)
                {
                    if (Vector3.Distance(bot.transform.position, there) > 1f) bot.ServerPlace(there, facing);
                    yield return null;
                }
            }
            bot.ServerPlace(there, facing);
            yield return Watch(4f);
            Assert.AreEqual(0, shots, "il ne tire pas à travers");
            bot.Blind = true;
            yield return Wait(() => SmokeCloud.Count == 0, 25f, "dissipée");
            Assert.IsFalse(SmokeCloud.Hides(at + Vector3.up * 1.6f, there + Vector3.up * 1.6f));
            bot.ServerPlace(there, facing);
            bot.Blind = false;
            yield return Watch(8f);
            Assert.Greater(shots, 0, "sans fumée, il tire");
        }

        [UnityTest]
        public IEnumerator Running_MakesBreathHeard_AndABotTurns()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var noise = PlayerAvatar.Local.GetComponent<BodyNoise>();
            Assert.IsNotNull(noise);
            Assert.AreEqual(0f, noise.Breath.Loud);
            Clearing(24f, out var at, out var way);
            Stand(at);
            var bot = Bots[0];
            bot.ServerPlace(at + way * 10f, Quaternion.LookRotation(way).eulerAngles.y);
            bot.Blind = false;
            yield return null;
            float back = Vector3.Angle(bot.Eyes.rotation * Vector3.forward, -way);
            Assert.Greater(back, 120f, "il me tourne le dos");
            Bot.Noise(_health, _health.Eyes.position, Breath.RunStep);
            yield return Wait(() => Vector3.Angle(bot.Eyes.rotation * Vector3.forward, _health.Eyes.position - bot.Eyes.position) < 40f, 2f, "il se tourne vers le bruit");
            bot.Blind = true;
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            _p.Sprint = true;
            float effort = 0f;
            for (float t = 0f; t < 7f; t += Time.deltaTime)
            {
                _p.Move = Vector2.up;
                if (Vector3.Dot(_rig.position - at, way) > 7f) Stand(at); // sur place, sans fin
                effort = Mathf.Max(effort, noise.Breath.Effort);
                yield return null;
            }
            _p.Move = Vector2.zero;
            _p.Sprint = false;
            Assert.Greater(effort, 0.3f, "essoufflé");
            Assert.IsTrue(noise.transform.GetComponentsInChildren<AudioSource>().Any(s => s.name == "Souffle"), "on l'entend");
        }
    }
}
