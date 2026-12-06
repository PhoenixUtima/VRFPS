using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Matériaux URP/Lit générés (couleur unie, émissif en option).</summary>
    public static class Materials
    {
        public const string Dir = "Assets/VRFPS/Materials";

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
