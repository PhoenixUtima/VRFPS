using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Captures d'écran de contrôle (armes, viseurs, stand), écrites dans .superpowers/shots/.
    /// Batch, avec carte graphique (sans -nographics) :
    ///   -executeMethod VRFPS.EditorTools.VisualPreview.CaptureAll
    /// </summary>
    public static class VisualPreview
    {
        const string OutDir = ".superpowers/shots";

        public static void CaptureAll()
        {
            CaptureArmory();
            CaptureRange();
        }

        /// <summary>Chaque arme et chaque viseur, de profil et de trois quarts, sur fond neutre.</summary>
        public static void CaptureArmory()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.9f, 0.78f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(35f, -120f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.6f;
            fill.color = new Color(0.75f, 0.82f, 1f);
            fill.transform.rotation = Quaternion.Euler(20f, 60f, 0f);
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));

            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.85f;
                Shoot(cam, b.center + new Vector3(dist, 0f, 0f), b.center, $"weapon_{name}_side", 30f);
                Shoot(cam, b.center + new Vector3(-0.55f, 0.35f, -0.6f).normalized * dist * 0.6f, b.center + new Vector3(0f, 0f, b.extents.z * 0.3f), $"weapon_{name}_3q", 30f);
                Object.DestroyImmediate(go);
            }
            // Étui de cuisse, vide puis avec le pistolet (même repère).
            var holsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/ThighHolster.prefab");
            var pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/Pistol.prefab");
            if (holsterPrefab)
            {
                var h = (GameObject)PrefabUtility.InstantiatePrefab(holsterPrefab);
                var b = Bounds(h);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.9f;
                Shoot(cam, b.center + new Vector3(0.6f, 0.35f, -0.5f).normalized * dist, b.center, "holster_empty_3q", 30f);
                if (pistolPrefab)
                {
                    var p = (GameObject)PrefabUtility.InstantiatePrefab(pistolPrefab);
                    var both = Bounds(h); both.Encapsulate(Bounds(p));
                    dist = both.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.9f;
                    Shoot(cam, both.center + new Vector3(dist, 0f, 0f), both.center, "holster_pistol_side", 30f);
                    Shoot(cam, both.center + new Vector3(0.6f, 0.35f, -0.5f).normalized * dist, both.center, "holster_pistol_3q", 30f);
                    Shoot(cam, both.center + new Vector3(-0.7f, 0.3f, 0.3f).normalized * dist, both.center, "holster_pistol_leg_side", 30f);
                    Object.DestroyImmediate(p);
                }
                Object.DestroyImmediate(h);
            }
            foreach (var name in new[] { "RedDot", "Holo", "Scope4x", "Scope8x" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad);
                Shoot(cam, b.center + new Vector3(0.6f, 0.45f, -0.65f).normalized * dist, b.center, $"optic_{name}_3q", 30f);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures armes OK");
        }

        /// <summary>Main droite en pose crosse sur chaque arme : index le long du pontet, puis sur la détente.</summary>
        [MenuItem("VRFPS/Captures/Prises en main")]
        public static void CaptureGrips()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(35f, -120f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.8f;
            fill.transform.rotation = Quaternion.Euler(20f, 60f, 0f);
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var angles = new float[VRFPS.Core.HandJoint.Count];
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                var frame = new GameObject("Frame").transform;
                var hand = VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right, VRFPS.Player.Hands.GloveTexture.Fallback());
                hand.Skin.forceMatrixRecalculationPerRender = true;
                var pose = VRFPS.Player.Hands.HandVisual.CrossePose(view);
                hand.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var g = view.GripPoint.position;
                foreach (var (touch, tag) in new[] { (0f, "safe"), (1f, "trigger") })
                {
                    VRFPS.Core.HandPoses.Crosse(0f, touch, angles);
                    hand.ApplyAngles(angles);
                    Shoot(cam, g + new Vector3(0.32f, 0.04f, 0.02f), g, $"grip_{name}_{tag}_right", 30f);
                    Shoot(cam, g + new Vector3(-0.32f, 0.06f, 0.05f), g, $"grip_{name}_{tag}_left", 30f);
                }
                Shoot(cam, g + new Vector3(0.05f, -0.3f, 0.12f), g, $"grip_{name}_below", 30f);
                Object.DestroyImmediate(frame.gameObject);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures prises OK");
        }

        /// <summary>
        /// Diagnostic : main droite en pose crosse (sécurité / détente) sur chaque arme ; compte les sommets du gant
        /// à l'intérieur du modèle (lancer de rayons, parité des faces), par partie de la main, et situe le bout de l'index.
        /// </summary>
        public static void ReportGripFit()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var angles = new float[VRFPS.Core.HandJoint.Count];
            var report = new System.Text.StringBuilder("[VRFPS] ajustement des prises");
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.position = new Vector3(0f, 10f, 0f);
                var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh && mf.GetComponent<Renderer>() && mf.GetComponent<Renderer>().enabled && mf.gameObject.activeInHierarchy)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Physics.SyncTransforms();
                var frame = new GameObject("Frame").transform;
                var hand = VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right);
                var pose = VRFPS.Player.Hands.HandVisual.CrossePose(view);
                hand.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var weights = hand.Skin.sharedMesh.boneWeights;
                var baked = new Mesh();
                foreach (var (touch, tag) in new[] { (0f, "sécurité"), (1f, "détente") })
                {
                    VRFPS.Core.HandPoses.Crosse(0f, touch, angles);
                    hand.ApplyAngles(angles);
                    hand.Skin.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    var m = hand.Skin.transform.localToWorldMatrix;
                    int[] inside = new int[4], total = new int[4];
                    for (int i = 0; i < verts.Length; i++)
                    {
                        int b = weights[i].boneIndex0;
                        int g = b == 0 ? 0 : b <= 3 ? 1 : b <= 6 ? 2 : 3;
                        total[g]++;
                        if (Inside(m.MultiplyPoint3x4(verts[i]))) inside[g]++;
                    }
                    var tip = hand.Bones[VRFPS.Player.Hands.HandSkeleton.FingerBone(0, 2)];
                    var tipW = tip.TransformPoint(new Vector3(0f, 0f, 0.016f));
                    var tipL = go.transform.InverseTransformPoint(tipW);
                    report.AppendLine($"{name} {tag} : dedans paume {inside[0]}/{total[0]}, pouce {inside[1]}/{total[1]}, index {inside[2]}/{total[2]}, autres {inside[3]}/{total[3]} ; bout de l'index (arme) {tipL.x:0.000} {tipL.y:0.000} {tipL.z:0.000}");
                }
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(frame.gameObject);
                Object.DestroyImmediate(go);
            }
            Physics.queriesHitBackfaces = backfaces;
            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Ajuste la pose crosse sur les 4 armes. Critère : le plus de sommets du gant au contact de la surface (à moins de
        /// 5 mm) et le moins à l'intérieur (pénalité ×3). Alterne : décalage de la main (repère de l'arme, main droite),
        /// flexion de chaque doigt enroulé (MCP × a, PIP/DIP × b), pouce (écartement, base). Puis l'index sur la détente :
        /// bout dans le plan de l'arme (|x| ≤ 6 mm), le moins dedans. Écrit les valeurs dans le journal.
        /// </summary>
        public static void FitGripPose()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Physics.queriesHitBackfaces = true;
            var weapons = new System.Collections.Generic.List<(GameObject go, VRFPS.Player.Hands.HandVisual hand)>();
            float x = 0f;
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab"));
                go.transform.position = new Vector3(x, 10f, 0f); x += 3f;
                foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh && mf.GetComponent<Renderer>() && mf.GetComponent<Renderer>().enabled && mf.gameObject.activeInHierarchy)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                var frame = new GameObject("Frame").transform;
                weapons.Add((go, VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right)));
            }
            Physics.SyncTransforms();
            var weights = weapons[0].hand.Skin.sharedMesh.boneWeights;
            var baked = new Mesh();
            var a = new float[VRFPS.Core.HandJoint.Count];
            VRFPS.Core.HandPoses.Crosse(0f, 1f, a);
            var off = Vector3.zero;

            void Place()
            {
                foreach (var (go, hand) in weapons)
                {
                    var p = VRFPS.Player.Hands.HandVisual.CrossePose(go.GetComponent<VRFPS.Weapons.WeaponView>());
                    hand.transform.SetPositionAndRotation(p.position + go.transform.rotation * off, p.rotation);
                }
            }
            // Score des os [b0, b1] : contact moyen − 3 × pire part dedans.
            float Score(int b0, int b1, out float inside, out float near)
            {
                inside = 0f; near = 0f;
                foreach (var (go, hand) in weapons)
                {
                    hand.ApplyAngles(a);
                    hand.Skin.BakeMesh(baked, true);
                    var v = baked.vertices; var m = hand.Skin.transform.localToWorldMatrix;
                    int n = 0, c = 0, t = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        int b = weights[i].boneIndex0;
                        if (b < b0 || b > b1) continue;
                        t++;
                        var w = m.MultiplyPoint3x4(v[i]);
                        if (Inside(w)) n++;
                        else if (Physics.CheckSphere(w, 0.005f, ~0, QueryTriggerInteraction.Ignore)) c++;
                    }
                    if (t == 0) continue;
                    inside = Mathf.Max(inside, (float)n / t);
                    near += (float)c / t / weapons.Count;
                }
                return near - 3f * inside;
            }
            float All() => Score(0, 15, out _, out _);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    float best = float.NegativeInfinity, bestV = off[axis], c0 = off[axis];
                    for (float d = -0.03f; d <= 0.0301f; d += 0.005f)
                    {
                        off[axis] = c0 + d; Place();
                        float sc = All();
                        if (sc > best) { best = sc; bestV = off[axis]; }
                    }
                    off[axis] = bestV; Place();
                }
                for (int f = 1; f < 4; f++)
                {
                    int j0 = VRFPS.Core.HandJoint.Finger(f, 0);
                    float m0 = a[j0], p0 = a[j0 + 1], d0 = a[j0 + 2], best = float.NegativeInfinity;
                    (float, float, float) bestA = (m0, p0, d0);
                    for (float sa = 0.5f; sa <= 1.51f; sa += 0.1f)
                        for (float sb = 0.5f; sb <= 1.51f; sb += 0.1f)
                        {
                            a[j0] = m0 * sa; a[j0 + 1] = Mathf.Min(110f, p0 * sb); a[j0 + 2] = Mathf.Min(80f, d0 * sb);
                            float sc = Score(4 + f * 3, 6 + f * 3, out _, out _);
                            if (sc > best) { best = sc; bestA = (a[j0], a[j0 + 1], a[j0 + 2]); }
                        }
                    (a[j0], a[j0 + 1], a[j0 + 2]) = bestA;
                }
                {
                    float best = float.NegativeInfinity; (float, float) bestT = (a[0], a[1]);
                    for (float sp = 0f; sp <= 70f; sp += 5f)
                        for (float cm = -30f; cm <= 40f; cm += 5f)
                        {
                            a[0] = sp; a[1] = cm;
                            float sc = Score(1, 3, out _, out _);
                            if (sc > best) { best = sc; bestT = (sp, cm); }
                        }
                    (a[0], a[1]) = bestT;
                }
            }

            var log = new System.Text.StringBuilder("[VRFPS] pose ajustée");
            log.Append($" | décalage {off.x:0.000} {off.y:0.000} {off.z:0.000}");
            string[] names = { "paume", "pouce", "index", "majeur", "annulaire", "auriculaire" };
            int[,] ranges = { { 0, 0 }, { 1, 3 }, { 4, 6 }, { 7, 9 }, { 10, 12 }, { 13, 15 } };
            for (int g = 0; g < 6; g++)
            {
                Score(ranges[g, 0], ranges[g, 1], out var ins, out var near);
                log.Append($" | {names[g]} dedans {ins:P0} contact {near:P0}");
            }
            for (int f = 1; f < 4; f++)
            {
                int j0 = VRFPS.Core.HandJoint.Finger(f, 0);
                log.Append($" | doigt {f} : {a[j0]:0} {a[j0 + 1]:0} {a[j0 + 2]:0}");
            }
            log.Append($" | pouce : écart {a[0]:0} base {a[1]:0} mcp {a[2]:0} ip {a[3]:0}");
            {
                int i0 = VRFPS.Core.HandJoint.Finger(0, 0);
                float bestScore = float.NegativeInfinity, bestIns = 1f, bestX = 0f; (float, float) best = (a[i0], a[i0 + 1]);
                for (float mc = 0f; mc <= 60f; mc += 2.5f)
                    for (float pp = 0f; pp <= 90f; pp += 5f)
                    {
                        a[i0] = mc; a[i0 + 1] = pp; a[i0 + 2] = pp * 0.5f;
                        Score(4, 6, out var ins, out _);
                        float worstX = 0f;
                        foreach (var (go, hand) in weapons)
                        {
                            var tip = hand.Bones[VRFPS.Player.Hands.HandSkeleton.FingerBone(0, 2)].TransformPoint(new Vector3(0f, 0f, 0.016f));
                            worstX = Mathf.Max(worstX, Mathf.Abs(go.transform.InverseTransformPoint(tip).x));
                        }
                        float score = worstX <= 0.006f ? -ins * 10f + (mc + pp) * 0.001f : -1f - worstX - ins;
                        if (score > bestScore) { bestScore = score; best = (mc, pp); bestIns = ins; bestX = worstX; }
                    }
                log.Append($" | index sur détente : {best.Item1:0.#} {best.Item2:0} {best.Item2 * 0.5f:0.#} (dedans {bestIns:P0}, |x| bout {bestX * 1000f:0} mm)");
            }
            Object.DestroyImmediate(baked);
            Debug.Log(log.ToString());
        }

        static readonly RaycastHit[] s_hits = new RaycastHit[64];

        /// <summary>Point dans le modèle : nombre impair de faces traversées, majorité sur 3 directions.</summary>
        static bool Inside(Vector3 p)
        {
            int votes = 0;
            foreach (var d in new[] { new Vector3(1f, 0.013f, 0.007f), new Vector3(-0.011f, 1f, 0.017f), new Vector3(0.009f, -0.015f, -1f) })
            {
                int n = Physics.RaycastNonAlloc(p, d.normalized, s_hits, 5f, ~0, QueryTriggerInteraction.Ignore);
                if ((n & 1) == 1) votes++;
            }
            return votes >= 2;
        }

        /// <summary>Le stand vu depuis le pas de tir, puis de plus haut.</summary>
        public static void CaptureRange()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var cam = MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), "warmup", 90f, 64, 64); // premier rendu incomplet
            File.Delete($"{OutDir}/warmup.png");
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), "range_firingline", 90f, 1600, 1000);
            Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(-6f, 1.0f, 8f), "range_left", 90f, 1600, 1000);
            Shoot(cam, new Vector3(-1.2f, 1.5f, -1.5f), new Vector3(0.5f, 0.9f, 0.6f), "range_bench", 70f, 1600, 1000);
            Shoot(cam, new Vector3(8f, 3.5f, -9f), new Vector3(0f, 1f, 6f), "range_canopy", 75f, 1600, 1000);
            Shoot(cam, new Vector3(0f, 1.6f, 40f), new Vector3(3f, 1.0f, 100f), "range_downrange", 75f, 1600, 1000);
            Shoot(cam, new Vector3(30f, 30f, -30f), new Vector3(0f, 0f, 80f), "range_aerial", 70f, 1600, 1000);
            Debug.Log("[VRFPS] captures stand OK");
            ReportBudget();
        }

        /// <summary>Budget de la scène ouverte : triangles affichés (hors textes) et matériaux distincts.</summary>
        public static void ReportBudget()
        {
            long tris = 0;
            var mats = new System.Collections.Generic.HashSet<Material>();
            foreach (var mf in Object.FindObjectsByType<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mf.sharedMesh || !mr || mf.GetComponent<TMPro.TMP_Text>()) continue;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3;
                foreach (var m in mr.sharedMaterials) if (m) mats.Add(m);
            }
            Debug.Log($"[VRFPS] budget scène : {tris} triangles, {mats.Count} matériaux");
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                long t = 0;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) t += mf.sharedMesh.GetIndexCount(s) / 3;
                Debug.Log($"[VRFPS] budget {name} : {t} triangles");
            }
        }

        internal static Camera MakeCamera(Color bg)
        {
            var cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one * 0.1f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        internal static void Shoot(Camera cam, Vector3 from, Vector3 at, string file, float fov, int w = 1400, int h = 900)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Directory.CreateDirectory(OutDir);
            File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
