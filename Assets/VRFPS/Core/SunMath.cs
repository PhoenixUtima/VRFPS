using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Heures proposées (en attendant un cycle qui défile) : 17 h = la lumière d'origine du stand.</summary>
    public enum DayPreset : byte { Dawn, Noon, Afternoon, Dusk, MoonNight, DarkNight }

    /// <summary>Tout ce qu'une heure règle : lumière principale (soleil ou lune), ambiance, brouillard, ciel, exposition.</summary>
    public struct SkyState
    {
        public float Hour;
        /// <summary>Rotation de la lumière directionnelle (son avant = sens de la lumière).</summary>
        public Quaternion LightRotation;
        public Color LightColor;
        public float LightIntensity;
        /// <summary>La lumière principale joue la lune (une seule lumière directionnelle, une seule carte d'ombres).</summary>
        public bool IsMoon;
        public bool Shadows;
        public float ShadowStrength;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color FogColor;
        /// <summary>Exposition du ciel procédural ; la nuit, il garde sa forme mais très assombri.</summary>
        public float SkyExposure;
        public bool SunDisk;
        /// <summary>Exposition du post-traitement (l'œil s'adapte : plus haute quand il fait sombre).</summary>
        public float PostExposure;
        /// <summary>Plafonniers de l'auvent et lampes des cibles allumés.</summary>
        public bool FloodLights;
        /// <summary>0 = plein jour, 1 = nuit noire (luminosité des réticules, gain de la vision nocturne…).</summary>
        public float Darkness;
        /// <summary>Couleurs éteintes à toute heure (choix du joueur : « pas censé être un jeu joyeux ») : points de saturation retirés, 0 à 40.</summary>
        public float Muted;
    }

    /// <summary>
    /// Course du soleil simplifiée et préréglages d'heure. Le stand regarde vers +Z ; le soleil passe de la droite
    /// (matin) à l'arrière gauche (soir), 15° de cap par heure, hauteur en sinus entre 6 h et 18 h,
    /// calée pour que 17 h donne exactement l'éclairage d'origine (17° de hauteur, cap 55°).
    /// </summary>
    public static class SunMath
    {
        public const DayPreset Default = DayPreset.Afternoon;

        const float RefHour = 17f, RefElevation = 17f, RefAzimuth = 55f, DegPerHour = 15f;
        /// <summary>Hauteur à midi, déduite du calage de 17 h.</summary>
        public static readonly float NoonElevation = RefElevation / Mathf.Sin(Mathf.PI * (RefHour - 6f) / 12f);

        /// <summary>Hauteur du soleil (degrés, négative sous l'horizon).</summary>
        public static float Elevation(float hour) => NoonElevation * Mathf.Sin(Mathf.PI * (hour - 6f) / 12f);

        /// <summary>Cap de la lumière (rotation Y, degrés).</summary>
        public static float Azimuth(float hour) => RefAzimuth + (hour - RefHour) * DegPerHour;

        public static Quaternion SunRotation(float hour) => Quaternion.Euler(Elevation(hour), Azimuth(hour), 0f);

        /// <summary>La lune : haute, derrière le tireur, les cibles éclairées de face.</summary>
        public static readonly Quaternion MoonRotation = Quaternion.Euler(38f, 25f, 0f);

        /// <summary>Obscurité de 17 h : en dessous, plein jour pour les textes et voyants.</summary>
        const float DayDarkness = 0.1f;

        /// <summary>
        /// Facteur de couleur des éléments non éclairés (textes, écrans) : 1 de jour (17 h compris), descend
        /// linéairement jusqu'à <paramref name="nightScale"/> en nuit noire. Lisibles, sans briller dans le noir.
        /// </summary>
        public static float NightTint(float darkness, float nightScale) =>
            1f - (1f - nightScale) * Mathf.Clamp01((darkness - DayDarkness) / (1f - DayDarkness));

        public static string Name(DayPreset preset) => preset switch
        {
            DayPreset.Dawn => "Aube",
            DayPreset.Noon => "Midi",
            DayPreset.Afternoon => "17 h",
            DayPreset.Dusk => "Crépuscule",
            DayPreset.MoonNight => "Nuit de pleine lune",
            _ => "Nuit noire",
        };

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static SkyState Get(DayPreset preset)
        {
            switch (preset)
            {
                case DayPreset.Dawn:
                    return Day(6.75f, C(0.96f, 0.80f, 0.70f), 1.2f, 0.8f,
                        C(0.36f, 0.42f, 0.56f), C(0.56f, 0.47f, 0.44f), C(0.20f, 0.18f, 0.16f),
                        C(0.64f, 0.62f, 0.64f), 1.0f, 0.45f, false, 0.3f, 26f);
                case DayPreset.Noon:
                    // Soleil haut : le sol à plat reçoit presque toute la lumière directe, d'où une intensité
                    // modérée pour que le gravier ne soit pas éblouissant (au plus 2× le sol de 17 h).
                    return Day(12f, C(0.98f, 0.97f, 0.94f), 1.02f, 0.85f,
                        C(0.61f, 0.71f, 0.87f), C(0.67f, 0.67f, 0.64f), C(0.36f, 0.33f, 0.28f),
                        C(0.74f, 0.78f, 0.82f), 1.2f, -0.15f, false, 0f, 24f);
                case DayPreset.Dusk:
                    return Day(17.85f, C(1f, 0.52f, 0.32f), 0.7f, 0.6f,
                        C(0.20f, 0.22f, 0.34f), C(0.38f, 0.28f, 0.25f), C(0.10f, 0.09f, 0.09f),
                        C(0.36f, 0.30f, 0.33f), 0.8f, 0.7f, true, 0.55f, 16f);
                case DayPreset.MoonNight:
                    return Night(0f, C(0.60f, 0.70f, 1f), 0.3f, true,
                        C(0.05f, 0.07f, 0.13f), C(0.04f, 0.05f, 0.08f), C(0.02f, 0.02f, 0.03f),
                        C(0.04f, 0.05f, 0.08f), 0.06f, 1.3f, 0.85f);
                case DayPreset.DarkNight:
                    return Night(2f, C(0.50f, 0.60f, 0.90f), 0.05f, false,
                        C(0.012f, 0.015f, 0.030f), C(0.010f, 0.012f, 0.020f), C(0.005f, 0.005f, 0.008f),
                        C(0.010f, 0.012f, 0.020f), 0.012f, 1.6f, 1f);
                default:
                    // 17 h : l'image de référence du jeu. Soleil bas mais pâle, couleurs éteintes, ombres bleutées.
                    return Day(RefHour, C(1f, 0.88f, 0.74f), 1.65f, 0.86f,
                        C(0.60f, 0.70f, 0.86f), C(0.66f, 0.63f, 0.58f), C(0.36f, 0.32f, 0.26f),
                        C(0.66f, 0.65f, 0.60f), 1.2f, 0.02f, false, DayDarkness, 20f);
            }
        }

        static SkyState Day(float hour, Color light, float intensity, float shadowStrength, Color sky, Color equator,
            Color ground, Color fog, float skyExposure, float postExposure, bool floodLights, float darkness, float muted) => new SkyState
        {
            Hour = hour, LightRotation = SunRotation(hour), LightColor = light, LightIntensity = intensity,
            IsMoon = false, Shadows = true, ShadowStrength = shadowStrength,
            AmbientSky = sky, AmbientEquator = equator, AmbientGround = ground, FogColor = fog,
            SkyExposure = skyExposure, SunDisk = true, PostExposure = postExposure, FloodLights = floodLights, Darkness = darkness, Muted = muted,
        };

        static SkyState Night(float hour, Color light, float intensity, bool shadows, Color sky, Color equator,
            Color ground, Color fog, float skyExposure, float postExposure, float darkness) => new SkyState
        {
            Hour = hour, LightRotation = MoonRotation, LightColor = light, LightIntensity = intensity,
            IsMoon = true, Shadows = shadows, ShadowStrength = shadows ? 0.55f : 0f,
            AmbientSky = sky, AmbientEquator = equator, AmbientGround = ground, FogColor = fog,
            SkyExposure = skyExposure, SunDisk = false, PostExposure = postExposure, FloodLights = true, Darkness = darkness, Muted = 14f,
        };
    }
}
