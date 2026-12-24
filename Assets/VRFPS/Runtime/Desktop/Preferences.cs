using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Réglages de cette machine (page Réglages du menu) : gardés d'une fois sur l'autre, appliqués au démarrage.</summary>
    public static class Preferences
    {
        const string VolumeKey = "VRFPS.Volume", MouseKey = "VRFPS.Souris", QualityKey = "VRFPS.Image", HeadsetKey = "VRFPS.Casque";

        /// <summary>Dernier choix : casque, clavier, ou jamais choisi (null).</summary>
        public static bool? Headset
        {
            get => PlayerPrefs.HasKey(HeadsetKey) ? PlayerPrefs.GetInt(HeadsetKey) == 1 : (bool?)null;
            set { if (value.HasValue) PlayerPrefs.SetInt(HeadsetKey, value.Value ? 1 : 0); else PlayerPrefs.DeleteKey(HeadsetKey); PlayerPrefs.Save(); }
        }

        public static MenuChoices Load() => new MenuChoices(PlayerPrefs.GetInt(VolumeKey, MenuChoices.Default.Volume),
            PlayerPrefs.GetInt(MouseKey, MenuChoices.Default.Mouse), PlayerPrefs.GetInt(QualityKey, MenuChoices.Default.Quality));

        public static void Save(MenuChoices c)
        {
            PlayerPrefs.SetInt(VolumeKey, c.Volume);
            PlayerPrefs.SetInt(MouseKey, c.Mouse);
            PlayerPrefs.SetInt(QualityKey, c.Quality);
            PlayerPrefs.Save();
            Apply(c);
        }

        /// <summary>Degrés par point de souris.</summary>
        public static float Sensitivity => Load().Mouse * 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            s_scale = -1f;
            if (!Application.isEditor) Apply(Load());
        }

        static float s_scale = -1f, s_shadows;
        static int s_msaa;

        static void Apply(MenuChoices c)
        {
            AudioListener.volume = c.Volume / 10f;
            // L'éditeur garderait ces valeurs dans le réglage du projet.
            if (Application.isEditor || Application.isMobilePlatform || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return;
            if (s_scale < 0f) (s_scale, s_shadows, s_msaa) = (urp.renderScale, urp.shadowDistance, urp.msaaSampleCount);
            urp.renderScale = s_scale * (c.Quality == 0 ? 0.75f : 1f);
            urp.shadowDistance = s_shadows * (c.Quality == 0 ? 0.55f : c.Quality == 2 ? 1.5f : 1f);
            urp.msaaSampleCount = c.Quality == 0 ? Mathf.Min(2, s_msaa) : c.Quality == 2 ? Mathf.Max(8, s_msaa) : s_msaa;
        }
    }
}
