using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Range;
using TMPro;
using Unity.Netcode.Components;
using VRFPS.Core;
using VRFPS.UI;

namespace VRFPS.EditorTools
{
    /// <summary>Génère la scène du stand de tir. Batch : -executeMethod VRFPS.EditorTools.SceneBuilder.BuildAll</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/VRFPS/Scenes/Range.unity", MenuPath = "Assets/VRFPS/Scenes/Menu.unity";

        public static void BuildAll()
        {
            SoundBankBuilder.Build();
            PrefabBuilder.BuildAll();
            BuildMenu();
            BuildRange(); // en dernier : reste ouverte
            Debug.Log("[VRFPS] scène OK");
        }

        public static void BuildRange()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RangeLighting.Build(); // ciel, soleil, ambiance, brouillard, reflets, post-traitement
            RangeDecor.Build();    // sol, merlons, pas de tir couvert, arbres, collines

            BuildLanes();
            FxBuilder.PlaceAmbientDust(); // poussière dans le soleil sous l'auvent
            AddNightDimmers(); // avant le casque : seuls les textes du stand baissent la nuit
            BuildRig();
            BuildSessionSettings();
            CityAssets.Place();
            var match = new GameObject("MatchDirector");
            match.AddComponent<NetworkObject>();
            match.AddComponent<VRFPS.Combat.MatchDirector>();
            var loot = new GameObject("LootDirector");
            loot.AddComponent<NetworkObject>();
            loot.AddComponent<VRFPS.Urban.LootDirector>();
            BuildNetwork();

            new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // Les objets réseau placés dans la scène ont besoin d'un identifiant calculé une fois la scène enregistrée.
            foreach (var no in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                PrefabBuilder.StampHash(no);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // Le menu en premier : c'est lui que le jeu ouvre.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MenuPath, true), new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>Scène de démarrage. Le stand ne se charge qu'une fois la partie choisie.</summary>
        public static void BuildMenu() => HideoutBuilder.Build(MenuPath);

        /// <summary>
        /// Textes du stand (TextMeshPro, non éclairés) : ils baissent avec l'obscurité (TimeOfDay) au lieu de briller
        /// dans le noir. Écran de score et inscriptions des établis, sous les plafonniers, gardent un peu plus.
        /// </summary>
        static void AddNightDimmers()
        {
            foreach (var t in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var d = t.gameObject.AddComponent<NightDimmer>();
                d.NightScale = t.name.StartsWith("Sign RESET") ? 0.6f // peint sur le bois clair sous le plafonnier : garder du contraste
                    : t.name == "Label" || t.name.StartsWith("Sign MUNITIONS") ? 0.45f
                    : t.name.StartsWith("Lane ") ? 0.35f
                    : 0.5f; // panneaux de distance : texte sombre, simple accord avec le panneau
            }
        }

        internal static PlayerInputs BuildRig()
        {
            var rig = new GameObject("XR Rig");
            rig.transform.position = RigSpawn; // poste des 200 m, derrière l'établi, à côté du râtelier
            var cc = rig.AddComponent<CharacterController>();
            cc.radius = 0.25f;
            cc.height = 1.7f;
            cc.center = new Vector3(0f, 0.85f, 0f);

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rig.transform, false);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.01f;
            RangeLighting.SetupCamera(cam);
            camGo.AddComponent<AudioListener>();
            Track(camGo, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");

            var left = Hand(offset.transform, "LeftHand", "{LeftHand}");
            var right = Hand(offset.transform, "RightHand", "{RightHand}");

            var origin = rig.AddComponent<XROrigin>();
            origin.Origin = rig;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = cam;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 1.6f;

            var inputs = rig.AddComponent<PlayerInputs>();
            inputs.Head = camGo.transform;
            inputs.LeftHand = left;
            inputs.RightHand = right;

            var loco = rig.AddComponent<RigLocomotion>();
            loco.Inputs = inputs;
            loco.Head = camGo.transform;
            return inputs;
        }

        static Transform Hand(Transform parent, string name, string usage)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Track(go, $"<XRController>{usage}/devicePosition", $"<XRController>{usage}/deviceRotation",
                $"<XRController>{usage}/trackingState");
            return go.transform;
        }

        static void Track(GameObject go, string pos, string rot, string state)
        {
            var t = go.AddComponent<TrackedPoseDriver>();
            t.positionInput = new InputActionProperty(new InputAction(go.name + " Position", binding: pos, expectedControlType: "Vector3"));
            t.rotationInput = new InputActionProperty(new InputAction(go.name + " Rotation", binding: rot, expectedControlType: "Quaternion"));
            t.trackingStateInput = new InputActionProperty(new InputAction(go.name + " Tracking", binding: state, expectedControlType: "Integer"));
        }

        // ---------- Stand de tir ----------

        public const float LaneWidth = SpawnSpots.LaneWidth;
        /// <summary>Apparition du joueur : poste central, à côté de son râtelier (R2).</summary>
        /// <summary>Seul coin équipement (râtelier et casier) : le poste des 200 m (demande utilisateur 2026-12-09).</summary>
        public const int EquipmentLane = 4;
        /// <summary>Apparition : derrière l'établi du poste des 200 m, entre son râtelier et son casier.</summary>
        public static readonly Vector3 RigSpawn = new Vector3((EquipmentLane - 2) * LaneWidth + 0.4f, 0f, -1.0f);

