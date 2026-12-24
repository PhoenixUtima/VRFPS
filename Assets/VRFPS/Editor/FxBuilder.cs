using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Fx;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Génère les effets : textures (code), matériaux URP Particles, maillages (douilles, pétales d'éclair, quad),
    /// prefabs d'effets et la bibliothèque Resources/VRFPS/FxLibrary.asset.
    /// Batch : -executeMethod VRFPS.EditorTools.FxBuilder.BuildAll (appelé par PrefabBuilder.BuildAll).
    /// </summary>
    public static class FxBuilder
    {
        public const string TexDir = "Assets/VRFPS/Textures/Fx";
        public const string PrefabDir = "Assets/VRFPS/Prefabs/Fx";
        public const string MatDir = PrefabDir + "/Materials";
        public const string MeshDir = PrefabDir + "/Meshes";
        public const string LibraryPath = "Assets/VRFPS/Resources/VRFPS/FxLibrary.asset";
        public const string AmbientDustPath = PrefabDir + "/AmbientDust.prefab";

        const string UnlitParticles = "Universal Render Pipeline/Particles/Unlit";
        const string LitParticles = "Universal Render Pipeline/Particles/Simple Lit";

        public static void BuildAll()
        {
            foreach (var d in new[] { TexDir, PrefabDir, MatDir, MeshDir, Path.GetDirectoryName(LibraryPath) })
                Directory.CreateDirectory(d!);

            // Textures.
            var disc = SaveTexture("FxSoftDisc", 64, 64, SoftDisc);
            var smoke = SaveTexture("FxSmoke", 256, 256, Smoke);
            var spark = SaveTexture("FxSpark", 32, 32, Spark);
            var star = SaveTexture("FxFlashStar", 128, 128, FlashStar);
            var petal = SaveTexture("FxFlashPetal", 64, 128, FlashPetal);
            var steelMark = SaveTexture("FxImpactMark", 128, 128, ImpactMarkTex);
            var dirtMark = SaveTexture("FxDirtMark", 128, 128, DirtMarkTex);
            var flake = SaveTexture("FxFlake", 32, 32, Flake);

            // Matériaux.
            var mStar = ParticleMat("FxFlashStar", UnlitParticles, star, new Color(1f, 0.85f, 0.62f, 1f), additive: true);
            var mCone = ParticleMat("FxFlashCone", UnlitParticles, petal, new Color(1f, 0.78f, 0.5f, 1f), additive: true, cullOff: true);
            var mSmoke = ParticleMat("FxSmoke", LitParticles, smoke, new Color(0.86f, 0.86f, 0.84f, 0.42f), additive: false);
            var mSpark = ParticleMat("FxSpark", UnlitParticles, spark, new Color(1f, 0.78f, 0.45f, 1f), additive: true);
            var mGlow = ParticleMat("FxGlow", UnlitParticles, disc, new Color(1f, 0.72f, 0.42f, 0.9f), additive: true);
            var mChip = ParticleMat("FxChip", LitParticles, flake, Color.white, additive: false);
            var mDust = ParticleMat("FxDust", LitParticles, smoke, new Color(0.66f, 0.6f, 0.5f, 0.5f), additive: false);
            var mClod = ParticleMat("FxClod", LitParticles, flake, Color.white, additive: false);
            var mAmbient = ParticleMat("FxAmbientDust", UnlitParticles, disc, new Color(1f, 0.93f, 0.78f, 0.32f), additive: true);
            var mSteelMark = ParticleMat("FxMarkSteel", LitParticles, steelMark, new Color(1f, 1f, 1f, 0.95f), additive: false);
            var mDirtMark = ParticleMat("FxMarkGround", LitParticles, dirtMark, new Color(0.24f, 0.18f, 0.12f, 0.85f), additive: false);
            var brass = LitMat("FxBrass", new Color(0.76f, 0.57f, 0.31f), 1f, 0.66f);
            // Douille de chasse VIDE : gris anthracite roussi, bien distincte de la cartouche pleine rouge (RoundMeshes).
            var plastic = LitMat("FxShellPlastic", new Color(0.17f, 0.16f, 0.155f), 0f, 0.35f);

            // Maillages.
            var casingMeshes = new Mesh[4];
            for (int k = 0; k < 4; k++) casingMeshes[k] = SaveMesh(CasingMesh((CasingKind)k), $"{MeshDir}/Casing_{(CasingKind)k}.asset");
            var quad = SaveMesh(MarkQuad(), $"{MeshDir}/FxMarkQuad.asset");

            // Prefabs.
            var lib = LoadOrCreateLibrary();
            for (int w = 0; w < WeaponCatalog.All.Count; w++)
            {
                var id = (WeaponId)w;
                var cone = SaveMesh(FlashCone(FxRules.Muzzle(id)), $"{MeshDir}/FlashCone_{id}.asset");
                lib.Flashes[w] = BuildFlash(id, cone, mStar, mCone);
            }
            lib.Smoke = SaveSystem(SmokeSystem(mSmoke));
            lib.Sparks = SaveSystem(SparksSystem(mSpark));
            lib.Glow = SaveSystem(GlowSystem(mGlow));
            lib.Chips = SaveSystem(ChipsSystem(mChip));
            lib.Dust = SaveSystem(DustSystem(mDust));
            lib.Clods = SaveSystem(ClodsSystem(mClod));
            lib.AmbientDust = SaveSystem(AmbientDustSystem(mAmbient));
            lib.CasingMeshes = casingMeshes;
            foreach (var (kind, ammo) in new[] { (CasingKind.Pistol, AmmoType.Pistol9), (CasingKind.Rifle, AmmoType.Rifle556),
                (CasingKind.Shell, AmmoType.Shell12), (CasingKind.Sniper, AmmoType.Sniper308) })
                lib.RoundMeshes[(int)kind] = RoundMeshes.Live(ammo);
            lib.RoundMats = RoundMeshes.Mats(AmmoType.Rifle556);
            lib.ShellRoundMats = RoundMeshes.Mats(AmmoType.Shell12);
            lib.Brass = brass;
            lib.ShellPlastic = plastic;
            lib.CasingPrefab = BuildCasing(casingMeshes[(int)CasingKind.Rifle], brass);
            lib.MarkPrefab = BuildMark(quad, mSteelMark);
            lib.SteelMark = mSteelMark;
            lib.GroundMark = mDirtMark;
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("[VRFPS] effets OK");
        }

        /// <summary>Poussière en suspension sous l'auvent du pas de tir (scène en cours de génération).</summary>
        public static void PlaceAmbientDust()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AmbientDustPath);
            if (!prefab) { Debug.LogWarning("[VRFPS] poussière d'ambiance absente : lancer FxBuilder.BuildAll"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "AmbientDust";
            // Boîte d'émission 14 × 2,2 × 3 m : x ∈ [-7, 7], y ∈ [0,3 ; 2,5], z ∈ [-2, 1].
            go.transform.position = new Vector3(0f, 1.4f, -0.5f);
        }

        // =====================================================================================
        // Textures (générées par code, enregistrées en PNG : résultat reproductible)
        // =====================================================================================

        static Texture2D SaveTexture(string name, int w, int h, Func<float, float, Color> f)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            var path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed; // dégradés doux : pas de bandes
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Bruit fractal dans [0, 1].</summary>
        static float Fbm(float x, float y, int seed, int octaves = 5)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x, y, seed + o * 31) * amp;
                norm += amp;
                x *= 2.03f; y *= 2.03f; amp *= 0.5f;
            }
            return sum / norm;
        }

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static Color Gray(float v, float a) => new Color(v, v, v, Mathf.Clamp01(a));

        static Color SoftDisc(float u, float v)
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float a = Smooth(1f, 0f, r);
            return Gray(1f, a * a);
        }

        /// <summary>Fumée : 4 volutes différentes (atlas 2 × 2), bruit fractal dans un disque aux bords déchiquetés.</summary>
        static Color Smoke(float u, float v)
        {
            int tx = u < 0.5f ? 0 : 1, ty = v < 0.5f ? 0 : 1;
            int seed = 11 + tx + ty * 2;
            float lu = (u - tx * 0.5f) * 2f, lv = (v - ty * 0.5f) * 2f;
            float r = new Vector2(lu - 0.5f, lv - 0.5f).magnitude * 2f;
            float n = Fbm(lu * 4f, lv * 4f, seed);
            float edge = Smooth(1f, 0.25f, r + (n - 0.5f) * 0.6f);
            float density = Mathf.Clamp01(edge * (0.25f + n * 1.1f));
            float shade = 0.72f + 0.28f * Fbm(lu * 3f + 7f, lv * 3f + 3f, seed + 100, 3);
            return Gray(shade, density);
        }

        /// <summary>Étincelle : cœur brûlant symétrique (allongé par le rendu étiré selon la vitesse).</summary>
        static Color Spark(float u, float v)
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float core = Mathf.Exp(-(r / 0.22f) * (r / 0.22f));
            float halo = Mathf.Exp(-(r / 0.55f) * (r / 0.55f)) * 0.35f;
            return Gray(1f, Mathf.Clamp01(core + halo) * Smooth(1f, 0.85f, r));
        }

        /// <summary>Étoile d'éclair vue de face : cœur blanc, 7 branches de longueurs inégales, bords orangés.</summary>
        static Color FlashStar(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float th = Mathf.Atan2(dy, dx);
            float spikes = 0f;
            const int count = 7;
            for (int k = 0; k < count; k++)
            {
                float ang = k * Mathf.PI * 2f / count + (Hash(k, 1, 5) - 0.5f) * 0.6f;
                float len = 0.55f + 0.45f * Hash(k, 2, 5);
                float wid = (0.07f + 0.07f * Hash(k, 3, 5)) * Mathf.Max(0.15f, 1f - 0.7f * r / len);
                float d = Mathf.DeltaAngle(th * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float s = Mathf.Exp(-(d / wid) * (d / wid)) * Mathf.Pow(Mathf.Clamp01(1f - r / len), 1.5f);
                spikes = Mathf.Max(spikes, s);
            }
            float core = Mathf.Exp(-(r / 0.18f) * (r / 0.18f));
            float glow = Mathf.Exp(-(r / 0.45f) * (r / 0.45f)) * 0.3f;
            float flicker = 0.8f + 0.2f * Fbm(u * 6f, v * 6f, 21, 3);
            float i = Mathf.Clamp01((core + spikes * 0.9f + glow) * flicker) * Smooth(1f, 0.9f, r);
            var c = Color.Lerp(new Color(1f, 0.42f, 0.1f), new Color(1f, 0.96f, 0.85f), Mathf.Clamp01(i * 1.4f));
            c.a = i;
            return c;
        }

        /// <summary>Pétale de flamme : u en travers, v le long (0 = bouche). Vif à la base, s'effile vers la pointe.</summary>
        static Color FlashPetal(float u, float v)
        {
            float across = Mathf.Abs(u - 0.5f) * 2f;
            float width = 0.85f * (1f - 0.7f * v);
            float side = Mathf.Exp(-(across / width) * (across / width) * 3f);
            float n = 0.7f + 0.3f * Fbm(u * 3f, v * 6f, 33, 4);
            float i = Mathf.Clamp01(side * Mathf.Pow(1f - v, 1.2f) * n * Smooth(0f, 0.06f, v));
            var c = Color.Lerp(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.45f, 0.12f), v);
            c.a = i;
            return c;
        }

        /// <summary>Marque sur l'acier : trou sombre et traînées de plomb irrégulières.</summary>
        static Color ImpactMarkTex(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float th = Mathf.Atan2(dy, dx);
            float n = Fbm(Mathf.Cos(th) * 2.5f + 5f, Mathf.Sin(th) * 2.5f + 5f, 41, 4);
            float reach = 0.3f + 0.6f * n * n;
            float smear = Smooth(reach, reach * 0.35f, r);
            float hole = Smooth(0.17f, 0.1f, r);
            float grain = 0.8f + 0.2f * Fbm(u * 10f, v * 10f, 43, 3);
            float a = Mathf.Max(hole, smear * 0.85f) * grain * Smooth(1f, 0.9f, r);
            float shade = Mathf.Lerp(0.22f, 0.03f, hole) * (0.85f + 0.3f * Fbm(u * 6f, v * 6f, 44, 3));
            return Gray(shade, a);
        }

        /// <summary>Marque au sol : tache de terre retournée aux bords irréguliers (teintée par le matériau).</summary>
        static Color DirtMarkTex(float u, float v)
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float n = Fbm(u * 3f, v * 3f, 51, 5);
            float a = Smooth(0.95f, 0.3f, r + (n - 0.5f) * 0.6f) * 0.9f;
            float shade = 0.6f + 0.4f * Fbm(u * 8f, v * 8f, 52, 3);
            return Gray(shade, a);
        }

        /// <summary>Éclat irrégulier (peinture, motte de terre).</summary>
        static Color Flake(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float th = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f; // [0, 1]
            const int verts = 6;
            float f = th * verts;
            int i0 = Mathf.FloorToInt(f) % verts, i1 = (i0 + 1) % verts;
            float rr = Mathf.Lerp(0.55f + 0.4f * Hash(i0, 0, 61), 0.55f + 0.4f * Hash(i1, 0, 61), f - Mathf.Floor(f));
            float a = Smooth(rr, rr - 0.1f, r);
            return Gray(0.85f + 0.15f * Fbm(u * 5f, v * 5f, 62, 2), a);
        }

        // =====================================================================================
        // Matériaux
        // =====================================================================================

        static Material LoadOrCreateMat(string name, string shader)
        {
            var path = $"{MatDir}/{name}.mat";
            var s = Shader.Find(shader) ?? throw new Exception("Shader introuvable : " + shader);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(s);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = s;
            return mat;
        }

        /// <summary>Matériau URP Particles transparent (additif ou mélange alpha), réglé comme le fait l'inspecteur URP.</summary>
        static Material ParticleMat(string name, string shader, Texture tex, Color color, bool additive, bool cullOff = false)
        {
            var mat = LoadOrCreateMat(name, shader);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", cullOff ? (float)CullMode.Off : (float)CullMode.Back);
            if (mat.HasProperty("_BlendModePreserveSpecular")) mat.SetFloat("_BlendModePreserveSpecular", 0f);
            if (mat.HasProperty("_ReceiveShadows")) mat.SetFloat("_ReceiveShadows", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SOFTPARTICLES_ON");
            mat.DisableKeyword("_FADING_ON");
            mat.DisableKeyword("_DISTORTION_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("DepthNormals", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LitMat(string name, Color color, float metallic, float smoothness)
        {
            var mat = LoadOrCreateMat(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================================
        // Maillages
        // =====================================================================================

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Quad 1 × 1 centré, face visible vers -Z (comme le quad de Unity), couleurs de sommet blanches.</summary>
        static Mesh MarkQuad()
        {
            var m = new Mesh { name = "FxMarkQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Profils de révolution (z depuis le culot, rayon), en mètres. Bouche ouverte pour les douilles métalliques.</summary>
        static (float z, float r)[] CasingProfile(CasingKind kind) => kind switch
        {
            CasingKind.Pistol => new[]
            {
                (0f, 0f), (0f, 0.0049f), (0.0011f, 0.0049f), (0.0013f, 0.0041f), (0.0022f, 0.0041f), (0.0025f, 0.0049f),
                (0.019f, 0.0048f), (0.019f, 0.0043f), (0.016f, 0.0043f), (0.016f, 0f),
            },
            CasingKind.Rifle => new[]
            {
                (0f, 0f), (0f, 0.0048f), (0.0011f, 0.0048f), (0.0014f, 0.0041f), (0.0026f, 0.0041f), (0.003f, 0.0048f),
                (0.0355f, 0.0046f), (0.0385f, 0.0032f), (0.045f, 0.0032f), (0.045f, 0.0028f), (0.040f, 0.0028f), (0.040f, 0f),
            },
            // Bout éclaté après le tir : le sertissage s'est ouvert en pétales (voir ShellPetals), on voit l'intérieur
            // du tube jusqu'à la bourre.
            CasingKind.Shell => new[]
            {
                (0f, 0f), (0f, 0.0112f), (0.0015f, 0.0112f), (0.0016f, 0.0104f), (0.014f, 0.0104f),
                (0.014f, 0.0103f), (0.064f, 0.0103f), (0.0705f, 0.0116f), (0.0705f, 0.0108f), (0.064f, 0.0095f),
                (0.050f, 0.0095f), (0.050f, 0f),
            },
            _ => new[]
            {
                (0f, 0f), (0f, 0.006f), (0.0013f, 0.006f), (0.0016f, 0.0052f), (0.003f, 0.0052f), (0.0034f, 0.006f),
                (0.039f, 0.0058f), (0.0425f, 0.0043f), (0.051f, 0.0043f), (0.051f, 0.0038f), (0.046f, 0.0038f), (0.046f, 0f),
            },
        };

        /// <summary>
        /// Douille de chasse vide : au-delà du tube (z &gt; 6,4 cm), six pétales du sertissage éclaté, plus ou moins ouverts
        /// et longs selon l'angle autour de l'axe.
        /// </summary>
        static (float z, float r) ShellPetals(float z, float r, float angle)
        {
            const float mouth = 0.064f;
            if (z <= mouth + 1e-5f) return (z, r);
            float k = 0.5f + 0.5f * Mathf.Cos(6f * angle); // 1 au milieu d'un pétale, 0 entre deux
            float t = (z - mouth) / 0.0065f;
            return (z + 0.0025f * k * t, r * (1f + 0.10f * k * t));
        }

        /// <summary>Douille par révolution, centrée (axe = Z). Cartouche de chasse : tube plastique (sous-maillage 0), culot laiton (1).</summary>
        static Mesh CasingMesh(CasingKind kind)
        {
            const int sides = 20;
            const float shellBrassTop = 0.014f;
            var profile = CasingProfile(kind);
            float length = FxRules.CasingSize(kind).length;
            bool shell = kind == CasingKind.Shell;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new[] { new List<int>(), new List<int>() };

            for (int i = 0; i + 1 < profile.Length; i++)
            {
                var (z0, r0) = profile[i];
                var (z1, r1) = profile[i + 1];
                if (r0 <= 0f && r1 <= 0f) continue;
                float dz = z1 - z0, dr = r1 - r0, len = Mathf.Sqrt(dz * dz + dr * dr);
                if (len < 1e-7f) continue;
                float nr = dz / len, nz = -dr / len; // normale extérieure dans le plan (z, r)
                int sub = shell && Mathf.Max(z0, z1) > shellBrassTop + 1e-5f ? 0 : (shell ? 1 : 0);
                int start = verts.Count;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    var (pz0, pr0) = shell ? ShellPetals(z0, r0, a) : (z0, r0);
                    var (pz1, pr1) = shell ? ShellPetals(z1, r1, a) : (z1, r1);
                    verts.Add(new Vector3(c * pr0, s * pr0, pz0 - length / 2f));
                    verts.Add(new Vector3(c * pr1, s * pr1, pz1 - length / 2f));
                    var n = new Vector3(c * nr, s * nr, nz);
                    normals.Add(n);
                    normals.Add(n);
                    uvs.Add(new Vector2((float)j / sides, z0 / length));
                    uvs.Add(new Vector2((float)j / sides, z1 / length));
                }
                for (int j = 0; j < sides; j++)
                {
                    int a0 = start + j * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                    tris[sub].AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            }

            var m = new Mesh { name = "Casing_" + kind };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = shell ? 2 : 1;
            m.SetTriangles(tris[0], 0);
            if (shell) m.SetTriangles(tris[1], 1);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Cône de l'éclair : pétales en quads croisés partant de la bouche (+Z), inclinés selon l'ouverture de l'arme ;
        /// jets latéraux (±X) pour le frein de bouche. Alpha des sommets = intensité relative.
        /// </summary>
        static Mesh FlashCone(MuzzleProfile p)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var tris = new List<int>();

            void Petal(Quaternion rot, Vector3 origin, float length, float width, float alpha)
            {
                for (int plane = 0; plane < 2; plane++)
                {
                    var across = plane == 0 ? Vector3.right : Vector3.up;
                    int s = verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = k % 2, v = k / 2;
                        verts.Add(origin + rot * (across * ((u - 0.5f) * width) + Vector3.forward * (v * length)));
                        uvs.Add(new Vector2(u, v));
                        colors.Add(new Color(1f, 1f, 1f, alpha));
                    }
                    tris.AddRange(new[] { s, s + 2, s + 1, s + 2, s + 3, s + 1 });
                }
            }

            var origin = new Vector3(0f, 0f, 0.004f);
            for (int k = 0; k < p.PetalCount; k++)
            {
                float az = k * 360f / p.PetalCount + (Hash(k, 7, 71) - 0.5f) * 30f;
                float tilt = k == 0 ? 0f : p.ConeAngle * (0.6f + 0.4f * Hash(k, 8, 71));
                float len = p.PetalLength * (k == 0 ? 1f : 0.7f + 0.25f * Hash(k, 9, 71));
                float wid = p.PetalWidth * (k == 0 ? 1f : 0.75f);
                Petal(Quaternion.AngleAxis(az, Vector3.forward) * Quaternion.AngleAxis(tilt, Vector3.right), origin, len, wid, k == 0 ? 1f : 0.8f);
            }
            if (p.SideJets)
                for (int s = -1; s <= 1; s += 2)
                    Petal(Quaternion.AngleAxis(90f * s, Vector3.up), new Vector3(0f, 0f, -0.015f), p.PetalLength * 0.6f, p.PetalWidth * 0.9f, 0.8f);

            var m = new Mesh { name = "FlashCone" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetColors(colors);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================================
        // Prefabs
        // =====================================================================================

        static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static ParticleSystem SaveSystem(ParticleSystem ps) =>
            SavePrefab(ps.gameObject, $"{PrefabDir}/{ps.name}.prefab").GetComponent<ParticleSystem>();

        static FxLibrary LoadOrCreateLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
            if (!lib)
            {
                lib = ScriptableObject.CreateInstance<FxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            if (lib.Flashes == null || lib.Flashes.Length != WeaponCatalog.All.Count) lib.Flashes = new MuzzleFlashFx[WeaponCatalog.All.Count];
            return lib;
        }

        static MuzzleFlashFx BuildFlash(WeaponId id, Mesh cone, Material starMat, Material coneMat)
        {
            var p = FxRules.Muzzle(id);
            var root = new GameObject("MuzzleFlash_" + id);
            var fx = root.AddComponent<MuzzleFlashFx>();
            fx.Weapon = id;
            fx.LightIntensity = p.LightIntensity;

            // Étoile vue de face : 1 ou 2 particules additives, ~40 ms, rotation aléatoire.
            var star = NewSystem("Star", starMat, 4, world: false);
            star.transform.SetParent(root.transform, false);
            star.transform.localPosition = new Vector3(0f, 0f, 0.015f);
            var main = star.main;
            main.duration = 0.05f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.03f, 0.045f);
            main.startSize = new ParticleSystem.MinMaxCurve(p.FlashSize * 0.8f, p.FlashSize * 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = star.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(id == WeaponId.Shotgun ? 2 : 1)) });
            SizeOverLife(star, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.85f)));
            AlphaOverLife(star, Color.white, (0f, 1f), (0.4f, 1f), (1f, 0f));
            fx.Star = star;

            // Cône de pétales (vu de côté).
            var coneGo = new GameObject("Cone");
            coneGo.transform.SetParent(root.transform, false);
            coneGo.AddComponent<MeshFilter>().sharedMesh = cone;
            var mr = coneGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = coneMat;
            NoShadowsNoProbes(mr);
            mr.enabled = false;
            fx.Cone = mr;

            // Lumière ponctuelle sans ombres.
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = p.LightRange;
            light.intensity = p.LightIntensity;
            light.color = new Color(1f, 0.72f, 0.42f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            fx.Light = light;

            return SavePrefab(root, $"{PrefabDir}/MuzzleFlash_{id}.prefab").GetComponent<MuzzleFlashFx>();
        }

        static Casing BuildCasing(Mesh mesh, Material brass)
        {
            var root = new GameObject("Casing");
            root.layer = 2; // « Ignore Raycast » : invisible pour les requêtes physiques par défaut
            var c = root.AddComponent<Casing>();
            c.Filter = root.AddComponent<MeshFilter>();
            c.Filter.sharedMesh = mesh;
            c.Renderer = root.AddComponent<MeshRenderer>();
            c.Renderer.sharedMaterial = brass;
            c.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            c.Renderer.lightProbeUsage = LightProbeUsage.Off;
            var (length, radius) = FxRules.CasingSize(CasingKind.Rifle);
            c.Collider = root.AddComponent<CapsuleCollider>();
            c.Collider.direction = 2;
            c.Collider.radius = radius;
            c.Collider.height = length;
            c.Collider.sharedMaterial = CasingPhysics();
            c.Body = root.GetComponent<Rigidbody>();
            c.Body.mass = 0.01f;
            c.Body.linearDamping = 0.05f;
            c.Body.angularDamping = 0.05f;
            c.Body.maxAngularVelocity = 80f;
            c.Body.interpolation = RigidbodyInterpolation.Interpolate;
            c.Body.collisionDetectionMode = CollisionDetectionMode.Continuous; // contacts exacts (le spéculatif signale le choc un pas trop tôt)
            return SavePrefab(root, $"{PrefabDir}/Casing.prefab").GetComponent<Casing>();
        }

        static PhysicsMaterial CasingPhysics()
        {
            var path = $"{MatDir}/FxCasing.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (!pm)
            {
                pm = new PhysicsMaterial("FxCasing");
                AssetDatabase.CreateAsset(pm, path);
            }
            pm.bounciness = 0.35f;
            pm.dynamicFriction = 0.45f;
            pm.staticFriction = 0.5f;
            pm.bounceCombine = PhysicsMaterialCombine.Average;
            pm.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        static ImpactMark BuildMark(Mesh quad, Material mat)
        {
            var root = new GameObject(ImpactMark.ObjectName);
            var m = root.AddComponent<ImpactMark>();
            root.AddComponent<MeshFilter>().sharedMesh = quad;
            m.Renderer = root.AddComponent<MeshRenderer>();
            m.Renderer.sharedMaterial = mat;
            NoShadowsNoProbes(m.Renderer);
            return SavePrefab(root, $"{PrefabDir}/ImpactMark.prefab").GetComponent<ImpactMark>();
        }

        static void NoShadowsNoProbes(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ---------- Systèmes de particules ----------

        /// <summary>Système vide, sans émission automatique (les effets émettent par code), sans ombres.</summary>
        static ParticleSystem NewSystem(string name, Material mat, int max, bool world)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 0.1f;
            main.startRotation = 0f;
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.maxParticles = max;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(Array.Empty<ParticleSystem.Burst>());
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            r.sharedMaterial = mat;
            r.sortMode = ParticleSystemSortMode.None;
            r.maxParticleSize = 0.5f;
            NoShadowsNoProbes(r);
            return ps;
        }

        static void SizeOverLife(ParticleSystem ps, AnimationCurve curve, float multiplier = 1f)
        {
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(multiplier, curve);
        }

        static void AlphaOverLife(ParticleSystem ps, Color color, params (float t, float a)[] alphas) =>
            ColorOverLife(ps, new[] { (0f, color), (1f, color) }, alphas);

        static void ColorOverLife(ParticleSystem ps, (float t, Color c)[] colors, params (float t, float a)[] alphas)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i].c, colors[i].t);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
            g.SetKeys(ck, ak);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        static void Spin(ParticleSystem ps, float radPerSec)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-radPerSec, radPerSec);
        }

        static void Drag(ParticleSystem ps, float drag)
        {
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = 100f;
            lv.drag = drag;
            lv.multiplyDragByParticleSize = false;
            lv.multiplyDragByParticleVelocity = false;
        }

        static void Bounce(ParticleSystem ps, float bounce, float dampen, float lifetimeLoss)
        {
            var co = ps.collision;
            co.enabled = true;
            co.type = ParticleSystemCollisionType.World;
            co.mode = ParticleSystemCollisionMode.Collision3D;
            co.quality = ParticleSystemCollisionQuality.Medium;
            co.collidesWith = ~0;
            co.enableDynamicColliders = false;
            co.bounce = bounce;
            co.dampen = dampen;
            co.lifetimeLoss = lifetimeLoss;
            co.radiusScale = 0.5f;
            co.maxCollisionShapes = 64;
        }

        static void RandomFrame2x2(ParticleSystem ps)
        {
            var ts = ps.textureSheetAnimation;
            ts.enabled = true;
            ts.mode = ParticleSystemAnimationMode.Grid;
            ts.numTilesX = 2;
            ts.numTilesY = 2;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f); // une volute au hasard, fixe
        }

        /// <summary>Fumée de bouche : volutes éclairées qui ralentissent, montent, grossissent et se dissipent en 1 à 2 s.</summary>
        static ParticleSystem SmokeSystem(Material mat)
        {
            var ps = NewSystem("FxSmoke", mat, 60, world: true);
            SizeOverLife(ps, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 1f)), 3.5f);
            AlphaOverLife(ps, Color.white, (0f, 0f), (0.06f, 1f), (0.4f, 0.6f), (1f, 0f));
            Drag(ps, 2.5f);
            var fo = ps.forceOverLifetime;
            fo.enabled = true;
            fo.space = ParticleSystemSimulationSpace.World;
            fo.x = 0f; fo.y = 0.12f; fo.z = 0f; // les gaz chauds montent
            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = 0.08f;
            nz.frequency = 0.6f;
            nz.scrollSpeed = 0.3f;
            nz.damping = true;
            nz.quality = ParticleSystemNoiseQuality.Low;
            Spin(ps, 0.5f);
            RandomFrame2x2(ps);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.maxParticleSize = 0.25f; // jamais plus d'un quart de l'écran, même collée à l'œil
            r.sortMode = ParticleSystemSortMode.Distance;
            return ps;
        }

        /// <summary>Étincelles : traits additifs étirés selon la vitesse, tombent, rebondissent et refroidissent.</summary>
        static ParticleSystem SparksSystem(Material mat)
        {
            var ps = NewSystem("FxSparks", mat, 80, world: true);
            var main = ps.main;
            main.gravityModifier = 1f;
            ColorOverLife(ps, new[] { (0f, new Color(1f, 0.95f, 0.8f)), (0.5f, new Color(1f, 0.6f, 0.2f)), (1f, new Color(0.8f, 0.25f, 0.05f)) },
                (0f, 1f), (0.7f, 1f), (1f, 0f));
            SizeOverLife(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            Bounce(ps, 0.35f, 0.4f, 0.25f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.025f;
            r.lengthScale = 1.5f;
            r.minParticleSize = 0.001f;
            return ps;
        }

        /// <summary>Éclat lumineux bref au point d'impact sur l'acier.</summary>
        static ParticleSystem GlowSystem(Material mat)
        {
            var ps = NewSystem("FxGlow", mat, 16, world: true);
            AlphaOverLife(ps, Color.white, (0f, 1f), (1f, 0f));
            SizeOverLife(ps, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 1.2f)));
            ps.GetComponent<ParticleSystemRenderer>().minParticleSize = 0.004f;
            return ps;
        }

        /// <summary>Éclats de peinture : petites écailles qui tournoient, tombent et rebondissent.</summary>
        static ParticleSystem ChipsSystem(Material mat)
        {
            var ps = NewSystem("FxChips", mat, 50, world: true);
            var main = ps.main;
            main.gravityModifier = 1f;
            AlphaOverLife(ps, Color.white, (0f, 1f), (0.8f, 1f), (1f, 0f));
            Spin(ps, 12f);
            Bounce(ps, 0.2f, 0.5f, 0f);
            ps.GetComponent<ParticleSystemRenderer>().minParticleSize = 0.0008f;
            return ps;
        }

        /// <summary>Poussière (impacts au sol, chute des cibles) : bouffées éclairées freinées par l'air.</summary>
        static ParticleSystem DustSystem(Material mat)
        {
            var ps = NewSystem("FxDust", mat, 80, world: true);
            var main = ps.main;
            main.gravityModifier = 0.03f;
            SizeOverLife(ps, new AnimationCurve(new Keyframe(0f, 0.38f), new Keyframe(1f, 1f)), 2.6f);
            AlphaOverLife(ps, Color.white, (0f, 0f), (0.05f, 1f), (0.5f, 0.5f), (1f, 0f));
            Drag(ps, 3f);
            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = 0.05f;
            nz.frequency = 0.5f;
            nz.scrollSpeed = 0.2f;
            nz.damping = true;
            nz.quality = ParticleSystemNoiseQuality.Low;
            Spin(ps, 0.4f);
            RandomFrame2x2(ps);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.maxParticleSize = 0.3f;
            r.sortMode = ParticleSystemSortMode.Distance;
            return ps;
        }

        /// <summary>Mottes de terre et gravillons qui retombent.</summary>
        static ParticleSystem ClodsSystem(Material mat)
        {
            var ps = NewSystem("FxClods", mat, 50, world: true);
            var main = ps.main;
            main.gravityModifier = 1f;
            AlphaOverLife(ps, Color.white, (0f, 1f), (0.85f, 1f), (1f, 0f));
            Spin(ps, 8f);
            Bounce(ps, 0.15f, 0.6f, 0.1f);
            ps.GetComponent<ParticleSystemRenderer>().minParticleSize = 0.0008f;
            return ps;
        }

        /// <summary>Poussière en suspension dans le soleil : très peu de grains, lents, faible opacité, qui scintillent.</summary>
        static ParticleSystem AmbientDustSystem(Material mat)
        {
            var ps = NewSystem("AmbientDust", mat, 80, world: true);
            var main = ps.main;
            main.duration = 10f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.005f, 0.03f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.008f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.rateOverTime = 6f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 2.2f, 3f);
            shape.randomDirectionAmount = 1f;
            AlphaOverLife(ps, Color.white, (0f, 0f), (0.15f, 1f), (0.85f, 1f), (1f, 0f));
            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = 0.04f;
            nz.frequency = 0.25f;
            nz.scrollSpeed = 0.6f;
            nz.damping = true;
            nz.quality = ParticleSystemNoiseQuality.Low;
            nz.sizeAmount = 1.5f; // scintillement : la taille pulse au gré du bruit
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.minParticleSize = 0.0007f;
            return ps;
        }
    }
}
