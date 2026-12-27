using UnityEditor;
using UnityEngine;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range la caméra de surveillance faite dans Blender (tools/blender/surveillance.py) dans un prefab que la ville copie.</summary>
    public static class StreetCameraBuilder
    {
        public static void Build()
        {
            var root = new GameObject("StreetCamera");
            void Part(string name, string mesh, Vector3 at)
            {
                string path = $"Assets/VRFPS/Meshes/Range/{mesh}.asset";
                if (!BlenderModels.TryLoad(path, out var m, out var look)) { Debug.LogError("[VRFPS] modèle absent : " + mesh); return; }
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = look;
            }
            Part("Bras", "CamMount", Vector3.zero);
            Part("Tête", "CamHead", new Vector3(0f, 0f, 0.36f));
            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/VRFPS/Resources/{StreetWatch.Model}.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("CAMERA OK");
        }
    }
}