        static void BuildLanes()
        {
            var root = new GameObject("Range").transform;

            // Ligne de tir peinte sur la dalle (z = 0) ; établis, auvent et marquages : voir RangeDecor.
            var line = MeshObject(root, "FiringLine", Box("FiringLine", new Vector3(LaneWidth * 5f, 0.003f, 0.08f), 0f),
                Materials.PaintWhite, new Vector3(0f, RangeDecor.PadTop + 0.0015f, 0f));
            line.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RangeDecor.MarkStatic(line);

            // Séparateurs de couloirs : voiles de béton préfabriqués coiffés d'un profilé (même encombrement qu'avant).
            var divider = DividerMesh();
            var dividerMats = new[] { Materials.Concrete, Materials.SteelGreen };
            for (int i = 0; i <= 5; i++)
            {
                float x = (i - 2.5f) * LaneWidth;
                var go = RangeDecor.Place("Divider", root, divider, dividerMats, new Vector3(x, 0f, 3f), Quaternion.identity);
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.8f, 0f);
                box.size = new Vector3(0.08f, 1.6f, 5f);
                RangeDecor.MarkStatic(go);
            }

            // Cibles fixes : un couloir par distance, de gauche à droite.
            for (int i = 0; i < RangeRules.Distances.Length; i++)
            {
                float d = RangeRules.Distances[i];
                float x = (i - 2) * LaneWidth;
                BuildTarget(root, $"Target_{d:0}m", new Vector3(x, 0f, d), d, false);
            }
            // Cibles mobiles : juste derrière les distances 25 et 50 m, en travers du couloir central.
            BuildTarget(root, "Target_25m_moving", new Vector3(0f, 0f, 28f), 25f, true);
            BuildTarget(root, "Target_50m_moving", new Vector3(0f, 0f, 53f), 50f, true);
            BuildNightLights(root);

