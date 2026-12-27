using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Shop;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Cassettes cachées en ville : posées, ramassées à la main, l'identifiant s'affiche un instant, et le joueur l'a pour de bon.</summary>
    public class CassetteHuntTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Cassette_IsFoundAndKept()
        {
            string before = ProgressFile.Folder, folder = System.IO.Path.Combine(Application.temporaryCachePath, "progression-cassettes");
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            ProgressFile.Folder = folder;
            try
            {
                yield return Open(MatchMode.Teams, 1);
                var hunt = CassetteHunt.Current;
                Assert.AreEqual(Cassettes.PerCity, hunt.Count);
                Assert.AreEqual(hunt.Count, Enumerable.Range(0, hunt.Count).Select(hunt.NumberOf).Distinct().Count());
                bool took = false;
                for (int i = 0; i < hunt.Count && !took; i++)
                {
                    var at = hunt.At(i);
                    int number = hunt.NumberOf(i);
                    Assert.IsTrue(Physics.Raycast(at + Vector3.up * 0.06f, Vector3.down, out var under, 0.2f), "posée sur quelque chose");
                    foreach (var l in LootDirector.Current.Items) if (l.Set && !l.Taken) Assert.Greater((l.At - at).magnitude, 0.12f, "pas dans une boîte");
                    // Un endroit à moins d'un mètre d'où on la voit.
                    for (int k = 0; k < 24 && !took; k++)
                    {
                        var p = at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (0.55f + 0.15f * (k / 8));
                        if (!NavMesh.SamplePosition(p + Vector3.down * 0.6f, out var nav, 0.7f, NavMesh.AllAreas) || (nav.position - p).y > 0f) continue;
                        var eye = nav.position + Vector3.up * 1.6f;
                        if (Physics.Linecast(eye, at + Vector3.up * 0.05f)) continue;
                        Stand(nav.position);
                        yield return new WaitForSeconds(0.6f);
                        _p.LookAt(at);
                        yield return new WaitForSeconds(0.2f);
                        if (k < 8) Shoot("cassette-" + i);
                        if (!_p.CanTake || !_p.TakeWhat.Contains("cassette")) continue; // CanTake met le nom à jour
                        _p.Interact();
                        yield return Wait(() => ProgressFile.Now.Found(number) || !_p.Busy, 4f, "la main y va");
                        if (!ProgressFile.Now.Found(number)) continue;
                        took = true;
                        Assert.AreEqual(Cassettes.IdOf(number), CassetteHunt.Flash);
                        Assert.Greater(CameraGlitch.Now, 0f, "la caméra saute");
                        Assert.AreEqual(Cassettes.PerCity - 1, hunt.Count);
                        yield return Wait(() => CassetteHunt.Flash == null, 2f, "un instant seulement");
                        Assert.AreEqual(0f, CameraGlitch.Now);
                    }
                }
                Assert.IsTrue(took, "aucune ne se prend");
                Assert.AreEqual(1, Progress.Read(System.IO.File.ReadAllText(ProgressFile.FilePath)).CassetteCount, "gardée sur le disque");
            }
            finally { ProgressFile.Folder = before; }
        }
    }
}
