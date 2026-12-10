using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Exécutable du jeu, casque ou clavier-souris au choix (tools/jouer.cmd, tools/clavier.cmd). À refaire quand le jeu change : les deux joueurs
    /// doivent avoir la même version. Batch : -executeMethod VRFPS.EditorTools.KeyboardBuild.Build
    /// </summary>
    public static class KeyboardBuild
    {
        public const string Output = "Builds/Clavier/VRFPS.exe";

        [MenuItem("VRFPS/Construire le jeu")]
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("[VRFPS] construction du jeu : " + report.SummarizeErrors());
            Debug.Log("[VRFPS] jeu prêt : " + Output);
        }
    }
}
