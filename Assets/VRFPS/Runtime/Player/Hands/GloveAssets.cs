#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRFPS.Player.Hands
{
    /// <summary>
    /// Éditeur seulement : enregistre texture, matériau et maillages du gant comme ressources (mises à jour
    /// sur place, identifiants stables) et les assigne aux mains du prefab joueur en construction.
    /// Appelé par <c>PrefabBuilder.BuildPlayer</c>.
    /// </summary>
    public static class GloveAssets
    {
        public const string MaterialPath = "Assets/VRFPS/Materials/Glove.mat";
        public const string TexturePath = "Assets/VRFPS/Materials/Glove_Trame.asset";
        public const string MeshDir = "Assets/VRFPS/Prefabs/Hands";

        public static void SaveAndAssign(GameObject playerRoot)
        {
            var mat = SaveMaterial();
            var right = SaveMesh(VRFPS.Core.HandSide.Right);
            var left = SaveMesh(VRFPS.Core.HandSide.Left);
            foreach (var hv in playerRoot.GetComponentsInChildren<HandVisual>(true))
            {
                hv.Skin.sharedMesh = hv.Side == VRFPS.Core.HandSide.Right ? right : left;
                hv.Skin.sharedMaterial = mat;
            }
        }

        static Material SaveMaterial()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath)!);
            var fresh = GloveTexture.Generate();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (!tex)
            {
                tex = fresh;
                AssetDatabase.CreateAsset(tex, TexturePath);
            }
            else
            {
                EditorUtility.CopySerialized(fresh, tex);
                Object.DestroyImmediate(fresh);
            }
            tex.name = "Glove_Trame";
            EditorUtility.SetDirty(tex);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            GloveTexture.Setup(mat, tex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Mesh SaveMesh(VRFPS.Core.HandSide side)
        {
            Directory.CreateDirectory(MeshDir);
            var path = $"{MeshDir}/Glove_{side}.asset";
            var fresh = GloveMeshBuilder.Build(side);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = fresh;
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                EditorUtility.CopySerialized(fresh, mesh);
                Object.DestroyImmediate(fresh);
            }
            mesh.name = $"Glove_{side}";
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
#endif
