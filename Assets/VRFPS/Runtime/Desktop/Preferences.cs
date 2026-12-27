using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>Réglages de cette machine (page Réglages du menu) : gardés d'une fois sur l'autre, appliqués au démarrage.</summary>
    public static class Preferences
    {
        const string VolumeKey = "VRFPS.Volume", MouseKey = "VRFPS.Souris", QualityKey = "VRFPS.Image", HeadsetKey = "VRFPS.Casque", WindowKey = "VRFPS.Fenetre", SteadyKey = "VRFPS.Stable", FilmKey = "VRFPS.Camera", CampKey = "VRFPS.Camp", EarsKey = "VRFPS.Oreilles", WordsKey = "VRFPS.Abattu";

        /// <summary>Camp choisi à l'accueil (<see cref="Camps.Names"/>) : l'emblème de son tampon. Ni équipe, ni règle.</summary>
        public static int Camp { get => Mathf.Clamp(PlayerPrefs.GetInt(CampKey, 1), 0, 1); set => PlayerPrefs.SetInt(CampKey, value); }

        /// <summary>L'image ne suit pas le balancement des pas.</summary>
        public static bool Steady { get; private set; }

        /// <summary>Image d'une caméra portée (<see cref="FilmLook"/>).</summary>
        public static bool Film { get; private set; } = true;

        /// <summary>Oreilles qui sifflent après une explosion proche : 0 non, 1 doux, 2 normal.</summary>
        public static int Ears { get; private set; } = 2;

        /// <summary>Ce que dit la radio, écrit en bas de l'image.</summary>
        public static bool Words { get; private set; } = true;

        /// <summary>Dernier choix : casque, clavier, ou jamais choisi (null).</summary>
        public static bool? Headset
        {
            get => PlayerPrefs.HasKey(HeadsetKey) ? PlayerPrefs.GetInt(HeadsetKey) == 1 : (bool?)null;
            set { if (value.HasValue) PlayerPrefs.SetInt(HeadsetKey, value.Value ? 1 : 0); else PlayerPrefs.DeleteKey(HeadsetKey); PlayerPrefs.Save(); }
        }

        public static MenuChoices Load() => new MenuChoices(PlayerPrefs.GetInt(VolumeKey, MenuChoices.Default.Volume),
            PlayerPrefs.GetInt(MouseKey, MenuChoices.Default.Mouse), PlayerPrefs.GetInt(QualityKey, MenuChoices.Default.Quality), PlayerPrefs.GetInt(WindowKey, 0) == 1,
            PlayerPrefs.GetInt(SteadyKey, 0) == 1, PlayerPrefs.GetInt(FilmKey, 1) == 1, PlayerPrefs.GetInt(EarsKey, MenuChoices.Default.Ears), PlayerPrefs.GetInt(WordsKey, 1) == 1);

        public static void Save(MenuChoices c)
        {
            PlayerPrefs.SetInt(VolumeKey, c.Volume);
            PlayerPrefs.SetInt(MouseKey, c.Mouse);
            PlayerPrefs.SetInt(QualityKey, c.Quality);
            PlayerPrefs.SetInt(WindowKey, c.Window ? 1 : 0);
            PlayerPrefs.SetInt(SteadyKey, c.Steady ? 1 : 0);
            PlayerPrefs.SetInt(FilmKey, c.Film ? 1 : 0);
            PlayerPrefs.SetInt(EarsKey, c.Ears);
            PlayerPrefs.SetInt(WordsKey, c.Words ? 1 : 0);
            PlayerPrefs.Save();
            Apply(c);
        }

        /// <summary>Degrés par point de souris.</summary>
        public static float Sensitivity => Load().Mouse * 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            s_scale = -1f;
            if (Application.isEditor) return;
            Apply(Load());
            if (!Application.isMobilePlatform && !Application.isBatchMode) new GameObject("Plein écran").AddComponent<FullScreenKey>();
        }

        /// <summary>La ligne de commande impose la taille de l'image (essais côte à côte) : ne pas y toucher.</summary>
        static readonly bool s_sized = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-screen-"));

        /// <summary>
        /// Dit au système plein écran ou fenêtre à chaque lancement : Unity rouvrirait sinon le jeu comme il l'a laissé, même après un essai
        /// en fenêtre.
        /// </summary>
        static void Frame(bool window)
        {
            var d = Display.main;
            if (window) UnityEngine.Screen.SetResolution(d.systemWidth * 3 / 4, d.systemHeight * 3 / 4, FullScreenMode.Windowed);
            else UnityEngine.Screen.SetResolution(d.systemWidth, d.systemHeight, FullScreenMode.FullScreenWindow);
        }

        public static void ToggleWindow()
        {
            var c = Load();
            Save(new MenuChoices(c.Volume, c.Mouse, c.Quality, !c.Window, c.Steady, c.Film, c.Ears, c.Words));
        }

        static bool? s_window;

        static float s_scale = -1f, s_shadows;
        static int s_msaa;

        /// <summary>On joue à l'écran, pas au casque : l'image peut être plus fine.</summary>
        public static void OnScreen()
        {
            if (!Application.isEditor) Apply(Load());
        }

        static void Apply(MenuChoices c)
        {
            AudioListener.volume = c.Volume / 10f;
            Steady = c.Steady;
            Film = c.Film;
            Ears = c.Ears;
            Words = c.Words;
            // L'éditeur garderait ces valeurs dans le réglage du projet.
            if (Application.isEditor || Application.isMobilePlatform || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return;
            if (s_window != c.Window && !(s_sized && s_window == null)) Frame(c.Window);
            s_window = c.Window;
            if (s_scale < 0f) (s_scale, s_shadows, s_msaa) = (urp.renderScale, urp.shadowDistance, urp.msaaSampleCount);
            urp.renderScale = s_scale * (c.Quality == 0 ? 0.75f : 1f);
            // À l'écran, une carte d'ombres deux fois plus fine et plus lointaine ; au casque, tout est dessiné deux fois : on garde la sienne.
            bool flat = UI.HudEye.Centered;
            urp.shadowDistance = s_shadows * (c.Quality == 0 ? 0.55f : c.Quality == 2 ? 1.6f : flat ? 1.25f : 1f);
            urp.mainLightShadowmapResolution = flat && c.Quality > 0 ? 4096 : 2048;
            urp.msaaSampleCount = c.Quality == 0 ? Mathf.Min(2, s_msaa) : c.Quality == 2 ? Mathf.Max(8, s_msaa) : s_msaa;
        }
    }
}
