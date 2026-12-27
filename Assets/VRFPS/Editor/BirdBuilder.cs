using UnityEditor;
using UnityEngine;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range les oiseaux faits dans Blender (tools/blender/oiseaux.py) dans un prefab où la ville lit leurs formes.</summary>
    public static class BirdBuilder
    {
        public static void Build()
        {
            var root = new GameObject("Birds");
            foreach (string kind in new[] { "Pigeon", "Corbeau" })
            {
                var group = new GameObject(kind).transform;
                group.SetParent(root.transform, false);
                foreach (string pose in new[] { "Pose", "Vol0", "Vol1", "Vol2", "Vol3" })
                {
                    if (!BlenderModels.TryLoad($"Assets/VRFPS/Meshes/Range/{kind}{pose}.asset", out var mesh, out var look)) { Debug.LogError("[VRFPS] modèle absent : " + kind + pose); return; }
                    var go = new GameObject(pose);
                    go.transform.SetParent(group, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = look;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/VRFPS/Resources/{BirdLife.Model}.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("OISEAUX OK");
        }
    }
}
