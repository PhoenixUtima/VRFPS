using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;

namespace VRFPS.Tests
{
    /// <summary>Défauts de caméra en vraie ville : balle reçue, explosion proche, mort ; rien si le rendu caméra est coupé.</summary>
    public class GlitchTests : CityPlay
    {
        [UnityTest]
        public IEnumerator Hit_Blast_AndDeath_BreakTheImage_Briefly()
        {
            yield return Open(MatchMode.LastStanding, 1);
            Clearing(8f, out var at, out var way);
            Stand(at);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(0f, CameraGlitch.Now);
            Shoot("defaut-0");
            yield return new WaitForSeconds(0.6f); // la photo a pris du temps
            _health.ServerHit(35f, at + way * 5f + Vector3.up);
            yield return null; yield return null;
            Assert.Greater(CameraGlitch.Now, 0.2f, "balle reçue");
            Shoot("defaut-1");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0f, CameraGlitch.Now, "déjà fini");
            yield return new WaitForSeconds(GlitchRules.Rest);
            CameraGlitch.Blast(Camera.main.transform.position + way * 3f);
            yield return null;
            Assert.Greater(CameraGlitch.Now, 0.8f, "explosion toute proche");
            Shoot("defaut-2");
            yield return new WaitForSeconds(2f);
            _health.ServerHit(500f, at + way * 5f + Vector3.up);
            yield return Wait(() => _health.Out, 2f, "à terre");
            // La caméra tombe et sa vitre casse d'abord ; l'image ne lâche qu'à la fin.
            yield return new WaitForSeconds(BreakRules.FirstHit * 0.5f);
            Assert.Less(CameraGlitch.Now, 0.2f, "elle tombe encore");
            yield return Wait(() => CameraGlitch.Now > 0.8f, BreakRules.Whole + 1f, "caméra coupée");
            Shoot("defaut-3");
        }
    }
}
