using UnityEngine;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.Urban
{
    /// <summary>
    /// Vent de la ville : les nuages avancent dans le ciel, et leurs ombres glissent sur les rues, les champs et les montagnes, dans le même sens que
    /// les fumées. Une seule petite image, projetée par le soleil ; rien la nuit, ni quand il pleut (plus d'ombre du tout).
    /// </summary>
    public sealed class CloudShadows : MonoBehaviour
    {
        /// <summary>Sens du vent (x, z) : celui des fumées.</summary>
        public static readonly Vector2 Wind = new Vector2(0.8f, 0.4f).normalized;
        /// <summary>Une image couvre tant de mètres ; vitesse des ombres au sol (m/s) ; part de soleil qui reste sous un nuage.</summary>
        public const float Tile = 520f, Speed = 7f, Under = 0.38f;
        public const int Side = 128;
        static readonly int CloudsId = Shader.PropertyToID("_VRFPS_Clouds");
        Texture2D _shade;
        Light _sun;

        public static bool Shades(WeatherKind weather, float darkness) => weather == WeatherKind.Clear && darkness < 0.5f;

        void OnEnable() => Shader.SetGlobalVector(CloudsId, new Vector4(Wind.x, Wind.y, 1f / 90f, 0f));

        void OnDisable()
        {
            Shader.SetGlobalVector(CloudsId, Vector4.zero);
            Clear();
        }

        void OnDestroy() { if (_shade) Destroy(_shade); }

        void Clear()
        {
            if (_sun) _sun.cookie = null;
            _sun = null;
        }

        void LateUpdate()
        {
            var day = TimeOfDay.Current;
            if (!day || !day.Sun || !City.Playing || !Shades(day.Weather, day.Darkness)) { Clear(); return; }
            if (!_shade) _shade = Paint(City.Current.Seed);
            if (_sun != day.Sun)
            {
                Clear();
                _sun = day.Sun;
                _sun.cookie = _shade;
            }
            var data = _sun.GetUniversalAdditionalLightData();
            // Soleil bas : l'image s'étirerait au sol ; elle est tassée d'autant.
            float tall = Tile * Mathf.Clamp(-_sun.transform.forward.y, 0.2f, 1f);
            data.lightCookieSize = new Vector2(Tile, tall);
            // Le déplacement au sol, vu depuis le soleil.
            var move = new Vector3(Wind.x, 0f, Wind.y) * (Speed * Time.time);
            var local = Quaternion.Inverse(_sun.transform.rotation) * move;
            data.lightCookieOffset = new Vector2(Mathf.Repeat(local.x, Tile), Mathf.Repeat(local.y, tall));
        }

        /// <summary>Taches douces qui se répètent sans raccord : 1 au soleil, moins sous un nuage.</summary>
        public static float[] Shade(int seed)
        {
            float ox = 40f + (seed & 0xff) * 1.7f, oy = 40f + (seed >> 8 & 0xff) * 1.3f; // loin de zéro : ce bruit s'y replie comme un miroir
            float Wrapped(float x, float y, float f)
            {
                float N(float a, float b) => Mathf.PerlinNoise(ox + a * f, oy + b * f);
                return Mathf.Lerp(Mathf.Lerp(N(x, y), N(x - 1f, y), x), Mathf.Lerp(N(x, y - 1f), N(x - 1f, y - 1f), x), y);
            }
            var all = new float[Side * Side];
            for (int j = 0; j < Side; j++)
                for (int i = 0; i < Side; i++)
                {
                    float x = i / (float)Side, y = j / (float)Side, n = Wrapped(x, y, 4f) * 0.62f + Wrapped(x, y, 9f) * 0.26f + Wrapped(x, y, 19f) * 0.12f;
                    all[j * Side + i] = n;
                }
            // La moitié au soleil, un bon quart à l'ombre, le reste en bord doux : pareil pour toutes les villes.
            var sorted = (float[])all.Clone();
            System.Array.Sort(sorted);
            float from = sorted[all.Length / 2], full = sorted[all.Length * 7 / 10];
            for (int k = 0; k < all.Length; k++) all[k] = Mathf.Lerp(1f, Under, Mathf.SmoothStep(0f, 1f, (all[k] - from) / (full - from)));
            return all;
        }

        static Texture2D Paint(int seed)
        {
            var t = new Texture2D(Side, Side, TextureFormat.RGBA32, true, true) { name = "Ombres des nuages", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var shade = Shade(seed);
            var px = new Color32[shade.Length];
            for (int k = 0; k < px.Length; k++) { byte v = (byte)(255f * shade[k]); px[k] = new Color32(v, v, v, v); }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
