using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.EditorTools;
using VRFPS.Sights;

namespace VRFPS.Tests
{
    /// <summary>Thermique : renderer de chaleur dans l'asset URP, shader de chaleur, sources de chaleur du joueur.</summary>
    public class ThermalAssetsTests
    {
        const string PipelinePath = "Assets/VRFPS/Settings/URP.asset";
        const string ThermalPath = "Assets/VRFPS/Settings/URP_Thermal.asset";

        [Test]
        public void Pipeline_ListsTheThermalRenderer_AtItsIndex()
        {
            var list = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(PipelinePath)).FindProperty("m_RendererDataList");
            Assert.Greater(list.arraySize, ScopeCamera.ThermalRenderer);
            Assert.AreEqual(ThermalPath, AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(ScopeCamera.ThermalRenderer).objectReferenceValue));
            Assert.AreEqual("Assets/VRFPS/Settings/URP_Renderer.asset", AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(0).objectReferenceValue),
                "le renderer normal reste le premier (par défaut)");
            Assert.AreEqual(0, new SerializedObject(AssetDatabase.LoadMainAssetAtPath(PipelinePath)).FindProperty("m_DefaultRendererIndex").intValue);
        }

        [Test]
        public void ThermalRenderer_DrawsOpaquesOnlyWithTheHeatMaterial()
        {
            var data = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(ThermalPath));
            Assert.AreEqual(0, data.FindProperty("m_OpaqueLayerMask.m_Bits").intValue, "pas de rendu normal des opaques");
            Assert.AreEqual(0, data.FindProperty("m_TransparentLayerMask.m_Bits").intValue, "pas de transparents");
            var features = data.FindProperty("m_RendererFeatures");
            Assert.AreEqual(1, features.arraySize);
            var feature = features.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.IsNotNull(feature);
            Assert.AreEqual(features.arraySize, data.FindProperty("m_RendererFeatureMap").arraySize, "carte des features à jour");
            var mat = new SerializedObject(feature).FindProperty("settings.overrideMaterial").objectReferenceValue as Material;
            Assert.IsNotNull(mat);
            Assert.AreEqual("VRFPS/Heat", mat.shader.name);
        }

        static long FeatureId()
        {
            var features = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(ThermalPath)).FindProperty("m_RendererFeatures");
            Assert.AreEqual(1, features.arraySize);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(features.GetArrayElementAtIndex(0).objectReferenceValue, out _, out long id);
            return id;
        }

        [Test]
        public void Build_KeepsTheExistingFeature_NoNoiseOnRegeneration()
        {
            long committed = FeatureId();
            ThermalRendererBuilder.Build();
            Assert.AreEqual(committed, FeatureId(), "la feature déjà dans l'asset est réutilisée");
            ThermalRendererBuilder.Build();
            Assert.AreEqual(committed, FeatureId(), "deuxième génération");
            var data = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(ThermalPath));
            var map = data.FindProperty("m_RendererFeatureMap");
            Assert.AreEqual(1, map.arraySize);
            Assert.AreEqual(committed, map.GetArrayElementAtIndex(0).longValue, "carte des features inchangée");
            Assert.AreEqual(1, AssetDatabase.LoadAllAssetRepresentationsAtPath(ThermalPath).Length, "pas de feature orpheline");
        }

        [Test]
        public void HeatShader_HasHeat()
        {
            var s = Shader.Find("VRFPS/Heat");
            Assert.IsNotNull(s);
            Assert.GreaterOrEqual(s.FindPropertyIndex("_Heat"), 0);
        }

        [Test]
        public void Player_HasPlayerHeat()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VRFPS/Prefabs/Player.prefab");
            Assert.IsNotNull(player.GetComponent<PlayerHeat>());
        }
    }
}
