using System;
using System.IO;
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

        /// <summary>cloudflared livré avec le jeu (licence Apache 2.0 jointe) : celui installé sur ce PC, trop gros pour le dépôt.</summary>
        static void AddBridge()
        {
            var source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "cloudflared", "cloudflared.exe");
            if (!File.Exists(source)) throw new Exception("[VRFPS] cloudflared absent de ce PC, le jeu ne pourrait pas ouvrir de partie sur Internet : " + source);
            var folder = Path.Combine(Path.GetDirectoryName(Output), VRFPS.Net.BridgeHost.Folder);
            Directory.CreateDirectory(folder);
            File.Copy(source, Path.Combine(folder, "cloudflared.exe"), true);
            File.Copy("tools/cloudflared/LICENSE", Path.Combine(folder, "LICENSE.txt"), true);
        }

        /// <summary>
        /// Unity interroge le logiciel du casque avant la première image, pour choisir la carte graphique : s'il est bloqué, le jeu ne s'ouvre
        /// jamais. Sans cette ligne il n'est contacté que quand le joueur choisit le casque, sous la garde de <see cref="VRFPS.Desktop.XrStart"/>.
        /// </summary>
        static void LeaveHeadsetAlone()
        {
            var path = Path.Combine(Path.GetDirectoryName(Output), Path.GetFileNameWithoutExtension(Output) + "_Data", "boot.config");
            var lines = File.ReadAllLines(path);
            var kept = lines.Where(l => !l.StartsWith("xrsdk-pre-init-library")).ToArray();
            if (kept.Length == lines.Length) throw new Exception("[VRFPS] boot.config : la ligne du casque a changé de nom, le jeu pourrait rester bloqué par lui");
            File.WriteAllLines(path, kept);
        }

        [MenuItem("VRFPS/Construire le jeu")]
        public static void Build()
        {
            Branding.Apply();
            PlayerSettings.enableFrameTimingStats = true; // durées par fil et par carte graphique, pour « -bilan »
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None, // sans compression : tools/paquet-maj.sh doit pouvoir y chercher les données privées
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("[VRFPS] construction du jeu : " + report.SummarizeErrors());
            LeaveHeadsetAlone();
            AddBridge();
            Debug.Log("[VRFPS] jeu prêt : " + Output);
        }
    }
}
