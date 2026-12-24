using System;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
#if VRFPS_HAS_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif
#if VRFPS_HAS_OPENXR
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Mise en place reproductible du projet, lancée en batch :
    ///   passe 1 : -executeMethod VRFPS.EditorTools.ProjectSetup.AddPackages
    ///   passe 2 : -executeMethod VRFPS.EditorTools.ProjectSetup.Configure
    ///   passe 3 : -importPackage "Library/PackageCache/com.unity.ugui@*/Package Resources/TMP Essential Resources.unitypackage"
    /// Run() enchaîne les deux quand les paquets sont déjà présents.
    /// </summary>
    public static class ProjectSetup
    {
        static readonly string[] Packages =
        {
            "com.unity.render-pipelines.universal",
            "com.unity.inputsystem",
            "com.unity.xr.openxr",
            "com.unity.xr.interaction.toolkit",
            "com.unity.netcode.gameobjects",
            "com.unity.transport",
            "com.unity.multiplayer.playmode",
            "com.unity.test-framework",
        };

        static readonly (string name, int major)[] RequiredMajors =
        {
            ("com.unity.netcode.gameobjects", 2),
            ("com.unity.xr.interaction.toolkit", 3),
        };

        public static void Run()
        {
            AddPackages();
            Configure();
        }

        public static void AddPackages()
        {
            var req = Client.AddAndRemove(Packages, null);
            while (!req.IsCompleted) Thread.Sleep(50);
            if (req.Status != StatusCode.Success)
                throw new Exception("Ajout des paquets échoué : " + req.Error?.message);

            foreach (var p in req.Result)
                Debug.Log($"[VRFPS] paquet {p.name} {p.version}");

            foreach (var (name, major) in RequiredMajors)
            {
                var info = req.Result.FirstOrDefault(p => p.name == name)
                           ?? throw new Exception($"Paquet manquant : {name}");
                int got = int.Parse(info.version.Split('.')[0]);
                if (got != major)
                    throw new Exception($"{name} {info.version} : majeure {major} attendue");
            }
            Debug.Log("[VRFPS] paquets OK");
        }

        public static void Configure()
        {
#if VRFPS_HAS_URP && VRFPS_HAS_OPENXR
            ConfigureUrp();
            ConfigureXr();
            ConfigureInput();
            ImportTmpEssentials();
            AssetDatabase.SaveAssets();
            Debug.Log("[VRFPS] configuration OK");
#else
            throw new Exception("Paquets URP/OpenXR absents : lancer AddPackages d'abord");
#endif
        }

#if VRFPS_HAS_URP
        const string UrpPath = "Assets/VRFPS/Settings/URP.asset";
        const string RendererPath = "Assets/VRFPS/Settings/URP_Renderer.asset";

        static void ConfigureUrp()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (asset == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, UrpPath);
            }
            asset.msaaSampleCount = 4; // MSAA x4 : net en VR, abordable sur une 4060
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            EditorUtility.SetDirty(asset);
        }
#endif

#if VRFPS_HAS_OPENXR
        static void ConfigureXr()
        {
            const BuildTargetGroup group = BuildTargetGroup.Standalone;

            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                    out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = false; // le jeu démarre le casque lui-même, quand le joueur le choisit (XrStart)
            if (!XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, group)
                && !general.Manager.activeLoaders.Any(l => l is OpenXRLoader))
                throw new Exception("Impossible d'activer le loader OpenXR");

            FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group)
                           ?? throw new Exception("OpenXRSettings introuvables");
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            var wanted = new[]
            {
                typeof(OculusTouchControllerProfile),
                typeof(ValveIndexControllerProfile),
                typeof(HTCViveControllerProfile),
            };
            foreach (var t in wanted)
            {
                var f = settings.GetFeature(t) ?? throw new Exception("Profil introuvable : " + t.Name);
                f.enabled = true;
            }
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(general);
        }
#endif

        /// <summary>Polices et shaders TextMeshPro (compatibles rendu stéréo instancié), importés une fois.</summary>
        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
            var ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui")
                       ?? throw new Exception("Paquet com.unity.ugui introuvable");
            var pkg = System.IO.Path.Combine(ugui.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
            // En batch, l'import n'est pas terminé quand -quit ferme Unity : utiliser plutôt
            //   Unity -batchmode -quit -projectPath . -importPackage "<ugui>/Package Resources/TMP Essential Resources.unitypackage"
            Debug.LogWarning("[VRFPS] import TMP Essentials lancé ; en batch, passer par -importPackage");
        }

        static void ConfigureInput()
        {
            // 1 = Input System uniquement
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            var so = new SerializedObject(ps);
            var prop = so.FindProperty("activeInputHandler");
            prop.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