            BuildScoreboard(root);
            BuildResetButton(root);
            BuildAmmoCrates(root);
            BuildRacks(root);
            BuildLocker(root, "OpticLocker", OpticLocker.Sights, 2, CityShelter.Locker, "POINT ROUGE", "HOLO", "LUNETTE ×4", "LUNETTE ×8", "VISION NOCT.", "THERMIQUE");
            BuildLocker(root, "AccessoryLocker", OpticLocker.Accessories, 1, CityShelter.Accessories, "SILENCIEUX", "LAMPE", "LASER");
            BuildMagazineRack(root);
            BuildLobby(root);
            ShopBuilder.Build(root);
        }

        /// <summary>
        /// Salle de préparation d'une partie (<see cref="LobbyBoard"/>) : un grand écran sur un portique, au-dessus des cibles, et la
        /// tablette que chaque machine pose sur l'établi de son joueur. Éteints quand on s'entraîne seul.
        /// </summary>
        static void BuildLobby(Transform parent)
        {
            var root = new GameObject("Lobby").transform;
            root.SetParent(parent, false);
            var board = root.gameObject.AddComponent<LobbyBoard>();
            board.Panel = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            var mats = new[] { Materials.SteelGreen, Materials.GunPolymer };

            var wall = new GameObject("GrandEcran").transform;
            wall.SetParent(root, false);
            wall.localPosition = new Vector3(1.2f, 3.8f, 8.6f); // poteaux entre deux couloirs, haut sous le bord de l'auvent
            float w = LobbyBoard.WallSize.x, h = LobbyBoard.WallSize.y, x = w * 0.5f + 0.16f, foot = -3.8f;
            var k = new MeshKit();
            k.Box(1, new Vector3(0f, 0f, 0.07f), new Vector3(w + 0.1f, h + 0.1f, 0.12f), 0.02f);                                   // caisson
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(0, new Vector3(0f, s * (h * 0.5f + 0.06f), 0.06f), new Vector3(w + 0.24f, 0.1f, 0.2f), 0.012f);           // cadre
                k.Box(0, new Vector3(s * (w * 0.5f + 0.06f), 0f, 0.06f), new Vector3(0.1f, h + 0.22f, 0.2f), 0.012f);
                k.Box(0, new Vector3(s * x, (foot + h * 0.5f) * 0.5f, 0.22f), new Vector3(0.16f, h * 0.5f - foot, 0.16f), 0.012f); // poteaux
                k.Box(0, new Vector3(s * x, foot + 0.02f, 0.22f), new Vector3(0.42f, 0.04f, 0.42f), 0.008f);
                k.Box(0, new Vector3(s * x, foot + 1.35f, 0.62f), new Vector3(0.08f, 3.1f, 0.08f), 0.008f, Quaternion.Euler(-16f, 0f, 0f)); // jambe de force
            }
            foreach (float y in new[] { -0.6f, 0.6f }) k.Box(0, new Vector3(0f, y, 0.2f), new Vector3(w + 0.3f, 0.12f, 0.12f), 0.01f); // traverses
            k.Build("Portique", wall, $"{RangeDecor.MeshDir}/LobbyWall.asset", mats);
            foreach (int s in new[] { -1, 1 })
            {
                var post = wall.gameObject.AddComponent<BoxCollider>();
                post.center = new Vector3(s * x, foot * 0.5f, 0.22f);
                post.size = new Vector3(0.18f, -foot, 0.18f);
            }
            board.Wall = wall.gameObject;

            var desk = new GameObject("Tablette").transform;
            desk.SetParent(root, false);
            desk.localPosition = RigSpawn + new Vector3(-0.50f, 1.146f, 1.24f);
            float dw = LobbyBoard.DeskSize.x, dh = LobbyBoard.DeskSize.y;
            k = new MeshKit();
            k.Box(1, new Vector3(0f, 0f, 0.024f), new Vector3(dw + 0.06f, dh + 0.05f, 0.036f), 0.012f);
            foreach (int s in new[] { -1, 1 }) k.Box(0, new Vector3(s * 0.2f, -0.08f, 0.11f), new Vector3(0.012f, 0.28f, 0.008f), 0.003f, Quaternion.Euler(-32f, 0f, 0f)); // béquille
            k.Build("Boitier", desk, $"{RangeDecor.MeshDir}/LobbyDesk.asset", mats);
            board.Desk = desk.gameObject;
            board.MapPhotos = CinemaStudio.MapPhotos();
            board.ArmPhotos = CinemaStudio.ArmPhotos();
        }

        /// <summary>
        /// Le casier de viseurs du coin équipement, derrière le joueur à son apparition, ouvert vers lui (R3) : meuble bas,
        /// huit cases (deux colonnes, quatre rangées) (planches, cloisons, fond), le nom du viseur sous chaque case.
        /// </summary>
        static void BuildLocker(Transform parent, string name, Optic[] holds, int columns, Vector3 at, params string[] names)
        {
            var go = Furniture(parent, name, at);
            var locker = go.AddComponent<OpticLocker>();
            locker.Holds = holds;
            locker.Columns = columns;
            int rows = locker.Rows;
            float w = locker.Width, d = OpticLocker.Depth, low = OpticLocker.LowerShelf, row = OpticLocker.RowHeight;
            float top = low + rows * row, back = d * 0.5f - 0.01f, zc = 0.05f; // cases ouvertes vers −z local, fond en +z
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, low * 0.5f, zc), new Vector3(w, low, d), 0.006f);                                  // meuble bas
            k.Box(0, new Vector3(0f, (low + top) * 0.5f, zc + back), new Vector3(w, top - low, 0.02f), 0.002f);           // fond
            k.Box(2, new Vector3(0f, (low + top) * 0.5f, zc + back - 0.0115f), new Vector3(w - 0.04f, top - low - 0.004f, 0.003f), 0f);     // doublure claire
            k.Box(2, new Vector3(0f, low + 0.0015f, zc), new Vector3(w - 0.04f, 0.003f, d - 0.03f), 0f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(0, new Vector3(sx * (w * 0.5f - 0.01f), (low + top) * 0.5f, zc), new Vector3(0.02f, top - low, d), 0.002f); // côtés
            k.Box(0, new Vector3(0f, top + 0.015f, zc), new Vector3(w + 0.02f, 0.03f, d + 0.02f), 0.004f);               // dessus
            for (int r = 1; r < rows; r++)
            {
                k.Box(2, new Vector3(0f, low + r * row, zc), new Vector3(w - 0.04f, 0.02f, d - 0.02f), 0.002f);
                k.Box(1, new Vector3(0f, low + r * row, zc - d * 0.5f + 0.004f), new Vector3(w - 0.04f, 0.022f, 0.011f), 0.001f); // bandeau sombre des étiquettes
            }            // planches
            for (int c = 1; c < columns; c++)
            {
                float x = (c - columns * 0.5f) * OpticLocker.SlotSpacing;
                k.Box(1, new Vector3(x, (low + top) * 0.5f, zc), new Vector3(0.015f, top - low, d - 0.02f), 0.002f);     // cloisons
            }
            {
                k.Build("Frame", go.transform, $"{RangeDecor.MeshDir}/{name}.asset", new[] { Materials.SteelGreen, Materials.GunMetal, Materials.SteelPale });
                var body = go.AddComponent<BoxCollider>();
                body.center = new Vector3(0f, low * 0.5f, zc);
                body.size = new Vector3(w, low, d);
                for (int r = 1; r < rows; r++)
                {
                    var shelf = go.AddComponent<BoxCollider>();
                    shelf.center = new Vector3(0f, low + r * row, zc);
                    shelf.size = new Vector3(w, 0.02f, d);
                }
                var rear = go.AddComponent<BoxCollider>();
                rear.center = new Vector3(0f, (low + top) * 0.5f + 0.015f, zc + back);
                rear.size = new Vector3(w, top - low + 0.03f, 0.03f);
                locker.CreateSlots();
                for (int s = 0; s < locker.Slots.Length && s < names.Length; s++)
                {
                    var local = locker.Slots[s].localPosition;
                    Sign(go.transform, names[s], new Vector3(local.x, local.y - 0.02f, zc - d * 0.5f - 0.003f), 0.02f, true);
                    var sign = go.transform.Find("Sign " + names[s]);
                    sign.localRotation = Quaternion.identity; // sur la tranche de la planche, vers le tireur
                    sign.GetComponent<TextMeshPro>().rectTransform.sizeDelta = new Vector2(0.45f, 0.03f);
                }
                // Pas statique : en ville, il suit son joueur.
            }
        }

        /// <summary>Meuble du coin équipement, à cette place par rapport au joueur, tourné vers lui. Pas statique : en ville, il suit son joueur.</summary>
        static GameObject Furniture(Transform parent, string name, Vector3 at)
        {
            var player = new Vector3(RigSpawn.x, 0f, RigSpawn.z);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(player + at, Quaternion.LookRotation(at));
            return go;
        }

        /// <summary>Étiquette à plat sur une face tournée vers le joueur.</summary>
        static void Label(Transform on, string text, Vector3 at, float width, float size = 0.02f)
        {
            Sign(on, text, at, size, true);
            var sign = on.Find("Sign " + text);
            sign.localRotation = Quaternion.identity;
            sign.GetComponent<TextMeshPro>().rectTransform.sizeDelta = new Vector2(width, size * 1.6f);
        }

        /// <summary>
        /// Le râtelier du coin équipement, debout derrière la ligne de tir à droite du poste des 200 m (R2) : meuble bas, tapis de caoutchouc où posent
        /// les crosses, panneau, et une fourche qui tient chaque canon ; nom de l'arme devant sa crosse.
        /// </summary>
        static void BuildRacks(Transform parent)
        {
            const float front = -0.10f, panelZ = 0.24f, shelf = WeaponRack.Shelf, top = 1.80f;
            float width = WeaponRack.Width, depth = panelZ + 0.03f - front, zc = (panelZ + 0.03f + front) * 0.5f;
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.04f, zc + 0.015f), new Vector3(width - 0.04f, 0.08f, depth - 0.05f), 0.004f);                 // plinthe
            k.Box(0, new Vector3(0f, (0.08f + shelf - 0.03f) * 0.5f, zc), new Vector3(width, shelf - 0.11f, depth), 0.006f);         // meuble bas
            k.Box(1, new Vector3(0f, shelf - 0.020f, zc - 0.004f), new Vector3(width + 0.02f, 0.022f, depth + 0.012f), 0.004f);      // tablette
            k.Box(2, new Vector3(0f, shelf - 0.0045f, zc), new Vector3(width - 0.05f, 0.009f, depth - 0.05f), 0.002f);              // tapis
            for (int c = 0; c < 3; c++) // portes du meuble : jeu, poignée
            {
                float x = (c - 1) * width / 3f;
                k.Box(0, new Vector3(x, 0.30f, front - 0.006f), new Vector3(width / 3f - 0.02f, 0.34f, 0.014f), 0.004f);
                k.Box(1, new Vector3(x + width / 6f - 0.05f, 0.36f, front - 0.020f), new Vector3(0.014f, 0.11f, 0.014f), 0.003f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(0, new Vector3(sx * (width * 0.5f - 0.02f), (shelf + top) * 0.5f, panelZ), new Vector3(0.04f, top - shelf, 0.06f), 0.004f); // montants
            k.Box(3, new Vector3(0f, (shelf + top) * 0.5f, panelZ + 0.012f), new Vector3(width - 0.05f, top - shelf, 0.016f), 0.002f);              // panneau
            k.Box(1, new Vector3(0f, top + 0.012f, panelZ), new Vector3(width + 0.01f, 0.024f, 0.075f), 0.004f);                                    // coiffe
            int n = System.Enum.GetValues(typeof(WeaponId)).Length;
            for (int i = 0; i < n; i++)
            {
                var w = (WeaponId)i;
                var grip = WeaponRack.GripOf(w);
                // Fourche : hauteur au-dessus de la poignée, demi-écart des doigts (ce qu'ils tiennent : garde-main, canon ou glissière).
                var (up, half) = w switch
                {
                    WeaponId.Pistol => (0.12f, 0.022f),
                    WeaponId.Smg => (0.19f, 0.029f),
                    WeaponId.Carbine => (0.18f, 0.032f),
                    WeaponId.Shotgun => (0.60f, 0.024f),
                    _ => (0.30f, 0.032f),
                };
                float tip = w == WeaponId.Pistol ? 0.035f : 0.045f;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float x = grip.x + sx * (half + 0.005f);
                    k.Box(1, new Vector3(x, grip.y + up, (panelZ + tip) * 0.5f), new Vector3(0.008f, 0.016f, panelZ - tip), 0.002f);
                    k.Box(2, new Vector3(x - sx * 0.0045f, grip.y + up, tip + 0.03f), new Vector3(0.004f, 0.020f, 0.055f), 0.001f);
                }
                k.Box(1, new Vector3(grip.x, grip.y + up, panelZ - 0.002f), new Vector3(half * 2f + 0.05f, 0.05f, 0.010f), 0.002f);
                if (w != WeaponId.Pistol) continue; // sa tablette à lui
                k.Box(1, new Vector3(grip.x, grip.y - 0.066f, (0.015f + panelZ) * 0.5f), new Vector3(0.10f, 0.008f, panelZ - 0.015f), 0.002f);
                k.Box(2, new Vector3(grip.x, grip.y - 0.0605f, (0.02f + panelZ) * 0.5f), new Vector3(0.09f, 0.003f, panelZ - 0.03f), 0.001f);
            }
            var tag = WeaponRack.GripOf(WeaponId.Pistol) + new Vector3(0f, 0.22f, panelZ + 0.002f);
            k.Box(1, tag + new Vector3(0f, 0f, 0.0035f), new Vector3(0.16f, 0.032f, 0.006f), 0.001f);
            var go = Furniture(parent, "WeaponRack", CityShelter.Rack);
            k.Build("Frame", go.transform, $"{RangeDecor.MeshDir}/WeaponRack.asset", new[] { Materials.SteelGreen, Materials.GunMetal, Materials.GunRubber, Materials.SteelPale });
            var low = go.AddComponent<BoxCollider>();
            low.center = new Vector3(0f, shelf * 0.5f, zc);
            low.size = new Vector3(width, shelf, depth);
            var back = go.AddComponent<BoxCollider>();
            back.center = new Vector3(0f, (shelf + top) * 0.5f, panelZ + 0.01f);
            back.size = new Vector3(width, top - shelf, 0.06f);
            var rack = go.AddComponent<WeaponRack>();
            rack.CreateSlots();
            foreach (var (w, name) in new[] { (WeaponId.Smg, "MITRAILLETTE"), (WeaponId.Carbine, "CARABINE"), (WeaponId.Rifle, "FUSIL"), (WeaponId.Dmr, "SEMI-AUTO"), (WeaponId.Shotgun, "POMPE"), (WeaponId.Sniper, "PRÉCISION") })
                Label(go.transform, name, new Vector3(WeaponRack.GripOf(w).x, shelf - 0.020f, front - 0.0125f), WeaponRack.SlotSpacing);
            Label(go.transform, "PISTOLET", tag, WeaponRack.SlotSpacing);
        }

        /// <summary>
        /// Râteliers à chargeurs, un par sorte : plateau incliné, dossier, joues, étiquette, et ses chargeurs alignés (un seul maillage par râtelier),
        /// sur un pied commun.
        /// </summary>
        static void BuildMagazineRack(Transform parent)
        {
            var go = Furniture(parent, "MagazineRack", CityShelter.Magazines);
            const float wide = MagazineRack.Pitch - 0.03f, deep = 0.15f, backZ = 0.075f;
            float span = MagazineRack.Columns * MagazineRack.Pitch, top = MagazineRack.LowerTray + (MagazineRack.Rows - 1) * MagazineRack.RowHeight + 0.27f;
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.025f, backZ + 0.02f), new Vector3(span, 0.05f, 0.40f), 0.006f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(0, new Vector3(sx * MagazineRack.Pitch * 0.5f, top * 0.5f, backZ + 0.035f), new Vector3(0.05f, top, 0.04f), 0.004f);
            for (int r = 0; r < MagazineRack.Rows; r++)
                k.Box(1, new Vector3(0f, MagazineRack.LowerTray + r * MagazineRack.RowHeight + 0.14f, backZ + 0.012f), new Vector3(span - 0.04f, 0.035f, 0.012f), 0.002f);
            var names = new Dictionary<AmmoType, string>
            {
                [AmmoType.Pistol9] = "PISTOLET", [AmmoType.Smg9] = "MITRAILLETTE", [AmmoType.Sniper308] = "PRÉCISION",
                [AmmoType.Rifle556] = "FUSIL", [AmmoType.RifleShort] = "FUSIL COURT", [AmmoType.RifleDrum] = "TAMBOUR",
            };
            var lean = Quaternion.Euler(8f, 0f, 0f); // chargeurs appuyés au dossier
            for (int i = 0; i < MagazineRack.Types.Length; i++)
            {
                var type = MagazineRack.Types[i];
                var tray = MagazineRack.TrayOf(i);
                k.Box(0, tray + new Vector3(0f, -0.009f, 0f), new Vector3(wide, 0.012f, deep), 0.002f);                                         // plateau
                k.Box(2, tray + new Vector3(0f, -0.0015f, 0f), new Vector3(wide - 0.02f, 0.003f, deep - 0.02f), 0.001f);                        // tapis
                k.Box(3, tray + new Vector3(0f, 0.115f, backZ), new Vector3(wide, 0.26f, 0.008f), 0.002f);                                      // dossier
                k.Box(0, tray + new Vector3(0f, 0.004f, -deep * 0.5f), new Vector3(wide, 0.042f, 0.007f), 0.002f);                              // rebord
                for (int sx = -1; sx <= 1; sx += 2)
                    k.Box(0, tray + new Vector3(sx * (wide * 0.5f - 0.003f), 0.025f, 0f), new Vector3(0.006f, 0.08f, deep), 0.002f);            // joues
                Label(go.transform, $"{names[type]} · {WeaponCatalog.MagazineCapacity(type)}", tray + new Vector3(0f, 0.004f, -deep * 0.5f - 0.0042f), wide, 0.018f);

                // Chargeurs côte à côte, balles vers le joueur.
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponPrefabBuilder.AmmoPrefabDir}/Magazine_{type}.prefab");
                var row = new GameObject("Rangée");
                var box = MagBounds(prefab);
                float step = box.size.z + 0.016f;
                Mesh brass = null;
                int count = Mathf.Clamp(Mathf.FloorToInt((wide - 0.03f) / step), 1, 5);
                for (int m = 0; m < count; m++)
                {
                    var one = Object.Instantiate(prefab, row.transform);
                    foreach (var round in one.GetComponent<VRFPS.Weapons.MagazineView>().TopRounds) // cartouche simplifiée : un étui, une pointe
                    {
                        var f = round.GetComponentInChildren<MeshFilter>();
                        if (m == 0 && !brass)
                        {
                            var b = f.sharedMesh.bounds;
                            float r = Mathf.Min(b.extents.x, b.extents.y), z0 = b.min.z, z1 = b.max.z, neck = Mathf.Lerp(z0, z1, 0.68f);
                            var c = new MeshKit();
                            c.Lathe(0, new Vector3(b.center.x, b.center.y, 0f), new[] { new Vector2(z0, 0f), new Vector2(z0, r), new Vector2(neck, r), new Vector2(neck, r * 0.8f), new Vector2(Mathf.Lerp(neck, z1, 0.6f), r * 0.6f), new Vector2(z1, 0f) }, 10);
                            brass = c.ToMesh("Cartouche");
                        }
                        f.sharedMesh = brass;
                        var paint = f.GetComponent<MeshRenderer>();
                        paint.sharedMaterials = new[] { paint.sharedMaterials[0] };
                    }
                    one.transform.localRotation = lean * Quaternion.Euler(0f, 90f, 0f);
                    one.transform.localPosition = new Vector3((m - (count - 1) * 0.5f) * step, 0f, 0f) - lean * new Vector3(0f, box.min.y, 0f) + new Vector3(0f, box.extents.x * Mathf.Sin(8f * Mathf.Deg2Rad), -0.004f);
                }
                var (mesh, mats) = Merge(row, $"Magazines_{type}");
                Object.DestroyImmediate(row);
                Object.DestroyImmediate(brass);
                RangeDecor.Place("Magazines " + type, go.transform, mesh, mats, tray, Quaternion.identity);
            }
            k.Build("Frame", go.transform, $"{RangeDecor.MeshDir}/MagazineRack.asset", new[] { Materials.SteelGreen, Materials.GunMetal, Materials.GunRubber, Materials.SteelPale });
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, top * 0.5f, backZ + 0.02f);
            col.size = new Vector3(span, top, 0.06f);
            go.AddComponent<MagazineRack>().CreateSlots();
        }

        static Bounds MagBounds(GameObject prefab)
        {
            Bounds? all = null;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var m = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                    if (all is Bounds a) { a.Encapsulate(p); all = a; } else all = new Bounds(p, Vector3.zero);
                }
            }
            return all ?? default;
        }

        /// <summary>Tous les maillages sous cet objet réunis en un seul (une partie par matière), enregistré avec ceux du stand.</summary>
        static (Mesh mesh, Material[] mats) Merge(GameObject root, string name)
        {
            var by = new Dictionary<Material, List<CombineInstance>>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var mats = f.GetComponent<MeshRenderer>().sharedMaterials;
                for (int s = 0; s < f.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!by.TryGetValue(mats[s], out var list)) by[mats[s]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = root.transform.worldToLocalMatrix * f.transform.localToWorldMatrix });
                }
            }
            var parts = new List<CombineInstance>();
            foreach (var list in by.Values)
            {
                var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                part.CombineMeshes(list.ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = part });
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), false, false);
            foreach (var p in parts) Object.DestroyImmediate(p.mesh);
            return (MeshKit.Save(mesh, $"{RangeDecor.MeshDir}/{name}.asset"), new List<Material>(by.Keys).ToArray());
        }

        /// <summary>
        /// Projecteurs de nuit (RangeLighting) : un plafonnier sous l'auvent au-dessus de chaque établi (décalé des
        /// chevrons), une lampe devant chaque cible. Allumés par TimeOfDay le soir et la nuit.
        /// </summary>
        static void BuildNightLights(Transform root)
        {
            const float z = 0.2f;
            var benches = new Vector3[RangeRules.Distances.Length];
            for (int i = 0; i < benches.Length; i++)
                benches[i] = new Vector3((i - 2) * LaneWidth + 0.6f, RangeDecor.RoofY(z) - 0.13f, z);
            var targets = new List<(string, Vector3, bool)>();
            foreach (var t in root.GetComponentsInChildren<Target>())
                targets.Add((t.name, t.transform.position, (bool)t.GetComponent<MovingTarget>()));
            RangeLighting.BuildFloodlights(root, benches, targets.ToArray());
            RangeDecor.MarkStatic(root.Find("LampHousings").gameObject);
        }

        // ---------- Maillages du stand (partagés, enregistrés dans Meshes/Range) ----------

        static Mesh Box(string name, Vector3 size, float c)
        {
            var k = new MeshKit();
            k.Box(0, Vector3.zero, size, c);
            return Save(k, name);
        }

        static Mesh Save(MeshKit k, string name) => MeshKit.Save(k.ToMesh(name), $"{RangeDecor.MeshDir}/{name}.asset");

        static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos) =>
            RangeDecor.Place(name, parent, mesh, new[] { mat }, localPos, Quaternion.identity);

        /// <summary>Séparateur : voile 0,08 x 1,6 x 5 m (origine au pied, au centre), coiffe métallique.</summary>
        static Mesh DividerMesh()
        {
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.78f, 0f), new Vector3(0.08f, 1.56f, 5f), 0.008f);
            k.Box(1, new Vector3(0f, 1.575f, 0f), new Vector3(0.1f, 0.05f, 5.02f), 0.004f);
            k.Box(1, new Vector3(0f, 0.04f, 0f), new Vector3(0.14f, 0.08f, 5.02f), 0.006f);
            return Save(k, "Divider");
        }

        /// <summary>Pied de cible : platine lestée, montant, axe de basculement à y = 1 m.</summary>
        static Mesh TargetStandMesh()
        {
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.03f, 0.05f), new Vector3(0.7f, 0.06f, 0.45f), 0.008f);
            k.Box(0, new Vector3(0f, 0.5f, 0.05f), new Vector3(0.06f, 0.94f, 0.06f), 0.004f);
            k.Box(0, new Vector3(0f, 0.2f, 0.16f), new Vector3(0.04f, 0.04f, 0.32f), 0.003f, Quaternion.Euler(-40f, 0f, 0f));
            k.Box(0, new Vector3(0f, 0.97f, 0.03f), new Vector3(0.36f, 0.05f, 0.08f), 0.004f);
            k.Cylinder(0, new Vector3(-0.2f, 1f, 0.03f), Quaternion.Euler(0f, 90f, 0f), 0.014f, 0f, 0.4f, 0.002f, 10);
            return Save(k, "TargetStand");
        }

        /// <summary>Plaque d'acier 0,6 x 0,8 x 0,03 m (repère : bas de plaque, centre), pattes de charnière.</summary>
        static Mesh TargetPlateMesh()
        {
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.03f), 0.006f);
            foreach (float x in new[] { -0.12f, 0.12f })
                k.Box(0, new Vector3(x, 0.02f, 0.03f), new Vector3(0.05f, 0.06f, 0.03f), 0.003f);
            return Save(k, "TargetPlate");
        }

        static Mesh BullMesh()
        {
            var k = new MeshKit();
            k.Cylinder(0, Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 0.11f, -0.001f, 0.001f, 0f, 32);
            return Save(k, "TargetBull");
        }

        static void BuildTarget(Transform parent, string name, Vector3 pos, float distance, bool moving)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<NetworkObject>();
            var target = go.AddComponent<Target>();
            target.Distance = distance;
            if (moving)
            {
                var nt = go.AddComponent<NetworkTransform>();
                nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = false;
                nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
                nt.Interpolate = true;
                go.AddComponent<MovingTarget>();
            }

            MeshObject(go.transform, "Post", TargetStandMesh(), Materials.SteelGreen, Vector3.zero);
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1f, 0f);
            target.Pivot = pivot;
            // Plaque acier peinte en blanc (collider : la plaque seule), mouche orange devant.
            var plate = MeshObject(pivot, "Plate", TargetPlateMesh(), Materials.SteelWhite, Vector3.zero);
            var box = plate.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.4f, 0f);
            box.size = new Vector3(0.6f, 0.8f, 0.03f);
            MeshObject(pivot, "Bull", BullMesh(), Materials.SteelOrange, new Vector3(0f, 0.45f, -0.017f));
        }

        static void BuildScoreboard(Transform parent)
        {
            var go = new GameObject("Scoreboard");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-0.85f, 1.25f, 0.6f);
            go.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            go.AddComponent<NetworkObject>();
            var board = go.AddComponent<Scoreboard>();

            // Panneau sombre dans un cadre métallique, sur un pied posé sur l'établi (plateau à y = 0,9).
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0f, 0.022f), new Vector3(0.7f, 0.35f, 0.012f), 0.002f);
            k.Box(1, new Vector3(0f, 0.19f, 0.024f), new Vector3(0.76f, 0.03f, 0.04f), 0.006f);
            k.Box(1, new Vector3(0f, -0.19f, 0.024f), new Vector3(0.76f, 0.03f, 0.04f), 0.006f);
            k.Box(1, new Vector3(-0.365f, 0f, 0.024f), new Vector3(0.03f, 0.35f, 0.04f), 0.006f);
            k.Box(1, new Vector3(0.365f, 0f, 0.024f), new Vector3(0.03f, 0.35f, 0.04f), 0.006f);
            k.Box(1, new Vector3(0f, 0f, 0.034f), new Vector3(0.7f, 0.35f, 0.008f), 0.002f);
            k.Box(1, new Vector3(0f, -0.27f, 0.05f), new Vector3(0.04f, 0.18f, 0.03f), 0.004f);
            k.Box(1, new Vector3(0f, -0.343f, 0.07f), new Vector3(0.22f, 0.014f, 0.16f), 0.003f);
            k.Build("Panel", go.transform, $"{RangeDecor.MeshDir}/Scoreboard.asset",
                new[] { Materials.Get("PanelDark", new Color(0.05f, 0.06f, 0.07f), smoothness: 0.6f), Materials.SteelGreen });

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var tmp = textGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(0.64f, 0.3f);
            tmp.fontSize = 1f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.96f, 0.66f, 0.28f);
            tmp.text = "SCORE  0";
            board.Label = tmp;
            BuildScreenMenuButton(go.transform);
        }

        /// <summary>
        /// L'écran des scores se vise au canon (laser) ; son bouton « Menu », en bas à droite, ouvre la tablette quand
        /// on tire dessus (la balle ne part pas).
        /// </summary>
        static void BuildScreenMenuButton(Transform board)
        {
            var screen = board.gameObject.AddComponent<VRFPS.UI.PointerScreen>();
            screen.Size = new Vector2(0.7f, 0.35f);
            var go = new GameObject("MenuButton");
            go.transform.SetParent(board, false);
            go.transform.localPosition = new Vector3(0.26f, -0.13f, -0.004f);
            var button = go.AddComponent<VRFPS.UI.ScreenButton>();
            button.Size = new Vector2(0.13f, 0.06f);
            button.Action = VRFPS.UI.ScreenAction.OpenMenu;
            // Le menu s'affiche à la place du score : score et bouton s'effacent tant qu'il est ouvert.
            screen.HideWhenMenu = new[] { board.GetComponent<Scoreboard>().Label.gameObject, go };

            var mat = Materials.WithShader("ScreenButton", "VRFPS/Panel");
            mat.SetColor("_Color", VRFPS.UI.PanelKit.Selected);
            mat.SetColor("_EdgeColor", VRFPS.UI.PanelKit.Accent);
            mat.SetFloat("_Edge", 0.08f);
            mat.SetFloat("_EdgeGlow", 0.35f);
            EditorUtility.SetDirty(mat);
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.name = "Face";
            face.transform.SetParent(go.transform, false);
            face.transform.localScale = new Vector3(button.Size.x, button.Size.y, 1f);
            var r = face.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            button.Face = r;

            var textGo = new GameObject("MenuText");
            textGo.transform.SetParent(go.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.001f);
            var tmp = textGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = button.Size;
            tmp.fontSize = 0.32f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = VRFPS.UI.PanelKit.TextOn;
            tmp.text = "MENU";
        }

        static void BuildResetButton(Transform parent)
        {
            var go = new GameObject("ResetButton");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0.9f, 0.9f, 0.3f);
            go.AddComponent<NetworkObject>();
            var button = go.AddComponent<ResetButton>();

            // Boîtier jaune vissé sur l'établi, collerette noire ; le champignon rouge s'enfonce dedans.
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.01f, 0f), new Vector3(0.15f, 0.02f, 0.15f), 0.004f);
            k.Tube(1, new Vector3(0f, 0.02f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.052f, 0.044f, 0f, 0.012f, 0.002f, 24);
            foreach (var p in new[] { new Vector3(-0.06f, 0f, -0.06f), new Vector3(0.06f, 0f, -0.06f), new Vector3(-0.06f, 0f, 0.06f), new Vector3(0.06f, 0f, 0.06f) })
                k.Cylinder(1, p + new Vector3(0f, 0.02f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.006f, 0f, 0.002f, 0.001f, 8);
            k.Build("Base", go.transform, $"{RangeDecor.MeshDir}/ResetBase.asset", new[] { Materials.PaintYellow, Materials.GunMetal });

            var cap = new MeshKit();
            cap.Lathe(0, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), new List<Vector2>
            {
                new Vector2(-0.012f, 0.028f), new Vector2(0.004f, 0.028f), new Vector2(0.006f, 0.038f), new Vector2(0.011f, 0.037f),
                new Vector2(0.015f, 0.03f), new Vector2(0.017f, 0.015f), new Vector2(0.0175f, 0f),
            }, 28, 35f);
            var capGo = cap.Build("Cap", go.transform, $"{RangeDecor.MeshDir}/ResetCap.asset",
                new[] { Materials.Get("ButtonRed", new Color(0.85f, 0.1f, 0.08f), emissive: true) });
            capGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            button.Cap = capGo.transform;
            Sign(go.transform, "RESET", new Vector3(0f, 0.002f, -0.115f), 0.05f, true);
        }

        /// <summary>Bac à munitions sur la gauche de chaque établi (dessus à 0,9 m) : caisse vert olive ouverte, cartouches debout.</summary>
        static void BuildAmmoCrates(Transform parent)
        {
            var mats = new[] { Materials.GunPolymerOd, Materials.Get("AmmoBrass", new Color(0.78f, 0.58f, 0.26f)), Materials.GunMetal };
            const float w = 0.4f, h = 0.16f, d = 0.26f, t = 0.012f;
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, t * 0.5f, 0f), new Vector3(w, t, d), 0.003f);
            k.Box(0, new Vector3(0f, h * 0.5f, (d - t) * 0.5f), new Vector3(w, h, t), 0.003f);
            k.Box(0, new Vector3(0f, h * 0.5f, -(d - t) * 0.5f), new Vector3(w, h, t), 0.003f);
            k.Box(0, new Vector3((w - t) * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d - 2f * t), 0.003f);
            k.Box(0, new Vector3(-(w - t) * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d - 2f * t), 0.003f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(2, new Vector3(sx * (w * 0.5f + 0.008f), h - 0.035f, 0f), new Vector3(0.016f, 0.02f, 0.09f), 0.003f);
            var up = Quaternion.Euler(-90f, 0f, 0f);
            for (int ix = 0; ix < 10; ix++)
                for (int iz = 0; iz < 6; iz++)
                {
                    var p = new Vector3(-w * 0.5f + 0.035f + ix * 0.037f, t, -d * 0.5f + 0.035f + iz * 0.038f);
                    k.Cylinder(1, p, up, 0.0065f, 0f, 0.07f, 0.001f, 10);
                    k.Cylinder(1, p, up, 0.0042f, 0.07f, 0.088f, 0.0015f, 8);
                }
            for (int i = 0; i < RangeRules.Distances.Length; i++)
            {
                var go = new GameObject(i == 2 ? "AmmoCrate" : $"AmmoCrate {i + 1}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3((i - 2) * LaneWidth - 0.95f, RangeDecor.BenchSize.y, 0.32f);
                go.AddComponent<NetworkObject>();
                go.AddComponent<AmmoCrate>();
                k.Build("Body", go.transform, $"{RangeDecor.MeshDir}/AmmoCrate.asset", mats);
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, h * 0.5f, 0f);
                col.size = new Vector3(w, h, d);
                Sign(go.transform, "MUNITIONS", new Vector3(0f, h * 0.55f, -d * 0.5f - 0.002f), 0.042f, true);
                go.transform.Find("Sign MUNITIONS").localRotation = Quaternion.identity; // sur la face avant, vers le tireur
            }
        }

        static void Sign(Transform parent, string text, Vector3 pos, float size, bool local = false)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = pos; else go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // à plat, lisible depuis la ligne de tir
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(size * 8f, size * 1.2f);
            tmp.fontSize = size * 10f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 4f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.80f, 0.77f, 0.70f);
            tmp.text = text;
        }

        /// <summary>Réglages de la partie (menu ≡) : objet réseau de la scène, comme l'heure.</summary>
        static void BuildSessionSettings()
        {
            var go = new GameObject("SessionSettings");
            go.AddComponent<NetworkObject>();
            go.AddComponent<VRFPS.Session.SessionSettings>();
            new GameObject("BotDirector").AddComponent<VRFPS.Combat.BotDirector>().Prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath).GetComponent<VRFPS.Combat.Bot>();
        }

        static void BuildNetwork()
        {
            var go = new GameObject("NetworkManager");
            var nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = utp;
            nm.NetworkConfig.TickRate = 60;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.PlayerPath);
            nm.NetworkConfig.PlayerPrefab = player;

            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (list)
            {
                if (!list.Contains(player)) list.Add(new NetworkPrefab { Prefab = player });
                var dropped = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.DroppedPath);
                if (dropped && !list.Contains(dropped)) list.Add(new NetworkPrefab { Prefab = dropped });
                var droppedOptic = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.DroppedOpticPath);
                if (droppedOptic && !list.Contains(droppedOptic)) list.Add(new NetworkPrefab { Prefab = droppedOptic });
                var droppedMag = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.DroppedMagPath);
                if (droppedMag && !list.Contains(droppedMag)) list.Add(new NetworkPrefab { Prefab = droppedMag });
                var bot = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.BotPath);
                if (bot && !list.Contains(bot)) list.Add(new NetworkPrefab { Prefab = bot });
                if (!nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
                    nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
                EditorUtility.SetDirty(list);
            }
        }
    }
}
