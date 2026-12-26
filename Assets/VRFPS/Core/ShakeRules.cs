using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Secousse d'une explosion : forte tout près, plus rien au loin ; elle arrive avec le souffle, après la lumière.</summary>
    public static class ShakeRules
    {
        /// <summary>Tremblement le plus fort (degrés) : de haut en bas, de côté, penché.</summary>
        public static readonly Vector3 Most = new Vector3(2.4f, 1.5f, 3f);

        /// <summary>Part de la secousse ressentie à cette distance : entière jusqu'à <paramref name="near"/>, nulle à <paramref name="far"/>.</summary>
        public static float Strength(float distance, float near, float far)
        {
            float k = Mathf.Clamp01((far - distance) / Mathf.Max(0.01f, far - near));
            return k * k;
        }

        /// <summary>Ce qu'il en reste après <paramref name="t"/> secondes : un coup, puis un grondement qui s'éteint.</summary>
        public static float Fade(float t, float seconds)
        {
            if (t < 0f || t >= seconds) return 0f;
            float k = 1f - t / seconds;
            return k * k;
        }

        /// <summary>Angles de la tête (degrés) pour cette force, à cet instant : tremblement serré, sans saut.</summary>
        public static Vector3 Angles(float strength, float time)
        {
            strength = Mathf.Clamp01(strength);
            float N(float row, float speed) => (Mathf.PerlinNoise(time * speed, row) - 0.5f) * 2f;
            return new Vector3(N(0.7f, 13f) * Most.x, N(3.3f, 11f) * Most.y, N(7.9f, 9f) * Most.z) * strength;
        }
    }
}
