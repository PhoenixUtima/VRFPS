using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>
    /// Vieille réglette à néon au-dessus d'une page du menu : elle éclaire le panneau (VRFPS/StripLight), tremble un peu, et le tube hésite de temps en
    /// temps. Quand le joueur est devant, les autres lampes de la pièce baissent.
    /// </summary>
    public sealed class StripLamp : MonoBehaviour
    {
        public MenuSurface Surface;
        [Tooltip("Voile de lumière, et tube.")]
        public Renderer Veil, Tube;
        public float Seed;

        /// <summary>Ce qui reste des lampes de la pièce devant elle, et le temps du fondu (s).</summary>
        const float Left = 0.42f, Seconds = 0.6f;
        static readonly int LevelId = Shader.PropertyToID("_Level"), LowId = Shader.PropertyToID("_Low"), ColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color White = new Color(1f, 0.985f, 0.90f);
        static float s_near;

        /// <summary>Force du tube, de 0 à 1 (essais).</summary>
        public float Level { get; private set; } = 1f;
        MaterialPropertyBlock _block;
        float _low, _night = -1f;

        /// <summary>La nuit, il ne reste qu'elle : le bas du panneau doit rester lisible.</summary>
        const float NightLow = 1.5f;

        void Awake() => _low = Veil.sharedMaterial.GetFloat(LowId);

        /// <summary>À chaque image, par le menu : la page devant laquelle il est, s'il est arrivé.</summary>
        public static void Attend(bool before, float dt)
        {
            s_near = Mathf.MoveTowards(s_near, before ? 1f : 0f, dt / Seconds);
            LampFlicker.Panel = Mathf.Lerp(1f, Left, Mathf.SmoothStep(0f, 1f, s_near));
        }

        void OnDestroy() { s_near = 0f; LampFlicker.Panel = 1f; }

        void Update()
        {
            float t = Time.unscaledTime + Seed;
            float level = 1f - 0.05f * Mathf.PerlinNoise(t * 11f, Seed);
            // Toutes les vingt secondes environ, le tube hésite : deux ou trois battements courts.
            float turn = Mathf.Repeat(t, 21f + Seed % 7f);
            if (turn < 0.45f && Mathf.PerlinNoise(t * 26f, Seed + 5f) > 0.52f) level *= 0.62f;
            float night = 1f - Mathf.InverseLerp(0.15f, 0.45f, RenderSettings.ambientEquatorColor.grayscale);
            if (Mathf.Abs(level - Level) < 0.004f && Mathf.Abs(night - _night) < 0.01f) return;
            (Level, _night) = (level, night);
            _block ??= new MaterialPropertyBlock();
            Veil.GetPropertyBlock(_block);
            _block.SetFloat(LevelId, level);
            _block.SetFloat(LowId, Mathf.Lerp(_low, Mathf.Max(_low, NightLow), night));
            Veil.SetPropertyBlock(_block);
            Tube.GetPropertyBlock(_block);
            _block.SetColor(ColorId, White * level);
            Tube.SetPropertyBlock(_block);
        }
    }
}
