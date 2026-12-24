using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRFPS.Desktop
{
    /// <summary>Réglages d'image du téléphone, au démarrage. Rien n'est touché sur PC ni au casque.</summary>
    public static class PhoneQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            if (!Application.isMobilePlatform) return;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            // Détails lointains plus tôt remplacés ; les seuils de la ville sont corrigés de ce réglage.
            QualitySettings.lodBias = 0.8f;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return;
            // Environ 900 lignes au plus : au-delà, l'écran du téléphone ne montre plus la différence.
            urp.renderScale = Mathf.Clamp(900f / Mathf.Min(Screen.width, Screen.height), 0.55f, 1f);
            urp.msaaSampleCount = 2;
            urp.shadowDistance = 35f;
            urp.shadowCascadeCount = 1;
            urp.mainLightShadowmapResolution = 1024;
            urp.maxAdditionalLightsCount = 1;
            // Ombres de contact : trop chères pour une puce de téléphone.
            foreach (var data in urp.rendererDataList)
                if (data)
                    foreach (var feature in data.rendererFeatures)
                        if (feature) feature.SetActive(false);
        }
    }
}
