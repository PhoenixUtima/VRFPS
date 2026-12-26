using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;

namespace VRFPS.Tests
{
    /// <summary>Effets générés par FxBuilder (lancer SceneBuilder.BuildAll) : bibliothèque complète, réglages VR.</summary>
    public class FxAssetsTests
    {
        const string LibraryPath = "Assets/VRFPS/Resources/VRFPS/FxLibrary.asset";

        static FxLibrary Lib()
        {
            var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
            Assert.IsNotNull(lib, "FxLibrary absente : lancer SceneBuilder.BuildAll");
            return lib;
        }

        [Test]
        public void Library_IsLoadableFromResources_AndComplete()
        {
            Assert.IsNotNull(Resources.Load<FxLibrary>(FxLibrary.ResourcePath));
            var lib = Lib();
            for (int w = 0; w < 4; w++)
            {
                Assert.IsNotNull(lib.Flashes[w], ((WeaponId)w).ToString());
                Assert.AreEqual((WeaponId)w, lib.Flashes[w].Weapon);
            }
            Assert.IsNotNull(lib.Smoke);
            Assert.IsNotNull(lib.Sparks);
            Assert.IsNotNull(lib.Glow);
            Assert.IsNotNull(lib.Chips);
            Assert.IsNotNull(lib.Dust);
            Assert.IsNotNull(lib.Clods);
            Assert.IsNotNull(lib.AmbientDust);
            Assert.IsNotNull(lib.CasingPrefab);
            Assert.AreEqual(4, lib.CasingMeshes.Length);
            foreach (var m in lib.CasingMeshes) Assert.IsNotNull(m);
            Assert.AreEqual(2, lib.CasingMeshes[(int)CasingKind.Shell].subMeshCount, "cartouche : plastique + laiton");
            Assert.IsNotNull(lib.Brass);
            Assert.IsNotNull(lib.ShellPlastic);
            AssertSpentShellLooksSpent(lib);
            Assert.IsNotNull(lib.MarkPrefab);
            Assert.IsNotNull(lib.MarkPrefab.Renderer, "quad de la marque (nommée « Impact » en jeu)");
            Assert.IsNotNull(lib.SteelMark);
            Assert.IsNotNull(lib.GroundMark);
        }

        [Test]
        public void FlashLights_HaveNoShadows_AndProfileShape()
        {
            foreach (var f in Lib().Flashes)
            {
                Assert.IsNotNull(f.Light, f.name);
                Assert.AreEqual(LightShadows.None, f.Light.shadows, f.name);
                Assert.IsFalse(f.Light.enabled, "éteinte hors tir");
                Assert.IsNotNull(f.Star, f.name);
                Assert.IsNotNull(f.Cone, f.name);
                Assert.IsFalse(f.Cone.enabled, "pétales cachés hors tir");
                Assert.AreEqual(ParticleSystemSimulationSpace.Local, f.Star.main.simulationSpace, "l'étoile suit l'arme");
            }
            var sniper = Lib().Flashes[(int)WeaponId.Sniper].Cone.GetComponent<MeshFilter>().sharedMesh.bounds;
            var rifle = Lib().Flashes[(int)WeaponId.Rifle].Cone.GetComponent<MeshFilter>().sharedMesh.bounds;
            var shotgun = Lib().Flashes[(int)WeaponId.Shotgun].Cone.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(sniper.size.x, rifle.size.x * 2f, "jets latéraux du frein de bouche");
            Assert.Greater(shotgun.size.y, rifle.size.y * 1.5f, "cône large du fusil à pompe");
        }

