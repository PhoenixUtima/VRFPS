using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Longues voix enregistrées (haut-parleurs, radio) : gardées compressées, chargées seulement quand elles servent.</summary>
    public class VoiceImportRules : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/VRFPS/Marechal/") && !assetPath.Contains("/Resources/VRFPS/Radio/")) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = true;
            imp.loadInBackground = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.45f;
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
        }
    }
}
