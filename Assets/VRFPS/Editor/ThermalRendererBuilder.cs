using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Sights;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Renderer de la lunette thermique (URP_Thermal) : aucun rendu normal, une passe RenderObjects qui dessine tous les
    /// opaques avec le matériau « chaleur » (VRFPS/Heat). Placé à l'index ScopeCamera.ThermalRenderer de l'asset URP ;
    /// le renderer normal reste le premier (par défaut). À chaque génération, la feature déjà présente est réutilisée et
    /// seuls ses réglages sont remis : l'asset ne change pas d'une génération à l'autre (pas de nouvel identifiant).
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
            // Garde la première RenderObjects de l'asset ; supprime les autres features (et les orphelines).
            RenderObjects heat = null;
            foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(RendererPath))
            {
                if (!(sub is ScriptableRendererFeature f)) continue;
                if (!heat && f is RenderObjects ro) heat = ro;
                else Object.DestroyImmediate(f, true);
            }
            data.opaqueLayerMask = 0;
            data.transparentLayerMask = 0;
            data.postProcessData = null;

            if (!heat)
            {
                heat = ScriptableObject.CreateInstance<RenderObjects>();
                AssetDatabase.AddObjectToAsset(heat, data);
            }
            heat.name = "Heat";
            heat.settings.passTag = "Heat";
            heat.settings.Event = RenderPassEvent.AfterRenderingOpaques;
            heat.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            heat.settings.filterSettings.LayerMask = ~0;
            heat.settings.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material;
            heat.settings.overrideMaterial = mat;
            heat.settings.overrideMaterialPassIndex = 0;
            EditorUtility.SetDirty(heat);

            // Liste et carte des features : réécrites seulement si elles ne sont plus exactement [heat].
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(heat, out _, out long id);
            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            bool upToDate = features.arraySize == 1 && features.GetArrayElementAtIndex(0).objectReferenceValue == heat
                && map.arraySize == 1 && map.GetArrayElementAtIndex(0).longValue == id;
            if (!upToDate)
            {
                features.ClearArray();
                features.InsertArrayElementAtIndex(0);
                features.GetArrayElementAtIndex(0).objectReferenceValue = heat;
                map.ClearArray();
                map.InsertArrayElementAtIndex(0);
                map.GetArrayElementAtIndex(0).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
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
