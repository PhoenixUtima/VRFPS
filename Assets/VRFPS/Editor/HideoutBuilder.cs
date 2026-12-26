using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRFPS.Core;
using VRFPS.UI;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Scène du menu : la planque. Une pièce de briques éventrée au crépuscule, la ville derrière la brèche (photo prise par
    /// <see cref="CinemaStudio"/>), une planche à carte sur la table, une radio à droite, un tableau électrique à gauche, et deux combattants.
    /// Le joueur est en zéro, face à +z ; les pages du menu ont chacune leur place (<see cref="MenuStation"/>).
    /// </summary>
    public static class HideoutBuilder
    {
        const float Left = -2.7f, Right = 2.7f, Back = -2.3f, Front = 3.9f, High = 2.9f;
        const int Slab = 0, Brick = 1, Wood = 2, Bags = 3, Metal = 4, Black = 5;

        public static void Build(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Sky();
            var decor = new GameObject("Décor").transform;
            Walls(decor);
            Backdrop(decor);
            Lights();
            FxBuilder.PlaceAmbientDust();
            var dust = GameObject.Find("AmbientDust");
            if (dust) dust.transform.position = new Vector3(0f, 1.4f, 2f);

            var inputs = SceneBuilder.BuildRig();
            inputs.transform.position = Vector3.zero;
            Object.DestroyImmediate(inputs.GetComponent<VRFPS.Player.RigLocomotion>()); // on ne marche pas dans le menu
            var cam = inputs.Head.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;

            var menu = new GameObject("StartMenu").AddComponent<StartMenu>();
            menu.Inputs = inputs;
            menu.PanelMaterial = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            menu.Logo = Branding.Logo;
            menu.MapPhotos = CinemaStudio.MapPhotos();
            // L'écran de chargement n'est dans aucune scène : sans ce matériau dans Resources, le jeu construit n'aurait pas son texte par-dessus tout.
            const string over = "Assets/VRFPS/Resources/VRFPS/OverText.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(over)) AssetDatabase.CreateAsset(new Material(Shader.Find("TextMeshPro/Mobile/Distance Field Overlay")), over);
            menu.Stations = new[]
            {
                Station("Accueil", MenuSurface.Air, new Pose(new Vector3(-0.72f, 1.62f, 2.2f), Quaternion.identity), 1.55f, new Vector3(0f, 1.65f, -0.1f), Quaternion.identity,
                    StartPage.Home, StartPage.Gate),
                Table(decor), Radio(decor), Panel(decor), Sheet(decor), Terminal(decor), Door(decor),
            };

            Fighter("Guetteur", new Vector3(1.62f, 0f, 3.0f), 222f, WeaponId.Rifle, 0, 0, cam.transform);
            Fighter("Guetteuse", new Vector3(0.62f, 0f, 3.35f), 12f, WeaponId.Sniper, 1, 1, null);
            AssetDatabase.SaveAssets(); // maillages réécrits : sinon la scène rouverte montrerait les anciens
            EditorSceneManager.SaveScene(scene, path);
        }

        static void Sky()
        {
            RenderSettings.skybox = SkyPhotos.Build()[(int)DayPreset.Dusk];
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.42f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.40f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.14f);
            RenderSettings.fog = false; // tout est à portée de main ; la photo du dehors a déjà sa brume
        }

        static MenuStation Station(string name, MenuSurface surface, Pose page, float scale, Vector3 eye, Quaternion look, params StartPage[] pages)
        {
            var root = new GameObject("Poste " + name).transform;
            var p = new GameObject("Page").transform;
            p.SetParent(root, false);
            p.SetPositionAndRotation(page.position, page.rotation);
            p.localScale = Vector3.one * scale;
            var v = new GameObject("Vue").transform;
            v.SetParent(root, false);
            v.SetPositionAndRotation(eye, look);
            return new MenuStation { Pages = pages, Surface = surface, Page = p, View = v };
        }

        /// <summary>Vue de face, à la distance où la page tient dans l'écran.</summary>
        static MenuStation Facing(string name, MenuSurface surface, Pose page, float scale, params StartPage[] pages) =>
            Station(name, surface, page, scale, page.position - page.rotation * Vector3.forward * (1.22f * scale), page.rotation, pages);

        // ---------- Pièce ----------

        static Material[] Stuff => new[]
        {
            Materials.Concrete, Materials.Textured("MenuBrick", "Brick", 1.25f, new Color(0.8f, 0.8f, 0.8f)), Materials.Wood, Materials.Sandbag,
            Materials.Textured("MenuMetal", "PaintedSteel", 1.1f, new Color(0.42f, 0.46f, 0.38f), "Green"), Materials.GunPolymer,
        };

        /// <summary>Pose cette pièce faite dans Blender (tools/blender/planque.py), déjà à sa place dans la scène ; faux : elle n'existe pas.</summary>
        static bool Made(Transform decor, string name, bool shadows = true)
        {
            string path = $"{RangeDecor.MeshDir}/{name}.asset";
            if (!BlenderModels.TryLoad(path, out var mesh, out _)) return false;
            var go = new GameObject(name);
            go.transform.SetParent(decor, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = BlenderModels.LooksOf(mesh, Stuff);
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        static void Walls(Transform decor)
        {
            if (Made(decor, "MenuRuin"))
            {
                Made(decor, "MenuDoor");
                Made(decor, "MenuCrates");
                Made(decor, "MenuProps", shadows: false); // les abat-jour sont autour des lampes
                Lay(decor, "Shotgun", new Vector3(2.2f, 1.04f, 1.5f), Quaternion.Euler(0f, 172f, 90f));
                Lay(decor, "Pistol", new Vector3(-2.2f, 0.52f, 2.1f), Quaternion.Euler(0f, 60f, 90f));
                Made(decor, "MenuHelmet");
                return;
            }
            var k = new MeshKit();
            var random = new System.Random(11);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            float depth = Front - Back, mid = (Front + Back) * 0.5f;
            k.Box(Slab, new Vector3(0f, -0.1f, mid + 0.6f), new Vector3(9f, 0.2f, depth + 1.4f), 0f);
            k.Box(Brick, new Vector3(0f, High * 0.5f, Back - 0.15f), new Vector3(Right - Left + 0.6f, High, 0.3f), 0.01f);
            k.Box(Brick, new Vector3(Left - 0.15f, High * 0.5f, mid), new Vector3(0.3f, High, depth), 0.01f);
            // Porte de tôle derrière le joueur.
            k.Box(Metal, new Vector3(0.9f, 1.02f, Back + 0.03f), new Vector3(0.98f, 2.04f, 0.06f), 0.008f);
            for (int i = 0; i < 3; i++) k.Box(Metal, new Vector3(0.9f, 0.4f + i * 0.62f, Back + 0.07f), new Vector3(0.9f, 0.05f, 0.03f), 0.006f);
            k.Box(Black, new Vector3(1.27f, 1.02f, Back + 0.10f), new Vector3(0.12f, 0.03f, 0.03f), 0.006f);
            // Mur de droite, écroulé vers l'avant ; mur du fond éventré au milieu.
            for (float z = Back; z < Front;)
            {
                float w = R(0.45f, 0.8f), h = Mathf.Clamp(High - Mathf.Max(0f, z - 0.9f) * 0.55f + R(-0.2f, 0.15f), 0.5f, High);
                k.Box(Brick, new Vector3(Right + 0.15f, h * 0.5f, z + w * 0.5f), new Vector3(0.3f, h, w + 0.01f), 0.012f);
                z += w;
            }
            for (float x = Left; x < Right;)
            {
                float w = R(0.4f, 0.7f), gap = Mathf.Abs(x + w * 0.5f - 0.35f);
                float h = gap < 1.5f ? R(0.45f, 0.85f) : Mathf.Min(High, 1.2f + (gap - 1.5f) * 1.9f + R(-0.2f, 0.3f));
                k.Box(Brick, new Vector3(x + w * 0.5f, h * 0.5f, Front), new Vector3(w + 0.01f, h, 0.3f), 0.012f);
                x += w;
            }
            // Dalle du plafond au bord cassé, ferraille qui dépasse, deux poutres.
            for (float x = Left - 0.3f; x < Right + 0.3f;)
            {
                float w = R(0.35f, 0.7f), end = 1.9f + R(-0.35f, 0.35f);
                k.Box(Slab, new Vector3(x + w * 0.5f, High + 0.1f, (Back + end) * 0.5f), new Vector3(w + 0.01f, 0.2f, end - Back), 0.012f);
                k.Cylinder(Black, new Vector3(x + w * 0.4f, High + 0.09f, end - 0.05f), Quaternion.Euler(R(4f, 26f), R(-14f, 14f), 0f), 0.007f, 0f, R(0.2f, 0.55f), 0f, 6);
                x += w;
            }
            foreach (float x in new[] { -1.55f, 1.35f }) k.Box(Wood, new Vector3(x, High - 0.09f, mid), new Vector3(0.16f, 0.18f, depth), 0.01f);
            for (int i = 0; i < 70; i++) // gravats, au pied de la brèche et du mur écroulé
            {
                float s = R(0.04f, 0.2f);
                bool side = i % 3 == 0;
                var at = side ? new Vector3(R(1.95f, 2.65f), s * 0.3f, R(1.6f, 3.7f)) : new Vector3(R(-2.4f, 2.5f), s * 0.3f, R(3.35f, 4.4f));
                k.Box(i % 4 == 0 ? Slab : Brick, at, new Vector3(s * 1.5f, s * 0.8f, s), s * 0.12f, Quaternion.Euler(R(-25f, 25f), R(0f, 180f), R(-25f, 25f)));
            }
            for (int row = 0; row < 4; row++) // sacs de sable
                for (int i = 0; i < 4 - row / 2; i++)
                    k.Box(Bags, new Vector3(-2.35f + i * 0.5f + row % 2 * 0.25f, 0.09f + row * 0.165f, 3.45f), new Vector3(0.52f, 0.18f, 0.30f), 0.075f, Quaternion.Euler(0f, R(-5f, 5f), R(-3f, 3f)));
            Crate(k, new Vector3(2.2f, 0f, 1.55f), 82f); Crate(k, new Vector3(2.22f, 0.52f, 1.55f), 88f);
            Crate(k, new Vector3(-2.2f, 0f, 2.35f), 96f);
            Crate(k, new Vector3(1.62f, 0f, 0.62f), 65f); // sous la radio
            k.Build("Pièce", decor, RangeDecor.MeshDir + "/MenuRuin.asset", Stuff);

            Lay(decor, "Shotgun", new Vector3(2.2f, 1.035f, 1.5f), Quaternion.Euler(0f, 172f, 90f));
            Lay(decor, "Pistol", new Vector3(-2.2f, 0.515f, 2.1f), Quaternion.Euler(0f, 60f, 90f));
            var helmet = new GameObject("Casque").transform;
            helmet.SetParent(decor, false);
            helmet.SetPositionAndRotation(new Vector3(-2.18f, 0.595f, 2.55f), Quaternion.Euler(0f, 120f, 0f));
            helmet.gameObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BodyMeshBuilder.Folder + "/Helmet.asset");
            helmet.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { Materials.Textured("MenuHelmet", "Camo", 0.8f, new Color(0.46f, 0.44f, 0.30f), normalScale: 0.6f), PrefabBuilder.BodyGear };
        }

        static void Crate(MeshKit k, Vector3 at, float turn) => k.At(at, Quaternion.Euler(0f, turn, 0f), () =>
        {
            k.Box(Wood, new Vector3(0f, 0.26f, 0f), new Vector3(1.05f, 0.50f, 0.58f), 0.006f);
            for (int s = -1; s <= 1; s += 2)
                for (int side = -1; side <= 1; side += 2) k.Box(Wood, new Vector3(s * 0.44f, 0.26f, side * 0.297f), new Vector3(0.09f, 0.52f, 0.02f), 0.004f);
        });

        /// <summary>Le dehors : photo d'une rue au crépuscule, prise d'ici, tendue loin derrière la brèche.</summary>
        static void Backdrop(Transform decor)
        {
            const float far = 25f;
            float wide = 2f * far * Mathf.Tan(CinemaStudio.BackdropHalfAngle * Mathf.Deg2Rad);
            var m = Materials.WithShader("MenuBackdrop", "Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CinemaStudio.Backdrop));
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Dehors";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(decor, false);
            q.transform.localPosition = new Vector3(0f, 1.65f, far);
            q.transform.localScale = new Vector3(wide, wide * 0.5f, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Lights()
        {
            var dusk = new GameObject("Couchant").AddComponent<Light>();
            dusk.type = LightType.Directional;
            dusk.transform.rotation = Quaternion.Euler(13f, 205f, 0f); // par la brèche
            dusk.intensity = 1.1f;
            dusk.color = new Color(1f, 0.55f, 0.36f);
            dusk.shadows = LightShadows.Soft;
            RenderSettings.sun = dusk;
            int n = 0;
            void Lamp(Vector3 at, Vector3 to, float angle, float power, float flicker)
            {
                var lamp = new GameObject("Lampe").AddComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at, Vector3.forward));
                lamp.spotAngle = angle;
                lamp.innerSpotAngle = angle * 0.4f;
                lamp.range = 7f;
                lamp.intensity = power;
                lamp.color = new Color(1f, 0.80f, 0.56f);
                var f = lamp.gameObject.AddComponent<LampFlicker>();
                f.Amount = flicker;
                f.Seed = 3f + 7f * n++;
            }
            Lamp(new Vector3(0.05f, 2.45f, 0.62f), new Vector3(0f, 0.9f, 0.75f), 82f, 1.6f, 0.07f);      // au-dessus de la table
            Lamp(new Vector3(0.75f, 2.5f, 1.55f), new Vector3(1.6f, 1.2f, 2.95f), 70f, 5.5f, 0.05f);    // le guetteur
            Lamp(new Vector3(0.2f, 2.4f, -0.1f), new Vector3(1.4f, 1.1f, 0.6f), 62f, 6f, 0.10f);       // la radio
            Lamp(new Vector3(-1.2f, 2.5f, 0.2f), new Vector3(Left, 1.4f, 0.7f), 78f, 4f, 0.06f);      // le tableau
            Lamp(new Vector3(-1.45f, 2.55f, 2.2f), new Vector3(Left, 1.5f, 2.42f), 74f, 1.5f, 0.05f);  // la feuille des touches
            Lamp(new Vector3(0f, 2.5f, -0.9f), new Vector3(0f, 1.35f, Back), 95f, 4f, 0.08f);          // la porte et la liaison

            var volume = new GameObject("PostProcess").AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = RangeLighting.BuildProfile();
        }

        // ---------- Postes ----------

        static MenuStation Table(Transform decor)
        {
            const float scale = 0.62f;
            var page = new Pose(new Vector3(0f, 0.93f, 0.74f), Quaternion.Euler(58f, 0f, 0f));
            var k = new MeshKit();
            k.Box(Wood, new Vector3(0f, 0.67f, 0.78f), new Vector3(1.55f, 0.05f, 0.85f), 0.006f);
            foreach (float x in new[] { -0.7f, 0.7f })
                foreach (float z in new[] { 0.42f, 1.14f }) k.Box(Wood, new Vector3(x, 0.325f, z), new Vector3(0.08f, 0.65f, 0.08f), 0.006f);
            k.At(page.position, page.rotation, () =>
            {
                k.Box(Wood, new Vector3(0f, 0f, 0.021f), new Vector3(1.26f, 0.84f, 0.022f), 0.005f);
                foreach (var at in new[] { new Vector2(-0.52f, 0.36f), new Vector2(0.52f, 0.36f), new Vector2(-0.52f, -0.36f), new Vector2(0.52f, -0.36f) })
                    k.Cylinder(Metal, new Vector3(at.x, at.y, 0f), Quaternion.identity, 0.011f, -0.006f, 0.008f, 0.002f, 12); // punaises
            });
            k.Box(Wood, new Vector3(0f, 0.90f, 1.10f), new Vector3(0.9f, 0.42f, 0.03f), 0.004f); // ce qui la tient penchée
            Made(decor, "MenuTray");
            k.Build("Table", decor, RangeDecor.MeshDir + "/MenuTable.asset", Stuff);
            var paper = Materials.Get("MenuPaper", Color.white, smoothness: 0.08f);
            paper.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CinemaStudio.Paper));
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Carte";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(decor, false);
            q.transform.SetPositionAndRotation(page.position + page.rotation * Vector3.forward * 0.007f, page.rotation);
            q.transform.localScale = new Vector3(1.13f, 0.75f, 1f);
            q.GetComponent<MeshRenderer>().sharedMaterial = paper;
            return Facing("Table", MenuSurface.Paper, page, scale, StartPage.Create);
        }

        static MenuStation Radio(Transform decor)
        {
            const float scale = 0.45f;
            var page = new Pose(new Vector3(1.38f, 0.98f, 0.62f), Quaternion.Euler(0f, 65f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () =>
            {
                k.Box(Metal, new Vector3(0f, -0.02f, 0.172f), new Vector3(0.98f, 0.86f, 0.30f), 0.02f);
                k.Box(Black, new Vector3(0f, 0f, 0.018f), new Vector3(0.79f, 0.50f, 0.012f), 0.002f); // façade, en retrait des boutons du menu : à la même profondeur, les deux clignotent
                foreach (int s in new[] { -1, 1 })
                {
                    k.Box(Black, new Vector3(s * 0.445f, 0.02f, -0.045f), new Vector3(0.022f, 0.36f, 0.022f), 0.006f); // poignées
                    foreach (float y in new[] { -0.15f, 0.19f }) k.Box(Black, new Vector3(s * 0.445f, y, -0.012f), new Vector3(0.022f, 0.022f, 0.08f), 0.004f);
                }
                for (int i = 0; i < 4; i++) k.Cylinder(Black, new Vector3(-0.30f + i * 0.13f, 0.33f, 0f), Quaternion.identity, 0.026f, -0.02f, 0.03f, 0.004f, 20); // boutons
                for (int i = 0; i < 9; i++) k.Box(Black, new Vector3(0.18f + i * 0.026f, 0.33f, 0.021f), new Vector3(0.010f, 0.09f, 0.008f), 0.002f); // haut-parleur
                k.Cylinder(Black, new Vector3(0.40f, 0.40f, 0.2f), Quaternion.Euler(-82f, 0f, 0f), 0.005f, 0f, 1.05f, 0f, 8); // antenne
                for (int i = 0; i < 6; i++) k.Box(Black, new Vector3(-0.35f + i * 0.14f, -0.36f, 0.020f), new Vector3(0.09f, 0.03f, 0.01f), 0.003f);
            });
            k.Build("Radio", decor, RangeDecor.MeshDir + "/MenuRadio.asset", Stuff);
            var sound = new GameObject("Grésillement");
            sound.transform.SetParent(decor, false);
            sound.transform.position = page.position;
            sound.AddComponent<AudioSource>().playOnAwake = false;
            sound.AddComponent<RadioStatic>();
            return Facing("Radio", MenuSurface.Metal, page, scale, StartPage.Join);
        }

        static MenuStation Panel(Transform decor)
        {
            const float scale = 1f;
            var page = new Pose(new Vector3(Left + 0.12f, 1.5f, 0.7f), Quaternion.Euler(0f, -90f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () =>
            {
                k.Box(Metal, new Vector3(0f, 0f, 0.075f), new Vector3(1.86f, 1.22f, 0.11f), 0.012f);
                k.Box(Black, new Vector3(0f, 0f, 0.017f), new Vector3(1.74f, 1.10f, 0.010f), 0.003f);
                foreach (float x in new[] { -0.6f, -0.45f, 0.5f }) k.Cylinder(Black, new Vector3(x, 0.6f, 0.07f), Quaternion.Euler(-90f, 0f, 0f), 0.022f, 0f, 0.85f, 0f, 12); // câbles
                foreach (int s in new[] { -1, 1 }) foreach (int u in new[] { -1, 1 }) k.Cylinder(Black, new Vector3(s * 0.90f, u * 0.58f, 0f), Quaternion.identity, 0.012f, 0.012f, 0.03f, 0.002f, 6);
            });
            k.Build("Tableau", decor, RangeDecor.MeshDir + "/MenuBoard.asset", Stuff);
            return Facing("Tableau", MenuSurface.Metal, page, scale, StartPage.Settings);
        }

        /// <summary>Touches : une feuille punaisée sur une planche, plus loin sur le mur de gauche.</summary>
        static MenuStation Sheet(Transform decor)
        {
            const float scale = 0.7f;
            var page = new Pose(new Vector3(Left + 0.10f, 1.55f, 2.42f), Quaternion.Euler(0f, -90f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () =>
            {
                k.Box(Wood, new Vector3(0f, 0f, 0.045f), new Vector3(1.32f, 0.86f, 0.05f), 0.006f);
                foreach (int s in new[] { -1, 1 }) foreach (int u in new[] { -1, 1 })
                    k.Cylinder(Metal, new Vector3(s * 0.585f, u * 0.365f, 0.005f), Quaternion.identity, 0.011f, -0.006f, 0.008f, 0.002f, 12); // punaises
            });
            k.Build("Planche", decor, RangeDecor.MeshDir + "/MenuSheet.asset", Stuff);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Feuille";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(decor, false);
            q.transform.SetPositionAndRotation(page.position + page.rotation * Vector3.forward * 0.012f, page.rotation);
            q.transform.localScale = new Vector3(1.22f, 0.77f, 1f);
            q.GetComponent<MeshRenderer>().sharedMaterial = Materials.Get("MenuSheet", new Color(0.80f, 0.74f, 0.62f), smoothness: 0.06f);
            return Facing("Feuille", MenuSurface.Paper, page, scale, StartPage.Controls);
        }

        /// <summary>Mise à jour : un poste de liaison au mur du fond.</summary>
        static MenuStation Terminal(Transform decor)
        {
            const float scale = 0.5f;
            var page = new Pose(new Vector3(-0.95f, 1.5f, Back + 0.25f), Quaternion.Euler(0f, 180f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () =>
            {
                k.Box(Metal, new Vector3(0f, -0.04f, 0.14f), new Vector3(1.02f, 0.78f, 0.22f), 0.02f);
                k.Box(Black, new Vector3(0f, 0f, 0.018f), new Vector3(0.88f, 0.56f, 0.020f), 0.006f);
                for (int i = 0; i < 12; i++) k.Box(Black, new Vector3(-0.36f + i * 0.045f, -0.36f, 0.026f), new Vector3(0.030f, 0.030f, 0.014f), 0.004f); // touches
                foreach (float x in new[] { 0.30f, 0.38f }) k.Cylinder(Black, new Vector3(x, -0.36f, 0.02f), Quaternion.identity, 0.022f, -0.01f, 0.02f, 0.003f, 16);
                foreach (float x in new[] { -0.3f, -0.2f, 0.34f }) k.Cylinder(Black, new Vector3(x, 0.34f, 0.16f), Quaternion.Euler(-90f, 0f, 0f), 0.014f, 0f, 1.1f, 0f, 10); // câbles
            });
            k.Build("Liaison", decor, RangeDecor.MeshDir + "/MenuTerminal.asset", Stuff);
            var s = Facing("Liaison", MenuSurface.Metal, page, scale, StartPage.Update);
            s.ScreenOnly = true;
            return s;
        }

        /// <summary>Quitter : la porte.</summary>
        static MenuStation Door(Transform decor)
        {
            const float scale = 0.5f;
            var page = new Pose(new Vector3(0.9f, 1.42f, Back + 0.13f), Quaternion.Euler(0f, 180f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () => k.Box(Black, new Vector3(0f, -0.01f, 0.025f), new Vector3(0.70f, 0.40f, 0.030f), 0.006f));
            k.Build("Écriteau", decor, RangeDecor.MeshDir + "/MenuDoorSign.asset", Stuff);
            var s = Facing("Porte", MenuSurface.Metal, page, scale, StartPage.Quit);
            s.ScreenOnly = true;
            return s;
        }

        // ---------- Combattants, armes ----------

        static void Fighter(string name, Vector3 at, float yaw, WeaponId weapon, int figure, int outfit, Transform glance)
        {
            var bot = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>();
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var f = root.AddComponent<MenuFighter>();
            var visual = Object.Instantiate(bot.Visual.gameObject, root.transform, false);
            visual.name = "Visual";
            f.Visual = visual.transform;
            f.Weapon = bot.WeaponPrefabs[(int)weapon];
            f.Figure = figure;
            f.Outfit = outfit;
            f.Glance = glance;
        }

        /// <summary>Arme posée à plat : seulement son image, sans rien de ce qui la fait marcher.</summary>
        static void Lay(Transform decor, string name, Vector3 on, Quaternion turn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/VRFPS/Prefabs/Weapons/{name}.prefab");
            if (!prefab) return;
            var pose = new GameObject(name).transform;
            pose.SetParent(decor, false);
            pose.rotation = turn;
            Bounds? all = null;
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>();
                if (!r.enabled || !mesh || !mesh.sharedMesh) continue;
                var part = new GameObject(r.name).transform;
                part.SetParent(pose, false);
                var local = prefab.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                part.localPosition = local.GetPosition();
                part.localRotation = local.rotation;
                part.localScale = local.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var copy = part.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                if (all == null) all = copy.bounds;
                else { var b = all.Value; b.Encapsulate(copy.bounds); all = b; }
            }
            if (all == null) return;
            pose.position += on - new Vector3(all.Value.center.x, all.Value.min.y, all.Value.center.z);
        }
    }
}
