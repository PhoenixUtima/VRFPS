using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Lumière et post-traitement du stand : fin d'après-midi, soleil bas et chaud, ciel dégagé.
    /// Ciel procédural, soleil seul à projeter des ombres (douces, en cascades, 80 m), ambiance aux couleurs
    /// du ciel, sonde de reflets, brouillard linéaire léger, volume global (ACES, bloom discret, étalonnage léger).
    /// Règle aussi l'asset URP (HDR, MSAA 4x, ombres douces, échelle 1) et active le post-traitement du renderer.
    /// Rien n'est précalculé : pas de lightmap, tout est prêt dès la génération en batch (-nographics).
    /// </summary>
    public static class RangeLighting
    {
        public const string UrpPath = "Assets/VRFPS/Settings/URP.asset";
        public const string RendererPath = "Assets/VRFPS/Settings/URP_Renderer.asset";
        public const string ProfilePath = "Assets/VRFPS/Settings/RangeVolume.asset";
        const string PostDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        /// <summary>Soleil : bas (17°), venant de l'arrière gauche du tireur ; les plaques sont éclairées de face.</summary>
        public static readonly Quaternion SunRotation = Quaternion.Euler(17f, 55f, 0f);
        public static readonly Color SunColor = new Color(1f, 0.84f, 0.66f);
        public static readonly Color FogColor = new Color(0.71f, 0.72f, 0.72f);

        /// <summary>Construit l'éclairage dans la scène ouverte et renvoie le soleil.</summary>
        public static Light Build()
        {
            ConfigurePipeline();

            var sky = Materials.WithShader("Sky", "Skybox/Procedural");
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.95f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.53f, 0.58f));
            sky.SetColor("_GroundColor", new Color(0.42f, 0.4f, 0.37f));
            sky.SetFloat("_Exposure", 1.2f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = SunRotation;
            sun.color = SunColor;
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;

            // Ambiance tirée des couleurs du ciel procédural (zénith bleu, horizon voilé chaud, sol brun) :
            // trois couleurs enregistrées dans la scène, sans calcul de sonde d'ambiance ni lightmap.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.55f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.56f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.27f, 0.24f, 0.20f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 1100f;

            // Sonde de reflets temps réel, rendue une fois au chargement, couvrant tout le stand.
            var probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0f, 2f, 20f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(600f, 200f, 800f);
            probe.boxProjection = false;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.farClipPlane = 1500f;
            probe.shadowDistance = 0f;

            var volume = new GameObject("PostProcess").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = BuildProfile();
            return sun;
        }

        /// <summary>Profil du volume global, enregistré dans Settings (recréé à chaque génération).</summary>
        public static VolumeProfile BuildProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            foreach (var c in profile.components.ToArray())
            {
                profile.components.Remove(c);
                AssetDatabase.RemoveObjectFromAsset(c);
                Object.DestroyImmediate(c, true);
            }

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.35f);
            color.contrast.Override(8f);
            color.saturation.Override(6f);

            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(6f);
            white.tint.Override(0f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        /// <summary>Asset URP et renderer : HDR, MSAA 4x, échelle 1, ombres douces 4 cascades sur 80 m, post-traitement.</summary>
        public static void ConfigurePipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (asset)
            {
                var so = new SerializedObject(asset);
                Set(so, "m_SupportsHDR", 1);
                Set(so, "m_MSAA", 4);
                Set(so, "m_RenderScale", 1f);
                Set(so, "m_MainLightShadowsSupported", 1);
                Set(so, "m_MainLightShadowmapResolution", 2048);
                Set(so, "m_AdditionalLightShadowsSupported", 0);
                Set(so, "m_ShadowDistance", 80f);
                Set(so, "m_ShadowCascadeCount", 4);
                so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.067f, 0.2f, 0.467f);
                Set(so, "m_CascadeBorder", 0.2f);
                Set(so, "m_SoftShadowsSupported", 1);
                Set(so, "m_SoftShadowQuality", 2); // moyenne
                Set(so, "m_ColorGradingMode", 1);  // HDR, adapté à l'ACES
                Set(so, "m_ColorGradingLutSize", 32);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
            else Debug.LogWarning("[VRFPS] asset URP introuvable : " + UrpPath);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var post = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostDataPath);
            if (renderer && post)
            {
                var so = new SerializedObject(renderer);
                so.FindProperty("postProcessData").objectReferenceValue = post;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
            }
            else Debug.LogWarning("[VRFPS] renderer URP ou données de post-traitement introuvables");
        }

        static void Set(SerializedObject so, string prop, int v)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning("[VRFPS] propriété URP absente : " + prop); return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0;
            else p.intValue = v; // pour une énumération : sa valeur, pas son rang
        }

        static void Set(SerializedObject so, string prop, float v)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning("[VRFPS] propriété URP absente : " + prop); return; }
            p.floatValue = v;
        }

        /// <summary>Caméra du casque : post-traitement actif, ombres, pas d'AA en post (le MSAA suffit).</summary>
        public static void SetupCamera(Camera cam)
        {
            cam.farClipPlane = 1500f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (!data) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.None;
            data.stopNaN = false;
            data.dithering = false;
        }
    }
}
