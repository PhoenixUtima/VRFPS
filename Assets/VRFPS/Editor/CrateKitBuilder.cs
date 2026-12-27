using UnityEditor;
using UnityEngine;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range les caisses faites dans Blender et leurs mots au pochoir là où la ville les trouve.</summary>
    public static class CrateKitBuilder
    {
        public static void Build()
        {
            string at = $"Assets/VRFPS/Resources/{CrateKit.ResourcePath}.asset";
            var kit = AssetDatabase.LoadAssetAtPath<CrateKit>(at);
            if (!kit) AssetDatabase.CreateAsset(kit = ScriptableObject.CreateInstance<CrateKit>(), at);
            if (!BlenderModels.TryLoad("Assets/VRFPS/Meshes/City/CaisseArme.asset", out kit.Long, out kit.Look) || !BlenderModels.TryLoad("Assets/VRFPS/Meshes/City/CaisseObjet.asset", out kit.Short, out _))
                throw new System.Exception("Modèle absent : caisses");
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(ProceduralTextures.Dir + "/Ville/MotsCaisses.png");
            if (!sheet) throw new System.Exception("Planche absente : MotsCaisses");
            kit.Words = HideoutBuilder.Painted("CrateWords", sheet);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log("CAISSES OK");
        }
    }
}
