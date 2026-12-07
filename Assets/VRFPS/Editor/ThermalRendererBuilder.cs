using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Sights;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Renderer de la lunette thermique (URP_Thermal) : aucun rendu normal, une passe RenderObjects qui dessine tous les
    /// opaques avec le matériau « chaleur » (VRFPS/Heat). Placé à l'index ScopeCamera.ThermalRenderer de l'asset URP ;
    /// le renderer normal reste le premier (par défaut). Reconstruit à chaque génération, sans toucher au reste de l'asset.
    /// </summary>
    public static class ThermalRendererBuilder
    {
        public const string RendererPath = "Assets/VRFPS/Settings/URP_Thermal.asset";
        const string PipelinePath = "Assets/VRFPS/Settings/URP.asset";
        const string MainRendererPath = "Assets/VRFPS/Settings/URP_Renderer.asset";

        public static void Build()
        {
            var mat = Materials.WithShader("Heat", "VRFPS/Heat");
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, RendererPath);
            }
            foreach (var old in AssetDatabase.LoadAllAssetRepresentationsAtPath(RendererPath))
                if (old is ScriptableRendererFeature) Object.DestroyImmediate(old, true);
            data.rendererFeatures.Clear();
            data.opaqueLayerMask = 0;
            data.transparentLayerMask = 0;
            data.postProcessData = null;

            var heat = ScriptableObject.CreateInstance<RenderObjects>();
            heat.name = "Heat";
            heat.settings.passTag = "Heat";
            heat.settings.Event = RenderPassEvent.AfterRenderingOpaques;
            heat.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            heat.settings.filterSettings.LayerMask = ~0;
            heat.settings.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material;
            heat.settings.overrideMaterial = mat;
            heat.settings.overrideMaterialPassIndex = 0;
            AssetDatabase.AddObjectToAsset(heat, data);
            data.rendererFeatures.Add(heat);

            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.ClearArray();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(heat, out _, out long id);
            map.InsertArrayElementAtIndex(0);
            map.GetArrayElementAtIndex(0).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);

            var pipeline = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(PipelinePath));
            var list = pipeline.FindProperty("m_RendererDataList");
            while (list.arraySize <= ScopeCamera.ThermalRenderer) list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(MainRendererPath);
            list.GetArrayElementAtIndex(ScopeCamera.ThermalRenderer).objectReferenceValue = data;
            pipeline.FindProperty("m_DefaultRendererIndex").intValue = 0;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
