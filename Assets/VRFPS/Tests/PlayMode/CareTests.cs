using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Allié relevé, bandages, plaques et santé affichée, dans une vraie ville avec un joueur au clavier.</summary>
    public class CareTests : CityPlay
    {
        static MatchGame Game => (MatchGame)typeof(MatchDirector).GetField("_game", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(MatchDirector.Current);

        /// <summary>Objets laissés au sol par ceux qui sont tombés.</summary>
        static int Loose()
        {
            int n = 0;
            foreach (var i in LootDirector.Current.Items) if (i.Loose && !i.Taken) n++;
            return n;
        }

        [UnityTest]
        public IEnumerator Keyboard_RaisesAnAlly_WhereHeFell()
        {
            yield return Open(MatchMode.BattleRoyale, 3);
            byte mine = Game.Find(_health.Id).Side;
            var ally = Bots.First(b => Game.Find(b.Id).Side == mine);
            Clearing(8f, out var at, out var way);
            Stand(at);
            var there = at + way * 1.5f;
            ally.ServerPlace(there, 0f);
            _p.LookAt(there + Vector3.up * 0.3f);
            yield return null; yield return null;
            var rescuer = PlayerAvatar.Local.GetComponent<Rescuer>();
            Assert.AreEqual(0ul, rescuer.Near);
            ally.ServerHit(500f, at + way * 6f + Vector3.up);
            yield return Wait(() => _p.CanRaise, 3f, "à portée");
            Assert.AreEqual(1, rescuer.Marks);
            Assert.IsTrue(ally.Down);
            yield return new WaitForSeconds(1.2f);
            _p.LookAt(rescuer.NearAt);
            yield return null;
            Shoot("relever-1");
            _p.Raising = true;
            yield return Wait(() => Game.Find(ally.Id).Help > 2f, 5f, "main posée");
            Shoot("relever-2");
            _p.Raising = false;
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, Game.Find(ally.Id).Help, "lâché : tout est à refaire");
            yield return Wait(() => _p.CanRaise, 2f, "encore à portée");
            float start = Time.time;
            for (; Time.time < start + 7f && ally.Down;) { _p.Raising = true; yield return null; }
            Assert.IsFalse(ally.Down, "relevé");
            Assert.That(Time.time - start, Is.InRange(RescueRules.Takes - 0.1f, RescueRules.Takes + 1.5f));
            Assert.AreEqual(RescueRules.Health, ally.Health);
            Assert.Less(Vector3.Distance(ally.transform.position, there), 2.5f, "là où il est tombé");
            yield return null; yield return null;
            Assert.AreEqual(0, rescuer.Marks);
            Assert.IsFalse(ally.Fallen, "plus de corps à terre");
            yield return Wait(() => !_p.Busy, 3f, "mains reprises");
            Shoot("relever-3");

            // Bandage, arme en main : elle y reste.
            _p.LookAt(at + way * 8f + Vector3.up * 1.5f);
            _p.Slot(WeaponLocation.Thigh);
            yield return new WaitForSeconds(1.5f);
            _health.ServerHit(40f, at - way * 5f + Vector3.up);
            var care = PlayerAvatar.Local.GetComponent<PlayerCare>();
            _p.Care = CareKind.Bandage;
            yield return Wait(() => care.Share > 0.5f, 5f, "bandage, arme en main");
            Shoot("bandage-2");
            yield return Wait(() => _health.Health >= Vitality.Max, 5f, "soigné");
            _p.Care = null;
        }

        [UnityTest]
        public IEnumerator Keyboard_DragsAnAlly_ThenRaisesHimThere()
        {
            yield return Open(MatchMode.Teams, 3);
            byte mine = Game.Find(_health.Id).Side;
            var ally = Bots.First(b => Game.Find(b.Id).Side == mine);
            Clearing(9f, out var far, out var way);
            var at = far + way * 7f; // il reculera vers far
            Stand(at);
            _p.LookAt(at + way + Vector3.up * 1.5f);
            _p.Slot(WeaponLocation.Thigh);
            yield return new WaitForSeconds(1.5f);
            var there = at + way * 1.5f;
            ally.ServerPlace(there, 0f);
            _p.LookAt(there + Vector3.up * 0.3f);
            yield return null; yield return null;
            ally.ServerHit(500f, at + way * 6f + Vector3.up);
            yield return Wait(() => _p.CanRaise, 3f, "à portée");
            yield return new WaitForSeconds(1.2f);
            var rescuer = PlayerAvatar.Local.GetComponent<Rescuer>();
            _p.LookAt(rescuer.NearAt);
            yield return null;
            var from = Game.Find(ally.Id).Fell;
            var torso = ally.Fallen.Torso.position;
            float left = Game.Find(ally.Id).Rescue;
            _p.Raising = true;
            yield return null;
            _p.Move = new Vector2(0f, -1f);
            yield return Wait(() => rescuer.Hauling == ally.Id, 4f, "les deux mains sur lui");
            var kit = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            Assert.IsTrue(kit.HandFree(HandSide.Right) && kit.HandFree(HandSide.Left), "arme rangée");
            left = Game.Find(ally.Id).Rescue;
            float start = Time.time;
            var began = _rig.position;
            for (; Time.time < start + 4f;)
            {
                _p.Raising = true;
                _p.Fire = true;
                _p.LookAt(rescuer.NearAt);
                if (Time.time > start + 2f && Time.time - Time.deltaTime <= start + 2f)
                    Shoot("trainer-1");
                yield return null;
            }
            _p.Fire = false;
            Shoot("trainer-2");
            var fell = Game.Find(ally.Id).Fell;
            Assert.That(Vector3.Distance(began, _rig.position), Is.InRange(3f, RescueRules.Pace * 4.3f), "lentement");
            Assert.Greater(Vector3.Distance(from, fell), 2.5f, "il suit");
            Assert.Less(Vector3.ProjectOnPlane(ally.Fallen.Torso.position - fell, Vector3.up).magnitude, 0.8f, "son corps aussi");
            Assert.Less(ally.Fallen.Torso.position.y - fell.y, 0.7f, "au sol");
            Assert.AreEqual(left, Game.Find(ally.Id).Rescue, 0.5f, "le temps s'arrête");
            _p.Move = Vector2.zero;
            start = Time.time;
            for (; Time.time < start + 8f && ally.Down;) { _p.Raising = true; yield return null; }
            Assert.IsFalse(ally.Down, "relevé sur place, sans lâcher la touche");
            Assert.Less(Vector3.Distance(ally.transform.position, fell), 1.5f);
            Assert.AreEqual(0ul, rescuer.Hauling);
            _p.Raising = false;
            yield return Wait(() => !kit.HandFree(HandSide.Right) && !_p.Busy, 4f, "l'arme revient");
        }

        [UnityTest]
        public IEnumerator FallenPlayer_KeepsHisThings_AndComesBackInPlace()
        {
            yield return Open(MatchMode.BattleRoyale, 3);
            var me = Game.Find(_health.Id);
            var ally = Bots.First(b => Game.Find(b.Id).Side == me.Side);
            Game.Find(ally.Id).Bot = false; // tient la place d'un autre joueur
            Clearing(8f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(0.3f);
            ally.ServerPlace(at + way * 1.5f, 0f);
            int loose = Loose();
            _health.ServerHit(500f, at + way * 6f + Vector3.up);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(_health.Out);
            Assert.AreEqual(loose, Loose(), "rien par terre");
            Assert.Greater(me.Rescue, 28f);
            for (float t = 0f; t < 6f && _health.Out; t += Time.deltaTime)
            {
                if (Vector3.Distance(ally.transform.position, me.Fell) > 2f) ally.ServerPlace(me.Fell + way, 0f);
                Game.Help(ally.Id, me.Id, Time.deltaTime);
                yield return null;
            }
            Assert.IsFalse(_health.Out, "relevé");
            Assert.AreEqual(RescueRules.Health, _health.Health, 1f);
            yield return new WaitForSeconds(0.8f);
            Assert.Less(Vector3.ProjectOnPlane(PlayerAvatar.Local.Head.position - at, Vector3.up).magnitude, 1.5f, "là où il est tombé");
            Assert.IsFalse(_p.Frozen);
            Shoot("releve-moi");

            // Personne ne vient : ses affaires tombent.
            _health.ServerHit(500f, at + way * 6f + Vector3.up);
            yield return null;
            me.Rescue = 0.2f;
            yield return Wait(() => Loose() > loose, 3f, "affaires au sol");
        }

        [UnityTest]
        public IEnumerator Keyboard_BandageAndPlate_HealAndProtect()
        {
            yield return Open(MatchMode.LastStanding, 1);
            var care = PlayerAvatar.Local.GetComponent<PlayerCare>();
            Clearing(8f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 8f + Vector3.up * 1.4f);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual((2, 0), (care.Left(CareKind.Bandage), care.Left(CareKind.Plate)));
            Shoot("sante-0");
            _p.Care = CareKind.Bandage;
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(care.Holds(HandSide.Left), "pas blessé : rien à faire");
            _p.Care = null;
            yield return null;

            _health.ServerHit(70f, at - way * 5f + Vector3.up);
            yield return null;
            _p.Care = CareKind.Bandage;
            yield return Wait(() => care.Share > 0.5f, 5f, "bandage tenu contre le bras");
            Shoot("bandage-1");
            _p.Care = null;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(2, care.Left(CareKind.Bandage), "lâché trop tôt : il reste");
            Assert.Less(_health.Health, 61f);
            _p.Care = CareKind.Bandage;
            yield return Wait(() => _health.Health >= Vitality.Max, 6f, "soigné");
            _p.Care = null;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(1, care.Left(CareKind.Bandage));

            care.ServerGive(CareKind.Plate);
            care.ServerGive(CareKind.Plate);
            yield return null;
            Assert.IsFalse(care.HasRoom(CareKind.Plate));
            for (int i = 1; i <= 2; i++)
            {
                yield return Wait(() => !_p.Busy, 3f, "mains libres");
                _p.Care = CareKind.Plate;
                if (i == 1) { yield return Wait(() => care.Holds(HandSide.Left), 2f, "plaque en main"); yield return new WaitForSeconds(0.2f); Shoot("plaque-1"); }
                yield return Wait(() => _health.Armor >= Vitality.PlateArmor * i, 6f, "plaque " + i);
                _p.Care = null;
                yield return null;
            }
            _health.ServerHit(50f, at + way * 5f + Vector3.up, null, true);
            yield return null;
            Assert.AreEqual((Vitality.Max, 30f), (_health.Health, _health.Armor));
            _health.ServerHit(35f, at + way * 5f + Vector3.up);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(65f, _health.Health, "aux jambes, rien ne protège");
            Shoot("sante-1");

            // Ce qu'il porte se compte en regardant sur soi.
            while (care.HasRoom(CareKind.Bandage)) care.ServerGive(CareKind.Bandage);
            yield return null; yield return null;
            Assert.AreEqual(CareRules.Most(CareKind.Bandage), care.transform.GetComponentsInChildren<Transform>().Count(t => t.name == CareRules.Name(CareKind.Bandage)), "un objet par bandage");
            _p.LookAt(care.Place(CareKind.Bandage).position);
            yield return new WaitForSeconds(0.3f);
            Shoot("ceinture");

            // Écran au poignet du casque, montré ici devant les yeux.
            WristGauge.Always = true;
            yield return null; yield return null;
            var face = PlayerAvatar.Local.GetComponent<WristGauge>().Face;
            var eye = new GameObject("Oeil").AddComponent<Camera>();
            eye.transform.SetPositionAndRotation(face.position - face.forward * 0.22f, Quaternion.LookRotation(face.forward, face.up));
            eye.nearClipPlane = 0.02f;
            eye.fieldOfView = 40f;
            var rt = new RenderTexture(800, 600, 24);
            eye.targetTexture = rt;
            yield return null; yield return null;
            face = PlayerAvatar.Local.GetComponent<WristGauge>().Face;
            eye.transform.SetPositionAndRotation(face.position - face.forward * 0.22f, Quaternion.LookRotation(face.forward, face.up));
            eye.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(800, 600, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 800, 600), 0, 0);
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(".superpowers/photos/poignet.png", t.EncodeToPNG());
            WristGauge.Always = false;
            Object.Destroy(eye.gameObject);
            Object.Destroy(t);
        }
    }
}
