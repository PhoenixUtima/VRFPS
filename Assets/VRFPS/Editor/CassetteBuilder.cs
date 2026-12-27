using UnityEditor;
using UnityEngine;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range la cassette faite dans Blender (tools/blender/cassette.py) dans un prefab que la ville copie.</summary>
    public static class CassetteBuilder
    {
        public static void Build()
        {
            if (!BlenderModels.TryLoad("Assets/VRFPS/Meshes/Range/Cassette.asset", out var mesh, out var look)) { Debug.LogError("[VRFPS] modèle absent : Cassette"); return; }
            var go = new GameObject("Cassette");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            PrefabUtility.SaveAsPrefabAsset(go, $"Assets/VRFPS/Resources/{CassetteHunt.Model}.prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("CASSETTE OK");
        }
    }
}
