using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.UI;

namespace VRFPS.Net
{
    /// <summary>
    /// Bilan d'une image (« -bilan 6 », seul, au clavier) : la vue fait un tour complet pendant ce nombre de secondes, puis recommence sans les ombres, sans
    /// tel script, etc. ; ce que chaque chose coûte s'écrit au journal et le jeu se ferme. Ne sert qu'à mesurer.
    /// </summary>
    public class FrameReport : MonoBehaviour
    {
        const string Arg = "-bilan";
        float _seconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Arg);
            if (i < 0 || i + 1 >= args.Length || !float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float s)) return;
            var go = new GameObject("Bilan");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameReport>()._seconds = s;
        }

        readonly List<(string name, ProfilerRecorder rec)> _counts = new List<(string, ProfilerRecorder)>();
        readonly FrameTiming[] _timing = new FrameTiming[1];

        IEnumerator Start()
        {
            DesktopPlayer player = null;
            for (float t = 0f; t < 90f; t += Time.unscaledDeltaTime)
            {
                player = FindAnyObjectByType<DesktopPlayer>();
                if (player && player.Ready && !LoadingScreen.Covering) break;
                yield return null;
            }
            if (!player) { Debug.Log("[VRFPS] bilan : pas de joueur"); Application.Quit(); yield break; }
            foreach (var n in new[] { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" })
                _counts.Add((n, ProfilerRecorder.StartNew(ProfilerCategory.Render, n)));
            _counts.Add(("GC Allocated In Frame", ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")));
            yield return new WaitForSecondsRealtime(6f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            yield return Turn(player, "tout");
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cam = Camera.main;
            var data = cam ? cam.GetUniversalAdditionalCameraData() : null;
            if (urp)
            {
                float far = urp.shadowDistance;
                urp.shadowDistance = 0f;
                yield return Turn(player, "sans ombres");
                urp.shadowDistance = far;
                int msaa = urp.msaaSampleCount;
                urp.msaaSampleCount = 1;
                yield return Turn(player, "sans lissage des bords");
                urp.msaaSampleCount = msaa;
                foreach (var d in urp.rendererDataList.ToArray())
                    if (d)
                        foreach (var f in d.rendererFeatures)
                        {
                            if (!f || !f.isActive) continue;
                            f.SetActive(false);
                            yield return Turn(player, "sans " + f.name);
                            f.SetActive(true);
                            var settings = f.GetType().GetField("m_Settings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(f);
                            var late = settings?.GetType().GetField("AfterOpaque", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                            if (late == null) continue;
                            bool was = (bool)late.GetValue(settings);
                            late.SetValue(settings, !was);
                            yield return Turn(player, f.name + (was ? " avant" : " après") + " le décor");
                            late.SetValue(settings, was);
                        }
                float scale = urp.renderScale;
                urp.renderScale = scale * 0.5f;
                yield return Turn(player, "image deux fois plus petite");
                urp.renderScale = scale;
            }
            if (data)
            {
                data.renderPostProcessing = false;
                yield return Turn(player, "sans effets d'image");
                data.renderPostProcessing = true;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bilan-scripts") >= 0) foreach (var group in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(b => b.isActiveAndEnabled && b != this && b.GetType().Namespace is string n && n.StartsWith("VRFPS") && Works(b.GetType()))
                .GroupBy(b => b.GetType()).OrderBy(g => g.Key.Name).ToArray())
            {
                if (group.Key == typeof(DesktopPlayer) || group.Key == typeof(NetworkProbe)) continue;
                var all = group.ToArray();
                foreach (var b in all) if (b) b.enabled = false;
                yield return Turn(player, $"sans {group.Key.Name} ({all.Length})", 0.25f);
                foreach (var b in all) if (b) b.enabled = true;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bilan-detail") >= 0)
            {
                // Ce que gagne un passage plus rapide aux modèles simplifiés.
                float threshold = QualitySettings.meshLodThreshold, reach = QualitySettings.lodBias;
                QualitySettings.meshLodThreshold = 10f;
                yield return Turn(player, "seuil 10");
                QualitySettings.meshLodThreshold = threshold;
                foreach (float more in new[] { 1f, 2f })
                {
                    foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) r.meshLodSelectionBias = more;
                    yield return Turn(player, "simplifié de " + more);
                }
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) r.meshLodSelectionBias = 0f;
                QualitySettings.lodBias = reach * 0.7f;
                yield return Turn(player, "habillage à 42 m");
                QualitySettings.lodBias = reach;
            }
            // Une famille d'objets de la ville à la fois : ce qu'elle coûte vraiment, ombres et niveaux de détail compris.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bilan-familles") >= 0)
            {
                foreach (var family in FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).GroupBy(Family).Where(g => g.Count() > 3).OrderBy(g => g.Key).ToArray())
                {
                    foreach (var r in family) if (r) r.forceRenderingOff = true;
                    yield return Turn(player, "sans " + family.Key, 0.4f);
                    foreach (var r in family) if (r) r.forceRenderingOff = false;
                }
                foreach (var b in new MonoBehaviour[] { FindAnyObjectByType<Urban.CityFurnishing>(), FindAnyObjectByType<Urban.CityOpenings>() })
                {
                    if (!b) continue;
                    b.enabled = false;
                    yield return Turn(player, "sans " + b.GetType().Name, 0.4f);
                    b.enabled = true;
                }
            }
            if (cam)
            {
                int mask = cam.cullingMask;
                cam.cullingMask = 0;
                yield return Turn(player, "rien à dessiner");
                cam.cullingMask = mask;
            }
            yield return Turn(player, "tout, à la fin");
            Census();
            Application.Quit();
        }

        static string Family(Renderer r)
        {
            var root = r.transform.root;
            var next = r.transform;
            while (next.parent && next.parent != root) next = next.parent;
            if (next == root || next.name != "Ville" || r.transform == next) return root.name.Split('(')[0];
            var kind = r.transform;
            while (kind.parent != next) kind = kind.parent;
            return "Ville " + (kind.GetComponent<LODGroup>() && kind.name.Contains("(Clone)") ? kind.name.Split('(')[0].TrimEnd('1', '2') : kind.name.Split(' ', '-')[0]);
        }

        /// <summary>Ce qui est dessiné ou porte une ombre en ce moment, par famille d'objets.</summary>
        static void Census()
        {
            var by = new Dictionary<string, (int count, int casters, long tris, long shadow)>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.isVisible) continue;
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                long tris = 0;
                for (int s = 0; mesh && s < mesh.subMeshCount; s++) tris += mesh.GetIndexCount(s) / 3;
                var root = r.transform.root;
                var next = r.transform;
                while (next.parent && next.parent != root) next = next.parent;
                var key = System.Text.RegularExpressions.Regex.Replace(root.name + " / " + (next == root ? "" : next.name), "[0-9]+", "#");
                // La ville tient sous un seul objet : une ligne par sorte de chose, et par arbre.
                if (next != root && next.name == "Ville" && r.transform != next)
                {
                    var kind = r.transform;
                    while (kind.parent != next) kind = kind.parent;
                    key = "Ville / " + kind.name.Split(' ', '-')[0];
                }
                by.TryGetValue(key, out var v);
                bool casts = r.shadowCastingMode != ShadowCastingMode.Off;
                by[key] = (v.count + 1, v.casters + (casts ? 1 : 0), v.tris + tris, v.shadow + (casts ? tris : 0));
            }
            foreach (var p in by.OrderByDescending(p => p.Value.tris).Take(40))
                Debug.Log($"[VRFPS] bilan | objets {p.Key} : {p.Value.count}, {p.Value.tris} triangles ; ombres : {p.Value.casters}, {p.Value.shadow}");
        }

        static bool Works(Type t)
        {
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var n in new[] { "Update", "LateUpdate", "FixedUpdate", "OnGUI" })
                for (var c = t; c != null && c != typeof(MonoBehaviour); c = c.BaseType)
                    if (c.GetMethod(n, own, null, Type.EmptyTypes, null) != null) return true;
            return false;
        }

        IEnumerator Turn(DesktopPlayer player, string what, float part = 1f)
        {
            for (int i = 0; i < 5; i++) yield return null;
            LinkStats frames = new LinkStats(), main = new LinkStats(), render = new LinkStats(), gpu = new LinkStats();
            var sums = new double[_counts.Count];
            float seconds = _seconds * part;
            int n = 0;
            var worst = new List<(double gpu, string what)>();
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (player) player.Look(new Vector2(360f / seconds * Time.unscaledDeltaTime, 0f));
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
                {
                    main.Add((float)(_timing[0].cpuMainThreadFrameTime - _timing[0].cpuMainThreadPresentWaitTime));
                    render.Add((float)_timing[0].cpuRenderThreadFrameTime);
                    if (_timing[0].gpuFrameTime > 0) gpu.Add((float)_timing[0].gpuFrameTime);
                    // Les pires images, et ce qu'on y voyait.
                    if (_timing[0].gpuFrameTime > 7.0 && what == "tout")
                        worst.Add((_timing[0].gpuFrameTime, $"{t:0.00} s, cap {Camera.main.transform.eulerAngles.y:0}, œil {Camera.main.transform.position}, {string.Join(", ", _counts.Select(k => k.name + " " + k.rec.LastValue))}, fumées {FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Count(q => q.particleCount > 0)}"));
                }
                for (int i = 0; i < sums.Length; i++) sums[i] += _counts[i].rec.LastValue;
                n++;
            }
            var c = CultureInfo.InvariantCulture;
            string line = string.Format(c, "[VRFPS] bilan | {0} | image {1:0.00} (99 % {2:0.0}) | principal {3:0.00} | dessin {4:0.00} | carte {5:0.00} (95 % {6:0.00})", what,
                frames.Percentile(50), frames.Percentile(99), main.Percentile(50), render.Percentile(50), gpu.Percentile(50), gpu.Percentile(95));
            for (int i = 0; i < sums.Length; i++) line += string.Format(c, " | {0} {1:0}", _counts[i].name.Replace(" Count", ""), sums[i] / Math.Max(1, n));
            Debug.Log(line);
            foreach (var w in worst.OrderByDescending(w => w.gpu).Where((_, i) => i % 6 == 0).Take(12)) Debug.Log($"[VRFPS] bilan | pire image {w.gpu:0.0} ms : {w.what}");
        }

        void OnDestroy() { foreach (var (_, r) in _counts) r.Dispose(); }
    }
}
