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

        /// <summary>Scène de démarrage : un sol dans la pénombre et le panneau. Le stand ne se charge qu'une fois la partie choisie.</summary>
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Une ruine au crépuscule : le ciel par la brèche, une lampe de chantier sur les armes.
            var sky = SkyPhotos.Build()[(int)VRFPS.Core.DayPreset.Dusk];
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.42f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.40f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.34f, 0.27f, 0.27f);
            RenderSettings.fogStartDistance = 4f;
            RenderSettings.fogEndDistance = 60f;
            BuildMenuDecor();

            var dusk = new GameObject("Couchant").AddComponent<Light>();
            dusk.type = LightType.Directional;
            dusk.transform.rotation = Quaternion.Euler(9f, 205f, 0f); // de derrière le mur
            dusk.intensity = 0.7f;
            dusk.color = new Color(1f, 0.55f, 0.36f);
            dusk.shadows = LightShadows.Soft;
            RenderSettings.sun = dusk;
            foreach (var (at, to, power) in new[] { (new Vector3(2.6f, 2.9f, 1.0f), new Vector3(1.75f, 1.0f, 2.3f), 26f), (new Vector3(-2.7f, 2.9f, 1.1f), new Vector3(-1.8f, 1.0f, 2.4f), 15f) })
            {
                var lamp = new GameObject("Lampe").AddComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
                lamp.spotAngle = 75f;
                lamp.innerSpotAngle = 30f;
                lamp.range = 9f;
                lamp.intensity = power;
                lamp.color = new Color(1f, 0.80f, 0.56f);
            }
            var volume = new GameObject("PostProcess").AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = RangeLighting.BuildProfile();

            var inputs = BuildRig();
            inputs.transform.position = Vector3.zero;
            Object.DestroyImmediate(inputs.GetComponent<RigLocomotion>()); // on ne marche pas dans le menu
            var cam = inputs.Head.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;

            var menu = new GameObject("StartMenu").AddComponent<VRFPS.UI.StartMenu>();
            menu.Inputs = inputs;
            menu.PanelMaterial = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            menu.Logo = Branding.Logo;
            EditorSceneManager.SaveScene(scene, MenuPath);
        }

        /// <summary>Décor du menu : mur éventré, gravats, sacs de sable, et sur les caisses un fusil, un pistolet et un casque.</summary>
        static void BuildMenuDecor()
        {
            var decor = new GameObject("Décor").transform;
            var k = new MeshKit();
            var random = new System.Random(11);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            k.Box(0, new Vector3(0f, -0.1f, 14f), new Vector3(40f, 0.2f, 34f), 0f);                 // dalle
            float x = -7f;
            while (x < 7f) // mur : pans de hauteurs inégales, brèche au milieu
            {
                float w = R(0.5f, 0.9f), gap = Mathf.Abs(x + w * 0.5f);
                float h = gap < 1.5f ? R(0.35f, 0.8f) : Mathf.Min(3.4f, 1.1f + (gap - 1.5f) * 1.4f + R(-0.25f, 0.35f));
                k.Box(1, new Vector3(x + w * 0.5f, h * 0.5f, 5.2f), new Vector3(w + 0.01f, h, 0.32f), 0.012f);
                x += w;
            }
            for (int i = 0; i < 46; i++) // gravats
            {
                float s = R(0.05f, 0.24f);
                k.Box(i % 3 == 0 ? 0 : 1, new Vector3(R(-3.4f, 3.4f), s * 0.3f, R(3.7f, 5.0f)), new Vector3(s * 1.5f, s * 0.8f, s), s * 0.12f, Quaternion.Euler(R(-25f, 25f), R(0f, 180f), R(-25f, 25f)));
            }
            for (int row = 0; row < 3; row++) // sacs de sable
                for (int i = 0; i < 4 - row; i++)
                    k.Box(3, new Vector3(-3.6f + i * 0.52f + row * 0.26f, 0.09f + row * 0.165f, 3.3f), new Vector3(0.52f, 0.18f, 0.30f), 0.075f, Quaternion.Euler(0f, R(-5f, 5f), R(-3f, 3f)));
            void Crate(Vector3 at, float turn) => k.At(at, Quaternion.Euler(0f, turn, 0f), () =>
            {
                k.Box(2, new Vector3(0f, 0.26f, 0f), new Vector3(1.05f, 0.50f, 0.58f), 0.006f);
                for (int s = -1; s <= 1; s += 2)
                    for (int side = -1; side <= 1; side += 2) k.Box(2, new Vector3(s * 0.44f, 0.26f, side * 0.297f), new Vector3(0.09f, 0.52f, 0.02f), 0.004f);
            });
            Crate(new Vector3(1.85f, 0f, 2.35f), -14f); Crate(new Vector3(1.88f, 0.52f, 2.35f), -10f);
            Crate(new Vector3(-1.9f, 0f, 2.45f), 13f); Crate(new Vector3(-1.92f, 0.52f, 2.45f), 17f);
            k.Build("Ruine", decor, RangeDecor.MeshDir + "/MenuRuin.asset", new[] { Materials.Concrete, Materials.Textured("MenuBrick", "Brick", 1.25f, new Color(0.8f, 0.8f, 0.8f)), Materials.Wood, Materials.Sandbag });

            Lay("Rifle", new Vector3(1.80f, 1.035f, 2.28f), Quaternion.Euler(0f, 74f, 90f));
            Lay("Pistol", new Vector3(-2.12f, 1.035f, 2.38f), Quaternion.Euler(0f, 60f, 90f));
            var helmet = new GameObject("Casque").transform;
            helmet.SetParent(decor, false);
            helmet.SetPositionAndRotation(new Vector3(-1.66f, 1.115f, 2.42f), Quaternion.Euler(0f, 150f, 0f));
            helmet.gameObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BodyMeshBuilder.Folder + "/Helmet.asset");
            var cloth = Materials.Textured("MenuHelmet", "Camo", 0.8f, new Color(0.46f, 0.44f, 0.30f), normalScale: 0.6f);
            helmet.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { cloth, PrefabBuilder.BodyGear };

            // Arme posée à plat : seulement son image, sans rien de ce qui la fait marcher.
            void Lay(string name, Vector3 on, Quaternion turn)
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

        static PlayerInputs BuildRig()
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
            BuildLockers(root);
        }

        /// <summary>
        /// Le casier de viseurs du coin équipement, derrière le joueur à son apparition, ouvert vers lui (R3) : meuble bas,
        /// six cases (deux colonnes, trois rangées) (planches, cloisons, fond), le nom du viseur sous chaque case.
        /// </summary>
        static void BuildLockers(Transform parent)
        {
            float w = OpticLocker.Width, d = OpticLocker.Depth, low = OpticLocker.LowerShelf, row = OpticLocker.RowHeight;
            float top = low + OpticLocker.Rows * row, back = d * 0.5f - 0.01f, zc = 0.05f; // cases ouvertes vers −z local, fond en +z
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, low * 0.5f, zc), new Vector3(w, low, d), 0.006f);                                  // meuble bas
            k.Box(0, new Vector3(0f, (low + top) * 0.5f, zc + back), new Vector3(w, top - low, 0.02f), 0.002f);           // fond
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(0, new Vector3(sx * (w * 0.5f - 0.01f), (low + top) * 0.5f, zc), new Vector3(0.02f, top - low, d), 0.002f); // côtés
            k.Box(0, new Vector3(0f, top + 0.015f, zc), new Vector3(w + 0.02f, 0.03f, d + 0.02f), 0.004f);               // dessus
            for (int r = 1; r < OpticLocker.Rows; r++)
                k.Box(1, new Vector3(0f, low + r * row, zc), new Vector3(w - 0.04f, 0.02f, d - 0.02f), 0.002f);            // planches
            for (int c = 1; c < OpticLocker.Columns; c++)
            {
                float x = (c - OpticLocker.Columns * 0.5f) * OpticLocker.SlotSpacing;
                k.Box(1, new Vector3(x, (low + top) * 0.5f, zc), new Vector3(0.015f, top - low, d - 0.02f), 0.002f);     // cloisons
            }
            var names = new[] { "POINT ROUGE", "HOLO", "LUNETTE ×4", "LUNETTE ×8", "VISION NOCT.", "THERMIQUE" };
            {
                var player = new Vector3(RigSpawn.x, 0f, RigSpawn.z);
                var pos = player + new Vector3(0.2f, 0f, -1.2f);
                var go = new GameObject("OpticLocker");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - player));
                k.Build("Frame", go.transform, $"{RangeDecor.MeshDir}/OpticLocker.asset", new[] { Materials.SteelGreen, Materials.GunMetal });
                var body = go.AddComponent<BoxCollider>();
                body.center = new Vector3(0f, low * 0.5f, zc);
                body.size = new Vector3(w, low, d);
                for (int r = 1; r < OpticLocker.Rows; r++)
                {
                    var shelf = go.AddComponent<BoxCollider>();
                    shelf.center = new Vector3(0f, low + r * row, zc);
                    shelf.size = new Vector3(w, 0.02f, d);
                }
                var rear = go.AddComponent<BoxCollider>();
                rear.center = new Vector3(0f, (low + top) * 0.5f + 0.015f, zc + back);
                rear.size = new Vector3(w, top - low + 0.03f, 0.03f);
                var locker = go.AddComponent<OpticLocker>();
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

        /// <summary>
        /// Le râtelier mural du coin équipement, debout derrière la ligne de tir à droite du poste des 200 m, tourné vers le joueur (R2) :
        /// socle, deux montants, panneau, deux crochets sous chaque arme couchée ; nom de l'arme au-dessus du canon.
        /// </summary>
        static void BuildRacks(Transform parent)
        {
            int n = System.Enum.GetValues(typeof(WeaponId)).Length;
            float width = WeaponRack.Width, top = WeaponRack.LowestGrip + (n - 1) * WeaponRack.SlotSpacing + 0.3f;
            const float panelZ = 0.1f, panelBottom = 0.5f;
            var k = new MeshKit();
            k.Box(0, new Vector3(0f, 0.03f, 0.05f), new Vector3(width, 0.06f, 0.36f), 0.006f);                   // socle
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(0, new Vector3(sx * (width * 0.5f - 0.025f), top * 0.5f, panelZ), new Vector3(0.05f, top, 0.05f), 0.004f); // montants
            k.Box(0, new Vector3(0f, (top + panelBottom) * 0.5f, panelZ + 0.02f), new Vector3(width - 0.05f, top - panelBottom, 0.02f), 0.002f); // panneau
            for (int i = 0; i < n; i++)
            {
                float y = WeaponRack.LowestGrip + (n - 1 - i) * WeaponRack.SlotSpacing - 0.05f;
                foreach (float x in new[] { WeaponRack.GripX - 0.18f, WeaponRack.GripX + 0.42f })
                    k.Box(1, new Vector3(x, y, panelZ * 0.5f), new Vector3(0.025f, 0.025f, panelZ), 0.003f);       // crochets
            }
            var labels = new[] { "PISTOLET", "FUSIL", "POMPE", "PRÉCISION" };
            {
                float laneX = (EquipmentLane - 2) * LaneWidth;
                var pos = new Vector3(laneX + 1.2f, 0f, -1.2f);
                var player = new Vector3(RigSpawn.x, 0f, RigSpawn.z);
                var go = new GameObject("WeaponRack");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - player));
                k.Build("Frame", go.transform, $"{RangeDecor.MeshDir}/WeaponRack.asset", new[] { Materials.SteelGreen, Materials.GunMetal });
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, top * 0.5f, panelZ + 0.02f);
                col.size = new Vector3(width, top, 0.06f);
                var rack = go.AddComponent<WeaponRack>();
                rack.CreateSlots();
                for (int s = 0; s < n && s < labels.Length; s++)
                {
                    var local = rack.Slots[s].localPosition;
                    Sign(go.transform, labels[s], new Vector3(0.48f, local.y + 0.11f, panelZ + 0.005f), 0.035f, true);
                    var sign = go.transform.Find("Sign " + labels[s]);
                    sign.localRotation = Quaternion.identity; // face au tireur
                    sign.GetComponent<TextMeshPro>().rectTransform.sizeDelta = new Vector2(0.4f, 0.05f); // une ligne
                }
                // Pas statique : en ville, il suit son joueur.
            }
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
