using UnityEngine;

namespace VRFPS.Player.Hands
{
    /// <summary>
    /// Texture du gant générée par code (aucune ressource externe) : moitié gauche = tissu gris foncé tramé (sergé),
    /// moitié droite = renfort plus clair, grain matelassé. Matériau URP Lit de secours si aucun n'est assigné.
    /// </summary>
    public static class GloveTexture
    {
        public const int Width = 256, Height = 128;
        public static readonly Color Fabric = new Color(0.115f, 0.118f, 0.125f);
        public static readonly Color Reinforcement = new Color(0.30f, 0.30f, 0.29f);
        public const float Smoothness = 0.18f;

        static Material _fallback;

        public static Texture2D Generate()
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { name = "Gant_Trame", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[Width * Height];
            var rng = new System.Random(1234);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float noise = (float)rng.NextDouble();
                    float v;
                    Color baseColor;
                    if (x < Width / 2)
                    {
                        // Sergé : diagonales de fils, une sur deux un peu plus claire, irrégularités.
                        int d = (x + y) & 3;
                        float twill = d < 2 ? 1f : 0.78f;
                        float thread = ((x & 1) == 0 ? 1f : 0.93f) * ((y % 3) == 0 ? 0.95f : 1f);
                        v = twill * thread * (0.9f + 0.2f * noise);
                        baseColor = Fabric;
                    }
                    else
                    {
                        // Renfort : petits coussins (grille décalée), bords plus sombres, grain fin.
                        int lx = x - Width / 2;
                        float cx = (lx % 8) - 3.5f, cy = (y % 8) - 3.5f;
                        if (((y / 8) & 1) == 1) cx = ((lx + 4) % 8) - 3.5f;
                        float bump = 1f - Mathf.Clamp01((cx * cx + cy * cy) / 20f);
                        v = (0.78f + 0.3f * bump) * (0.92f + 0.12f * noise);
                        baseColor = Reinforcement;
                    }
                    var c = baseColor * v;
                    px[y * Width + x] = new Color(c.r, c.g, c.b, 1f);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Applique la texture et les réglages du tissu à un matériau URP Lit.</summary>
        public static void Setup(Material mat, Texture2D tex)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        }

        /// <summary>Matériau créé à l'exécution quand le prefab n'en fournit pas (tests, prefab construit par code).</summary>
        public static Material Fallback()
        {
            if (_fallback) return _fallback;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _fallback = new Material(shader) { name = "Gant (exécution)" };
            Setup(_fallback, Generate());
            return _fallback;
        }
    }
}
