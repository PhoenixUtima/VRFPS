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
            Lights();
            Outside(decor);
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
                Table(decor), Radio(decor), Panel(decor), Sheet(decor), Terminal(decor), Door(decor), Television(decor),
            };
            menu.Sheet = Sheet(menu);
            menu.Radio = Object.FindAnyObjectByType<RadioFace>();
            menu.Board = Object.FindAnyObjectByType<BoardFace>();
            menu.Terminal = Object.FindAnyObjectByType<TerminalFace>();
            menu.Television = Object.FindAnyObjectByType<TapeFace>();
            menu.Door = Object.FindAnyObjectByType<DoorFace>();
            menu.Keysheet = new GameObject("Marques de la feuille").AddComponent<KeySheet>();
            menu.Keysheet.transform.SetParent(menu.transform, false);
            menu.Keysheet.Panel = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            Annex(decor, menu);

            // Deux rondes qui ne se croisent pas : lui à droite, elle au milieu de la brèche.
            menu.Filming = SportCamera(decor); // une fois la radio en place
            Fighter("Guetteur", WeaponId.Rifle, 0, 0, cam.transform, new GuardStop(1.12f, 3.0f, 214f, 15f), new GuardStop(1.00f, 2.45f, 200f, 9f), new GuardStop(0.98f, 3.25f, 8f, 10f, 1f));
            Fighter("Guetteuse", WeaponId.Sniper, 1, 2, null, new GuardStop(0.32f, 3.35f, 12f, 12f), new GuardStop(-0.35f, 3.3f, -14f, 9f), new GuardStop(0.10f, 3.35f, 4f, 11f, 1f));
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

        /// <summary>Vue d'un panneau et de la réglette au-dessus : plus loin, un peu plus haut. (choix 23, 25 et 26 : le panneau tient les deux tiers de l'image)</summary>
        static MenuStation Lit(string name, MenuSurface surface, Pose page, float scale, float high, params StartPage[] pages) =>
            Station(name, surface, page, scale, page.position + page.rotation * new Vector3(0f, 0.115f * high, -1.27f * high), page.rotation, pages);

        /// <summary>
        /// Vieille réglette au-dessus d'un panneau (tools/blender/reglettes.py) et sa lumière. size : le panneau ; reach : ce que la lumière couvre autour ;
        /// tube : hauteur au-dessus du panneau, et distance de la page.
        /// </summary>
        static void Neon(Transform decor, string mesh, MenuSurface surface, Pose page, Vector2 size, float length, Vector2 tube, Vector2 reach, float front)
        {
            if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/{mesh}.asset", out var body, out var look)) throw new System.Exception("Modèle absent : " + mesh);
            var lamp = new GameObject(mesh).AddComponent<StripLamp>();
            lamp.transform.SetParent(decor, false);
            lamp.transform.SetPositionAndRotation(page.position, page.rotation);
            lamp.Surface = surface;
            lamp.Seed = 3f + 5f * (int)surface;
            float top = size.y * 0.5f;
            RangeDecor.Place("Réglette", lamp.transform, body, new[] { look }, new Vector3(0f, top, 0f), Quaternion.identity);
            Renderer Piece(PrimitiveType shape, string name, Vector3 at, Quaternion turn, Vector3 scale, Material m)
            {
                var go = GameObject.CreatePrimitive(shape);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(lamp.transform, false);
                go.transform.localPosition = at;
                go.transform.localRotation = turn;
                go.transform.localScale = scale;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            // Le tube, contre le dos de la tôle, qui s'ouvre vers le bas et le mur.
            var white = Materials.WithShader("NeonTube", "Universal Render Pipeline/Unlit");
            var at = new Vector3(0f, top + tube.x - 0.030f, -tube.y + 0.012f);
            lamp.Tube = Piece(PrimitiveType.Cylinder, "Tube", at, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.026f, length * 0.5f - 0.05f, 0.026f), white);
            var veil = Materials.WithShader("Neon" + surface, "VRFPS/StripLight");
            var cover = new Vector2(size.x + reach.x * 2f, size.y + reach.y * 2f);
            veil.SetVector("_Size", cover);
            veil.SetVector("_Tube", new Vector4(length * 0.5f - 0.05f, at.y, tube.y));
            // Le tableau est noir : il lui faut plus de lumière qu'au papier.
            veil.SetFloat("_Gain", surface == MenuSurface.Board ? 1.7f : surface == MenuSurface.Map ? 1.0f : 1.15f);
            veil.SetFloat("_Low", surface == MenuSurface.Board ? 1.25f : 0.78f);
            lamp.Veil = Piece(PrimitiveType.Quad, "Lumière", new Vector3(0f, 0f, -front), Quaternion.identity, new Vector3(cover.x, cover.y, 1f), veil);
        }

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

        // ---------- Dehors ----------

        static OutsideView[] Views()
        {
            var skies = SkyPhotos.Build();
            OutsideView View(int i, Color sun, float power, Vector3 turn, Color up, Color around, Color down, float saturation = 1f, float exposure = 1f, float rain = 0f, bool fights = false)
            {
                var v = CinemaStudio.Outside[i];
                var sky = skies[(int)v.Hour];
                return new OutsideView
                {
                    Name = v.Name, Photo = AssetDatabase.LoadAssetAtPath<Texture2D>(CinemaStudio.Backdrop(v.Name)), Sky = (Texture2D)sky.GetTexture("_MainTex"),
                    SkySet = new Vector4(sky.GetFloat("_Exposure") * exposure, sky.GetFloat("_Rotation"), v.Grey ? 1.5f : sky.GetFloat("_Max"), saturation),
                    Sun = sun, SunPower = power, SunTurn = Quaternion.Euler(turn), AmbientSky = up, AmbientEquator = around, AmbientGround = down, Rain = rain, Fights = fights,
                };
            }
            return new[]
            {
                View(0, new Color(1f, 0.55f, 0.36f), 1.1f, new Vector3(13f, 205f), new Color(0.40f, 0.42f, 0.60f), new Color(0.50f, 0.40f, 0.38f), new Color(0.18f, 0.15f, 0.14f), fights: true),
                View(1, new Color(1f, 0.76f, 0.60f), 1.0f, new Vector3(11f, 158f), new Color(0.42f, 0.48f, 0.62f), new Color(0.52f, 0.46f, 0.46f), new Color(0.20f, 0.18f, 0.17f)),
                View(2, new Color(1f, 0.90f, 0.76f), 1.8f, new Vector3(34f, 198f), new Color(0.58f, 0.66f, 0.78f), new Color(0.56f, 0.54f, 0.50f), new Color(0.27f, 0.25f, 0.21f)),
                View(3, new Color(0.80f, 0.85f, 0.90f), 0.55f, new Vector3(58f, 190f), new Color(0.50f, 0.54f, 0.58f), new Color(0.45f, 0.47f, 0.48f), new Color(0.21f, 0.21f, 0.21f), 0.05f, 0.75f, 1f),
                View(4, new Color(0.56f, 0.68f, 1f), 0.45f, new Vector3(36f, 206f), new Color(0.15f, 0.19f, 0.31f), new Color(0.14f, 0.15f, 0.21f), new Color(0.06f, 0.06f, 0.07f), fights: true),
            };
        }

        /// <summary>Le dehors : photos de rues prises d'ici, tendues loin derrière la brèche ; leur ciel, leur soleil, la pluie et les oiseaux.</summary>
        static void Outside(Transform decor)
        {
            const float far = 25f;
            float wide = 2f * far * Mathf.Tan(CinemaStudio.BackdropHalfAngle * Mathf.Deg2Rad);
            var outside = new GameObject("Dehors").AddComponent<MenuOutside>();
            outside.transform.SetParent(decor, false);
            outside.Views = Views();
            var m = Materials.WithShader("MenuBackdrop", "VRFPS/MenuOutside");
            m.SetTexture("_From", outside.Views[0].Photo);
            m.SetTexture("_To", outside.Views[1].Photo);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Photo";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(outside.transform, false);
            q.transform.localPosition = new Vector3(0f, 1.65f, far);
            q.transform.localScale = new Vector3(wide, wide * 0.5f, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outside.Photo = r;
            outside.SkyMaterial = Materials.WithShader("MenuSky", "VRFPS/MenuSky");
            outside.Sun = RenderSettings.sun;
            outside.Rain = Rain(outside.transform);
            outside.Birds = Birds(outside.transform);
        }

        /// <summary>Pluie derrière la brèche seulement : des traits fins, qui tombent un peu en biais.</summary>
        static ParticleSystem Rain(Transform parent)
        {
            var go = new GameObject("Pluie");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(0f, 7.5f, 9.4f), Quaternion.Euler(94f, 0f, 0f));
            var p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main;
            main.startLifetime = 0.95f;
            main.startSpeed = 9.5f;
            main.startSize = 0.011f;
            main.startColor = new Color(0.78f, 0.84f, 0.92f, 0.30f);
            main.maxParticles = 1100;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            var e = p.emission;
            e.rateOverTime = 900f;
            var s = p.shape;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(15f, 9.5f, 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1f;
            var m = Materials.WithShader("MenuRain", "Universal Render Pipeline/Particles/Unlit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        static Transform[] Birds(Transform parent)
        {
            var wing = new Mesh { name = "MenuWing", vertices = new[] { Vector3.zero, new Vector3(0f, 0f, 0.09f), new Vector3(0.24f, 0f, 0.02f), new Vector3(0.12f, 0.01f, 0.09f) }, triangles = new[] { 0, 1, 3, 0, 3, 2, 0, 3, 1, 0, 2, 3 } };
            wing.RecalculateNormals();
            wing.RecalculateBounds();
            string path = RangeDecor.MeshDir + "/MenuWing.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(wing, path);
            var dark = Materials.WithShader("MenuBird", "Universal Render Pipeline/Unlit");
            dark.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.042f));
            var all = new Transform[7];
            for (int i = 0; i < all.Length; i++)
            {
                all[i] = new GameObject("Oiseau" + i).transform;
                all[i].SetParent(parent, false);
                all[i].rotation = Quaternion.Euler(0f, 90f, 0f);
                for (int w = 0; w < 2; w++)
                {
                    var part = new GameObject(w == 0 ? "Aile droite" : "Aile gauche");
                    part.transform.SetParent(all[i], false);
                    part.transform.localScale = new Vector3(w == 0 ? 1f : -1f, 1f, 1f);
                    part.AddComponent<MeshFilter>().sharedMesh = wing;
                    var r = part.AddComponent<MeshRenderer>();
                    r.sharedMaterial = dark;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                all[i].gameObject.SetActive(false);
            }
            return all;
        }

        // ---------- Caméra sport ----------

        /// <summary>Le dessus de ce qu'il y a là dans la pièce.</summary>
        static Vector3 Rest(Transform decor, float x, float z)
        {
            var added = new System.Collections.Generic.List<Collider>();
            foreach (var m in decor.GetComponentsInChildren<MeshFilter>()) if (m.sharedMesh && m.sharedMesh.name.StartsWith("Menu")) { var c = m.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = m.sharedMesh; added.Add(c); }
            Physics.SyncTransforms();
            float top = 0f;
            foreach (var hit in Physics.RaycastAll(new Vector3(x, 2.3f, z), Vector3.down, 2.3f)) top = Mathf.Max(top, hit.point.y);
            foreach (var c in added) Object.DestroyImmediate(c);
            Debug.Log($"[VRFPS] dessus en {x} {z} : {top:0.00}");
            return new Vector3(x, top, z);
        }

        static MenuCamera SportCamera(Transform decor)
        {
            var root = new GameObject("Caméra sport").AddComponent<MenuCamera>();
            root.transform.SetParent(decor, false);
            var foot = new MeshKit();
            foot.Box(Black, new Vector3(0f, 0.003f, 0f), new Vector3(0.046f, 0.006f, 0.046f), 0.002f); // socle collé
            foot.Cylinder(Black, new Vector3(0f, 0.012f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.007f, -0.009f, 0.009f, 0.001f, 14); // articulation
            foot.Box(Black, new Vector3(0f, 0.022f, 0f), new Vector3(0.007f, 0.026f, 0.012f), 0.002f);
            foot.Build("Pied", root.transform, RangeDecor.MeshDir + "/MenuCameraFoot.asset", Stuff);
            var body = new GameObject("Boîtier").transform;
            body.SetParent(root.transform, false);
            body.localPosition = new Vector3(0f, 0.055f, 0f);
            var k = new MeshKit();
            k.Box(Black, Vector3.zero, new Vector3(0.071f, 0.051f, 0.032f), 0.006f);
            k.Box(Metal, new Vector3(0.016f, 0.007f, 0.018f), new Vector3(0.031f, 0.031f, 0.008f), 0.004f); // cadre de l'objectif
            k.Cylinder(Black, new Vector3(0.016f, 0.007f, 0.018f), Quaternion.identity, 0.0125f, 0f, 0.0065f, 0.0015f, 28);
            k.Box(Black, new Vector3(-0.018f, 0.004f, 0.0165f), new Vector3(0.026f, 0.030f, 0.002f), 0.0008f); // petit écran de devant
            k.Box(Metal, new Vector3(-0.010f, 0.027f, 0f), new Vector3(0.015f, 0.004f, 0.010f), 0.0015f); // déclencheur
            k.Build("Coque", body, RangeDecor.MeshDir + "/MenuCameraBody.asset", Stuff);
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "Voyant";
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(body, false);
            lamp.transform.localPosition = new Vector3(-0.028f, 0.018f, 0.0165f);
            lamp.transform.localScale = new Vector3(0.0055f, 0.0055f, 0.003f);
            root.Lamp = lamp.GetComponent<Renderer>();
            root.Lamp.sharedMaterial = Materials.WithShader("MenuCameraLamp", "Universal Render Pipeline/Unlit");
            root.Lamp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.Body = body;
            root.ScreenMaterial = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            var room = new Vector3(0.2f, 1.2f, 1.9f);
            root.Spots = new[]
            {
                new MenuCamera.Spot { At = new Vector3(1.35f, 2.72f, 1.75f), LookAt = new Vector3(0.75f, 1.1f, 3.6f), Hanging = true }, // poutre de droite
                new MenuCamera.Spot { At = Rest(decor, 2.75f, 2.75f), LookAt = new Vector3(0.2f, 0.9f, 1.5f) },                       // mur écroulé de droite
                new MenuCamera.Spot { At = Rest(decor, 1.41f, 0.96f), LookAt = new Vector3(0.4f, 1.25f, 3.2f) },                     // dessus de la radio
            };
            root.Put(0);
            return root;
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
            Prints(decor, page, scale);
            Neon(decor, "NeonTable", MenuSurface.Map, page, new Vector2(1.26f, 0.84f), 1.24f, new Vector2(0.075f, 0.200f), new Vector2(0.30f, 0.30f), 0.020f);
            return Lit("Table", MenuSurface.Map, page, scale, 0.84f, StartPage.Create);
        }

        /// <summary>Photos des cartes, chacune tenue par une punaise : le papier rebique vers le bas (planche faite par tools/menu_carte.py).</summary>
        static void Prints(Transform decor, Pose page, float scale)
        {
            const int cols = 12, rows = 8;
            var paper = Materials.Get("MenuPrints", Color.white, smoothness: 0.34f);
            paper.SetTexture("_BaseMap", MenuImage("PhotosCartes"));
            paper.SetFloat("_AlphaClip", 1f);
            paper.SetFloat("_Cutoff", 0.5f);
            paper.EnableKeyword("_ALPHATEST_ON");
            paper.SetFloat("_Cull", 0f);
            paper.doubleSidedGI = true;
            var k = new MeshKit();
            var pins = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                var center = StartMenuModel.PhotoAt(i) * scale;
                var size = StartMenuModel.PrintSize * scale;
                var turn = Quaternion.Euler(0f, 0f, new[] { -1.4f, 0.9f, -0.5f, 1.1f, -1.2f, 1.6f }[i]);
                float left = new[] { 1.1f, 0.7f, 1.0f, 0.5f, 0.9f, 0.6f }[i], right = new[] { 0.6f, 1.0f, 0.8f, 1.1f, 0.6f, 1.15f }[i];
                Vector3 At(float u, float v) // u, v : de 0 à 1, v vers le bas
                {
                    float side = u * 2f - 1f, corner = side < 0f ? left : right;
                    float lift = 0.0007f + 0.0016f * v * v + 0.0034f * corner * Mathf.Pow(Mathf.Abs(side), 2.4f) * v * v + 0.0006f * side * side;
                    var p = turn * new Vector3(side * size.x / 2f, (0.5f - v) * size.y, 0f);
                    return page.position + page.rotation * new Vector3(center.x + p.x, center.y + p.y, 0.0068f - lift);
                }
                var grid = new int[(cols + 1) * (rows + 1)];
                for (int y = 0; y <= rows; y++)
                    for (int x = 0; x <= cols; x++)
                    {
                        float u = x / (float)cols, v = y / (float)rows, e = 0.02f;
                        var n = Vector3.Cross(At(u + e, v) - At(u - e, v), At(u, v - e) - At(u, v + e)).normalized;
                        if (Vector3.Dot(n, page.rotation * Vector3.back) < 0f) n = -n;
                        grid[y * (cols + 1) + x] = k.V(At(u, v), n, new Vector2((i % 3 + u) / 3f, 1f - (i / 3 + v) / 2f));
                    }
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        int a = y * (cols + 1) + x;
                        k.Quad(0, grid[a], grid[a + 1], grid[a + cols + 2], grid[a + cols + 1]);
                    }
                pins.Add(At(0.5f, 0.07f) + page.rotation * Vector3.back * 0.0004f);
            }
            k.Build("Photos des cartes", decor, RangeDecor.MeshDir + "/MenuPrints.asset", new[] { paper });
            if (!BlenderModels.TryLoad(RangeDecor.MeshDir + "/MenuPin.asset", out var pin, out var look)) throw new System.Exception("Modèle absent : MenuPin");
            for (int i = 0; i < pins.Count; i++) RangeDecor.Place("Punaise" + i, decor, pin, new[] { look }, pins[i], page.rotation * Quaternion.Euler(4f * (i % 3 - 1), 3f * (i % 2 * 2 - 1), 0f));
        }

        static Texture2D MenuImage(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTextures.Dir}/Menu/{name}.png");

        /// <summary>Ce qui se dessine sur la carte quand sa page est ouverte ; l'outil du tampon y attend, caché.</summary>
        static MapSheet Sheet(StartMenu menu)
        {
            var sheet = new GameObject("Feuille de carte").AddComponent<MapSheet>();
            sheet.transform.SetParent(menu.transform, false);
            sheet.Panel = menu.PanelMaterial;
            sheet.Inks = new[] { MenuImage("EncreGarde"), MenuImage("EncreVeilleurs") };
            sheet.DustLook = AssetDatabase.LoadAssetAtPath<Material>("Assets/VRFPS/Prefabs/Fx/Materials/FxAmbientDust.mat");
            if (!BlenderModels.TryLoad(RangeDecor.MeshDir + "/MenuStamp.asset", out var tool, out var look)) throw new System.Exception("Modèle absent : MenuStamp");
            sheet.Stamp = RangeDecor.Place("Tampon", sheet.transform, tool, new[] { look }, Vector3.zero, Quaternion.identity, 1f / 0.62f).transform; // dessiné en mètres
            sheet.Stamp.gameObject.SetActive(false);
            return sheet;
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
            Face(decor, page);
            return Facing("Radio", MenuSurface.Radio, page, scale, StartPage.Join);
        }

        /// <summary>Touches, lettres, lampes et vitre de l'afficheur, dans les creux de la façade (tools/blender/poste.py et planque.py).</summary>
        static void Face(Transform decor, Pose page)
        {
            Mesh Model(string name, out Material look)
            {
                if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/{name}.asset", out var m, out look)) throw new System.Exception("Modèle absent : " + name);
                return m;
            }
            var face = new GameObject("Façade de la radio").AddComponent<RadioFace>();
            face.transform.SetParent(decor, false);
            face.transform.SetPositionAndRotation(page.position, page.rotation);
            face.Light = Materials.WithShader("ShopSegments", "VRFPS/Segments");

            // Toutes les touches en un seul maillage : une seule chose à dessiner, et chacune s'enfonce quand même (RadioFace.Move).
            var kinds = new[] { Model("RadioKey", out var plastic), Model("RadioErase", out _), Model("RadioWide", out _), Model("RadioWide", out _), Model("RadioJoin", out _) };
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            face.First = new int[RadioKeys.Count + 1];
            for (int key = 0; key < RadioKeys.Count; key++)
            {
                var m = kinds[Mathf.Max(0, key - RadioKeys.Erase + 1)];
                Vector3 at = RadioKeys.CenterOf(key) * RadioFace.Scale;
                at.z = RadioFace.Plate;
                int from = face.First[key] = verts.Count;
                foreach (var v in m.vertices) verts.Add(at + v);
                normals.AddRange(m.normals); tangents.AddRange(m.tangents); uvs.AddRange(m.uv);
                foreach (int t in m.GetTriangles(0)) tris.Add(from + t);
            }
            face.First[RadioKeys.Count] = verts.Count;
            var keys = new Mesh { name = "RadioKeys" };
            keys.SetVertices(verts); keys.SetNormals(normals); keys.SetTangents(tangents); keys.SetUVs(0, uvs); keys.SetTriangles(tris, 0);
            face.Keys = Part("Touches", face.transform, keys, plastic);

            // Lettres : un morceau de la planche de tools/menu_radio.py par touche.
            const float left = 305f, top = 320f, wide = 2048f / 2.2f, high = 1024f / 2.2f;
            var paint = Painted("RadioLetters", MenuImage("LettresRadio"));
            verts.Clear(); uvs.Clear(); tris.Clear(); normals.Clear(); tangents.Clear();
            for (int key = 0; key < RadioKeys.Count; key++)
            {
                var r = RadioKeys.Pixels(key);
                r = new Rect(r.x + 9f, r.y + 9f, r.width - 18f, r.height - 18f);
                int from = verts.Count;
                foreach (var p in new[] { new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax) })
                {
                    Vector3 at = RadioKeys.Point(p.x, p.y) * RadioFace.Scale;
                    at.z = RadioFace.Top + 0.0002f; // au ras du bord : plus bas, le creux de la touche mangerait le haut des mots
                    verts.Add(at); normals.Add(Vector3.back); tangents.Add(new Vector4(1f, 0f, 0f, -1f));
                    uvs.Add(new Vector2((p.x - left) / wide, 1f - (p.y - top) / high));
                }
                foreach (int t in new[] { 0, 1, 2, 0, 2, 3 }) tris.Add(from + t);
            }
            var letters = new Mesh { name = "RadioLetters" };
            letters.SetVertices(verts); letters.SetNormals(normals); letters.SetTangents(tangents); letters.SetUVs(0, uvs); letters.SetTriangles(tris, 0);
            face.Legends = Part("Lettres", face.transform, letters, paint);

            var lamp = Model("RadioLamp", out var parts);
            var k = new MeshKit();
            const float u = RadioFace.Unit;
            for (int i = 0; i < RadioFace.Lamps; i++)
            {
                var foot = RadioFace.LampAt(i);
                RangeDecor.Place("Lampe" + i, face.transform, lamp, new[] { parts }, foot, Quaternion.identity, 1f);
                var glass = new List<Vector2> { new Vector2(0.35f * u, 0.262f * u) };
                for (int j = 0; j <= 9; j++) { float a = j * Mathf.PI / 18f; glass.Add(new Vector2((1.56f - 0.25f + 0.25f * Mathf.Sin(a)) * u, 0.262f * Mathf.Cos(a) * u)); }
                k.At(foot, Quaternion.identity, () => k.Lathe(0, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), glass, 28, 60f));
            }
            k.Build("Verre des lampes", face.transform, RangeDecor.MeshDir + "/RadioGlass.asset", new[] { CityAssets.ClearGlass("RadioGlass", new Color(0.80f, 0.86f, 0.90f, 0.07f)) }, false);

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.name = "Vitre de l'afficheur";
            screen.transform.SetParent(face.transform, false);
            Vector3 mid = RadioKeys.Point(516f + 272f, 134f + 83f) * RadioFace.Scale;
            screen.transform.localPosition = new Vector3(mid.x, mid.y, 0.0340f);
            screen.transform.localScale = new Vector3(544f, 166f, 1f) * RadioFace.Pixel;
            screen.GetComponent<MeshRenderer>().sharedMaterial = Materials.Get("RadioScreen", new Color(0.012f, 0.010f, 0.009f), smoothness: 0.86f);
        }

        static MeshFilter Part(string name, Transform parent, Mesh mesh, Material look)
        {
            string path = $"{RangeDecor.MeshDir}/{mesh.name}.asset";
            var known = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (known) { EditorUtility.CopySerialized(mesh, known); Object.DestroyImmediate(mesh); mesh = known; } else AssetDatabase.CreateAsset(mesh, path);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<MeshFilter>();
            f.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            return f;
        }

        /// <summary>Peinture posée sur un objet : l'image s'y voit par sa transparence, éclairée comme lui.</summary>
        internal static Material Painted(string name, Texture2D image)
        {
            var m = CityAssets.ClearGlass(name, Color.white);
            m.SetTexture("_BaseMap", image);
            m.SetTexture("_MainTex", image);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureScale("_MainTex", Vector2.one);
            m.SetFloat("_Smoothness", 0.35f);
            // Sans reflets : ils se verraient sur tout le rectangle, même là où il n'y a pas de peinture.
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetFloat("_AlphaClip", 1f); // et rien du tout hors de la peinture
            m.SetFloat("_Cutoff", 0.05f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_QueueOffset", -10f);
            m.renderQueue = 2990;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Objet vivant d'une page, exactement à la place de cette page.</summary>
        static T On<T>(string name, Transform decor, Pose page, float scale) where T : Component
        {
            var t = new GameObject(name).transform;
            t.SetParent(decor, false);
            t.SetPositionAndRotation(page.position, page.rotation);
            t.localScale = Vector3.one * scale;
            return t.gameObject.AddComponent<T>();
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
            var face = new GameObject("Façade du tableau").AddComponent<BoardFace>();
            face.transform.SetParent(decor, false);
            face.transform.SetPositionAndRotation(page.position, page.rotation);
            Mesh Model(string name)
            {
                if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/Board{name}.asset", out var m, out var look)) throw new System.Exception("Modèle absent : Board" + name);
                face.Look = look;
                return m;
            }
            (face.Label, face.Choice, face.Duo, face.Big, face.Led) = (Model("Plate"), Model("Choice"), Model("Duo"), Model("Big"), Model("Led"));
            (face.Base, face.Lever, face.Knob, face.Slot, face.Screen) = (Model("Base"), Model("Lever"), Model("Knob"), Model("Slot"), Model("Screen"));
            // Tôle peinte, unie : la texture commune du coffret y faisait des taches sous la lampe.
            var steel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(steel.GetComponent<Collider>());
            steel.name = "Tôle";
            steel.transform.SetParent(face.transform, false);
            steel.transform.localPosition = new Vector3(0f, 0f, BoardFace.Plate - 0.0002f);
            steel.transform.localScale = new Vector3(1.748f, 1.108f, 1f);
            steel.GetComponent<MeshRenderer>().sharedMaterial = Materials.Textured("BoardSteel", "PaintedSteel", 0.9f, new Color(0.13f, 0.125f, 0.115f), "White", 0.5f, 0.55f);
            face.Letters = Painted("BoardLetters", MenuImage("LettresTableau"));
            face.Light = Materials.WithShader("ShopSegments", "VRFPS/Segments");
            Neon(decor, "NeonBoard", MenuSurface.Board, page, new Vector2(1.86f, 1.22f), 1.80f, new Vector2(0.085f, 0.180f), new Vector2(0.60f, 0.55f), 0.055f);
            return Lit("Tableau", MenuSurface.Board, page, scale, 1.22f, StartPage.Settings);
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
            Neon(decor, "NeonSheet", MenuSurface.Keys, page, new Vector2(1.32f, 0.86f), 1.28f, new Vector2(0.085f, 0.200f), new Vector2(0.45f, 0.45f), 0.022f);
            return Lit("Feuille", MenuSurface.Keys, page, scale, 0.86f, StartPage.Controls);
        }

        /// <summary>Mise à jour : un poste de liaison au mur du fond.</summary>
        static MenuStation Terminal(Transform decor)
        {
            const float scale = 0.5f;
            var page = new Pose(new Vector3(-0.36f, 1.5f, Back + 0.25f), Quaternion.Euler(0f, 180f, 0f));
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
            var face = On<TerminalFace>("Écran du poste", decor, page, scale);
            face.Light = Materials.WithShader("ShopSegments", "VRFPS/Segments");
            face.Panel = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            var s = Facing("Liaison", MenuSurface.Terminal, page, scale, StartPage.Update);
            s.ScreenOnly = true;
            return s;
        }

        /// <summary>Télévision sur son meuble, au fond à droite de la table : les parties filmées par les caméras de surveillance.</summary>
        static MenuStation Television(Transform decor)
        {
            var turn = Quaternion.Euler(0f, 245f, 0f);
            var at = new Vector3(2.39f, 0f, 2.90f);
            foreach (var part in new[] { "Television", "Television_objet0", "Television_objet1" }) // le meuble, et ce qui est posé dessus
            {
                if (!BlenderModels.TryLoad($"Assets/VRFPS/Meshes/Furniture/{part}.asset", out var mesh, out _)) throw new System.Exception("Modèle absent : " + part);
                RangeDecor.Place(part, decor, mesh, new[] { BlenderModels.Coat("Meuble_Television", "") }, at, turn);
            }
            // Dalle : 1,066 × 0,59 m, à 0,873 m du sol, face à 21,35 cm devant le mur (tools/blender/meubles.py).
            const float scale = 1.066f / (TapePage.Wide * TapePage.Pixel);
            var page = new Pose(at + turn * new Vector3(0f, 0.873f, 0.2195f), turn * Quaternion.Euler(0f, 180f, 0f));
            var face = On<TapeFace>("Écran de la télévision", decor, page, scale);
            face.Panel = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            return Station("Télévision", MenuSurface.Television, page, scale, page.position - page.rotation * Vector3.forward * 0.73f + Vector3.down * 0.05f, page.rotation, StartPage.Tapes);
        }

        /// <summary>Quitter : la porte.</summary>
        static MenuStation Door(Transform decor)
        {
            const float scale = 0.5f;
            var page = new Pose(new Vector3(0.9f, 1.42f, Back + 0.13f), Quaternion.Euler(0f, 180f, 0f));
            var k = new MeshKit();
            k.At(page.position, page.rotation, () => k.Box(Black, new Vector3(0f, -0.01f, 0.025f), new Vector3(0.70f, 0.40f, 0.030f), 0.006f));
            k.Build("Écriteau", decor, RangeDecor.MeshDir + "/MenuDoorSign.asset", Stuff);
            var face = On<DoorFace>("Pochoir de la porte", decor, page, scale);
            face.Light = Materials.WithShader("ShopSegments", "VRFPS/Segments");
            face.Letters = Painted("DoorLetters", MenuImage("LettresPorte"));
            var s = Facing("Porte", MenuSurface.Door, page, scale, StartPage.Quit);
            s.ScreenOnly = true;
            return s;
        }

        // ---------- Magasin ----------

        /// <summary>
        /// La pièce du magasin, derrière la planque (tools/blender/annexe.py, mêmes cotes) : au fond, de gauche à droite en entrant, la glace, l'établi
        /// et le comptoir. Trois places du menu, une seule grande page chacune : ses boutons sont tout en bas de l'image.
        /// </summary>
        static void Annex(Transform decor, StartMenu menu)
        {
            const float far = -6.10f, near = -2.60f, glace = 3.90f, line = -1.45f, table = -4.45f;
            var shop = new GameObject("Magasin").AddComponent<VRFPS.Shop.HomeShop>();
            shop.transform.SetParent(decor, false);
            var room = shop.Room = new GameObject("Pièce du magasin");
            room.transform.SetParent(shop.transform, false);
            void Piece(string name, Transform on, params Material[] mats)
            {
                if (!BlenderModels.TryLoad($"{RangeDecor.MeshDir}/{name}.asset", out var mesh, out var look)) throw new System.Exception("Modèle absent : " + name);
                RangeDecor.Place(name, on, mesh, mats.Length > 0 ? mats : new[] { look }, Vector3.zero, Quaternion.identity);
            }
            Piece("MenuAnnex", room.transform, ShopBuilder.Stuff);
            Piece("MenuAnnexGoods", room.transform);
            // La porte reste avec la planque : elle ferme l'ouverture quand la pièce n'est pas là.
            shop.Door = new GameObject("Porte").transform;
            shop.Door.SetParent(shop.transform, false);
            shop.Door.position = new Vector3(-2.0f, 0f, near - 0.05f);
            Piece("MenuAnnexDoor", shop.Door);
            Transform Spot(string name) { var t = new GameObject(name).transform; t.SetParent(room.transform, false); return t; }
            shop.TableModel = ShopBuilder.CounterModel();
            shop.BenchModel = ShopBuilder.BenchModel();
            shop.TablePlace = Spot("Plateau");
            ShopBuilder.Lean(shop.TablePlace, new Vector3(table, 1.005f, far + 0.36f), Vector3.back);
            shop.BenchPlace = Spot("Chaine");
            ShopBuilder.Stand(shop.BenchPlace, new Vector3(line, 0f, far + 0.60f), Vector3.back);
            var glass = new Vector2(1.2f, 2.05f);
            shop.Mirror = ShopBuilder.Glass(room.transform, new Vector3(glace, 1.14f, far + 0.045f), Vector3.back, glass);
            shop.Rack = WardrobeBuilder.Build(room.transform, new Vector3(2.45f, 0f, far), Quaternion.identity);
            shop.Standing = Spot("Devant la glace");
            shop.Standing.localPosition = new Vector3(glace + 0.42f, 0f, far + 1.35f); // vu au milieu de la glace depuis la place du menu
            shop.Standing.localRotation = Quaternion.Euler(0f, 180f, 0f);
            shop.Body = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>().Visual.gameObject;
            ShopBuilder.WorkLamps(room.transform, shop.TablePlace, shop.BenchPlace);
            foreach (float x in new[] { glace, line, table })
            {
                var l = new GameObject("Lampe").AddComponent<Light>();
                l.transform.SetParent(room.transform, false);
                l.transform.localPosition = new Vector3(x, 2.35f, x == glace ? -5.35f : -4.45f); // devant la glace : entre elle et le joueur
                l.type = LightType.Point;
                l.range = 5.5f;
                l.intensity = x == glace ? 1.9f : 1.3f; // la peinture se juge ici : rien de brûlé ; les deux postes ont leur lampe de travail
                l.color = ShopBuilder.White;
                l.shadows = LightShadows.None;
            }

            // Vue droit sur l'objet, un peu plus haut dans l'image que son milieu : les boutons tiennent dessous.
            MenuStation Place(string name, StartPage page, Vector3 middle, Quaternion look, float high)
            {
                const float half = 0.57735f; // tangente du demi-champ (30°)
                float ahead = page == StartPage.Mirror ? 0.55f : 0.80f;
                float away = high / (2f * half * 0.89f);
                var eye = middle - look * new Vector3(0f, high * 0.055f, away);
                var s = Station(name, MenuSurface.Metal, new Pose(eye + look * Vector3.forward * ahead, look), 2f * half * ahead / 1.06f, eye, look, page);
                s.Shop = true;
                return s;
            }
            var all = new List<MenuStation>(menu.Stations)
            {
                Place("Glace", StartPage.Mirror, new Vector3(3.05f, 1.16f, far), Quaternion.Euler(0f, 180f, 0f), 2.24f), // la glace et la penderie, côte à côte
                Place("Etabli", StartPage.Bench, shop.BenchPlace.position, shop.BenchPlace.rotation, 0.90f),
                Place("Comptoir", StartPage.Counter, shop.TablePlace.position, Quaternion.Euler(44f, 180f, 0f), 1.02f),
            };
            menu.Stations = all.ToArray();
            menu.Annex = shop;
            menu.Way = new Transform[3];
            var way = new[] { new Vector3(-1.45f, 0f, -1.35f), new Vector3(-1.55f, 0f, -2.45f), new Vector3(-1.55f, 0f, -3.55f) };
            for (int i = 0; i < way.Length; i++)
            {
                menu.Way[i] = new GameObject("Passage" + i).transform;
                menu.Way[i].SetParent(shop.transform, false);
                menu.Way[i].position = way[i];
            }
        }

        // ---------- Combattants, armes ----------

        static void Fighter(string name, WeaponId weapon, int figure, int outfit, Transform glance, params GuardStop[] round)
        {
            var bot = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>();
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(new Vector3(round[0].At.x, 0f, round[0].At.y), Quaternion.Euler(0f, round[0].Yaw, 0f));
            var f = root.AddComponent<MenuFighter>();
            var visual = Object.Instantiate(bot.Visual.gameObject, root.transform, false);
            visual.name = "Visual";
            f.Visual = visual.transform;
            f.Weapon = bot.WeaponPrefabs[(int)weapon];
            f.Figure = figure;
            f.Camp = Camps.Veilleurs;
            f.Outfit = outfit;
            f.Round = round;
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
