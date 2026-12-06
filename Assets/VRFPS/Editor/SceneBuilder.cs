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

            BuildRig();
            BuildNetwork();

            var boot = new GameObject("SessionBootstrap").AddComponent<SessionBootstrap>();
            boot.SimulatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPath);
            if (!boot.SimulatorPrefab) Debug.LogWarning("[VRFPS] simulateur de casque introuvable : " + SimulatorPath);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void BuildRig()
        {
            var rig = new GameObject("XR Rig");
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
                if (!nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
                    nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
                EditorUtility.SetDirty(list);
            }
        }
    }
}
