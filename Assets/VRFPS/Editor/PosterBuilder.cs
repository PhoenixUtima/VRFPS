using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Matière unique des affiches, d'après l'image imprimée par docs/preparation/affiches (copiée dans Materials/City). Au téléphone, l'image est deux fois plus petite.</summary>
    public static class PosterBuilder
    {
        const string Sheet = "Assets/VRFPS/Materials/Posters.png", Look = "Assets/VRFPS/Resources/VRFPS/Posters.mat";

        [MenuItem("VRFPS/Affiches")]
        public static void Build()
        {
            AssetDatabase.ImportAsset(Sheet);
            var import = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            import.maxTextureSize = 4096;
            import.alphaIsTransparency = true;
            import.mipMapsPreserveCoverage = true;
            import.alphaTestReferenceValue = 0.45f;
            import.anisoLevel = 6;
            import.wrapMode = TextureWrapMode.Clamp;
            import.textureCompression = TextureImporterCompression.Compressed;
            import.crunchedCompression = true;
            import.compressionQuality = 70;
            import.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
            import.SaveAndReimport();
            var m = AssetDatabase.LoadAssetAtPath<Material>(Look);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Universal Render Pipeline/Lit")), Look);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.84f));
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log("[VRFPS] affiches prêtes");
        }
    }
}
