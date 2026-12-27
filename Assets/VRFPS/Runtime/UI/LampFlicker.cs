using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Ampoule fatiguée : sa lumière tremble un peu, et baisse d'un coup de temps en temps.</summary>
    [RequireComponent(typeof(Light))]
    public class LampFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float Amount = 0.08f;
        public float Seed;
        /// <summary>Part de lumière laissée à la pièce ; 1 : toute (<see cref="ScreenGlow"/>).</summary>
        public static float Room = 1f;
        /// <summary>Pareil, devant une page éclairée par sa réglette (<see cref="StripLamp"/>).</summary>
        public static float Panel = 1f;
        /// <summary>Le joueur est au magasin, porte refermée : ces lampes ne traversent plus le mur.</summary>
        public static bool Shut;
        Light _light;
        float _full;

        void Awake()
        {
            _light = GetComponent<Light>();
            _full = _light.intensity;
        }

        void Update()
        {
            if (_light.enabled == Shut) _light.enabled = !Shut;
            if (Shut) return;
            float t = Time.time + Seed;
            float tremble = Mathf.PerlinNoise(t * 7f, Seed) - 0.5f;
            float drop = Mathf.PerlinNoise(t * 0.35f, Seed + 9f) > 0.72f ? Mathf.PerlinNoise(t * 23f, Seed + 4f) * 3f : 0f;
            _light.intensity = _full * Room * Panel * Mathf.Clamp(1f + Amount * (2f * tremble - drop), 0.3f, 1.2f);
        }
    }
}
