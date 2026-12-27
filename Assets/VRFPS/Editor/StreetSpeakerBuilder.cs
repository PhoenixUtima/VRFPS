using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range les haut-parleurs faits dans Blender (tools/blender/hautparleur.py) dans un prefab que la ville copie.</summary>
    public static class StreetSpeakerBuilder
    {
        public static void Build()
        {
            var root = new GameObject("StreetSpeaker");
            void Part(string name, string mesh, Vector3 at, float yaw)
            {
                if (!BlenderModels.TryLoad($"Assets/VRFPS/Meshes/Range/{mesh}.asset", out var m, out var look)) { Debug.LogError("[VRFPS] modèle absent : " + mesh); return; }
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = look;
            }
            Part("Support", "HautParleurSupport", Vector3.zero, 0f);
            Part("Devant", "HautParleur", new Vector3(0f, 0f, StreetSpeaker.Out), 0f);
            Part("Derrière", "HautParleur", new Vector3(0f, 0f, -StreetSpeaker.Out), 180f);
            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/VRFPS/Resources/{StreetVoice.Model}.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("HAUT-PARLEURS OK");
        }
    }
}
