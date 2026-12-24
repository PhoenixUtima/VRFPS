using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Appli Android (APK à installer soi-même). Demande le module Android d'Unity. Batch : -buildTarget Android -executeMethod VRFPS.EditorTools.PhoneBuild.Build</summary>
    public static class PhoneBuild
    {
        public const string Output = "Builds/Telephone/VRFPS.apk", Id = "com.phoenixutima.vrfps";

        [MenuItem("VRFPS/Construire l'appli Android")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) throw new Exception("[VRFPS] module Android d'Unity absent");
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, Id);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.bundleVersionCode = VRFPS.Core.UpdateRules.Code(PlayerSettings.bundleVersion); // plus grand à chaque version : Android installe par-dessus
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var sdk = SdkPath();
            var before = (string)sdk.GetValue(null);
            var own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), OwnSdk);
            if (Directory.Exists(own)) sdk.SetValue(null, own);
            try { Make(); }
            finally { sdk.SetValue(null, before); }
        }

        /// <summary>Outils Android avec CMake, absent de ceux installés avec Unity ; rendu au réglage d'avant après la construction.</summary>
        const string OwnSdk = "UnityAndroid/pret/SDK";

        /// <summary>Par son nom : ce réglage n'existe que si le module Android est installé.</summary>
        static System.Reflection.PropertyInfo SdkPath() =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Android.AndroidExternalToolsSettings")).First(t => t != null).GetProperty("sdkRootPath");

        static void Make()
        {
            Branding.Apply();
            var name = PlayerSettings.productName;
            PlayerSettings.productName = "VRFPS"; // sur PC le nom du dossier des réglages en dépend : il n'y change pas
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Output,
                target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC,
            });
            PlayerSettings.productName = name;
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("[VRFPS] appli Android : " + report.SummarizeErrors());
            Debug.Log($"[VRFPS] appli prête : {Output}, {report.summary.totalSize / 1048576} Mo");
        }
    }
}
