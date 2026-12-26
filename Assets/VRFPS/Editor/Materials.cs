using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Matériaux URP/Lit générés. Les matériaux texturés utilisent les jeux de <see cref="ProceduralTextures"/> ;
    /// les maillages générés ont des UV en mètres, et le matériau fixe la taille d'une tuile de texture.
    /// Tous les matériaux ont l'instanciation GPU activée.
    /// </summary>
    public static class Materials
    {
        public const string Dir = "Assets/VRFPS/Materials";

        /// <summary>Matériau sur un shader du projet (VRFPS/...), créé une fois puis mis à jour.</summary>
        public static Material WithShader(string name, string shader)
        {
            var s = Shader.Find(shader) ?? throw new System.Exception("Shader introuvable : " + shader);
            var mat = LoadOrCreate(name, s);
            mat.shader = s;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Matériau Lit de couleur unie (émissif en option).</summary>
        public static Material Get(string name, Color color, bool emissive = false, float smoothness = 0.4f)
        {
            var mat = LoadOrCreate(name, Lit);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 4f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // « None » : URP éteint la matière au réimport
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Matériau Lit texturé : couleur (variante), normal map, masque métal/occlusion/lissé.
        /// tile = taille d'une répétition de texture, en mètres.
        /// </summary>
        const string Sheet = "Matiere_Tole";

        public static Material Textured(string name, string set, float tile, Color tint, string variant = "",
            float normalScale = 1f, float smoothScale = 1f, float occlusion = 1f)
        {
            var mat = LoadOrCreate(name, Lit);
            mat.shader = Lit;
            mat.SetTexture("_BaseMap", ProceduralTextures.Albedo(set, variant));
            mat.SetTexture("_MainTex", ProceduralTextures.Albedo(set, variant));
            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_Color", tint);
            mat.SetTexture("_BumpMap", ProceduralTextures.Normal(set));
            mat.SetFloat("_BumpScale", normalScale);
            mat.EnableKeyword("_NORMALMAP");
            var mask = ProceduralTextures.Mask(set);
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", smoothScale);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_OcclusionMap", mask);
            mat.SetFloat("_OcclusionStrength", occlusion);
            mat.EnableKeyword("_OCCLUSIONMAP");
            var scale = Vector2.one / tile;
            if (set == "PaintedSteel" && BlenderModels.HasSet(Sheet))
            {
                // Tôle peinte cuite dans Blender (tools/blender/matiere.py) : claire, teintée par chaque peinture ; 2,20 m de côté.
                var (color, normal, paint) = BlenderModels.Set(Sheet);
                mat.SetTexture("_BaseMap", color);
                mat.SetTexture("_MainTex", color);
                mat.SetTexture("_BumpMap", normal);
                mat.SetTexture("_MetallicGlossMap", paint);
                mat.SetTexture("_OcclusionMap", paint);
                var full = tint * (variant == "Orange" ? new Color(0.95f, 0.42f, 0.10f) : variant == "Green" ? new Color(0.45f, 0.52f, 0.38f) : Color.white);
                full.a = tint.a;
                mat.SetColor("_BaseColor", full);
                mat.SetColor("_Color", full);
                scale = Vector2.one / 2.2f;
            }
            mat.SetTextureScale("_BaseMap", scale);
            mat.SetTextureScale("_MainTex", scale);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Matière cuite dans Blender : une image de chaque sorte pour tout l'objet, dépliée une fois.</summary>
        public static Material Cooked(string name, Texture color, Texture normal, Texture mask)
        {
            var mat = LoadOrCreate(name, Lit);
            mat.shader = Lit;
            mat.SetTexture("_BaseMap", color);
            mat.SetTexture("_MainTex", color);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_OcclusionMap", mask);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.EnableKeyword("_OCCLUSIONMAP");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Verre traité des optiques : sombre, très lisse, reflet bleu-violet.</summary>
        public static Material Glass() => Get("OpticGlass", new Color(0.03f, 0.04f, 0.07f), smoothness: 0.96f);

        // ---------- Palette du projet ----------
        // Armes et viseurs (UV en mètres, tuiles de quelques centimètres).
        public static Material GunMetal => Textured("GunMetal", "Anodized", 0.2f, Color.white);
        public static Material GunWorn => Textured("GunWorn", "GunWorn", 0.2f, Color.white);
        public static Material GunPolymer => Textured("GunPolymer", "Polymer", 0.12f, new Color(0.19f, 0.19f, 0.185f));
        public static Material GunPolymerTan => Textured("GunPolymer_Tan", "Polymer", 0.12f, new Color(0.62f, 0.52f, 0.38f));
        public static Material GunPolymerOd => Textured("GunPolymer_OD", "Polymer", 0.12f, new Color(0.30f, 0.33f, 0.24f));
        public static Material GunSteel => Textured("GunSteel", "BarrelSteel", 0.15f, Color.white);
        public static Material GunRubber => Textured("GunRubber", "Rubber", 0.06f, Color.white);

        // Décor (tuiles de l'ordre du mètre).
        public static Material Gravel => Textured("Ground", "Gravel", 2f, Color.white);
        public static Material Dirt => Textured("Berm", "Dirt", 4f, Color.white);
        public static Material Grass => Textured("Grass", "GrassDry", 4f, Color.white);
        public static Material Hills => Textured("Hills", "GrassDry", 8f, new Color(0.72f, 0.8f, 0.62f), normalScale: 0.5f);
        public static Material Concrete => Textured("Concrete", "Concrete", 3f, Color.white);
        public static Material Wood => Textured("Bench", "Wood", 8f * 0.1517f, Color.white); // 8 planches de l'établi par tuile
        public static Material Bark => Textured("Bark", "Bark", 1.5f, Color.white);
        public static Material Foliage => Textured("Foliage", "Foliage", 2f, new Color(0.78f, 0.8f, 0.68f));
        public static Material SteelWhite => Textured("TargetSteel", "PaintedSteel", 1f, Color.white, "White");
        /// <summary>Peinture gris clair de l'intérieur des meubles : les objets noirs s'y détachent.</summary>
        public static Material SteelPale => Textured("PaintedPale", "PaintedSteel", 2.3f, new Color(0.80f, 0.81f, 0.78f), "White");
        public static Material SteelOrange => Textured("TargetOrange", "PaintedSteel", 1f, Color.white, "Orange");
        public static Material SteelGreen => BlenderModels.Repeated("Matiere_ToleVerte", 2.2f) ?? Textured("PaintedGreen", "PaintedSteel", 2.3f, Color.white, "Green");
        public static Material PaintWhite => Textured("LineWhite", "PaintedSteel", 0.6f, new Color(0.95f, 0.95f, 0.92f), "White", 0.5f);
        public static Material PaintYellow => Textured("LineYellow", "PaintedSteel", 0.6f, new Color(0.95f, 0.75f, 0.12f), "White", 0.5f);
        public static Material Sandbag => Textured("Sandbag", "Burlap", 0.5f, Color.white);

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material LoadOrCreate(string name, Shader shader)
        {
            Directory.CreateDirectory(Dir);
            var path = $"{Dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }
    }
}
