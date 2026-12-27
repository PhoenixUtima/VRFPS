using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Oiseaux des rues : posés sur quelque chose, ils partent au tir et quand on court vers eux, et seulement ceux qui sont près.</summary>
    public class BirdLifeTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Birds_FlyFromShotsAndRunners()
        {
            yield return Open(MatchMode.Teams, 1);
            var life = BirdLife.Current;
            Assert.IsTrue(BirdLife.Out, "il fait jour");
            yield return Wait(() => life.Settled, 5f, "posés");
            int ground = Enumerable.Range(0, life.Count).First(i => life.Perched(i) && UnityEngine.AI.NavMesh.SamplePosition(life.At(i), out var on, 0.5f, UnityEngine.AI.NavMesh.AllAreas));
            var at = life.At(ground);
            // Tout doucement, à quatre mètres : ils restent.
            Vector3 side = Vector3.zero;
            for (int k = 0; k < 16 && side == Vector3.zero; k++)
            {
                var d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                if (Ballistics.Clear(at + Vector3.up * 1.2f, at + Vector3.up * 1.2f + d * 6f) && UnityEngine.AI.NavMesh.SamplePosition(at + d * 6f, out _, 0.6f, UnityEngine.AI.NavMesh.AllAreas)) side = d;
            }
            Assert.AreNotEqual(Vector3.zero, side);
            Stand(at + side * 6f);
            life.Restore();
            yield return new WaitForSeconds(1f);
            _p.LookAt(at + Vector3.up * 0.1f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(life.Perched(ground), "immobile à six mètres : ils restent");
            Assert.Greater(life.Seen(ground), 2);
            Shoot("oiseaux-0");
            // Un tir loin d'eux, puis tout près.
            BirdLife.ServerHeard(at + side * (StreetBirds.Shot + 10f), StreetBirds.Shot);
            yield return null;
            Assert.IsTrue(life.Perched(ground), "trop loin");
            BirdLife.ServerHeard(at + side * 20f, StreetBirds.Shot);
            yield return Wait(() => life.Leaving(ground), 1f, "ils partent");
            yield return new WaitForSeconds(0.75f);
            Shoot("oiseaux-1");
            yield return new WaitForSeconds(0.8f);
            Shoot("oiseaux-2");
            yield return Wait(() => !life.Leaving(ground) && !life.Perched(ground), 10f, "disparus");
            Assert.AreEqual(0, life.Seen(ground));
            // Revenus ; il court vers eux.
            life.Restore();
            for (float t = 0f; t < 1f && life.Perched(ground); t += Time.deltaTime) { Stand(at + side * (12f - 5f * t)); yield return null; }
            yield return Wait(() => life.Leaving(ground), 1f, "il court vers eux");
            // Le retour : de l'air à leur place.
            CityOpenings.ServerBirds(ground, 40f, false, true);
            yield return new WaitForSeconds(4f);
            Shoot("oiseaux-3");
            yield return Wait(() => life.Perched(ground), 8f, "reposés");
        }
    }
}
