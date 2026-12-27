using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Sights;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Renderer de la lunette thermique (URP_Thermal) : aucun rendu normal, une passe RenderObjects qui dessine les opaques, puis HeatGlass pour les
    /// vitres, avec le shader « chaleur » (VRFPS/Heat) à la place du leur : chaque matière garde ses textures. Placé à l'index ScopeCamera.ThermalRenderer de l'asset URP ;
    /// le renderer normal reste le premier (par défaut). À chaque génération, les features déjà présentes sont réutilisées et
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
            mat.enableInstancing = true; // sa présence garde la variante par exemplaires dans le jeu construit
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, RendererPath);
            }
            // Garde les deux features de l'asset ; supprime les autres (et les orphelines).
            RenderObjects heat = null;
            HeatGlass glass = null;
            foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(RendererPath))
            {
                if (!(sub is ScriptableRendererFeature f)) continue;
                if (!heat && f is RenderObjects ro) heat = ro;
                else if (!glass && f is HeatGlass hg) glass = hg;
                else Object.DestroyImmediate(f, true);
            }
            data.opaqueLayerMask = 0;
            data.transparentLayerMask = 0;
            data.postProcessData = null;

            if (!heat) AssetDatabase.AddObjectToAsset(heat = ScriptableObject.CreateInstance<RenderObjects>(), data);
            if (!glass) AssetDatabase.AddObjectToAsset(glass = ScriptableObject.CreateInstance<HeatGlass>(), data);
            glass.name = "Heat Glass";
            glass.Heat = mat.shader;
            var s = heat.settings;
            heat.name = s.passTag = "Heat";
            s.Event = RenderPassEvent.AfterRenderingOpaques;
            s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            s.filterSettings.LayerMask = ~0;
            s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Shader;
            s.overrideShader = mat.shader;
            s.overrideShaderPassIndex = 0;
            s.overrideMaterial = mat;
            var passes = new ScriptableRendererFeature[] { heat, glass };
            foreach (var p in passes) EditorUtility.SetDirty(p);

            // Liste et carte des features : réécrites seulement si elles ne sont plus exactement celles-là.
            var ids = new long[passes.Length];
            for (int i = 0; i < ids.Length; i++) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(passes[i], out _, out ids[i]);
            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            bool upToDate = features.arraySize == ids.Length && map.arraySize == ids.Length;
            for (int i = 0; upToDate && i < ids.Length; i++)
                upToDate = features.GetArrayElementAtIndex(i).objectReferenceValue == passes[i] && map.GetArrayElementAtIndex(i).longValue == ids[i];
            if (!upToDate)
            {
                features.arraySize = map.arraySize = ids.Length;
                for (int i = 0; i < ids.Length; i++)
                {
                    features.GetArrayElementAtIndex(i).objectReferenceValue = passes[i];
                    map.GetArrayElementAtIndex(i).longValue = ids[i];
                }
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
