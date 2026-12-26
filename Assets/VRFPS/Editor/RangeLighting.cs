using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Lumière et post-traitement du stand : fin d'après-midi, soleil bas et chaud, ciel dégagé.
    /// Ciel procédural, soleil seul à projeter des ombres (douces, en cascades, 80 m), ambiance aux couleurs
    /// du ciel, sonde de reflets, brouillard linéaire léger, volume global (ACES, bloom discret, étalonnage léger).
    /// Règle aussi l'asset URP (HDR, MSAA 4x, ombres douces, échelle 1) et active le post-traitement du renderer.
    /// Rien n'est précalculé : pas de lightmap, tout est prêt dès la génération en batch (-nographics).
    /// Les valeurs viennent de <see cref="SunMath"/> (17 h) ; <see cref="TimeOfDay"/> change l'heure en jeu.
    /// </summary>
    public static class RangeLighting
    {
        public const string UrpPath = "Assets/VRFPS/Settings/URP.asset";
        public const string RendererPath = "Assets/VRFPS/Settings/URP_Renderer.asset";
        public const string ProfilePath = "Assets/VRFPS/Settings/RangeVolume.asset";
        const string PostDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        /// <summary>Soleil : bas (17°), venant de l'arrière gauche du tireur ; les plaques sont éclairées de face.</summary>
        public static Quaternion SunRotation => SunMath.Get(SunMath.Default).LightRotation;
        public static Color SunColor => SunMath.Get(SunMath.Default).LightColor;
        public static Color FogColor => SunMath.Get(SunMath.Default).FogColor;

        /// <summary>Construit l'éclairage dans la scène ouverte et renvoie le soleil.</summary>
        public static Light Build()
        {
            ConfigurePipeline();
            var day = SunMath.Get(SunMath.Default);

            var skies = SkyPhotos.Build();
            RenderSettings.skybox = skies[(int)SunMath.Default];

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = SunRotation;
            sun.color = SunColor;
            sun.intensity = day.LightIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = day.ShadowStrength;
            sun.lightmapBakeType = LightmapBakeType.Realtime;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;

            // Ambiance tirée des couleurs du ciel procédural (zénith bleu, horizon voilé chaud, sol brun) :
            // trois couleurs enregistrées dans la scène, sans calcul de sonde d'ambiance ni lightmap.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = day.AmbientSky;
            RenderSettings.ambientEquatorColor = day.AmbientEquator;
            RenderSettings.ambientGroundColor = day.AmbientGround;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 15f;
            RenderSettings.fogEndDistance = 950f;

            // Sonde de reflets temps réel couvrant tout le stand, rendue par TimeOfDay au chargement puis à chaque
            // changement d'heure, une face par image (pas d'à-coup en VR).
            var probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0f, 2f, 20f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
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

            // Heure de la journée : objet réseau de la scène (l'hôte publie l'heure), 17 h par défaut.
            var time = new GameObject("TimeOfDay");
            time.AddComponent<NetworkObject>();
            var tod = time.AddComponent<TimeOfDay>();
            tod.Preset = SunMath.Default;
            tod.Sun = sun;
            tod.Probe = probe;
            tod.Volume = volume;
            tod.Skies = skies;
            return sun;
        }

        // ---------- Projecteurs de nuit (sans ombre, éteints de jour) ----------

        public static readonly Color LampColor = new Color(1f, 0.9f, 0.76f);

        /// <summary>
        /// Groupe des projecteurs, relié au TimeOfDay de la scène : un plafonnier sous l'auvent au-dessus de chaque
        /// établi, une lampe au sol devant chaque cible (décalée pour les cibles mobiles), visée sur la plaque.
        /// Spots sans ombre à portée courte : chaque objet n'en reçoit que quelques-uns (limite par objet du Forward).
        /// </summary>
        public static GameObject BuildFloodlights(Transform parent, Vector3[] benchLamps, (string name, Vector3 pos, bool moving)[] targets)
        {
            var root = new GameObject("Floodlights");
            root.transform.SetParent(parent, false);
            // Boîtiers toujours visibles (verre éteint) ; verre allumé, enfant de la lumière, visible seulement la nuit.
            var housings = new GameObject("LampHousings").transform;
            housings.SetParent(parent, false);
            var body = LampMesh(false);
            var glow = LampMesh(true);
            var bodyMats = new[] { Materials.SteelGreen, Materials.Get("LampLensOff", new Color(0.55f, 0.55f, 0.52f), smoothness: 0.9f) };
            var glowMats = new[] { Materials.Get("LampLensOn", new Color(1f, 0.93f, 0.8f), emissive: true) };

            void Lamp(string name, Vector3 pos, Quaternion rot, float angle, float intensity)
            {
                var l = Spot(root.transform, name, pos, rot, angle, 6f, intensity);
                Housing(housings, name, pos, rot, body, bodyMats);
                Housing(l.transform, "Glow", Vector3.zero, Quaternion.identity, glow, glowMats, local: true);
            }

            foreach (var p in benchLamps) Lamp("CanopyLamp", p, Quaternion.Euler(90f, 0f, 0f), 110f, 5f);
            foreach (var t in targets)
            {
                var plate = t.pos + Vector3.up * 1.4f; // centre de la plaque (axe à 1 m, plaque de 0,8 m)
                var at = new Vector3(t.pos.x + (t.moving ? 1f : 0f), 0.25f, t.pos.z - 2.5f);
                Lamp("TargetLamp " + t.name, at, Quaternion.LookRotation(plate - at), 55f, 11f);
            }
            root.SetActive(false); // 17 h : éteints (TimeOfDay les allume le soir et la nuit)
            var tod = Object.FindAnyObjectByType<TimeOfDay>();
            if (tod) tod.Floodlights = root;
            else Debug.LogWarning("[VRFPS] TimeOfDay introuvable : projecteurs non reliés");
            return root;
        }

        static Light Spot(Transform parent, string name, Vector3 pos, Quaternion rot, float angle, float range, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.SetPositionAndRotation(pos, rot);
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.range = range;
            l.intensity = intensity;
            l.color = LampColor;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.gameObject.AddComponent<UniversalAdditionalLightData>();
            return l;
        }

        /// <summary>Boîtier ou verre allumé (repère : verre en +Z), sans collider ni ombre.</summary>
        static void Housing(Transform parent, string name, Vector3 pos, Quaternion rot, Mesh mesh, Material[] mats, bool local = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (local) go.transform.SetLocalPositionAndRotation(pos, rot);
            else go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = BlenderModels.LooksOf(mesh, mats);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Boîtier (corps + verre éteint), ou seulement le verre allumé, un peu devant.</summary>
        static Mesh LampMesh(bool glow)
        {
            var k = new MeshKit();
            if (glow) k.Box(0, new Vector3(0f, 0f, 0.0065f), new Vector3(0.176f, 0.116f, 0.002f), 0f);
            else
            {
                k.Box(0, new Vector3(0f, 0f, -0.05f), new Vector3(0.22f, 0.16f, 0.1f), 0.01f);
                k.Box(1, new Vector3(0f, 0f, 0.002f), new Vector3(0.18f, 0.12f, 0.006f), 0.002f);
            }
            string name = glow ? "LampGlow" : "Lamp";
            return MeshKit.Save(k.ToMesh(name), $"{RangeDecor.MeshDir}/{name}.asset");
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
            bloom.threshold.Override(1.3f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.35f);
            color.contrast.Override(-4f);
            color.saturation.Override(-12f);

            // Étalonnage « fin d'été » : ombres bleutées et jamais bouchées, hautes lumières chaudes.
            var tones = Add<ShadowsMidtonesHighlights>(profile);
            tones.shadows.Override(new Vector4(0.95f, 1f, 1.08f, 0.10f));
            tones.midtones.Override(new Vector4(1f, 1f, 0.98f, 0f));
            tones.highlights.Override(new Vector4(1.05f, 1f, 0.92f, -0.04f));

            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(4f);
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

        /// <summary>Asset URP et renderer : HDR, MSAA 4x, échelle 1, ombres douces 3 cascades sur 80 m, post-traitement.</summary>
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
                Set(so, "m_ShadowCascadeCount", 3); // chaque zone de plus redessine la ville : la quatrième ne se voyait pas
                so.FindProperty("m_Cascade3Split").vector2Value = new Vector2(0.09f, 0.33f);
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
                ContactShadows(renderer);
                EditorUtility.SetDirty(renderer);
            }
            else Debug.LogWarning("[VRFPS] renderer URP ou données de post-traitement introuvables");
        }

        /// <summary>Occlusion ambiante : les coins, les pieds de mur et le dessous des objets s'assombrissent. Demi-résolution, tirée de la profondeur seule.</summary>
        static void ContactShadows(UniversalRendererData renderer)
        {
            var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            var ao = renderer.rendererFeatures.Find(x => x && x.GetType() == type);
            if (!ao)
            {
                ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                ao.name = "ContactShadows";
                AssetDatabase.AddObjectToAsset(ao, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id);
                var list = new SerializedObject(renderer);
                var features = list.FindProperty("m_RendererFeatures");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ao;
                var map = list.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                list.ApplyModifiedPropertiesWithoutUndo();
            }
            var so = new SerializedObject(ao);
            Set(so, "m_Settings.AOMethod", 1);       // bruit entrelacé
            Set(so, "m_Settings.Downsample", 1);
            Set(so, "m_Settings.AfterOpaque", 0);
            Set(so, "m_Settings.Source", 0);         // profondeur
            Set(so, "m_Settings.NormalSamples", 1);
            Set(so, "m_Settings.Intensity", 0.9f);
            Set(so, "m_Settings.DirectLightingStrength", 0.2f);
            Set(so, "m_Settings.Radius", 0.4f);
            Set(so, "m_Settings.Samples", 1);
            Set(so, "m_Settings.BlurQuality", 1);
            Set(so, "m_Settings.Falloff", 60f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ao);
            EditorUtility.SetDirty(renderer);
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
