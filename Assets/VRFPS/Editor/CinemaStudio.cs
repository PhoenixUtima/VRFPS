using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Urban;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Images prises dans les vraies villes du jeu : photos des cartes et dehors du menu (<see cref="Photos"/>), scènes des écrans de
    /// chargement (<see cref="Films"/> : une suite d'images dans .superpowers/film, que tools/cinema.sh change en vidéos de Resources/VRFPS/Cinema).
    /// À refaire seulement quand l'allure des villes ou des combattants change.
    /// </summary>
    public static class CinemaStudio
    {
        const string Dir = "Assets/VRFPS/Textures/Menu";
        public const string Backdrop = Dir + "/Backdrop.jpg", Paper = Dir + "/Paper.jpg", Frames = ".superpowers/film";
        /// <summary>Demi-angle de la photo du dehors, à l'horizontale (degrés) ; deux fois plus large que haute.</summary>
        public const float BackdropHalfAngle = 52f;
        const int Fps = 25, Seconds = 8;

        public static Texture2D[] MapPhotos()
        {
            var all = new Texture2D[Enum.GetValues(typeof(MatchMap)).Length];
            for (int i = 0; i < all.Length; i++) all[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Map{(MatchMap)i}.jpg");
            return all;
        }

        static MatchMap MapOf(CityStyle style) => (MatchMap)((int)MatchMap.Clearing + (int)style);

        static Camera s_cam;
        static City s_city;

        /// <summary>La vraie scène de jeu, avec cette ville à cette heure ; sans ville : le stand.</summary>
        static void Stage(CityStyle? style, DayPreset hour)
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            s_city = null;
            if (style.HasValue)
            {
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (root.name == "Decor" || root.name == "Range" || root.name == "AmbientDust") root.SetActive(false);
                s_city = Object.FindAnyObjectByType<City>();
                s_city.BuildNow(new CityPlan(4 + (int)style.Value, style.Value));
            }
            var time = Object.FindAnyObjectByType<VRFPS.Range.TimeOfDay>();
            time.Apply(hour);
            s_cam = VisualPreview.MakeCamera(Color.black);
            s_cam.clearFlags = CameraClearFlags.Skybox;
            s_cam.farClipPlane = 2000f;
            s_cam.nearClipPlane = 0.05f;
            s_cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            s_cam.transform.position = Vector3.up * 3f;
            Render(64, 64); // premier rendu : ombres et ciel pas encore prêts
        }

        static byte[] Render(int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            s_cam.targetTexture = rt;
            s_cam.Render();
            s_cam.targetTexture = null;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var jpg = tex.EncodeToJPG(93);
            Object.DestroyImmediate(tex);
            return jpg;
        }

        static void Look(Vector3 from, Vector3 at, float fov)
        {
            s_cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            s_cam.fieldOfView = fov;
        }

        static float Ground(Vector2 p) => s_city ? City.Center.y + s_city.Plan.Terrain.Height(p) : 0f;
        static Vector3 World(Vector2 p, float up) => new Vector3(p.x + City.Center.x, Ground(p) + up, p.y + City.Center.z);

        /// <summary>Tronçon de rue dégagé : il part de <see cref="From"/> et va vers <see cref="Way"/>.</summary>
        struct Run { public Vector2 From, Way, Side; }

        /// <summary>Le tronçon le mieux bordé de bâtiments où des combattants marchent <paramref name="length"/> mètres sans rien traverser.</summary>
        static Run Street(float length, bool northOnly = false)
        {
            var best = default(Run);
            float score = float.NegativeInfinity;
            var streets = new List<CityStreet>(s_city.Plan.Streets);
            if (streets.Count == 0) for (float at = -80f; at <= 80f; at += 6f) { streets.Add(new CityStreet(true, at)); streets.Add(new CityStreet(false, at)); } // clairière : à travers champs
            foreach (var s in streets)
            {
                if (northOnly && s.AlongX) continue;
                for (float along = -95f; along <= 95f; along += 5f)
                    foreach (int sign in northOnly ? new[] { 1 } : new[] { 1, -1 })
                    {
                        var way = (s.AlongX ? Vector2.right : Vector2.up) * sign;
                        var from = s.Point(along, 0f);
                        if (Mathf.Abs(along + sign * length) > 100f) continue;
                        bool free = true;
                        for (float d = -2f; d <= length + 1f && free; d += 0.8f)
                            free = !Physics.CheckBox(World(from + way * d, 1.35f), new Vector3(1.7f, 0.85f, 1.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                        if (!free) continue;
                        float near = 0f;
                        foreach (var b in s_city.Plan.Buildings)
                        {
                            var to = b.Ground.Center - (from + way * (length + 12f));
                            float ahead = Vector2.Dot(to, way);
                            near += ahead > -15f ? Mathf.Clamp01(1f - to.magnitude / 60f) : 0f;
                        }
                        near -= Mathf.Abs(Ground(from) - Ground(from + way * length)) * 0.15f;
                        if (near <= score) continue;
                        score = near;
                        best = new Run { From = from, Way = way, Side = new Vector2(way.y, -way.x) };
                    }
            }
            if (float.IsNegativeInfinity(score)) throw new Exception("[VRFPS] pas de rue dégagée dans " + s_city.Plan.Style);
            return best;
        }

        // ---------- Photos ----------

        public static void Photos()
        {
            Directory.CreateDirectory(Dir);
            Stage(CityStyle.Dense, DayPreset.Dusk);
            var data = s_cam.GetComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; // le menu a déjà le sien
            var run = Street(16f, northOnly: true);
            var eye = World(run.From, 2.6f);
            Look(eye, eye + new Vector3(run.Way.x, 0f, run.Way.y), 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(BackdropHalfAngle * Mathf.Deg2Rad) * 0.5f));
            File.WriteAllBytes(Backdrop, Brighter(Render(2048, 1024), 1.7f)); // sinon la rue se perd dans le noir derrière la pièce éclairée
            data.renderPostProcessing = true;

            var hours = new Dictionary<CityStyle, DayPreset> { [CityStyle.Clearing] = DayPreset.Noon, [CityStyle.Hamlet] = DayPreset.Afternoon, [CityStyle.Town] = DayPreset.Afternoon, [CityStyle.Dense] = DayPreset.Noon };
            foreach (var (style, hour) in hours)
            {
                Stage(style, hour);
                if (style == CityStyle.Town) MakePaper();
                RenderSettings.fog = true;
                Look(City.Center + new Vector3(-62f, 40f, -78f), City.Center + new Vector3(4f, 0f, 6f), 48f);
                File.WriteAllBytes($"{Dir}/Map{MapOf(style)}.jpg", Render(512, 360));
                if (style != CityStyle.Dense) continue;
                Look(City.Center + new Vector3(0f, 230f, -60f), City.Center, 60f);
                File.WriteAllBytes($"{Dir}/Map{MatchMap.AnyCity}.jpg", Render(512, 360));
            }
            Stage(null, DayPreset.Afternoon);
            Look(new Vector3(-2.2f, 1.75f, -1.6f), new Vector3(1.2f, 0.9f, 14f), 58f);
            File.WriteAllBytes($"{Dir}/Map{MatchMap.Range}.jpg", Render(512, 360));

            AssetDatabase.Refresh();
            foreach (var file in Directory.GetFiles(Dir, "*.jpg"))
            {
                var im = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\', '/'));
                im.wrapMode = TextureWrapMode.Clamp;
                im.anisoLevel = 8;
                im.SaveAndReimport();
            }
            Debug.Log("[VRFPS] photos du menu OK");
        }

        static byte[] Brighter(byte[] jpg, float gain)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(jpg);
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f - Mathf.Pow(1f - px[i].r, gain), 1f - Mathf.Pow(1f - px[i].g, gain), 1f - Mathf.Pow(1f - px[i].b, gain));
            tex.SetPixels(px);
            var done = tex.EncodeToJPG(93);
            Object.DestroyImmediate(tex);
            return done;
        }

        /// <summary>Papier de la table : la ville vue d'avion, passée au point de n'être plus qu'un fond sous l'encre.</summary>
        static void MakePaper()
        {
            RenderSettings.fog = false;
            Look(City.Center + Vector3.up * 300f, City.Center + Vector3.forward * 0.01f, 38f);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(Render(1536, 1024));
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % 1536, y = i / 1536;
                float grey = Mathf.Pow(Mathf.Clamp01(px[i].grayscale * 1.25f), 0.8f);
                float edge = Mathf.Min(Mathf.Min(x, 1535 - x) / 1536f, Mathf.Min(y, 1023 - y) / 1024f);
                float fold = Mathf.Min(Mathf.Abs(x - 512f), Mathf.Abs(x - 1024f), Mathf.Abs(y - 512f)); // plis
                float worn = 0.90f + 0.10f * Mathf.PerlinNoise(x * 0.006f, y * 0.006f) - 0.10f * Mathf.Exp(-edge * 45f) - 0.07f * Mathf.Exp(-fold * 0.35f);
                float ink = Mathf.Lerp(0.70f, 1f, grey);
                px[i] = new Color(0.86f * ink * worn, 0.80f * ink * worn, 0.66f * ink * worn);
            }
            tex.SetPixels(px);
            File.WriteAllBytes(Paper, tex.EncodeToJPG(92));
            Object.DestroyImmediate(tex);
        }

        // ---------- Films ----------

        public static void Films()
        {
            if (Directory.Exists(Frames)) Directory.Delete(Frames, true);
            Film(CityStyle.Clearing, DayPreset.Dawn);
            Film(CityStyle.Hamlet, DayPreset.Afternoon);
            Film(CityStyle.Town, DayPreset.Dusk);
            Film(CityStyle.Dense, DayPreset.Afternoon);
            Stand();
            Debug.Log("[VRFPS] films OK");
        }

        /// <summary>Trois combattants descendent une rue : la caméra tombe du ciel sur eux, puis les suit au ras du sol.</summary>
        static void Film(CityStyle style, DayPreset hour)
        {
            Stage(style, hour);
            var run = Street(17f);
            var squad = Squad(3);
            const float pace = 1.35f;
            Shoot(MapOf(style).ToString(), (t, dt) =>
            {
                float yaw = Mathf.Atan2(run.Way.x, run.Way.y) * Mathf.Rad2Deg;
                for (int i = 0; i < squad.Length; i++)
                {
                    var at = run.From + run.Way * (3.6f - i * 1.7f + t * pace) + run.Side * (i == 0 ? 0f : i == 1 ? 1.1f : -1.0f);
                    float look = yaw + (i == 0 ? 14f : i == 1 ? 38f : -34f) * Mathf.Sin(t * 0.9f + i * 1.7f);
                    squad[i].Pose(World(at, 0f), new Vector2(look, 3f), 0.12f + 0.08f * i, dt);
                }
                var lead = run.From + run.Way * (2.4f + t * pace);
                if (t < Seconds * 0.5f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / (Seconds * 0.5f));
                    Look(World(run.From - run.Way * Mathf.Lerp(1.6f, 1.0f, k) + run.Side * 0.4f, Mathf.Lerp(7.5f, 2.3f, k)),
                        World(lead + run.Way * Mathf.Lerp(16f, 4f, k), Mathf.Lerp(2.5f, 1.2f, k)), 58f);
                }
                else
                {
                    float k = (t - Seconds * 0.5f) / (Seconds * 0.5f);
                    // De face, en reculant devant eux.
                    Look(World(lead + run.Way * Mathf.Lerp(5.0f, 4.3f, k) + run.Side * Mathf.Lerp(-0.9f, 0.3f, k), 0.85f), World(lead + run.Way * 0.6f, 1.35f), 44f);
                }
            });
        }

        /// <summary>Le stand : un tireur en position, la caméra glisse le long de son arme vers les cibles.</summary>
        static void Stand()
        {
            Stage(null, DayPreset.Afternoon);
            var one = Squad(1)[0];
            var feet = new Vector3(SceneBuilder.RigSpawn.x, 0f, SceneBuilder.RigSpawn.z);
            Shoot(MatchMap.Range.ToString(), (t, dt) =>
            {
                one.Pose(feet, new Vector2(2f * Mathf.Sin(t * 0.7f), 1f), Mathf.Clamp01((t - 0.6f) / 0.8f), dt);
                float k = Mathf.SmoothStep(0f, 1f, t / Seconds);
                if (t < Seconds * 0.5f) Look(feet + new Vector3(Mathf.Lerp(-1.6f, -0.9f, k * 2f), 1.55f, Mathf.Lerp(1.5f, 0.9f, k * 2f)), feet + new Vector3(0.05f, 1.45f, 0.1f), 42f);
                else Look(feet + new Vector3(Mathf.Lerp(-0.9f, -0.5f, k * 2f - 1f), 1.8f, Mathf.Lerp(-1.6f, -1.1f, k * 2f - 1f)), feet + new Vector3(0.4f, 1.3f, 10f), 52f);
            });
        }

        static FighterPuppet[] Squad(int count)
        {
            var bot = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<Bot>();
            var arms = new[] { WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Sniper };
            var all = new FighterPuppet[count];
            for (int i = 0; i < count; i++)
            {
                all[i] = new FighterPuppet(Object.Instantiate(bot.Visual.gameObject).transform);
                all[i].Body.Figure = i % 2;
                all[i].Body.OutfitColor = OutfitPalette.Color(i * 2);
                foreach (var hand in all[i].Visual.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>(true)) hand.Skin.forceMatrixRecalculationPerRender = true;
                all[i].Arm(bot.WeaponPrefabs[(int)arms[i]]);
            }
            return all;
        }

        static void Shoot(string name, Action<float, float> at)
        {
            var folder = Directory.CreateDirectory($"{Frames}/{name}").FullName;
            const float dt = 1f / Fps;
            for (int i = 0; i < 12; i++) at(0f, dt); // les pieds se posent avant la première image
            for (int i = 0; i < Fps * Seconds; i++)
            {
                at(i * dt, dt);
                File.WriteAllBytes($"{folder}/{i:0000}.jpg", Render(1280, 720));
            }
        }
    }
}
