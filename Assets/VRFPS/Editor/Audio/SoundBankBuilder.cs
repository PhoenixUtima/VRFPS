using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Audio.Synth;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Génère tous les sons par synthèse (WAV 16 bits mono 48 kHz dans Assets/VRFPS/Audio) et la banque
    /// Resources/VRFPS/SoundBank.asset. Batch : -executeMethod VRFPS.EditorTools.SoundBankBuilder.Build
    /// (appelé aussi par SceneBuilder.BuildAll). Résultat reproductible : mêmes graines, mêmes octets.
    /// </summary>
    public static class SoundBankBuilder
    {
        public const string AudioRoot = "Assets/VRFPS/Audio";

        [MenuItem("VRFPS/Générer les sons")]
        public static void Build()
        {
            var written = new List<(SoundDef def, string[] paths)>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var def in SoundCatalog.All)
                {
                    var recorded = RecordedSounds.OnDisk(def.Id);
                    if (recorded.Count > 0) // enregistrement réel : remplace la synthèse
                    {
                        written.Add((def, recorded.ToArray()));
                        continue;
                    }
                    string folder = $"{AudioRoot}/{def.Folder}";
                    Directory.CreateDirectory(folder);
                    var paths = new string[def.Variants];
                    for (int v = 0; v < def.Variants; v++)
                    {
                        paths[v] = $"{folder}/{def.FileName(v)}";
                        var bytes = Wav.Encode(SoundCatalog.Render(def, v));
                        if (!File.Exists(paths[v]) || !SameBytes(paths[v], bytes)) File.WriteAllBytes(paths[v], bytes);
                    }
                    written.Add((def, paths));
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (var (def, paths) in written)
                foreach (var path in paths) ConfigureImporter(path, def);

            WriteBank(written);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRFPS] sons OK ({written.Count} sons, {CountClips(written)} clips)");
        }

        static int CountClips(List<(SoundDef def, string[] paths)> written)
        {
            int n = 0;
            foreach (var w in written) n += w.paths.Length;
            return n;
        }

        static bool SameBytes(string path, byte[] bytes)
        {
            var info = new FileInfo(path);
            if (info.Length != bytes.Length) return false;
            var old = File.ReadAllBytes(path);
            for (int i = 0; i < old.Length; i++) if (old[i] != bytes[i]) return false;
            return true;
        }

        /// <summary>
        /// PCM non compressé, décompressé au chargement : latence nulle pour les tirs et boucle du vent exacte
        /// (Vorbis ajouterait du remplissage au raccord). Environ 8 Mo en mémoire, acceptable sur PC VR.
        /// </summary>
        static void ConfigureImporter(string path, SoundDef def)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter imp)) return;
            var s = imp.defaultSampleSettings;
            bool changed = s.loadType != AudioClipLoadType.DecompressOnLoad || s.compressionFormat != AudioCompressionFormat.PCM ||
                           s.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate || !s.preloadAudioData ||
                           !imp.forceToMono || imp.loadInBackground;
            if (!changed) return;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
            imp.forceToMono = true;
            imp.loadInBackground = false;
            imp.SaveAndReimport();
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        static void WriteBank(List<(SoundDef def, string[] paths)> written)
        {
            EnsureFolder(Path.GetDirectoryName(SoundBank.AssetPath)!.Replace('\\', '/'));
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBank.AssetPath);
            bool create = bank == null;
            if (create) bank = ScriptableObject.CreateInstance<SoundBank>();
            bank.Entries.Clear();
            foreach (var (def, paths) in written)
            {
                var clips = new AudioClip[paths.Length];
                for (int i = 0; i < paths.Length; i++)
                {
                    clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                    if (!clips[i]) Debug.LogWarning("[VRFPS] clip introuvable : " + paths[i]);
                }
                bank.Entries.Add(new SoundBank.Entry
                {
                    Id = def.Id, Clips = clips, Volume = def.Volume, Spatial = def.Spatial,
                    MinDistance = def.MinDistance, MaxDistance = def.MaxDistance,
                    PitchJitter = def.PitchJitter, VolumeJitter = def.VolumeJitter,
                    Importance = def.Importance, MaxInstances = def.MaxInstances, Loop = def.Loop,
                });
            }
            if (create) AssetDatabase.CreateAsset(bank, SoundBank.AssetPath);
            EditorUtility.SetDirty(bank);
        }
    }
}
