using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using UnityEngine;
using VRFPS.UI;
using VRFPS.Urban;

namespace VRFPS.Net
{
    /// <summary>
    /// Endurance (« -endurance 5 -salle », hôte au clavier) : stand, ville, stand… autant de fois, et ce qui reste en mémoire à chaque retour
    /// s'écrit au journal. Un nombre qui monte à chaque tour est un oubli. Ne sert qu'à mesurer.
    /// </summary>
    public class EnduranceReport : MonoBehaviour
    {
        int _rounds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-endurance");
            if (i < 0 || i + 1 >= args.Length || !int.TryParse(args[i + 1], out int n)) return;
            var go = new GameObject("Endurance");
            DontDestroyOnLoad(go);
            go.AddComponent<EnduranceReport>()._rounds = n;
        }

        IEnumerator Start()
        {
            while (!City.InLobby || LoadingScreen.Covering) yield return null;
            yield return new WaitForSecondsRealtime(4f);
            yield return Weigh("départ");
            for (int k = 1; k <= _rounds; k++)
            {
                City.Current.ServerLaunch();
                float asked = Time.realtimeSinceStartup;
                while (!City.Playing || LoadingScreen.Covering) yield return null;
                float took = Time.realtimeSinceStartup - asked;
                int collected = GC.CollectionCount(0);
                float worst = 0f, total = 0f;
                int frames = 0;
                yield return new WaitForSecondsRealtime(3f);
                for (float t = 0f; t < 20f; t += Time.unscaledDeltaTime)
                {
                    yield return null;
                    total += Time.unscaledDeltaTime;
                    worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                    frames++;
                }
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[VRFPS] endurance | ville {0} : debout en {1:0.0} s, image {2:0.0} ms, pire {3:0.0}, ramasse-miettes {4}", k, took, total / frames * 1000f, worst * 1000f, GC.CollectionCount(0) - collected));
                yield return Weigh("ville " + k);
                City.Current.ServerBack();
                while (!City.InLobby || LoadingScreen.Covering) yield return null;
                yield return new WaitForSecondsRealtime(4f);
                yield return Weigh("retour " + k);
            }
            Application.Quit();
        }

        static IEnumerator Weigh(string when)
        {
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            yield return null;
            int Count<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length;
            Debug.Log($"[VRFPS] endurance | {when} : maillages {Count<Mesh>()}, matières {Count<Material>()}, images {Count<Texture>()}, objets {Count<GameObject>()}, sons {Count<AudioClip>()}, C# {GC.GetTotalMemory(false) >> 20} Mo, Unity {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} Mo");
            // Les familles les plus nombreuses, pour nommer un oubli.
            foreach (var (kind, names) in new[] { ("maillages", Resources.FindObjectsOfTypeAll<Mesh>().Select(m => m.name)), ("matières", Resources.FindObjectsOfTypeAll<Material>().Select(m => m.name)), ("objets", Resources.FindObjectsOfTypeAll<GameObject>().Select(m => m.name)) })
                Debug.Log($"[VRFPS] endurance | {when} {kind} | " + string.Join(", ", names.GroupBy(n => n.Split(' ')[0]).OrderByDescending(g => g.Count()).Take(12).Select(g => g.Key + " " + g.Count())));
        }
    }
}
