using UnityEngine;

namespace VRFPS.Fx
{
    /// <summary>
    /// Bibliothèque des effets, générée par FxBuilder (Resources/VRFPS/FxLibrary.asset) et chargée par FxManager.
    /// </summary>
    public class FxLibrary : ScriptableObject
    {
        public const string ResourcePath = "VRFPS/FxLibrary";

        [Header("Bouche du canon (par WeaponId)")]
        public MuzzleFlashFx[] Flashes = new MuzzleFlashFx[VRFPS.Core.WeaponCatalog.All.Count];

        [Header("Systèmes partagés (espace monde, émis par code)")]
        public ParticleSystem Smoke;
        public ParticleSystem Sparks;
        public ParticleSystem Glow;
        public ParticleSystem Chips;
        public ParticleSystem Dust;
        public ParticleSystem Clods;

        [Header("Douilles (par CasingKind)")]
        public Casing CasingPrefab;
        public Mesh[] CasingMeshes = new Mesh[4];
        public Material Brass;
        public Material ShellPlastic;
        [Header("Cartouches entières (par CasingKind, E11)")]
        public Mesh[] RoundMeshes = new Mesh[4];
        /// <summary>Laiton, cuivre, amorce.</summary>
        public Material[] RoundMats = new Material[3];
        /// <summary>Tube rouge, culot laiton, amorce.</summary>
        public Material[] ShellRoundMats = new Material[3];

        [Header("Marques d'impact")]
        public ImpactMark MarkPrefab;
        public Material SteelMark;
        public Material GroundMark;

        [Header("Ambiance")]
        public ParticleSystem AmbientDust;

        public static FxLibrary Load() => Resources.Load<FxLibrary>(ResourcePath);
    }
}
