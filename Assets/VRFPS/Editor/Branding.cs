using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>Logo, icône et écran d'ouverture. Dessins : docs/da (logo.py), convertis en images dans Textures/Logo.</summary>
    public static class Branding
    {
        public const string Dir = ProceduralTextures.Dir + "/Logo";
        public static readonly Color Night = new Color(0.078f, 0.090f, 0.102f);

        public static Texture2D Logo => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Logo.png");

        /// <summary>À appeler avant chaque construction : les réglages du projet ne sont pas gardés d'une fois sur l'autre.</summary>
        public static void Apply()
        {
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Icon.png") }, IconKind.Any);
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.backgroundColor = Night;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            // Sa propre image : le jeu décharge celles de l'ouverture une fois passées, le menu n'aurait plus la sienne.
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/Splash.png")) };
        }
    }
}
