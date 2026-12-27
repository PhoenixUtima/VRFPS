using UnityEngine;

namespace VRFPS.Core
{
    public enum WeatherKind : byte { Clear, Rain, Fog, Storm }

    /// <summary>
    /// Temps qu'il fait dans une ville : tiré avec elle, ou choisi par l'hôte. Il compte pour tout le monde pareil : on voit et on entend moins
    /// loin, les bots aussi.
    /// </summary>
    public static class WeatherRules
    {
        /// <summary>Réglage « Météo » : 0 au hasard, puis un de plus que <see cref="WeatherKind"/>.</summary>
        public static readonly string[] Names = { "Au hasard", "Dégagé", "Pluie", "Brouillard", "Orage" };
        /// <summary>Mots de la ligne de commande « -temps », dans le même ordre.</summary>
        public static readonly string[] Words = { "", "clair", "pluie", "brouillard", "orage" };

        /// <summary>Temps de cette ville. Une partie sur deux est dégagée.</summary>
        public static WeatherKind Of(int seed, int pick)
        {
            if (pick > 0) return (WeatherKind)Mathf.Min(pick - 1, (int)WeatherKind.Storm);
            int n = (int)(Hash(seed, 77) * 100f);
            return n < 48 ? WeatherKind.Clear : n < 72 ? WeatherKind.Rain : n < 86 ? WeatherKind.Fog : WeatherKind.Storm;
        }

        static float Hash(int seed, int n)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)n * 40503u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Force de la pluie, 0 à 1.</summary>
        public static float Rain(WeatherKind k) => k == WeatherKind.Storm ? 1f : k == WeatherKind.Rain ? 0.6f : 0f;
        /// <summary>Un bot ne voit pas plus loin (m) : à peu près là où un joueur ne distingue plus un homme.</summary>
        public static float Sight(WeatherKind k) => k == WeatherKind.Fog ? 38f : k == WeatherKind.Storm ? 75f : k == WeatherKind.Rain ? 110f : float.PositiveInfinity;
        /// <summary>Ce que la pluie laisse d'un bruit de pas, d'arme ou de voix.</summary>
        public static float Hearing(WeatherKind k) => k == WeatherKind.Storm ? 0.6f : k == WeatherKind.Rain ? 0.75f : 1f;
        /// <summary>Brume : distances où elle commence et où elle cache tout (m).</summary>
        public static Vector2 Fog(WeatherKind k) =>
            k == WeatherKind.Fog ? new Vector2(1f, 62f) : k == WeatherKind.Storm ? new Vector2(4f, 190f) : k == WeatherKind.Rain ? new Vector2(8f, 300f) : new Vector2(15f, 950f);

        /// <summary>L'éclairage de cette heure sous ce temps : soleil voilé, ombres molles, couleurs grises.</summary>
        public static SkyState Dress(SkyState s, WeatherKind k)
        {
            if (k == WeatherKind.Clear) return s;
            float sun = k == WeatherKind.Fog ? 0.3f : k == WeatherKind.Rain ? 0.28f : 0.16f;
            float dim = k == WeatherKind.Fog ? 0.95f : k == WeatherKind.Rain ? 0.78f : 0.58f;
            s.LightColor = Color.Lerp(s.LightColor, Grey(s.LightColor), 0.7f);
            s.LightIntensity *= sun;
            s.ShadowStrength *= 0.55f;
            s.SunDisk = false;
            s.Muted = Mathf.Max(s.Muted, k == WeatherKind.Rain ? 28f : 32f);
            s.AmbientSky = Cool(s.AmbientSky, dim * 1.6f); // sans soleil, c'est tout le ciel qui éclaire le sol
            s.AmbientEquator = Cool(s.AmbientEquator, dim * 1.2f);
            s.AmbientGround = Cool(s.AmbientGround, dim);
            s.FogColor = Cool(s.FogColor, dim);
            s.SkyExposure *= dim * 0.6f;
            s.PostExposure += k == WeatherKind.Storm ? 0.12f : 0.05f; // l'œil s'habitue
            return s;
        }

        static Color Grey(Color c) { float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; return new Color(g, g, g); }
        static Color Cool(Color c, float dim) => Color.Lerp(c, Grey(c) * new Color(0.95f, 1f, 1.06f), 0.75f) * dim;

        // ---------- Orage ----------

        /// <summary>Au plus un éclair par tranche de temps : jamais de clignotement.</summary>
        public const float BoltEvery = 15f;
        const float SoundSpeed = 340f;

        /// <summary>Éclair numéro n de cette ville : moment (s), direction (degrés), distance (m). Pareil sur toutes les machines, sans message.</summary>
        public static (float at, float bearing, float distance) Bolt(int seed, int n) =>
            (n * BoltEvery + Hash(seed, n * 3) * (BoltEvery - 6f), Hash(seed, n * 3 + 1) * 360f, Mathf.Lerp(250f, 2200f, Hash(seed, n * 3 + 2)));

        /// <summary>Le tonnerre arrive après, d'autant plus tard qu'il est loin.</summary>
        public static float ThunderDelay(float distance) => distance / SoundSpeed;
        public static float ThunderVolume(float distance) => Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(250f, 2200f, distance));

        /// <summary>Lueur, 0 à 1, tant de secondes après l'éclair : elle monte vite, faiblit, reprend un peu, puis s'éteint doucement.</summary>
        public static float Flash(float since)
        {
            if (since < 0f || since > 0.9f) return 0f;
            float first = since < 0.05f ? since / 0.05f : Mathf.Exp(-(since - 0.05f) * 7f);
            float again = since < 0.2f ? 0f : 0.35f * Mathf.Clamp01((since - 0.2f) / 0.05f) * Mathf.Exp(-(since - 0.2f) * 6f);
            return Mathf.Clamp01(first + again) * Mathf.Clamp01((0.9f - since) / 0.2f);
        }
    }
}
