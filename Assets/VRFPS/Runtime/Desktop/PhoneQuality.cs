using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRFPS.Desktop
{
    /// <summary>Réglages d'image du téléphone, au démarrage. Rien n'est touché sur PC (sauf « -image-telephone », pour mesurer) ni au casque.</summary>
    public static class PhoneQuality
    {
        /// <summary>Ces réglages sont en place (téléphone, ou PC qui les mesure).</summary>
        public static bool On { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            if (!Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs() ?? Array.Empty<string>(), "-image-telephone") < 0) return;
            On = true;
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
            FineShadows(urp);
            new GameObject("Garde fluidité").AddComponent<PhoneSmoothness>().Pipeline = urp;
            urp.maxAdditionalLightsCount = 1;
            // Ombres de contact : trop chères pour une puce de téléphone.
            foreach (var data in urp.rendererDataList)
                if (data)
                    foreach (var feature in data.rendererFeatures)
                        if (feature) feature.SetActive(false);
        }

        /// <summary>Deux zones de 1024 points : 2 cm par point autour du joueur (pieds de banc, armes), et des ombres jusqu'à 55 m.</summary>
        public static void FineShadows(UniversalRenderPipelineAsset urp)
        {
            urp.shadowDistance = 55f;
            urp.shadowCascadeCount = 2;
            urp.cascade2Split = 0.12f;
            urp.mainLightShadowmapResolution = 2048;
        }

        /// <summary>Téléphone trop lent : une zone, moins loin.</summary>
        public static void LightShadows(UniversalRenderPipelineAsset urp)
        {
            urp.shadowDistance = 35f;
            urp.shadowCascadeCount = 1;
            urp.mainLightShadowmapResolution = 1024;
        }
    }

    /// <summary>Si l'image rame plusieurs secondes de suite, les ombres s'allègent, une fois pour toutes.</summary>
    public class PhoneSmoothness : MonoBehaviour
    {
        /// <summary>Au-delà de cette durée moyenne (s) pendant autant de secondes, on allège.</summary>
        public const float SlowFrame = 1f / 40f, Patience = 6f;
        public UniversalRenderPipelineAsset Pipeline;
        float _mean, _slow;

        void Awake() => DontDestroyOnLoad(gameObject);

        void Update()
        {
            if (Step(Time.unscaledDeltaTime)) { PhoneQuality.LightShadows(Pipeline); Destroy(gameObject); }
        }

        /// <summary>Vrai quand il faut alléger. Une image isolée très longue (chargement) ne compte pas.</summary>
        public bool Step(float dt)
        {
            if (dt > 0.25f) { _slow = 0f; return false; }
            _mean = _mean <= 0f ? dt : Mathf.Lerp(_mean, dt, 0.05f);
            _slow = _mean > SlowFrame ? _slow + dt : 0f;
            return _slow >= Patience;
        }
    }
}
