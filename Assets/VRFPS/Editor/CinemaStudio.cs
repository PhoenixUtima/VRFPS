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
        public const string Paper = Dir + "/Paper.jpg", Frames = ".superpowers/film";
        /// <summary>Demi-angle de la photo du dehors, à l'horizontale (degrés) ; deux fois plus large que haute.</summary>
        public const float BackdropHalfAngle = 52f;
        /// <summary>Ce que l'on voit de l'accueil, dans l'ordre de <see cref="HideoutBuilder.Views"/> ; gain : photo éclaircie, sinon la rue se perd derrière la pièce éclairée.</summary>
        public static readonly (string Name, CityStyle Style, DayPreset Hour, float Gain, bool Grey)[] Outside =
        {
            ("Couchant", CityStyle.Dense, DayPreset.Dusk, 1.7f, false),
            ("Aube", CityStyle.Town, DayPreset.Dawn, 1.5f, false),
            ("Jour", CityStyle.Hamlet, DayPreset.Afternoon, 1f, false),
            ("Pluie", CityStyle.Dense, DayPreset.Noon, 1.45f, true),
            ("Nuit", CityStyle.Town, DayPreset.MoonNight, 2.6f, false),
        };
        public static string Backdrop(string name) => $"{Dir}/Dehors{name}.jpg";

        const int Fps = 25, Seconds = 8;

        public static Texture2D[] MapPhotos()
        {
            var all = new Texture2D[Enum.GetValues(typeof(MatchMap)).Length];
            for (int i = 0; i < all.Length; i++) all[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Map{(MatchMap)i}.jpg");
            return all;
        }

        public static Texture2D[] ArmPhotos()
        {
            var all = new Texture2D[Enum.GetValues(typeof(WeaponId)).Length];
            for (int i = 0; i < all.Length; i++) all[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Arme{(WeaponId)i}.png");
            return all;
        }

        /// <summary>Chaque arme de profil, sur fond transparent : la tablette de la salle de préparation.</summary>
        public static void TakeArmPhotos()
        {
            const int w = 512, h = 192;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.57f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.39f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.21f, 0.20f);
            foreach (var turn in new[] { new Vector3(42f, -120f, 0f), new Vector3(8f, -60f, 0f) })
            {
                var l = new GameObject("Lampe").AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.05f;
                l.transform.rotation = Quaternion.Euler(turn);
            }
            var cam = VisualPreview.MakeCamera(new Color(0f, 0f, 0f, 0f));
            cam.orthographic = true;
            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab");
                if (!prefab) throw new Exception("[VRFPS] arme absente : " + id);
                var gun = Object.Instantiate(prefab);
                Bounds? all = null;
                foreach (var r in gun.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled) { if (all == null) all = r.bounds; else { var b = all.Value; b.Encapsulate(r.bounds); all = b; } }
                var box = all.Value;
                cam.orthographicSize = 0.52f * Mathf.Max(box.size.y, box.size.z * h / w);
                cam.transform.SetPositionAndRotation(box.center + Vector3.right * 2f, Quaternion.LookRotation(Vector3.left));
                // Deux fois, sur noir puis sur blanc : ce qui change est transparent (l'image de l'URP n'a pas de transparence à elle).
                Color[] On(Color back)
                {
                    cam.backgroundColor = back;
                    var rt = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 8);
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.Render();
                    cam.targetTexture = null;
                    var before = RenderTexture.active;
                    RenderTexture.active = rt;
                    var shot = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, w * 2, h * 2), 0, 0);
                    RenderTexture.active = before;
                    RenderTexture.ReleaseTemporary(rt);
                    var all = shot.GetPixels();
                    Object.DestroyImmediate(shot);
                    return all;
                }
                Color[] dark = On(Color.black), light = On(Color.white);
                for (int i = 0; i < dark.Length; i++)
                {
                    float solid = Mathf.Clamp01(1f - (light[i].g - dark[i].g));
                    dark[i] = solid < 0.01f ? Color.clear : new Color(dark[i].r / solid, dark[i].g / solid, dark[i].b / solid, solid);
                }
                var tex = new Texture2D(w * 2, h * 2, TextureFormat.RGBA32, false);
                tex.SetPixels(dark);
                File.WriteAllBytes($"{Dir}/Arme{id}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(gun);
            }
            AssetDatabase.Refresh(); // réglages : TextureImportRules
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

        /// <summary>Les rues vues de la planque, à plusieurs heures.</summary>
        public static void Backdrops()
        {
            foreach (var v in Outside)
            {
                Stage(v.Style, v.Hour);
                s_cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = false; // le menu a déjà le sien
                var run = Street(16f, northOnly: true);
                var eye = World(run.From, 2.6f);
                Material sky = null;
                if (v.Grey)
                {
                    // Temps de pluie : plus de soleil ni d'ombres franches, le lointain se perd.
                    foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) l.intensity *= 0.12f;
                    RenderSettings.skybox = sky = new Material(RenderSettings.skybox);
                    sky.SetFloat("_Exposure", 0.42f);
                    sky.SetFloat("_Max", 1.2f);
                    sky.SetFloat("_Haze", 0.5f);
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.Exponential;
                    RenderSettings.fogDensity = 0.011f;
                    RenderSettings.fogColor = new Color(0.40f, 0.43f, 0.46f);
                    RenderSettings.ambientSkyColor = new Color(0.46f, 0.50f, 0.55f);
                    RenderSettings.ambientEquatorColor = new Color(0.40f, 0.42f, 0.44f);
                }
                Look(eye, eye + new Vector3(run.Way.x, 0f, run.Way.y), 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(BackdropHalfAngle * Mathf.Deg2Rad) * 0.5f));
                File.WriteAllBytes(Backdrop(v.Name), Treat(Render(2048, 1024), v.Gain, v.Grey ? 0.35f : 1f));
                if (sky) Object.DestroyImmediate(sky);
            }
            AssetDatabase.Refresh();
            foreach (var v in Outside)
            {
                var im = (TextureImporter)AssetImporter.GetAtPath(Backdrop(v.Name));
                im.wrapMode = TextureWrapMode.Clamp;
                im.anisoLevel = 8;
                im.SaveAndReimport();
            }
        }

        public static void Photos()
        {
            Directory.CreateDirectory(Dir);
            Backdrops();
            var data = s_cam.GetComponent<UniversalAdditionalCameraData>();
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

        static byte[] Treat(byte[] jpg, float gain, float color)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(jpg);
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                var c = Color.Lerp(Color.white * px[i].grayscale, px[i], color);
                px[i] = new Color(1f - Mathf.Pow(1f - c.r, gain), 1f - Mathf.Pow(1f - c.g, gain), 1f - Mathf.Pow(1f - c.b, gain));
            }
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

        /// <summary>Brouillon (VRFPS_BROUILLON=1) : quatre images par film, pour juger les cadrages avant de tout tourner.</summary>
        static bool s_draft;

        public static void Films()
        {
            s_draft = Environment.GetEnvironmentVariable("VRFPS_BROUILLON") == "1";
            // VRFPS_DES=10 : reprend au onzième, sans toucher aux premiers.
            int.TryParse(Environment.GetEnvironmentVariable("VRFPS_DES"), out int from);
            if (from == 0 && Directory.Exists(Frames)) Directory.Delete(Frames, true);
            var films = new Action[]
            {
                () => Film(CityStyle.Clearing, DayPreset.Dawn),
                () => Film(CityStyle.Hamlet, DayPreset.Afternoon),
                () => Film(CityStyle.Town, DayPreset.Dusk),
                () => Film(CityStyle.Dense, DayPreset.Afternoon),
                () => Stand(),
                () => Flyover(CityStyle.Clearing, DayPreset.Noon),
                () => Flyover(CityStyle.Hamlet, DayPreset.Dawn),
                () => Flyover(CityStyle.Town, DayPreset.Noon),
                () => Flyover(CityStyle.Dense, DayPreset.Dusk),
                () => Wreckage(CityStyle.Clearing, DayPreset.Dusk),
                () => Lookout(CityStyle.Hamlet, DayPreset.Afternoon),
                () => Lookout(CityStyle.Town, DayPreset.Dawn),
                () => Wreckage(CityStyle.Dense, DayPreset.MoonNight),
                () => Armory(),
            };
            for (int i = from; i < films.Length; i++) films[i]();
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

        /// <summary>Deux chasseurs au ras des toits : vus de derrière, puis d'en bas quand ils passent au-dessus.</summary>
        static void Flyover(CityStyle style, DayPreset hour)
        {
            Stage(style, hour);
            var sky = s_city.GetComponent<CitySky>();
            var jets = new[] { Object.Instantiate(sky.Jet).transform, Object.Instantiate(sky.Jet).transform };
            var run = Street(10f);
            Vector3 way = new Vector3(run.Way.x, 0f, run.Way.y), side = new Vector3(run.Side.x, 0f, run.Side.y), eye = World(run.From, 1.6f), mid = City.Center + Vector3.up * 62f;
            const float half = Seconds * 0.5f;
            Shoot(LoadingRules.Film(MapOf(style), 1), (t, dt) =>
            {
                bool below = t >= half;
                float along = below ? (t - half - 1.7f) * 120f : (t - half) * 55f + 20f;
                for (int i = 0; i < 2; i++)
                    jets[i].SetPositionAndRotation((below ? eye + Vector3.up * 48f : mid) + way * (along - i * 17f) + side * (i * 13f - 5f) + Vector3.up * (Mathf.Sin(t * 1.3f + i) * 1.5f - i * 3f),
                        Quaternion.LookRotation(way) * Quaternion.Euler(Mathf.Cos(t * 1.3f) * 2f, 0f, 9f * Mathf.Sin(t * 0.8f + i)));
                if (!below) Look(jets[0].position - way * Mathf.Lerp(38f, 30f, t / half) + side * 9f + Vector3.up * 10f, jets[0].position + way * 30f - Vector3.up * 12f, 55f);
                else
                {
                    // Le regard les attend, les suit, puis les perd derrière les toits.
                    float pitch = Mathf.Lerp(-28f, -46f, Mathf.SmoothStep(0f, 1f, (t - half) / 1.7f)) + 26f * Mathf.SmoothStep(0f, 1f, (t - half - 1.9f) / 1.6f);
                    Look(eye, eye + Quaternion.LookRotation(way) * Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward, 68f);
                }
            });
        }

        /// <summary>Un guetteur à sa fenêtre, vu de la pièce : la caméra s'approche de son épaule, puis le regarde de dehors.</summary>
        static void Lookout(CityStyle style, DayPreset hour)
        {
            Stage(style, hour);
            var all = CityPassages.Of(s_city.Plan);
            CityPassage pick = default;
            float score = float.NegativeInfinity;
            // D'abord une pièce dégagée au rez-de-chaussée ; à défaut plus meublée, puis à l'étage.
            foreach (var (room, high) in new[] { (0.9f, 3f), (0.6f, 3f), (0.9f, 12f), (0.6f, 12f), (0.4f, 12f) })
            foreach (var p in all)
            {
                if (!float.IsNegativeInfinity(score) && p.Equals(all[0])) break; // trouvé au tour d'avant
                if (p.Kind != OpeningKind.Window || p.Bare || p.Start != LeafState.Open || p.Sill > 1.3f || p.Sill < 0.6f || p.Foot.y > high) continue;
                Vector3 inside = City.Center + p.At(0f, 0.3f, -1.7f), out_ = City.Center + p.At(0f, 0.6f, 0.4f);
                if (Physics.CheckSphere(inside, room, 1) || Physics.CheckSphere(City.Center + p.At(1.2f, 0.4f, 2.6f), 0.4f, 1)) continue;
                float free = Physics.Raycast(out_, p.Out, out var hit, 80f, 1) ? hit.distance : 60f;
                float good = -Mathf.Abs(free - 25f);
                if (good > score) { score = good; pick = p; }
            }
            if (float.IsNegativeInfinity(score)) throw new Exception("[VRFPS] pas de fenêtre pour le guetteur dans " + style);
            var one = Squad(1)[0];
            Vector3 At(float x, float y, float z) => City.Center + pick.At(x, y - pick.Sill, z);
            float yaw = Quaternion.LookRotation(pick.Out).eulerAngles.y;
            Shoot(LoadingRules.Film(MapOf(style), 2), (t, dt) =>
            {
                one.Pose(At(0f, 0f, -0.75f), new Vector2(yaw + 24f * Mathf.Sin(t * 0.55f), 2f), 0.15f + 0.75f * Mathf.SmoothStep(0f, 1f, (t - 2f) / 1.2f), dt);
                float k = t / Seconds;
                if (k < 0.55f) Look(At(Mathf.Lerp(1.1f, 0.75f, k / 0.55f), 1.75f, Mathf.Lerp(-2.4f, -1.75f, k / 0.55f)), At(-0.1f, 1.45f, 0.6f), 60f);
                else Look(At(Mathf.Lerp(1.6f, 1.0f, (k - 0.55f) / 0.45f), 1.5f, 2.7f), At(0f, 1.5f, -0.6f), 42f);
            });
        }

        /// <summary>L'avion abattu : deux combattants en font le tour, l'arme haute.</summary>
        static void Wreckage(CityStyle style, DayPreset hour)
        {
            Stage(style, hour);
            if (!SkyPlan.CrashSite(s_city.Plan, 9, out var site)) throw new Exception("[VRFPS] pas de place pour l'épave dans " + style);
            var at = new Vector2(site.x, site.z);
            Object.Instantiate(s_city.GetComponent<CitySky>().Wreck, City.Center + site, Quaternion.Euler(0f, 30f, 0f));
            var glow = new GameObject("Feu").AddComponent<Light>();
            glow.color = new Color(1f, 0.48f, 0.16f);
            glow.range = 24f;
            glow.transform.position = City.Center + site + new Vector3(0f, 2.2f, 0f);
            // Le côté d'où l'on voit l'épave et les deux combattants, sans mur sur le chemin de la caméra.
            Vector3 Eye(float side, float k) => World(at + new Vector2(Mathf.Cos(side), Mathf.Sin(side)) * Mathf.Lerp(15f, 11.5f, k), Mathf.Lerp(3.4f, 1.3f, k));
            float from = 1.15f;
            int least = int.MaxValue;
            for (int n = 0; n < 24; n++)
            {
                float side = 1.15f + n * Mathf.PI / 12f;
                int blocked = 0;
                for (int s = 0; s <= 8; s++)
                {
                    var eye = Eye(side - s * 0.04f, s / 8f);
                    if (Physics.CheckSphere(eye, 0.7f, 1)) blocked += 3;
                    foreach (float a in new[] { side - 0.07f, side - 0.33f, side - 0.55f })
                        if (Physics.Linecast(eye, World(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8.2f, 1.2f), 1)) blocked++;
                }
                if (blocked < least) (least, from) = (blocked, side);
            }
            Debug.Log($"[VRFPS] épave {style} : {least} gênes");
            var squad = Squad(2);
            Shoot(LoadingRules.Film(MapOf(style), 2), (t, dt) =>
            {
                glow.intensity = 26f + 9f * Mathf.PerlinNoise(t * 5f, 0.3f);
                for (int i = 0; i < 2; i++)
                {
                    float a = from - 0.07f - i * 0.26f - t * 0.06f;
                    Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 8.2f, ahead = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                    squad[i].Pose(World(p, 0f), new Vector2(Mathf.Atan2(ahead.x, ahead.y) * Mathf.Rad2Deg + 35f * Mathf.Sin(t * 0.7f + i), 4f), 0.45f, dt);
                }
                Look(Eye(from - t * 0.04f, t / Seconds), World(at, 1.5f), 50f);
            });
        }

        /// <summary>Le stand, de tout près : la caméra glisse le long de l'arme pendant que le tireur vise.</summary>
        static void Armory()
        {
            Stage(null, DayPreset.Dusk);
            var one = Squad(1)[0];
            var feet = new Vector3(SceneBuilder.RigSpawn.x, 0f, SceneBuilder.RigSpawn.z);
            Shoot(LoadingRules.Film(MatchMap.Range, 1), (t, dt) =>
            {
                one.Pose(feet, new Vector2(1.5f * Mathf.Sin(t * 0.6f), 0f), 1f, dt);
                float k = Mathf.SmoothStep(0f, 1f, t / Seconds);
                Look(feet + new Vector3(Mathf.Lerp(0.85f, 0.6f, k), 1.6f, Mathf.Lerp(1.15f, -0.25f, k)), feet + new Vector3(0.08f, 1.47f, Mathf.Lerp(0.65f, 0.25f, k)), 38f);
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
                all[i].Body.TeamColor = Camps.Outfit(Camps.Veilleurs, i * 2);
                all[i].Body.Armband = Camps.Armband(Camps.Veilleurs);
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
                if (s_draft && i % 50 != 25) continue;
                File.WriteAllBytes($"{folder}/{i:0000}.jpg", Render(1280, 720));
            }
        }
    }
}
