using System.Linq;
using System.Collections.Generic;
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

        /// <summary>Lance à la suite les captures nommées dans .superpowers/voir.txt (Classe.Méthode).</summary>
        public static void Listed()
        {
            foreach (var line in System.IO.File.ReadAllLines(".superpowers/voir.txt"))
            {
                var p = line.Trim().Split('.');
                if (p.Length != 2) continue;
                typeof(VisualPreview).Assembly.GetType("VRFPS.EditorTools." + p[0]).GetMethod(p[1]).Invoke(null, null);
            }
        }

        /// <summary>Première page du menu dans son décor, comme au clavier puis comme au casque.</summary>
        public static void CaptureMenu()
        {
            EditorSceneManager.OpenScene(SceneBuilder.MenuPath);
            var menu = Object.FindAnyObjectByType<VRFPS.UI.StartMenu>();
            var cam = menu.Inputs.Head.GetComponent<Camera>();
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(VRFPS.UI.StartMenu).GetMethod("Build", any).Invoke(menu, null);
            var show = typeof(VRFPS.UI.StartMenu).GetMethod("Show", any);
            show.Invoke(menu, null);
            foreach (var f in Object.FindObjectsByType<VRFPS.UI.MenuFighter>(FindObjectsSortMode.None))
                for (int i = 0; i < 40; i++) f.Pose(i * 0.05f, 0.05f);
            typeof(VRFPS.UI.StartMenu).GetField("_keyboard", any).SetValue(menu, true);
            menu.Model.Headset = "Meta Quest Link";
            void Page(string name, VRFPS.Core.StartAction? press)
            {
                if (press.HasValue) menu.Model.Press(menu.Model.Items.ToList().FindIndex(i => i.Action == press.Value));
                show.Invoke(menu, null);
                if (name == "quit_vise") menu.Glow(0);
                var station = menu.Stations.FirstOrDefault(s => s.Has(menu.Model.Page)) ?? menu.Stations.First(s => s.Has(name.StartsWith("update") ? VRFPS.Core.StartPage.Update : VRFPS.Core.StartPage.Home));
                // Un rien de travers, comme la caméra du jeu : deux surfaces à la même profondeur se voient.
                var from = station.View.position + station.View.rotation * new Vector3(0.006f, 0.005f, 0f);
                Shoot(cam, from, from + station.View.rotation * new Vector3(0.004f, 0.003f, 1f), "menu_" + name, 60f, 1600, 900);
            }
            Page("warmup", null);
            Page("home", null);
            menu.Glow(4);
            Shoot(cam, new Vector3(0f, 1.65f, -0.1f), new Vector3(0f, 1.65f, 1f), "menu_survol", 60f, 1600, 900);
            var outside = Object.FindAnyObjectByType<VRFPS.UI.MenuOutside>();
            for (int v = 0; v < outside.Views.Length; v++)
            {
                outside.Show(v, v, 0f);
                for (int i = 0; i < 300; i++) foreach (var f in Object.FindObjectsByType<VRFPS.UI.MenuFighter>(FindObjectsSortMode.None)) f.Pose(v * 15f + i * 0.05f, 0.05f);
                foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) r.forceMatrixRecalculationPerRender = true;
                if (outside.RainNow > 0f) { outside.Rain.Simulate(3f, true, true); }
                else outside.Rain.Clear();
                Page("home" + v, null);
            }
            outside.Show(0, 0, 0f);
            menu.transform.localScale = Vector3.zero;
            for (int c = 0; c < menu.Filming.Spots.Length; c++)
            {
                menu.Filming.Put(c);
                var eye0 = menu.Filming.Eye;
                Shoot(cam, eye0.position, eye0.position + eye0.rotation * Vector3.forward, "menu_cam" + c, VRFPS.UI.MenuCamera.Field, 1600, 900);
                var there = menu.Filming.Body.position;
                Shoot(cam, new Vector3(0f, 1.65f, -0.1f), there, "menu_camvue" + c, 16f, 1600, 900);
            }
            Page("create", VRFPS.Core.StartAction.OpenCreate);
            menu.Model.Press(menu.Model.Items.ToList().FindIndex(i => i.Action == VRFPS.Core.StartAction.Mode && i.Index == (int)VRFPS.Core.MatchMode.Teams));
            menu.Model.Press(menu.Model.Items.ToList().FindIndex(i => i.Action == VRFPS.Core.StartAction.Map && i.Index == (int)VRFPS.Core.MatchMap.Town));
            menu.Model.Press(menu.Model.Items.ToList().FindIndex(i => i.Action == VRFPS.Core.StartAction.Access && i.Index == 1));
            show.Invoke(menu, null);
            menu.Glow(menu.Model.Items.ToList().FindIndex(i => i.Label == "Zone"));
            Page("create_choix", null);
            menu.Glow(menu.Model.Items.ToList().FindIndex(i => i.Label == "Zone"));
            menu.Sheet.Hit(1);
            foreach (var (t, tag) in new[] { (0.12f, "leve"), (0.35f, "touche"), (0.62f, "part"), (0.95f, "encre") }) { menu.Sheet.Step(t); Page2("create_" + tag); }
            menu.Sheet.Hit(0);
            menu.Sheet.Step(0.95f);
            Page2("create_garde");
            void Page2(string name)
            {
                var v = menu.Stations.First(s => s.Has(VRFPS.Core.StartPage.Create)).View;
                Shoot(cam, v.position, v.position + v.forward, "menu_" + name, 60f, 1600, 900);
            }
            menu.Model.ShowHome();
            Page("join", VRFPS.Core.StartAction.OpenJoin);
            menu.Model.Type("K7M4XR");
            show.Invoke(menu, null);
            menu.Glow(menu.Model.Items.ToList().FindIndex(i => i.Label == "G"));
            menu.Radio.Show(menu.Model, false);
            Page("join_pret", null);
            menu.Model.NoAnswer("Aucune partie à ce code");
            Page("join_echec", null);
            menu.Model.ShowHome();
            menu.Model.Remember(new VRFPS.Core.MenuChoices(7, 8, 1, false, true));
            Page("settings", VRFPS.Core.StartAction.OpenSettings);
            menu.Model.Touch = true;
            menu.Model.Remember(menu.Model.Choices);
            Page("settings_doigt", null);
            menu.Model.Touch = false;
            menu.Model.InHeadset = true;
            menu.Model.Remember(menu.Model.Choices);
            Page("settings_casque", null);
            menu.Model.InHeadset = false;
            menu.Model.Remember(menu.Model.Choices);
            var keys = new VRFPS.Core.KeyChoices(VRFPS.Desktop.KeyMap.Defaults);
            menu.Model.KeyName = i => VRFPS.Desktop.KeyMap.NameOf(keys[(VRFPS.Core.GameKey)i], null);
            menu.Model.KeyCode = i => keys[(VRFPS.Core.GameKey)i];
            menu.Model.KeyMoved = i => menu.Model.KeyCode(i) != VRFPS.Desktop.KeyMap.Defaults[i];
            menu.Model.PushToTalk = true;
            Page("controls", VRFPS.Core.StartAction.OpenControls);
            keys.Set(VRFPS.Core.GameKey.Right, keys[VRFPS.Core.GameKey.Left]);
            keys.Set(VRFPS.Core.GameKey.Plate, keys[VRFPS.Core.GameKey.Bandage]);
            keys.Set(VRFPS.Core.GameKey.Drop, (int)UnityEngine.InputSystem.Key.P);
            menu.Model.Press(menu.Model.Items.ToList().FindIndex(i => i.Action == VRFPS.Core.StartAction.Bind && i.Index == (int)VRFPS.Core.GameKey.Cycle));
            Page("controls_rature", null);
            keys.Set(VRFPS.Core.GameKey.Cycle, (int)UnityEngine.InputSystem.Key.K);
            menu.Keysheet.Frozen = 0.7f;
            menu.Model.StopListening();
            Page("controls_blanc", null);
            menu.Keysheet.Frozen = 9f;
            menu.Model.ShowHome();
            menu.Model.Installed = Application.version;
            Page("update", VRFPS.Core.StartAction.OpenUpdate);
            menu.Model.ShowProgress("Téléchargement", "Réception de la 0.7.2", 0.572f, 39845888);
            Page("update_recoit", null);
            menu.Model.ShowMessage("Impossible de chercher une mise à jour : vérifie ta connexion Internet, puis réessaie dans un moment. Rien n'a été changé sur ce PC.", "Pas de liaison");
            Page("update_echec", null);
            menu.Model.OpenTapes();
            Page("tele_vide", null);
            var tapes = VRFPS.Core.VideoTape.Load(System.IO.Path.GetFullPath(".superpowers/bandes"));
            if (tapes.Count > 0)
            {
                menu.Model.SetTapes(tapes);
                Page("tele", null);
                Page("tele_lecture", VRFPS.Core.StartAction.PlayTape);
            }
            menu.Model.ShowHome();
            Page("quit", VRFPS.Core.StartAction.OpenQuit);
            Page("quit_vise", null);
            menu.Model.ShowHome();
            menu.Model.ShowBusy("Démarrage du casque…\nCela peut prendre jusqu'à une minute.");
            Page("busy", null);
            menu.Model.AskHow(5);
            Page("gate", null);
            menu.Model.ShowHome();
            show.Invoke(menu, null);
            var eye = new Vector3(0f, 1.65f, 0f);
            Shoot(cam, eye, eye + new Vector3(0f, -0.25f, 1f), "menu_vr", 95f, 1600, 1400);
            Shoot(cam, eye, eye + new Vector3(1f, -0.3f, 0.3f), "menu_vr_right", 95f, 1600, 1400);
            Shoot(cam, eye, eye + new Vector3(-1f, -0.2f, 0f), "menu_vr_left", 95f, 1600, 1400);
            Shoot(cam, eye, eye + new Vector3(0.2f, -0.2f, -1f), "menu_vr_back", 95f, 1600, 1400);
        }

        public static void CaptureAll()
        {
            CaptureArmory();
            CaptureRange();
        }

        /// <summary>Scène vide éclairée comme un atelier.</summary>
        static Camera Studio()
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
            return MakeCamera(new Color(0.42f, 0.44f, 0.47f));
        }

        /// <summary>Armes refaites (sans la scène) : reconstruites, puis vues de près, à droite, à gauche et au boîtier.</summary>
        public static void CaptureMadeWeapons()
        {
            WeaponPrefabBuilder.BuildAll();
            var cam = Studio();
            foreach (VRFPS.Core.WeaponId id in System.Enum.GetValues(typeof(VRFPS.Core.WeaponId)))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab"));
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.62f;
                Shoot(cam, b.center + new Vector3(0.85f, 0.25f, 0.45f).normalized * dist, b.center, $"made_{id}_d", 30f);
                Shoot(cam, b.center + new Vector3(-0.85f, 0.25f, 0.35f).normalized * dist, b.center, $"made_{id}_g", 30f);
                var near = new Vector3(0f, 0.05f, 0.03f);
                Shoot(cam, near + new Vector3(0.30f, 0.10f, 0.10f), near, $"made_{id}_pres", 45f);
                Shoot(cam, new Vector3(-0.02f, 0.17f, -0.36f), new Vector3(0f, 0.08f, 0.1f), $"made_{id}_visee", 50f);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures armes refaites OK");
        }

        /// <summary>Mitraillette, chargeurs du fusil d'assaut, silencieux.</summary>
        public static void CaptureNewArms()
        {
            var cam = Studio();
            var muffler = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Optics/Suppressor.prefab");
            void Gun(string name, VRFPS.Core.AmmoType? mag, bool quiet, string shot)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab"));
                var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                view.ShowMagazine(mag);
                if (quiet)
                {
                    var m = (GameObject)PrefabUtility.InstantiatePrefab(muffler);
                    m.transform.SetParent(view.transform, false);
                    view.Screw(m.GetComponent<VRFPS.Sights.OpticView>());
                }
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad) * 0.85f;
                Shoot(cam, b.center + new Vector3(dist, 0f, 0f), b.center, $"new_{shot}_side", 30f);
                Shoot(cam, b.center + new Vector3(-0.55f, 0.35f, -0.6f).normalized * dist * 0.75f, b.center + new Vector3(0f, 0f, b.extents.z * 0.15f), $"new_{shot}_3q", 30f);
                Object.DestroyImmediate(go);
            }
            Gun("Smg", VRFPS.Core.AmmoType.Smg9, false, "smg");
            Gun("Smg", null, true, "smg_quiet_nomag");
            Gun("Rifle", VRFPS.Core.AmmoType.RifleDrum, false, "rifle_drum");
            Gun("Rifle", VRFPS.Core.AmmoType.RifleShort, true, "rifle_short_quiet");
            Gun("Pistol", VRFPS.Core.AmmoType.Pistol9, true, "pistol_quiet");
            Gun("Sniper", VRFPS.Core.AmmoType.Sniper308, true, "sniper_quiet");
        }

        /// <summary>Chaque arme et chaque viseur, de profil et de trois quarts, sur fond neutre.</summary>
        public static void CaptureArmory()
        {
            var cam = Studio();

            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper", "Smg" })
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
            foreach (var name in new[] { "RedDot", "Holo", "Scope4x", "Scope8x", "NightVision", "Thermal", "Suppressor", "Flashlight", "Laser" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{name}.prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var b = Bounds(go);
                float dist = b.extents.magnitude / Mathf.Tan(15f * Mathf.Deg2Rad);
                Shoot(cam, b.center + new Vector3(0.6f, 0.45f, -0.65f).normalized * dist, b.center, $"optic_{name}_3q", 30f);
                if (name == "NightVision" || name == "Thermal")
                {
                    Shoot(cam, b.center + new Vector3(-0.6f, 0.35f, 0.7f).normalized * dist, b.center, $"optic_{name}_front", 30f);
                    Shoot(cam, b.center + new Vector3(-1f, 0.05f, 0f) * dist, b.center, $"optic_{name}_left", 30f);
                }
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
                var hand = HandSkins.Dress(VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right, VRFPS.Player.Hands.GloveTexture.Fallback()));
                hand.Skin.forceMatrixRecalculationPerRender = true;
                var pose = VRFPS.Player.Hands.HandVisual.CrossePose(view, VRFPS.Core.HandSide.Right);
                hand.transform.SetPositionAndRotation(pose.position, pose.rotation);
                var g = view.GripPoint.position;
                foreach (var (touch, tag) in new[] { (0f, "safe"), (1f, "trigger") })
                {
                    VRFPS.Core.HandPoses.Crosse(0f, touch, angles, view.HandFit);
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

        /// <summary>Tablette du menu ≡ : page Partie (hôte), Munitions (invité), Joueur ; de jour puis de nuit.</summary>
        public static void CaptureMenuTablet()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = MakeCamera(new Color(0.45f, 0.55f, 0.65f));
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Materials/MenuPanel.mat");
            var tablet = VRFPS.UI.MenuTablet.Create("MenuTablet", mat);
            tablet.Creative = () => true; // page « Armes » visible, avec deux armes au sol
            tablet.Weapons = () => new[] { new VRFPS.Core.RecallRow(VRFPS.Core.WeaponId.Rifle, 14.2f, true),
                new VRFPS.Core.RecallRow(VRFPS.Core.WeaponId.Shotgun, 6.5f, true) };
            foreach (var (night, tag) in new[] { (false, "day"), (true, "night") })
            {
                Shader.SetGlobalFloat(VRFPS.Range.TimeOfDay.DarknessId, night ? 1f : 0f);
                if (night) cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f);
                foreach (var (page, edit) in new[] { (VRFPS.Core.MenuPage.Partie, true), (VRFPS.Core.MenuPage.Munitions, false), (VRFPS.Core.MenuPage.Objets, true), (VRFPS.Core.MenuPage.Joueur, false), (VRFPS.Core.MenuPage.Equipement, false), (VRFPS.Core.MenuPage.Armes, false) })
                {
                    tablet.OpenAt(new Pose(Vector3.zero, Quaternion.identity));
                    tablet.Model.CanEdit = edit;
                    tablet.Model.Press(new VRFPS.Core.TabletButton(VRFPS.Core.TabletButtonKind.Tab, (int)page), VRFPS.Core.SessionValues.Defaults, out _, out _);
                    tablet.SendMessage("Refresh");
                    foreach (var d in tablet.GetComponentsInChildren<VRFPS.Range.NightDimmer>()) d.SendMessage("LateUpdate");
                    Shoot(cam, new Vector3(0f, 0f, -0.45f), Vector3.zero, $"menu_tablet_{page}_{tag}", 50f);
                }
            }
            Shader.SetGlobalFloat(VRFPS.Range.TimeOfDay.DarknessId, 0f);
            Object.DestroyImmediate(tablet.gameObject);
            Debug.Log("[VRFPS] captures prises OK");
        }

        /// <summary>Pistolet (étape 2, 2026-12-10) : au repos, glissière à mi-course, glissière bloquée, sous plusieurs angles.</summary>
        public static void CapturePistolDetail()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Pistol.prefab"));
            var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
            float max = VRFPS.Core.ActionRules.For(VRFPS.Core.WeaponId.Pistol).MaxTravel;
            var c = go.transform.TransformPoint(new Vector3(0f, 0.03f, 0.05f));
            var port = go.transform.TransformPoint(new Vector3(0f, 0.055f, 0.03f));
            Shoot(cam, c + new Vector3(0.32f, 0.05f, 0.02f), c, "pistol_warmup", 32f); // 1er rendu (ombres pas prêtes) jeté
            File.Delete($"{OutDir}/pistol_warmup.png");
            foreach (var (t, tag) in new[] { (0f, "rest"), (max * 0.5f, "half"), (max, "back") })
            {
                view.ActionMoving.localPosition = view.ActionAxis * t;
                if (view.TiltingBarrel) // canon basculant posé comme en jeu (ActionAnimator.Place)
                {
                    var (bk, dg) = VRFPS.Core.BarrelTilt.Pose(t);
                    view.TiltingBarrel.localPosition = view.BarrelRest + view.ActionAxis * bk;
                    view.TiltingBarrel.localRotation = Quaternion.Euler(-dg, 0f, 0f);
                }
                view.ChamberRound.SetActive(t > 0f);
                Shoot(cam, c + new Vector3(0.32f, 0.05f, 0.02f), c, $"pistol_{tag}_right", 32f);
                Shoot(cam, c + new Vector3(-0.32f, 0.05f, 0.02f), c, $"pistol_{tag}_left", 32f);
                Shoot(cam, port + new Vector3(0.14f, 0.10f, -0.03f), port, $"pistol_{tag}_port", 26f);
                Shoot(cam, port + new Vector3(0.02f, 0.05f, -0.16f), port, $"pistol_{tag}_rear", 26f);
                var muzzle = go.transform.TransformPoint(new Vector3(0f, 0.055f, 0.145f));
                Shoot(cam, muzzle + new Vector3(0.10f, 0.05f, 0.09f), muzzle, $"pistol_{tag}_muzzle", 24f);
            }
            Object.DestroyImmediate(go);
            Debug.Log("[VRFPS] captures pistolet OK");
        }

        /// <summary>
        /// Réalisme plus, armes longues (étape 15.5) : fusil d'assaut, précision et pompe, culasse fermée, contrôle de chambre
        /// (balle visible dans la carcasse) et culasse reculée, vus de droite et de la fenêtre (de près, un peu au-dessus).
        /// </summary>
        public static void CaptureLongPorts()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            bool warm = false;
            foreach (var id in new[] { VRFPS.Core.WeaponId.Rifle, VRFPS.Core.WeaponId.Sniper, VRFPS.Core.WeaponId.Shotgun })
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab"));
                var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                float max = VRFPS.Core.ActionRules.For(id).MaxTravel;
                var p = view.EjectionBolt.localPosition + new Vector3(0f, 0f, view.EjectionPortLength / 2f); // milieu de la fenêtre
                var port = go.transform.TransformPoint(new Vector3(0.006f, p.y, p.z));
                var side = go.transform.TransformPoint(new Vector3(0f, p.y - 0.01f, p.z - 0.03f));
                if (!warm)
                {
                    Shoot(cam, side + new Vector3(0.45f, 0.04f, 0f), side, "longports_warmup", 30f); // 1er rendu (ombres pas prêtes) jeté
                    File.Delete($"{OutDir}/longports_warmup.png");
                    warm = true;
                }
                foreach (var (t, tag) in new[] { (0f, "closed"), (0.025f, "presscheck"), (max, "back") })
                {
                    VRFPS.Weapons.ActionAnimator.Place(view, view.HandleStaysForward ? 0f : t, t, t > 0f ? VRFPS.Core.ActionRules.For(id).LiftDeg : 0f);
                    view.ChamberRound.SetActive(t > 0f);
                    Shoot(cam, side + new Vector3(0.45f, 0.04f, 0f), side, $"longports_{id}_{tag}_right", 30f);
                    Shoot(cam, port + new Vector3(0.11f, 0.06f, -0.02f), port, $"longports_{id}_{tag}_port", 34f);
                }
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures fenêtres armes longues OK");
        }

        /// <summary>Balle posée à la main, culasse bloquée en arrière (2026-12-10) : pistolet, fusil d'assaut, précision.</summary>
        public static void CaptureOpenChamber()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            foreach (var id in new[] { VRFPS.Core.WeaponId.Pistol, VRFPS.Core.WeaponId.Rifle, VRFPS.Core.WeaponId.Sniper })
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab"));
                var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                float travel = VRFPS.Core.ActionRules.For(id).MaxTravel;
                VRFPS.Weapons.ActionAnimator.Place(view, view.HandleStaysForward ? 0f : travel, travel, view.BoltLift ? 60f : 0f);
                view.ChamberRound.SetActive(true);
                var at = view.ChamberRound.transform.position;
                Shoot(cam, at + go.transform.TransformDirection(new Vector3(0.22f, 0.10f, -0.02f)), at, $"openchamber_{id}", 20f);
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures chambre ouverte OK");
        }

        /// <summary>Pistolet à deux mains (soutien gauche sous la poignée), glissière entrouverte : balle chambrée visible.</summary>
        public static void CapturePistolSupport()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var angles = new float[VRFPS.Core.HandJoint.Count];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Pistol.prefab"));
            var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
            var frame = new GameObject("Frame").transform;
            var right = HandSkins.Dress(VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right, VRFPS.Player.Hands.GloveTexture.Fallback()));
            right.Skin.forceMatrixRecalculationPerRender = true;
            var rp = VRFPS.Player.Hands.HandVisual.CrossePose(view, VRFPS.Core.HandSide.Right);
            right.transform.SetPositionAndRotation(rp.position, rp.rotation);
            VRFPS.Core.HandPoses.Crosse(0f, 0f, angles, view.HandFit);
            right.ApplyAngles(angles);
            var left = HandSkins.Dress(VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Left, VRFPS.Player.Hands.GloveTexture.Fallback()));
            left.Skin.forceMatrixRecalculationPerRender = true;
            left.transform.SetPositionAndRotation(view.SupportHold.position, VRFPS.Core.HandPoseSnap.UnderGrip(go.transform.rotation, -1f));
            VRFPS.Core.HandPoses.Solve(VRFPS.Core.HandPoseMode.Support, new VRFPS.Core.HandFlex(1f, 1f, 1f), angles);
            left.ApplyAngles(angles);
            var g = view.GripPoint.position;
            Shoot(cam, g + new Vector3(0.30f, 0.02f, 0.05f), g, "support_Pistol_right", 34f);
            Shoot(cam, g + new Vector3(-0.30f, 0.02f, 0.05f), g, "support_Pistol_left", 34f);
            Shoot(cam, g + new Vector3(0.05f, -0.3f, -0.05f), g, "support_Pistol_below", 34f);
            frame.gameObject.SetActive(false);
            view.ActionMoving.localPosition = view.ActionAxis * 0.02f;
            view.ChamberRound.SetActive(true);
            var port = go.transform.TransformPoint(new Vector3(0f, 0.055f, 0.025f));
            Shoot(cam, port + new Vector3(0.22f, 0.12f, 0.03f), port, "presscheck_Pistol", 14f);
            Object.DestroyImmediate(frame.gameObject);
            Object.DestroyImmediate(go);
            Debug.Log("[VRFPS] captures prises OK");
        }

        /// <summary>
        /// Corps de l'avatar posé par <see cref="VRFPS.Core.BodySolver"/> (étape 3a) : de face, de dos, de profil, vue des
        /// yeux tête baissée de 60° (chez soi : casque caché), fusil tenu à deux mains. Plastron posé comme en jeu.
        /// Pièces de <c>Meshes/Body</c> si elles existent, sinon pavés aux cotes du plan.
        /// </summary>
        public static void CaptureBody()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40f, -140f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.transform.rotation = Quaternion.Euler(20f, 40f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 2f;
            ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.5f, 0.48f) };
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));

            var root = new GameObject("Player");
            VRFPS.Net.PlayerPrefabFactory.Populate(root);
            var body = root.GetComponent<VRFPS.Net.PlayerBody>();
            body.Outfit = PrefabBuilder.BodyOutfit;
            body.Gear = PrefabBuilder.BodyGear;
            VRFPS.Player.Hands.HandVisual left = null, right = null;
            foreach (var hv in root.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>(true))
            {
                hv.Skin.sharedMaterial = VRFPS.Player.Hands.GloveTexture.Fallback();
                hv.Skin.forceMatrixRecalculationPerRender = true;
                if (hv.Side == VRFPS.Core.HandSide.Left) left = hv; else right = hv;
            }
            var platePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabBuilder.AmmoPrefabDir + "/ChestPlate.prefab");
            var plate = platePrefab ? (GameObject)PrefabUtility.InstantiatePrefab(platePrefab) : null;
            var angles = new float[VRFPS.Core.HandJoint.Count];
            var eyes = new Vector3(0f, VRFPS.Core.BodyDims.ReferenceEye, 0f);
            var dims = VRFPS.Core.BodyDims.Reference;

            var holsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.PrefabDir + "/ThighHolster.prefab");
            var holster = holsterPrefab ? (GameObject)PrefabUtility.InstantiatePrefab(holsterPrefab) : null;
            var pistolPrefab = AssetDatabase.LoadAssetAtPath<VRFPS.Weapons.WeaponView>("Assets/VRFPS/Prefabs/Weapons/Pistol.prefab");
            var pistolGrip = pistolPrefab && pistolPrefab.GripPoint ? pistolPrefab.GripPoint.localPosition : Vector3.zero;

            var backPrefab = AssetDatabase.LoadAssetAtPath<VRFPS.Weapons.WeaponView>("Assets/VRFPS/Prefabs/Weapons/Rifle.prefab");
            var backRifle = backPrefab ? (VRFPS.Weapons.WeaponView)PrefabUtility.InstantiatePrefab(backPrefab) : null;

            void Pose(Quaternion head, bool owner, Vector3? at = null, float eyeHeight = VRFPS.Core.BodyDims.ReferenceEye,
                VRFPS.Core.FeetInput? feet = null, VRFPS.Weapons.WeaponView shouldered = null)
            {
                var e = at ?? eyes;
                var yaw = Quaternion.identity;
                var fit = VRFPS.Core.BodyFit.Default;
                float turn = VRFPS.Net.PlayerBody.Stock(shouldered, VRFPS.Core.HandSide.Right) is VRFPS.Core.StockInput stock
                    ? VRFPS.Core.BodySolver.ShoulderTurn(new Pose(e, head), yaw, eyeHeight, dims, fit.ChestOffset, stock) : 0f;
                var pose = VRFPS.Core.BodySolver.Solve(new Pose(e, head), yaw, eyeHeight, dims,
                    VRFPS.Net.PlayerBody.GloveWrist(left), VRFPS.Net.PlayerBody.GloveWrist(right), fit.ChestOffset, feet, turn);
                body.Apply(pose, dims, owner, false);
                var anchors = VRFPS.Core.BodySolver.Anchors(new Pose(e, head), yaw, eyeHeight, dims, fit.ChestOffset, turn);
                if (plate)
                {
                    var chest = anchors.Chest;
                    plate.transform.SetPositionAndRotation(chest.position + chest.rotation * (fit.ChestOffset + VRFPS.Core.ChestLayout.PlateCenter), chest.rotation);
                    plate.transform.localScale = new Vector3((3 * VRFPS.Core.ChestLayout.PouchPitch + 0.075f) / VRFPS.Weapons.ChestRig.PlateWidth, 1f, 1f);
                }
                if (backRifle)
                {
                    backRifle.gameObject.SetActive(!shouldered && !owner);
                    var bp = VRFPS.Core.HolsterLayout.WeaponPose(VRFPS.Core.WeaponLocation.BackRight, backRifle.GripPoint.localPosition, e, yaw, anchors.Hips, fit, anchors.Torso);
                    backRifle.transform.SetPositionAndRotation(bp.position, bp.rotation);
                }
                if (holster)
                {
                    var hp = VRFPS.Core.HolsterLayout.WeaponPose(VRFPS.Core.WeaponLocation.Thigh, pistolGrip, e, yaw, anchors.Hips, fit);
                    holster.transform.SetPositionAndRotation(hp.position, hp.rotation);
                }
            }

            // Repos : mains le long du corps, doigts vers le bas, pouce devant.
            VRFPS.Core.HandPoses.Solve(VRFPS.Core.HandPoseMode.Free, new VRFPS.Core.HandFlex(0.2f, 0.2f, 0.3f), angles);
            left.ApplyAngles(angles);
            right.ApplyAngles(angles);
            left.transform.SetPositionAndRotation(eyes + new Vector3(-0.25f, -0.86f, -0.10f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            right.transform.SetPositionAndRotation(eyes + new Vector3(0.25f, -0.86f, -0.10f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            Pose(Quaternion.identity, false);
            var mid = new Vector3(0f, 0.95f, 0f);
            Shoot(cam, mid + new Vector3(0.4f, 0.2f, 3f), mid, "body_warmup", 40f); // 1er rendu (ombres pas prêtes) jeté
            File.Delete($"{OutDir}/body_warmup.png");
            Shoot(cam, mid + new Vector3(0.5f, 0.15f, 3.2f), mid, "body_front", 38f);
            Shoot(cam, mid + new Vector3(-0.5f, 0.15f, -3.2f), mid, "body_back", 38f);
            Shoot(cam, mid + new Vector3(3.2f, 0.15f, 0.1f), mid, "body_side", 38f);

            // Vue des yeux, tête baissée de 60° (chez soi), mains devant.
            left.transform.SetPositionAndRotation(eyes + new Vector3(-0.18f, -0.45f, 0.30f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            right.transform.SetPositionAndRotation(eyes + new Vector3(0.18f, -0.45f, 0.30f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            var down = Quaternion.Euler(60f, 0f, 0f);
            Pose(down, true);
            Shoot(cam, eyes, eyes + down * Vector3.forward, "body_pov_down", 90f);

            // Accroupi (yeux à 68 % de la hauteur debout) : bassin, genoux et étui de cuisse descendus du même rapport.
            const float crouch = 0.68f;
            var crouchEyes = new Vector3(0f, VRFPS.Core.BodyDims.ReferenceEye * crouch, 0f);
            left.transform.SetPositionAndRotation(crouchEyes + new Vector3(-0.20f, -0.40f, 0.22f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            right.transform.SetPositionAndRotation(crouchEyes + new Vector3(0.20f, -0.40f, 0.22f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            Pose(Quaternion.Euler(10f, 0f, 0f), false, crouchEyes, VRFPS.Core.BodyDims.ReferenceEye * crouch);
            var low = new Vector3(0f, 0.6f, 0f);
            Shoot(cam, low + new Vector3(2.6f, 0.15f, 0.4f), low, "body_crouch", 38f);
            Shoot(cam, low + new Vector3(1.2f, 0.3f, 2.4f), low, "body_crouch_front", 38f);

            // En marche (1,2 m/s vers l'avant) : un pied en l'air au milieu de son pas, l'autre planté derrière.
            {
                var feet = default(VRFPS.Core.FeetState);
                const float dt = 1f / 72f;
                var walk = eyes;
                for (int i = 0; i < 400; i++)
                {
                    walk = eyes + new Vector3(0f, 0f, 1.2f * dt * i);
                    var (il, ir) = VRFPS.Core.BodySolver.IdealAnkles(new Pose(walk, Quaternion.identity), Quaternion.identity,
                        VRFPS.Core.BodyDims.ReferenceEye, dims, VRFPS.Core.BodyFit.Default.ChestOffset);
                    feet = VRFPS.Core.FootPlanter.Update(feet, il, ir, 0f, dt, 1f);
                    var air = feet.Left.Stepping ? feet.Left : feet.Right;
                    if (i > 100 && air.Stepping && air.T > 0.45f && air.T < 0.6f) break;
                }
                left.transform.SetPositionAndRotation(walk + new Vector3(-0.25f, -0.84f, -0.02f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                right.transform.SetPositionAndRotation(walk + new Vector3(0.25f, -0.84f, -0.14f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                Pose(Quaternion.identity, false, walk, VRFPS.Core.BodyDims.ReferenceEye, VRFPS.Core.FeetInput.From(feet, 1f));
                var hip = new Vector3(walk.x, 0.95f, walk.z);
                Shoot(cam, hip + new Vector3(3.2f, 0.15f, 0.1f), hip, "body_step", 38f);
                Shoot(cam, hip + new Vector3(1.0f, -0.4f, 3.0f), hip, "body_step_front", 38f);
            }

            // Fusil tenu à deux mains : main droite sur la poignée, gauche sur le garde-main.
            var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Rifle.prefab");
            if (riflePrefab)
            {
                var rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab);
                var view = rifle.GetComponent<VRFPS.Weapons.WeaponView>();
                var gripLocal = rifle.transform.InverseTransformPoint(view.GripPoint.position);
                void Hold(Vector3 grip)
                {
                    rifle.transform.SetPositionAndRotation(eyes + grip - gripLocal, Quaternion.identity);
                    var rp = VRFPS.Player.Hands.HandVisual.CrossePose(view, VRFPS.Core.HandSide.Right);
                    right.transform.SetPositionAndRotation(rp.position, rp.rotation);
                    VRFPS.Core.HandPoses.Crosse(0f, 0f, angles, view.HandFit);
                    right.ApplyAngles(angles);
                    if (view.BarrelZone is CapsuleCollider zone)
                    {
                        var frame = left.transform.parent;
                        frame.SetPositionAndRotation(zone.transform.TransformPoint(zone.center) + new Vector3(-0.03f, -0.04f, 0f),
                            Quaternion.LookRotation(Vector3.forward, Vector3.up));
                        var sp = left.SupportPose(zone, frame.position);
                        left.transform.SetPositionAndRotation(sp.position, sp.rotation);
                    }
                    VRFPS.Core.HandPoses.Solve(VRFPS.Core.HandPoseMode.Support, new VRFPS.Core.HandFlex(1f, 1f, 1f), angles);
                    left.ApplyAngles(angles);
                }

                // Épaulé, crosse à hauteur d'épaule : « before » = corps qui ignore l'arme, « after » = buste effacé.
                Hold(new Vector3(0.12f, -0.30f, 0.19f));
                var shoulder = eyes + new Vector3(0.05f, -0.28f, -0.02f);
                foreach (bool clears in new[] { false, true })
                {
                    string name = "body_shouldered_" + (clears ? "after" : "before");
                    Pose(Quaternion.identity, false, shouldered: clears ? view : null);
                    Shoot(cam, shoulder + new Vector3(0.9f, 0.45f, 0.75f), shoulder, name + "_front", 40f);
                    Shoot(cam, shoulder + new Vector3(1.4f, 0.1f, 0f), shoulder, name + "_side", 40f);
                    Shoot(cam, shoulder + new Vector3(0f, 1.3f, 0.01f), shoulder, name + "_top", 40f);
                    Shoot(cam, shoulder + new Vector3(-0.5f, 0.3f, 2.2f), shoulder + new Vector3(0f, -0.35f, 0f), name + "_whole", 45f);
                    Pose(Quaternion.Euler(35f, 25f, 0f), true, shouldered: clears ? view : null);
                    Shoot(cam, eyes, eyes + Quaternion.Euler(35f, 25f, 0f) * Vector3.forward, name + "_pov", 90f);
                }
                Hold(new Vector3(0.07f, -0.22f, 0.10f));
                Pose(Quaternion.identity, false, shouldered: view);
                var at = eyes + new Vector3(0f, -0.3f, 0.15f);
                Shoot(cam, at + new Vector3(-1.3f, 0.25f, 1.4f), at, "body_twohands", 40f);
                Shoot(cam, at + new Vector3(1.8f, 0.1f, 0.2f), at, "body_twohands_side", 40f);
                Pose(Quaternion.Euler(15f, 0f, 0f), true, shouldered: view);
                Shoot(cam, eyes, eyes + Quaternion.Euler(15f, 0f, 0f) * Vector3.forward, "body_twohands_pov", 90f);
                Object.DestroyImmediate(rifle);
            }
            Object.DestroyImmediate(root);
            if (plate) Object.DestroyImmediate(plate);
            if (holster) Object.DestroyImmediate(holster);

            // Les 8 couleurs de tenue côte à côte (réglage « Tenue ») ; le 2e sans casque (réglage « Casque » à non).
            var crowd = new List<GameObject>();
            for (int i = 0; i < VRFPS.Core.OutfitPalette.Count; i++)
            {
                var p = new GameObject("Player" + i);
                crowd.Add(p);
                VRFPS.Net.PlayerPrefabFactory.Populate(p);
                var b = p.GetComponent<VRFPS.Net.PlayerBody>();
                b.Outfit = PrefabBuilder.BodyOutfit;
                b.Gear = PrefabBuilder.BodyGear;
                b.OutfitColor = VRFPS.Core.OutfitPalette.Color(i);
                b.Figure = i % 2;
                var e = new Vector3((i - 3.5f) * 0.75f, VRFPS.Core.BodyDims.ReferenceEye, 0f);
                VRFPS.Player.Hands.HandVisual l = null, r = null;
                foreach (var hv in p.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>(true))
                {
                    hv.Skin.sharedMaterial = VRFPS.Player.Hands.GloveTexture.Fallback();
                    hv.Skin.forceMatrixRecalculationPerRender = true;
                    if (hv.Side == VRFPS.Core.HandSide.Left) l = hv; else r = hv;
                }
                VRFPS.Core.HandPoses.Solve(VRFPS.Core.HandPoseMode.Free, new VRFPS.Core.HandFlex(0.2f, 0.2f, 0.3f), angles);
                l.ApplyAngles(angles);
                r.ApplyAngles(angles);
                l.transform.SetPositionAndRotation(e + new Vector3(-0.25f, -0.86f, -0.10f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                r.transform.SetPositionAndRotation(e + new Vector3(0.25f, -0.86f, -0.10f), Quaternion.LookRotation(Vector3.down, Vector3.forward));
                var fit = VRFPS.Core.BodyFit.Default;
                var pose = VRFPS.Core.BodySolver.Solve(new Pose(e, Quaternion.identity), Quaternion.identity, VRFPS.Core.BodyDims.ReferenceEye,
                    dims, VRFPS.Net.PlayerBody.GloveWrist(l), VRFPS.Net.PlayerBody.GloveWrist(r), fit.ChestOffset);
                b.Apply(pose, dims, false, false);
            }
            var rowMid = new Vector3(0f, 0.95f, 0f);
            Shoot(cam, rowMid + new Vector3(0.4f, 0.4f, 5.6f), rowMid, "body_colors", 40f, 1800, 800);
            for (int i = 2; i < 4; i++) // visages, de face et de trois quarts, à portée de main puis à 2 m
            {
                var face = new Vector3((i - 3.5f) * 0.75f, VRFPS.Core.BodyDims.ReferenceEye - 0.02f, 0f);
                var who = i == 2 ? "face_man" : "face_woman";
                Shoot(cam, face + new Vector3(0f, 0.02f, 0.75f), face, who, 26f, 900, 900);
                Shoot(cam, face + new Vector3(0.45f, 0.05f, 0.6f), face, who + "_3q", 26f, 900, 900);
                Shoot(cam, face + new Vector3(0.3f, 0f, 2f), face, who + "_2m", 26f, 900, 900);
            }
            foreach (var p in crowd) Object.DestroyImmediate(p);
            Debug.Log("[VRFPS] captures corps OK");
        }

        /// <summary>Tenue à deux mains : bras, poignet et doigts de la main avant, vus des yeux et de près ; puis une foulée en six images.</summary>
        public static void CaptureSupport()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.48f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(40f, 60f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.5f, 0.48f) };
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var bot = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>();
            var one = new VRFPS.Combat.FighterPuppet(Object.Instantiate(bot.Visual.gameObject).transform);
            foreach (var hand in one.Visual.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>(true)) hand.Skin.forceMatrixRecalculationPerRender = true;
            float roll = VRFPS.Core.HandPoseSnap.ClampRoll, tilt = VRFPS.Core.HandPoseSnap.ClampTilt;
            foreach (var (id, r, k) in SupportShots(roll, tilt))
            {
                VRFPS.Core.HandPoseSnap.ClampRoll = r;
                VRFPS.Core.HandPoseSnap.ClampTilt = k;
                one.Arm(bot.WeaponPrefabs[(int)id]);
                for (int i = 0; i < 3; i++) one.Pose(Vector3.zero, Vector2.zero, 1f, 1f / 30f);
                var at = one.Gun.BarrelZone.transform.TransformPoint(((CapsuleCollider)one.Gun.BarrelZone).center);
                string name = $"support_{id}_{r:0}_{k:0}";
                Shoot(cam, at + new Vector3(0f, 0f, 3f), at, "support_essai", 30f);
                Shoot(cam, new Vector3(0.02f, 1.68f, 0.06f), at + new Vector3(-0.03f, 0f, 0f), name + "_yeux", 62f, 900, 700);
                Shoot(cam, at + new Vector3(-0.42f, 0.06f, -0.05f), at, name + "_gauche", 42f, 900, 700);
                Shoot(cam, at + new Vector3(0.38f, -0.16f, 0.12f), at, name + "_droite", 42f, 900, 700);
                Shoot(cam, at + new Vector3(-1.1f, 0.3f, 1.3f), at + new Vector3(0f, -0.1f, -0.2f), name + "_bras", 40f, 900, 700);
            }
            VRFPS.Core.HandPoseSnap.ClampRoll = roll;
            VRFPS.Core.HandPoseSnap.ClampTilt = tilt;

            one.Arm(bot.WeaponPrefabs[(int)VRFPS.Core.WeaponId.Rifle]);
            foreach (var (speed, name) in new[] { (2f, "marche"), (4f, "course") })
            {
                const float dt = 1f / 60f;
                for (int i = 0; i < 162; i++)
                {
                    var feet = new Vector3(0f, 0f, speed * dt * i - 5f);
                    one.Pose(feet, Vector2.zero, 0f, dt);
                    if (i >= 126 && (i - 126) % 6 == 0)
                        Shoot(cam, feet + new Vector3(3f, 1f, 0.1f), feet + new Vector3(0f, 0.85f, 0.1f), $"pas_{name}_{(i - 126) / 6}", 38f, 600, 800);
                }
                one.Plant();
            }
            Object.DestroyImmediate(one.Visual.gameObject);
            Debug.Log("[VRFPS] captures tenue OK");
        }

        /// <summary>« .superpowers/tenue.txt » (lignes « tour inclinaison ») : réglages à comparer ; sinon les trois armes longues.</summary>
        static IEnumerable<(VRFPS.Core.WeaponId, float, float)> SupportShots(float roll, float tilt)
        {
            const string tries = ".superpowers/tenue.txt";
            if (File.Exists(tries))
                foreach (var line in File.ReadAllLines(tries))
                {
                    var p = line.Split(' ');
                    yield return (VRFPS.Core.WeaponId.Rifle, float.Parse(p[0]), float.Parse(p[1]));
                }
            else
                foreach (var id in new[] { VRFPS.Core.WeaponId.Rifle, VRFPS.Core.WeaponId.Shotgun, VRFPS.Core.WeaponId.Sniper }) yield return (id, roll, tilt);
        }

        /// <summary>Fusil à pompe (E8) : pompe au repos puis tirée de 8,5 cm, fenêtre de chargement vue de dessous.</summary>
        public static void CaptureShotgunPump()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Shotgun.prefab"));
            var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
            var c = go.transform.TransformPoint(new Vector3(0f, 0.05f, 0.2f));
            Shoot(cam, c + new Vector3(0.75f, 0.10f, 0f), c, "pump_Shotgun_closed", 40f);
            view.ActionMoving.localPosition = view.ActionAxis * VRFPS.Core.ActionRules.For(VRFPS.Core.WeaponId.Shotgun).MaxTravel;
            Shoot(cam, c + new Vector3(0.75f, 0.10f, 0f), c, "pump_Shotgun_open", 40f);
            var port = view.LoadingPort.position;
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.transform.localScale = Vector3.one * 0.01f;
            marker.transform.position = port;
            Shoot(cam, port + new Vector3(0.15f, -0.25f, 0.05f), port, "pump_Shotgun_loadingport", 30f);
            Object.DestroyImmediate(marker);
            // Fenêtre d'éjection, côté droit : fermée, puis pompe à mi-course (3 cm) avec la cartouche de chambre.
            view.ActionMoving.localPosition = Vector3.zero;
            var portAt = view.EjectionBolt.position + go.transform.forward * (view.EjectionPortLength / 2f);
            Shoot(cam, portAt + new Vector3(0.22f, 0.06f, -0.05f), portAt, "port_Shotgun_closed", 30f);
            VRFPS.Weapons.ActionAnimator.Place(view, 0.03f, 0.03f, 0f);
            view.ChamberRound.SetActive(true);
            Shoot(cam, portAt + new Vector3(0.22f, 0.06f, -0.05f), portAt, "port_Shotgun_half", 30f);
            Object.DestroyImmediate(go);
            Debug.Log("[VRFPS] captures pompe OK");
        }

        /// <summary>Cartouches (E11) : les quatre côte à côte, haut de chaque chargeur (plein, impair, vide).</summary>
        public static void CaptureRounds()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.16f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(40f, -130f, 0f);
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var types = new[] { VRFPS.Core.AmmoType.Pistol9, VRFPS.Core.AmmoType.Rifle556, VRFPS.Core.AmmoType.Sniper308, VRFPS.Core.AmmoType.Shell12 };
            var made = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < types.Length; i++)
                made.Add(RoundMeshes.Spawn(types[i], "R" + i, null, new Vector3(i * 0.03f, 0f, 0f), Quaternion.Euler(-90f, 0f, 0f), true));
            Shoot(cam, new Vector3(0.045f, 0.06f, -0.16f), new Vector3(0.045f, 0f, 0f), "rounds_lineup", 30f);
            Shoot(cam, new Vector3(0.045f, 0.06f, -0.16f), new Vector3(0.045f, 0f, 0f), "rounds_lineup", 30f);
            Shoot(cam, new Vector3(0.09f, 0.09f, -0.05f), new Vector3(0.09f, 0.03f, 0f), "rounds_shell_top", 30f);
            foreach (var g in made) Object.DestroyImmediate(g);
            foreach (var t in new[] { VRFPS.Core.AmmoType.Pistol9, VRFPS.Core.AmmoType.Rifle556, VRFPS.Core.AmmoType.Sniper308 })
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Ammo/Magazine_{t}.prefab"));
                var mv = go.GetComponent<VRFPS.Weapons.MagazineView>();
                var eye = new Vector3(0.10f, 0.11f, -0.09f);
                foreach (var (n, tag) in new[] { (30, "even"), (29, "odd"), (0, "empty") })
                {
                    mv.ShowRounds(n);
                    Shoot(cam, eye, new Vector3(0f, -0.01f, 0f), $"magtop_{t}_{tag}", 30f);
                }
                Object.DestroyImmediate(go);
            }
            Debug.Log("[VRFPS] captures cartouches OK");
        }

        /// <summary>Levier d'armement du fusil d'assaut (E10) : au repos, tiré, culasse bloquée (levier en avant), contrôle de chambre.</summary>
        public static void CaptureRifleHandle()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Rifle.prefab"));
            var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
            var c = go.transform.TransformPoint(new Vector3(0f, 0.08f, -0.05f));
            var eye = c + new Vector3(0.28f, 0.14f, -0.14f);
            Shoot(cam, eye, c, "handle_Rifle_rest", 35f);
            Shoot(cam, eye, c, "handle_Rifle_rest", 35f); // 2e prise : la première sort trop sombre
            float rifleMax = VRFPS.Core.ActionRules.For(VRFPS.Core.WeaponId.Rifle).MaxTravel;
            VRFPS.Weapons.ActionAnimator.Place(view, rifleMax, rifleMax, 0f);
            Shoot(cam, eye, c, "handle_Rifle_pulled", 35f);
            view.ActionMoving.localPosition = Vector3.zero;
            Shoot(cam, eye, c, "handle_Rifle_locked", 35f);
            VRFPS.Weapons.ActionAnimator.Place(view, 0.025f, 0.025f, 0f);
            view.ChamberRound.SetActive(true);
            var portAt = view.EjectionBolt.position + go.transform.forward * (view.EjectionPortLength / 2f);
            Shoot(cam, portAt + new Vector3(0.2f, 0.06f, -0.05f), portAt, "handle_Rifle_presscheck", 30f);
            Object.DestroyImmediate(go);
            Debug.Log("[VRFPS] captures levier OK");
        }

        /// <summary>Verrou du fusil de précision (E9) : fermé, levier levé, verrou tiré, contrôle de chambre.</summary>
        public static void CaptureSniperBolt()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Sniper.prefab"));
            var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
            var c = go.transform.TransformPoint(new Vector3(0f, 0.07f, -0.06f));
            var eye = c + new Vector3(0.30f, 0.12f, -0.12f);
            Shoot(cam, eye, c, "bolt_Sniper_closed", 35f);
            view.BoltLift.localRotation = Quaternion.Euler(0f, 0f, 60f);
            Shoot(cam, eye, c, "bolt_Sniper_lifted", 35f);
            float sniperMax = VRFPS.Core.ActionRules.For(VRFPS.Core.WeaponId.Sniper).MaxTravel;
            VRFPS.Weapons.ActionAnimator.Place(view, sniperMax, sniperMax, 60f);
            Shoot(cam, eye, c, "bolt_Sniper_back", 35f);
            VRFPS.Weapons.ActionAnimator.Place(view, 0.03f, 0.03f, 60f);
            view.ChamberRound.SetActive(true);
            var portAt = view.EjectionBolt.position + go.transform.forward * (view.EjectionPortLength / 2f);
            Shoot(cam, portAt + new Vector3(0.2f, 0.06f, -0.05f), portAt, "bolt_Sniper_presscheck", 30f);
            Object.DestroyImmediate(go);
            Debug.Log("[VRFPS] captures verrou OK");
        }

        /// <summary>Cartouchière (E8) : bande pleine, puis avec trois passants vides, et la cartouche tenue en main.</summary>
        public static void CaptureBandolier()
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
            var cam = MakeCamera(new Color(0.42f, 0.44f, 0.47f));
            var belt = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Ammo/Bandolier.prefab"));
            Shoot(cam, new Vector3(0.35f, 0.12f, 0.05f), Vector3.zero, "bandolier_full", 35f);
            for (int i = 5; i < 8; i++) belt.transform.Find("Loop" + i).gameObject.SetActive(false);
            Shoot(cam, new Vector3(0.35f, 0.12f, 0.05f), Vector3.zero, "bandolier_5left", 35f);
            Object.DestroyImmediate(belt);
            var shell = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Ammo/Shell.prefab"));
            Shoot(cam, new Vector3(0.12f, 0.05f, 0.06f), Vector3.zero, "bandolier_shell", 35f);
            Object.DestroyImmediate(shell);
            Debug.Log("[VRFPS] captures cartouchière OK");
        }

        /// <summary>Douille tenue dans la main droite (poing serré, gâchette latérale) : vue du joueur et vue d'un autre.</summary>
        public static void CaptureHeldCasing()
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
            var lib = VRFPS.Fx.FxLibrary.Load();
            if (!lib) { Debug.LogError("[VRFPS] FxLibrary absente (lancer SceneBuilder.BuildAll)"); return; }

            var frame = new GameObject("Grip").transform; // repère de prise : avant = tir, haut = côté pouce
            frame.position = new Vector3(0f, 1.2f, 0f);
            var hand = HandSkins.Dress(VRFPS.Player.Hands.HandVisual.Create(frame, VRFPS.Core.HandSide.Right, VRFPS.Player.Hands.GloveTexture.Fallback()));
            hand.Skin.forceMatrixRecalculationPerRender = true;
            var angles = new float[VRFPS.Core.HandJoint.Count];
            VRFPS.Core.HandPoses.Free(new VRFPS.Core.HandFlex(0.6f, 0.3f, 1f), angles);
            hand.ApplyAngles(angles);

            var casing = new GameObject("Casing");
            casing.transform.SetParent(frame, false);
            casing.transform.localPosition = VRFPS.Fx.FxRules.HeldCasingPose.position;
            casing.transform.localRotation = VRFPS.Fx.FxRules.HeldCasingPose.rotation;
            var filter = casing.AddComponent<MeshFilter>();
            var renderer = casing.AddComponent<MeshRenderer>();
            foreach (var (kind, tag) in new[] { (VRFPS.Fx.CasingKind.Rifle, "rifle"), (VRFPS.Fx.CasingKind.Shell, "shell") })
            {
                filter.sharedMesh = lib.CasingMeshes[(int)kind];
                renderer.sharedMaterials = kind == VRFPS.Fx.CasingKind.Shell
                    ? new[] { lib.ShellPlastic, lib.Brass } : new[] { lib.Brass };
                var at = casing.transform.position;
                // Chauffe : le premier rendu après un changement n'a pas encore la pose ni le matériau de la main.
                Shoot(cam, frame.TransformPoint(new Vector3(0.08f, 0.22f, -0.3f)), at, "_warmup", 30f);
                File.Delete($"{OutDir}/_warmup.png");
                Shoot(cam, frame.TransformPoint(new Vector3(0.08f, 0.22f, -0.3f)), at, $"casing_held_{tag}_player", 30f);
                Shoot(cam, frame.TransformPoint(new Vector3(-0.25f, 0.08f, 0.35f)), at, $"casing_held_{tag}_other", 30f);
            }
            Object.DestroyImmediate(frame.gameObject);
            Debug.Log("[VRFPS] captures douille tenue OK");
        }

        /// <summary>
        /// Diagnostic : main droite en pose crosse calée (sécurité / détente) sur chaque arme. Pire enfoncement par partie
        /// de la main (capsules des phalanges, sommets de la paume), position de la pulpe de l'index par rapport à la détente.
        /// </summary>
        public static void ReportGripFit()
        {
            var report = new System.Text.StringBuilder("[VRFPS] ajustement des prises");
            var a = new float[VRFPS.Core.HandJoint.Count];
            var m = new Matrix4x4[VRFPS.Player.Hands.HandSkeleton.BoneCount];
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var view = prefab.GetComponent<VRFPS.Weapons.WeaponView>();
                using (var probe = new GripProbe(prefab))
                {
                    foreach (var side in new[] { VRFPS.Core.HandSide.Right, VRFPS.Core.HandSide.Left })
                        foreach (var (touch, tag) in new[] { (0f, "sécurité"), (1f, "détente") })
                        {
                            VRFPS.Core.HandPoses.Crosse(0f, touch, a, view.HandFit);
                            var root = GripFit.Root(view, view.HandFit, side);
                            GripFit.Bones(side, root, a, m);
                            report.AppendLine().Append($"{name} {side} {tag} :");
                            string[] parts = { "pouce", "index", "majeur", "annulaire", "auriculaire" };
                            for (int f = 0; f < 5; f++)
                            {
                                int b0 = f == 0 ? 1 : 4 + (f - 1) * 3;
                                float worst = float.MaxValue;
                                for (int b = b0; b < b0 + 3; b++)
                                {
                                    var l = GripFit.LinkOf(side, m, b);
                                    float c = probe.Inside((l.A + l.B) * 0.5f) ? -l.R : probe.Clearance(l.A, l.B, l.R);
                                    worst = Mathf.Min(worst, c);
                                }
                                report.Append($" {parts[f]} {worst * 1000f:0.0}");
                            }
                            int inside = 0;
                            foreach (var v in GripFit.PalmVertices(side))
                                if (probe.Inside(root.position + root.rotation * v)) inside++;
                            report.Append($" mm ; paume dedans {inside}");
                            if (view.TriggerPoint)
                            {
                                var t = GripFit.WeaponLocal(view, view.TriggerPoint);
                                var pad = GripFit.IndexPad(side, m);
                                var tip = GripFit.IndexTip(side, m);
                                report.Append($" ; pulpe → détente {Vector3.Distance(pad, t) * 1000f:0.0} mm, bout x {tip.x * 1000f:0.0} mm");
                            }
                        }
                }
            }
            Debug.Log(report.ToString());
        }

        /// <summary>Recalcule le calage de la pose crosse sur chaque arme (sans l'enregistrer) et l'écrit dans le journal.</summary>
        public static void FitGripPose()
        {
            foreach (var name in new[] { "Pistol", "Rifle", "Shotgun", "Sniper" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
                if (!prefab) continue;
                var fit = GripFit.Solve(prefab.GetComponent<VRFPS.Weapons.WeaponView>(), out var log);
                Debug.Log(log + (fit == null ? " | ÉCHEC" : $" | retenu : {JsonUtility.ToJson(fit)}"));
            }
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

        /// <summary>Lampe et laser allumés dans une pièce sombre : le rond de lumière, le point, le verre éclairé.</summary>
        public static void CaptureBeams()
        {
            ShaderUtil.allowAsyncCompilation = false; // sinon la photo part avant la bonne matière
            foreach (var type in new[] { "Flashlight", "Laser" })
            {
                var cam = Studio();
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) l.intensity *= 0.1f;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white * 0.02f;
                cam.backgroundColor = Color.black;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = new Vector3(0f, 0f, 6f);
                wall.transform.localScale = new Vector3(12f, 6f, 0.2f);
                wall.GetComponent<Renderer>().sharedMaterial = Materials.Concrete;
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.position = new Vector3(0f, -1.5f, 3f);
                ground.transform.localScale = new Vector3(12f, 0.2f, 8f);
                ground.GetComponent<Renderer>().sharedMaterial = Materials.Concrete;
                var view = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Weapons/Rifle.prefab"))).GetComponent<VRFPS.Weapons.WeaponView>();
                var side = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{type}.prefab"));
                side.transform.SetParent(view.transform, false);
                view.Fix(side.GetComponent<VRFPS.Sights.OpticView>());
                var beam = side.GetComponent<VRFPS.Sights.SideBeam>();
                VRFPS.Sights.SideBeam.Set(view, true, null);
                Physics.SyncTransforms();
                beam.Aim(cam.transform);
                Shoot(cam, new Vector3(-0.35f, 0.35f, -0.6f), new Vector3(0f, 0f, 4f), "beam_" + type, 60f, 1200, 800);
                Shoot(cam, side.transform.position + new Vector3(0.25f, 0.06f, 0.35f), side.transform.position, "beam_front_" + type, 40f, 900, 600);
            }
            Debug.Log("[VRFPS] captures faisceaux OK");
        }

        /// <summary>Lampe et laser posés sur chaque arme, vus de l'avant droit.</summary>
        public static void CaptureSides()
        {
            var cam = Studio();
            foreach (VRFPS.Core.WeaponId id in System.Enum.GetValues(typeof(VRFPS.Core.WeaponId)))
                foreach (var type in new[] { "Flashlight", "Laser" })
                {
                    if (type == "Laser" && id != VRFPS.Core.WeaponId.Pistol && id != VRFPS.Core.WeaponId.Rifle) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{id}.prefab"));
                    var view = go.GetComponent<VRFPS.Weapons.WeaponView>();
                    var side = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Optics/{type}.prefab"));
                    side.transform.SetParent(view.transform, false);
                    view.Fix(side.GetComponent<VRFPS.Sights.OpticView>());
                    var at = side.transform.position;
                    Shoot(cam, at + new Vector3(0.24f, 0.07f, 0.22f), at, $"side_{id}_{type}", 45f, 900, 600);
                    Object.DestroyImmediate(go);
                }
            Debug.Log("[VRFPS] captures lampes OK");
        }

        /// <summary>Râtelier du poste central (R2), copies des armes posées comme en jeu : depuis l'apparition et de face.</summary>
        public static void CaptureRack()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var rig = player.GetComponent<VRFPS.Weapons.WeaponRig>();
            var mount = player.GetComponent<VRFPS.Sights.OpticMount>();
            foreach (var r in Object.FindObjectsByType<VRFPS.Range.WeaponRack>(FindObjectsSortMode.None))
                r.BuildCopies(rig.Prefabs, mount ? mount.Prefabs : null, true);
            foreach (var l in Object.FindObjectsByType<VRFPS.Range.OpticLocker>(FindObjectsSortMode.None)) l.BuildCopies(mount ? mount.Prefabs : null);
            var cam = MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            foreach (var name in new[] { "AccessoryLocker", "MagazineRack", "OpticLocker" })
            {
                var t = GameObject.Find(name).transform;
                Shoot(cam, t.TransformPoint(new Vector3(0f, 1.45f, -1.15f)), t.TransformPoint(new Vector3(0f, 1.1f, 0f)), "corner_" + name, 60f, 1400, 900);
            }
            Shoot(cam, SceneBuilder.RigSpawn + new Vector3(0.6f, 2.6f, 1.6f), SceneBuilder.RigSpawn + new Vector3(0f, 0.8f, -0.4f), "corner_all", 75f, 1400, 900);
            var rack = GameObject.Find("WeaponRack").transform;
            var eye = SceneBuilder.RigSpawn + new Vector3(0f, 1.6f, 0f);
            Shoot(cam, eye, rack.position + Vector3.up * 1.1f, "warmup", 70f, 64, 64);
            File.Delete($"{OutDir}/warmup.png");
            Shoot(cam, eye, rack.position + Vector3.up * 1.1f, "rack_from_spawn", 70f, 1400, 900);
            Shoot(cam, rack.TransformPoint(new Vector3(0f, 1.3f, -1.4f)), rack.TransformPoint(new Vector3(0f, 1.1f, 0f)), "rack_front", 60f, 1400, 900);
            Shoot(cam, eye + new Vector3(-0.6f, 0f, -0.4f), new Vector3(0f, 1.0f, 2f), "rack_spawn_view", 90f, 1400, 900);
            Debug.Log("[VRFPS] capture râtelier OK");
        }

        /// <summary>Casier de viseurs du poste central (R3), copies posées comme en jeu : depuis l'apparition et de face.</summary>
        public static void CaptureLockers()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var rig = player.GetComponent<VRFPS.Weapons.WeaponRig>();
            var mount = player.GetComponent<VRFPS.Sights.OpticMount>();
            foreach (var r in Object.FindObjectsByType<VRFPS.Range.WeaponRack>(FindObjectsSortMode.None))
                r.BuildCopies(rig.Prefabs, mount ? mount.Prefabs : null, true);
            foreach (var l in Object.FindObjectsByType<VRFPS.Range.OpticLocker>(FindObjectsSortMode.None))
                l.BuildCopies(mount ? mount.Prefabs : null);
            var cam = MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var locker = GameObject.Find("OpticLocker").transform;
            var eye = SceneBuilder.RigSpawn + new Vector3(0f, 1.6f, 0f);
            var centre = locker.position + Vector3.up * 1.15f;
            Shoot(cam, eye, centre, "warmup", 70f, 64, 64);
            File.Delete($"{OutDir}/warmup.png");
            Shoot(cam, eye, centre, "locker_from_spawn", 70f, 1400, 900);
            Shoot(cam, locker.TransformPoint(new Vector3(0f, 1.35f, -0.9f)), centre, "locker_front", 60f, 1400, 900);
            Shoot(cam, eye + new Vector3(-1.2f, 0.3f, 0.6f), locker.position + Vector3.up * 0.9f, "locker_and_rack", 80f, 1400, 900);
            Debug.Log("[VRFPS] capture casiers OK");
        }

        /// <summary>Sac d'inventaire ouvert (R4), vu des yeux du joueur à l'apparition, et de trois quarts.</summary>
        public static void CaptureBag()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponPrefabBuilder.AmmoPrefabDir}/Bag.prefab");
            var eye = SceneBuilder.RigSpawn + new Vector3(0f, 1.6f, 0f);
            var pose = VRFPS.Core.BagLayout.BagPose(eye, Quaternion.identity);
            var bag = Object.Instantiate(prefab, pose.position, pose.rotation);
            // Garni comme en jeu : copies réduites aux places choisies par InventoryBag (mode réel).
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            var chest = player.GetComponent<VRFPS.Weapons.ChestRig>();
            var belt = player.GetComponent<VRFPS.Weapons.ShellBandolier>();
            var optics = player.GetComponent<VRFPS.Sights.OpticMount>().Prefabs;
            var grid = new GameObject("Grid").transform;
            var size = VRFPS.Player.PlayerBag.GridSize;
            grid.SetParent(bag.transform, false);
            grid.localPosition = new Vector3(-size.x * 0.5f, 0.004f, size.y * 0.5f);
            var contents = new VRFPS.Core.InventoryBag(VRFPS.Core.GameMode.Real);
            var items = new[]
            {
                VRFPS.Core.BagItem.OfMag(new VRFPS.Core.ItemId(1), VRFPS.Core.AmmoType.Rifle556),
                VRFPS.Core.BagItem.OfMag(new VRFPS.Core.ItemId(2), VRFPS.Core.AmmoType.Rifle556),
                VRFPS.Core.BagItem.OfMag(new VRFPS.Core.ItemId(3), VRFPS.Core.AmmoType.Pistol9),
                VRFPS.Core.BagItem.OfOptic(VRFPS.Core.Optic.Thermal),
                VRFPS.Core.BagItem.OfOptic(VRFPS.Core.Optic.RedDot),
                VRFPS.Core.BagItem.OfOptic(VRFPS.Core.Optic.Scope4x),
                VRFPS.Core.BagItem.OfMag(new VRFPS.Core.ItemId(4), VRFPS.Core.AmmoType.Sniper308),
                VRFPS.Core.BagItem.OfShell(), VRFPS.Core.BagItem.OfShell(), VRFPS.Core.BagItem.OfShell(),
            };
            foreach (var it in items)
            {
                var item = it;
                if (!contents.TryAdd(ref item)) continue;
                var holder = new GameObject("Slot").transform;
                holder.SetParent(grid, false);
                var r = contents.CellOf(item.Serial).Value;
                holder.localPosition = VRFPS.Player.PlayerBag.RectCenter(r);
                GameObject src = item.Kind == VRFPS.Core.BagKind.Magazine ? chest.MagazinePrefabs[(int)item.Ammo].gameObject
                    : item.Kind == VRFPS.Core.BagKind.Shell ? belt.Shell : optics[(int)item.Optic].gameObject;
                Object.Instantiate(src, holder, false);
                VRFPS.Player.PlayerBag.FitInto(holder, new Vector2(r.width, r.height) * VRFPS.Core.BagLayout.CellSize);
            }
            var cam = MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            Shoot(cam, eye, pose.position, "warmup", 70f, 64, 64);
            File.Delete($"{OutDir}/warmup.png");
            Shoot(cam, eye, pose.position, "bag_from_eyes", 70f, 1400, 900);
            Shoot(cam, pose.position + new Vector3(0.45f, 0.3f, -0.35f), pose.position, "bag_3q", 55f, 1400, 900);
            Object.DestroyImmediate(bag);

            // Page ARMES du sac créatif : onglets, flèches, une arme par tuile avec son viseur.
            bag = Object.Instantiate(prefab, pose.position, pose.rotation);
            grid = new GameObject("Grid").transform;
            grid.SetParent(bag.transform, false);
            grid.localPosition = new Vector3(-size.x * 0.5f, 0.004f, size.y * 0.5f);
            var panel = Shader.Find("VRFPS/Panel");
            var plates = new Renderer[3];
            VRFPS.Player.PlayerBag.CreateCreativeUi(grid, VRFPS.Player.PlayerBag.TabMaterial(panel, false), plates, out var pageLabel);
            plates[0].sharedMaterial = VRFPS.Player.PlayerBag.TabMaterial(panel, true);
            pageLabel.text = "1/2";
            var weapons = player.GetComponent<VRFPS.Weapons.WeaponRig>().Prefabs;
            var models = new[] { VRFPS.Core.WeaponId.Rifle, VRFPS.Core.WeaponId.Sniper, VRFPS.Core.WeaponId.Shotgun, VRFPS.Core.WeaponId.Pistol, VRFPS.Core.WeaponId.Rifle };
            for (int k = 0; k < models.Length; k++)
            {
                var spec = VRFPS.Core.WeaponCatalog.Get(models[k]);
                var tile = VRFPS.Core.CreativeBagLayout.Tile(k, VRFPS.Core.BagPage.Weapons);
                var holder = new GameObject("Tile").transform;
                holder.SetParent(grid, false);
                holder.localPosition = new Vector3(tile.center.x, 0f, -tile.center.y);
                VRFPS.Weapons.WeaponDisplay.BuildCopy(weapons[(int)models[k]], optics,
                    new VRFPS.Net.WeaponSlotNet(k == 4 ? VRFPS.Core.Optic.Thermal : VRFPS.Core.WeaponState.DefaultOptic(models[k]), spec.RailDefault, VRFPS.Core.FireMode.Semi),
                    holder, false);
                VRFPS.Player.PlayerBag.FitInto(holder, tile.size, longAlongRows: false);
            }
            Shoot(cam, eye, pose.position, "bag_creative", 70f, 1400, 900);
            Object.DestroyImmediate(bag);
            Debug.Log("[VRFPS] capture sac OK");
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
