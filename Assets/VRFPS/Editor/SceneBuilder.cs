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
        public const string ScenePath = "Assets/VRFPS/Scenes/Range.unity";
        public const string SimulatorPath =
            "Assets/Samples/XR Interaction Toolkit/3.7.0/XR Device Simulator/XR Device Simulator.prefab";

        public static void BuildAll()
        {
            SoundBankBuilder.Build();
            PrefabBuilder.BuildAll();
            BuildRange();
            Debug.Log("[VRFPS] scène OK");
        }

        public static void BuildRange()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.05f, 100f);
            ground.transform.localScale = new Vector3(40f, 0.1f, 260f);
            ground.isStatic = true;
            ground.GetComponent<Renderer>().sharedMaterial = Materials.Get("Ground", new Color(0.32f, 0.33f, 0.3f), smoothness: 0.1f);

            BuildLanes();
            FxBuilder.PlaceAmbientDust(); // poussière dans le soleil sous l'auvent
            BuildRig();
            BuildNetwork();

            var boot = new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>();
            boot.SimulatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPath);
            if (!boot.SimulatorPrefab) Debug.LogWarning("[VRFPS] simulateur de casque introuvable : " + SimulatorPath);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // Les objets réseau placés dans la scène ont besoin d'un identifiant calculé une fois la scène enregistrée.
            foreach (var no in Object.FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                PrefabBuilder.StampHash(no);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void BuildRig()
        {
            var rig = new GameObject("XR Rig");
            rig.transform.position = new Vector3(0f, 0f, -0.6f); // couloir central, derrière l'établi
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

        public const float LaneWidth = 3f;

        static void BuildLanes()
        {
            var wood = Materials.Get("Bench", new Color(0.36f, 0.26f, 0.17f), smoothness: 0.25f);
            var concrete = Materials.Get("Concrete", new Color(0.55f, 0.55f, 0.52f), smoothness: 0.1f);
            var white = Materials.Get("LineWhite", new Color(0.9f, 0.9f, 0.88f), smoothness: 0.1f);
            var root = new GameObject("Range").transform;

            // Établi (ligne de tir à z = 0), séparateurs de couloirs, ligne au sol.
            Solid(root, "Bench", new Vector3(0f, 0.45f, 0.35f), new Vector3(2.6f, 0.9f, 0.6f), wood);
            Visual(root, "FiringLine", new Vector3(0f, 0.002f, 0f), new Vector3(LaneWidth * 5f, 0.004f, 0.08f), white);
            for (int i = 0; i <= 5; i++)
            {
                float x = (i - 2.5f) * LaneWidth;
                Solid(root, "Divider", new Vector3(x, 0.8f, 3f), new Vector3(0.08f, 1.6f, 5f), concrete);
            }

            // Cibles fixes : un couloir par distance, de gauche à droite.
            for (int i = 0; i < RangeRules.Distances.Length; i++)
            {
                float d = RangeRules.Distances[i];
                float x = (i - 2) * LaneWidth;
                BuildTarget(root, $"Target_{d:0}m", new Vector3(x, 0f, d), d, false);
                Sign(root, $"{d:0} m", new Vector3(x, 0.02f, Mathf.Min(d - 1.5f, 8f)), Mathf.Clamp(d / 25f, 0.6f, 2f));
            }
            // Cibles mobiles : juste derrière les distances 25 et 50 m, en travers du couloir central.
            BuildTarget(root, "Target_25m_moving", new Vector3(0f, 0f, 28f), 25f, true);
            BuildTarget(root, "Target_50m_moving", new Vector3(0f, 0f, 53f), 50f, true);

            BuildScoreboard(root);
            BuildResetButton(root);
        }

        static void BuildTarget(Transform parent, string name, Vector3 pos, float distance, bool moving)
        {
            var steel = Materials.Get("TargetSteel", new Color(0.92f, 0.92f, 0.9f), smoothness: 0.5f);
            var red = Materials.Get("TargetRed", new Color(0.75f, 0.08f, 0.06f), smoothness: 0.4f);
            var dark = Materials.Get("GunPolymer", new Color(0.09f, 0.09f, 0.08f), smoothness: 0.2f);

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

            Visual(go.transform, "Post", new Vector3(0f, 0.5f, 0.05f), new Vector3(0.06f, 1f, 0.06f), dark);
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1f, 0f);
            target.Pivot = pivot;
            Solid(pivot, "Plate", new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.03f), steel);
            var bull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bull.name = "Bull";
            Object.DestroyImmediate(bull.GetComponent<Collider>());
            bull.transform.SetParent(pivot, false);
            bull.transform.localPosition = new Vector3(0f, 0.45f, -0.017f);
            bull.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bull.transform.localScale = new Vector3(0.22f, 0.002f, 0.22f);
            bull.GetComponent<Renderer>().sharedMaterial = red;
        }

        static void BuildScoreboard(Transform parent)
        {
            var go = new GameObject("Scoreboard");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-0.85f, 1.25f, 0.6f);
            go.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            go.AddComponent<NetworkObject>();
            var board = go.AddComponent<Scoreboard>();
            Visual(go.transform, "Panel", new Vector3(0f, 0f, 0.02f), new Vector3(0.7f, 0.35f, 0.02f),
                Materials.Get("PanelDark", new Color(0.05f, 0.06f, 0.07f), smoothness: 0.6f));
            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var tmp = textGo.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(0.64f, 0.3f);
            tmp.fontSize = 1f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.4f, 0.9f, 1f);
            tmp.text = "SCORE  0";
            board.Label = tmp;
        }

        static void BuildResetButton(Transform parent)
        {
            var go = new GameObject("ResetButton");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0.9f, 0.9f, 0.3f);
            go.AddComponent<NetworkObject>();
            var button = go.AddComponent<ResetButton>();
            var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseGo.name = "Base";
            Object.DestroyImmediate(baseGo.GetComponent<Collider>());
            baseGo.transform.SetParent(go.transform, false);
            baseGo.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            baseGo.transform.localScale = new Vector3(0.12f, 0.01f, 0.12f);
            baseGo.GetComponent<Renderer>().sharedMaterial = Materials.Get("GunPolymer", new Color(0.09f, 0.09f, 0.08f), smoothness: 0.2f);
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "Cap";
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(go.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            cap.transform.localScale = new Vector3(0.08f, 0.015f, 0.08f);
            cap.GetComponent<Renderer>().sharedMaterial = Materials.Get("ButtonRed", new Color(0.85f, 0.1f, 0.08f), emissive: true);
            button.Cap = cap.transform;
            Sign(go.transform, "RESET", new Vector3(0f, 0.002f, -0.1f), 0.12f, true);
        }

        static void Sign(Transform parent, string text, Vector3 pos, float size, bool local = false)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = pos; else go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // à plat, lisible depuis la ligne de tir
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = new Vector2(size * 4f, size * 1.2f);
            tmp.fontSize = size * 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.95f, 0.9f);
            tmp.text = text;
        }

        static void Solid(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void Visual(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            Solid(parent, name, localPos, size, mat);
            Object.DestroyImmediate(parent.Find(name).GetComponent<Collider>());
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
                if (!nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
                    nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
                EditorUtility.SetDirty(list);
            }
        }
    }
}
