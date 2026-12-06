using System.IO;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using VRFPS.Net;

namespace VRFPS.EditorTools
{
    /// <summary>Génère les prefabs du projet. Batch : -executeMethod VRFPS.EditorTools.PrefabBuilder.BuildAll</summary>
    public static class PrefabBuilder
    {
        public const string PrefabDir = "Assets/VRFPS/Prefabs";
        public const string PlayerPath = PrefabDir + "/Player.prefab";

        public static void BuildAll()
        {
            BuildPlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRFPS] prefabs OK");
        }

        public static GameObject BuildPlayer()
        {
            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();
            PlayerPrefabFactory.Populate(root);
            return Save(root, PlayerPath);
        }

        internal static GameObject Save(GameObject root, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            StampNetworkHash(prefab);
            return prefab;
        }
    
        /// <summary>
        /// En batch, NGO ne calcule pas l'identifiant réseau du prefab avant la sauvegarde :
        /// on appelle son OnValidate puis on réenregistre, pour que la valeur sur disque soit correcte.
        /// </summary>
        static void StampNetworkHash(GameObject prefab)
        {
            var no = prefab.GetComponent<NetworkObject>();
            if (!no) return;
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(no, null);
            EditorUtility.SetDirty(no);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }
    }
}