        [Test]
        public void SharedSystems_AreWorldSpace_Capped_WithoutShadows()
        {
            var lib = Lib();
            int total = 0;
            foreach (var ps in new[] { lib.Smoke, lib.Sparks, lib.Glow, lib.Chips, lib.Dust, lib.Clods })
            {
                Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace, ps.name);
                Assert.AreEqual(0f, ps.emission.rateOverTime.constant, ps.name + " : émis par code uniquement");
                var r = ps.GetComponent<ParticleSystemRenderer>();
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, ps.name);
                StringAssert.StartsWith("Universal Render Pipeline/Particles/", r.sharedMaterial.shader.name, ps.name);
                total += ps.main.maxParticles;
            }
            Assert.LessOrEqual(total, 400, "plafond dur de toutes les particules d'effets");
            Assert.LessOrEqual(lib.Smoke.GetComponent<ParticleSystemRenderer>().maxParticleSize, 0.3f, "fumée petite près de l'œil");
        }

        [Test]
        public void Materials_AreTransparentUrpParticles()
        {
            foreach (var path in Directory.GetFiles("Assets/VRFPS/Prefabs/Fx/Materials", "*.mat"))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path.Replace('\\', '/'));
                if (mat.shader.name == "Universal Render Pipeline/Lit") continue; // douilles opaques
                StringAssert.StartsWith("Universal Render Pipeline/Particles/", mat.shader.name, path);
                Assert.AreEqual(1f, mat.GetFloat("_Surface"), path + " : transparent");
                Assert.AreEqual(0f, mat.GetFloat("_ZWrite"), path);
                Assert.IsTrue(mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), path);
                Assert.GreaterOrEqual(mat.renderQueue, 3000, path);
            }
        }

        [Test]
        public void Textures_AreGenerated()
        {
            foreach (var name in new[] { "FxSoftDisc", "FxSmoke", "FxSpark", "FxFlashStar", "FxFlashPetal", "FxImpactMark", "FxDirtMark", "FxFlake" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/VRFPS/Textures/Fx/{name}.png"), name);
        }

        [Test]
        public void AmbientDust_IsPlacedUnderTheAwning_FewSlowFaint()
        {
            var scene = File.ReadAllText("Assets/VRFPS/Scenes/Range.unity");
            StringAssert.Contains("AmbientDust", scene, "poussière d'ambiance placée par SceneBuilder");
            var ps = Lib().AmbientDust;
            Assert.LessOrEqual(ps.main.maxParticles, 100, "très peu de particules");
            Assert.LessOrEqual(ps.main.startSpeed.constantMax, 0.05f, "lentes");
            var shape = ps.shape;
            Assert.AreEqual(ParticleSystemShapeType.Box, shape.shapeType);
            Assert.AreEqual(new Vector3(14f, 2.2f, 3f), shape.scale);
        }

        /// <summary>
        /// Demande utilisateur : cartouche de chasse vide et pleine de deux couleurs, la vide avec le bout éclaté (bouche
        /// ouverte en pétales, plus large que le tube) alors que la pleine est sertie (bout fermé, plus étroit).
        /// </summary>
        static void AssertSpentShellLooksSpent(FxLibrary lib)
        {
            Color spent = lib.ShellPlastic.GetColor("_BaseColor"), live = lib.ShellRoundMats[0].GetColor("_BaseColor");
            float d = Mathf.Abs(spent.r - live.r) + Mathf.Abs(spent.g - live.g) + Mathf.Abs(spent.b - live.b);
            if (!lib.ShellRoundMats[0].GetTexture("_BaseMap")) Assert.Greater(d, 0.4f, $"couleurs trop proches : vide {spent}, pleine {live}"); // la pleine peinte dans Blender est rouge par sa texture
            Assert.Greater(MouthRadius(lib.CasingMeshes[(int)CasingKind.Shell]), 0.0108f, "douille vide : bout éclaté, ouvert");
            Assert.Less(MouthRadius(lib.RoundMeshes[(int)CasingKind.Shell]), 0.0100f, "cartouche pleine : bout serti");
        }

        /// <summary>Rayon le plus grand dans les 3 derniers millimètres du bout (axe z).</summary>
        static float MouthRadius(Mesh m)
        {
            var v = m.vertices;
            float top = float.MinValue;
            foreach (var p in v) top = Mathf.Max(top, p.z);
            float r = 0f;
            foreach (var p in v) if (p.z > top - 0.003f) r = Mathf.Max(r, new Vector2(p.x, p.y).magnitude);
            return r;
        }
    }
}
