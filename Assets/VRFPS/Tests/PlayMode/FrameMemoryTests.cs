using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Session;

namespace VRFPS.Tests
{
    /// <summary>
    /// Mémoire jetée à chaque image dans la vraie scène (joueur armé, 4 bots). Elle finit en passages du ramasse-miettes,
    /// donc en à-coups dans le casque : 9 à 15 Ko par image avant le 2026-12-10.
    /// </summary>
    public class FrameMemoryTests
    {
        const int Budget = 128;

        float _median;

        /// <summary>Par le profileur, qui sépare le jeu de l'éditeur (le compteur « GC Allocated In Frame » mélange les deux).</summary>
        IEnumerator Measure()
        {
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            for (int i = 0; i < 120; i++) yield return null;
            ProfilerDriver.enabled = false;
            yield return null;
            var samples = new List<float>();
            for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
            {
                using var v = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                    HierarchyFrameDataView.columnDontSort, false);
                if (v != null && v.valid) samples.Add(v.GetItemColumnDataAsFloat(v.GetRootItemID(), HierarchyFrameDataView.columnGcMemory));
            }
            ProfilerDriver.ClearAllFrames();
            Assert.Greater(samples.Count, 60, "images mesurées");
            samples.Sort();
            _median = samples[samples.Count / 2];
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RealScene_ThrowsAwayAlmostNothing()
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName("Range"));
            DesktopPlayer p = null;
            while (!(p = Object.FindAnyObjectByType<DesktopPlayer>()) || !p.Ready) yield return null;
            yield return new WaitForSeconds(1f);
            p.Slot(WeaponLocation.BackRight);
            SessionSettings.Current.Request(SettingId.Bots, 4);
            yield return new WaitForSeconds(2f);

            yield return Measure();
            Debug.Log($"[VRFPS] mémoire par image : {_median} o");

            var nm = NetworkManager.Singleton;
            nm.Shutdown();
            while (nm.ShutdownInProgress) yield return null;
            Object.Destroy(nm.gameObject);
            yield return SceneManager.UnloadSceneAsync("Range");
            DesktopMode.Launch = default;
            Assert.Less(_median, Budget, "octets jetés par image");
        }
    }
}
