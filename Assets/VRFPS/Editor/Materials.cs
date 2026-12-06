using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Matériaux URP/Lit générés (couleur unie, émissif en option).</summary>
    public static class Materials
    {
        public const string Dir = "Assets/VRFPS/Materials";

        /// <summary>Matériau sur un shader du projet (VRFPS/...), créé une fois puis mis à jour.</summary>
        public static Material WithShader(string name, string shader)
        {
            Directory.CreateDirectory(Dir);
            var path = $"{Dir}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new System.Exception("Shader introuvable : " + shader);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = s;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Get(string name, Color color, bool emissive = false, float smoothness = 0.4f)
        {
            Directory.CreateDirectory(Dir);
            var path = $"{Dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 4f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
