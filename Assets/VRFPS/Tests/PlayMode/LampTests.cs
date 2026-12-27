using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Lampe d'arme : éblouissante la nuit, noyée au soleil ; braquée sur des yeux, elle gêne celui qui la reçoit.</summary>
    public class LampTests : CityPlay
    {
        static bool Outside(Vector3 p) => !Ballistics.Scenery(p, Vector3.up, 60f, out _) && !Physics.CheckSphere(p, 0.5f) && Ballistics.Scenery(p, Vector3.down, 2.2f, out _);

        [UnityTest]
        public IEnumerator Lamp_BurnsAtNight_FadesInTheSun_AndDazzlesABot()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(24f, out var at, out var way);
            Stand(at);
            _p.LookAt(at + way * 20f + Vector3.up * 1.6f);
            var loadout = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            yield return Wait(() => loadout.SoleItem.HasValue && !_p.Busy, 8f, "arme en main");
            var slot = loadout.Inventory.Get(loadout.SoleItem.Value);
            Assert.IsTrue(OpticRules.TryAttach(slot, Optic.Flashlight, 0f));
            loadout.Publish();
            yield return new WaitForSeconds(0.5f);
            var beam = System.Array.Find(Object.FindObjectsByType<SideBeam>(FindObjectsSortMode.None), b => b.Lit); // une autre peut traîner au sol, éteinte
            Assert.IsTrue(beam && beam.Lit);
            // Le même mur, de nuit, au crépuscule, à midi.
            Vector3 wall = default, normal = default;
            for (int k = 0; k < 36 && normal == default; k++)
            {
                var w = Quaternion.Euler(0f, k * 10f, 0f) * way;
                if (Ballistics.Scenery(at + Vector3.up * 1.6f, w, 40f, out var hit) && Mathf.Abs(hit.normal.y) < 0.1f && hit.distance > 6f && hit.collider.bounds.size.y > 2f && Outside(hit.point + hit.normal * 3f)) (wall, normal) = (hit.point, hit.normal);
            }
            Assert.AreNotEqual(default(Vector3), normal, "un mur");
            Ballistics.Scenery(wall + normal * 3f, Vector3.down, 3f, out var floor);
            Stand(floor.point);
            _p.LookAt(wall);
            float last = float.PositiveInfinity;
            foreach (var p in new[] { DayPreset.DarkNight, DayPreset.Dusk, DayPreset.Noon })
            {
                TimeOfDay.Current.Preset = p;
                yield return new WaitForSeconds(2f);
                Shoot("lampe-" + p);
                if (p == DayPreset.DarkNight) Assert.AreEqual(LampRules.Night, beam.Lamp.intensity, 0.5f, "la nuit, comme avant");
                Assert.Less(beam.Lamp.intensity, last, p.ToString());
                last = beam.Lamp.intensity;
            }
            Assert.Less(last, 25f, "à midi dehors");
            // Un bot en face, la lampe dans les yeux ; puis de jour.
            TimeOfDay.Current.Preset = DayPreset.DarkNight;
            var bot = Bots[0];
            Stand(at);
            float facing = Quaternion.LookRotation(-way).eulerAngles.y;
            bot.Blind = false;
            float most = 0f;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                if (Vector3.Distance(bot.transform.position, at + way * 7f) > 0.5f) bot.ServerPlace(at + way * 7f, facing);
                _p.LookAt(bot.Eyes.position);
                most = Mathf.Max(most, bot.Dazzled);
                yield return null;
            }
            Assert.Greater(most, 0.5f, "ébloui");
            bot.Blind = true;
            // À mon tour : la même lampe, comme si elle était à lui, face à moi.
            _health.ServerReturn(new Pose(at, Quaternion.LookRotation(way)));
            yield return new WaitForSeconds(0.3f);
            Stand(at);
            _p.LookAt(at + way * 6f + Vector3.up * 1.6f);
            yield return null;
            var weapon = Object.Instantiate(PlayerAvatar.Local.GetComponent<WeaponRig>().Current.gameObject).GetComponent<WeaponView>();
            weapon.transform.SetPositionAndRotation(at + way * 6f + Vector3.up * 1.5f, Quaternion.LookRotation(_health.Eyes.position - (at + way * 6f + Vector3.up * 1.5f)));
            var theirs = weapon.GetComponentInChildren<SideBeam>(true);
            weapon.Fix(theirs.GetComponent<OpticView>());
            SideBeam.Set(weapon, false, bot);
            SideBeam.Set(weapon, true, bot);
            yield return Wait(() => LampGlare.Now > 0.6f, 2f, "ébloui à mon tour");
            Shoot("lampe-dans-les-yeux");
            SideBeam.Set(weapon, false, bot);
            yield return new WaitForSeconds(LampRules.Recover + 0.2f);
            Assert.AreEqual(0f, LampGlare.Now, "la vue revient");
            Object.Destroy(weapon.gameObject);
        }
    }
}
