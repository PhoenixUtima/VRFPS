using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Range
{
    /// <summary>
    /// Heure de la journée du stand. Le préréglage se choisit dans l'inspecteur (en attendant le menu) ; en partie,
    /// l'hôte le publie et chacun l'applique : une seule lumière directionnelle (soleil le jour, lune la nuit),
    /// ambiance trilight, brouillard, copie du ciel (exposition, disque solaire), copie du profil de volume
    /// (exposition), projecteurs le soir et la nuit, sonde de reflets re-rendue au changement (faces étalées).
    /// Hors réseau (scène ouverte, tests), l'inspecteur s'applique directement. Les assets ne sont jamais modifiés.
    /// </summary>
    public class TimeOfDay : NetworkBehaviour
    {
        /// <summary>Variable globale de shader : obscurité 0 (plein jour) → 1 (nuit noire), pour les réticules.</summary>
        public static readonly int DarknessId = Shader.PropertyToID("_VRFPS_Darkness");
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        static readonly int SunDiskId = Shader.PropertyToID("_SunDisk");

        [Tooltip("Heure du stand. Hôte (ou hors réseau) seulement : chez un client, c'est l'heure de l'hôte qui s'applique.")]
        public DayPreset Preset = SunMath.Default;
        public Light Sun;
        public ReflectionProbe Probe;
        public Volume Volume;
        [Tooltip("Ciel photographié de chaque heure, dans l'ordre de DayPreset ; vide : le ciel de la scène, assombri.")]
        public Material[] Skies = new Material[0];
        [Tooltip("Plafonniers de l'auvent et lampes des cibles (sans ombre), allumés le soir et la nuit.")]
        public GameObject Floodlights;

        public static TimeOfDay Current { get; private set; }
        public DayPreset Applied { get; private set; }
        public float Darkness { get; private set; }

        readonly NetworkVariable<byte> _net = new NetworkVariable<byte>((byte)SunMath.Default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        bool _hasApplied;
        Material _sky, _skySource;
        ColorAdjustments _colorAdjust;
        bool _volumeReady;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) _net.Value = (byte)Preset;
        }

        void Update()
        {
            DayPreset target;
            if (IsSpawned)
            {
                if (IsServer && _net.Value != (byte)Preset) _net.Value = (byte)Preset;
                target = (DayPreset)_net.Value;
            }
            else target = Preset;
            if (!_hasApplied || target != Applied) Apply(target);
        }

        public void Apply(DayPreset preset)
        {
            var s = SunMath.Get(preset);
            if (Sun)
            {
                Sun.transform.rotation = s.LightRotation;
                Sun.color = s.LightColor;
                Sun.intensity = s.LightIntensity;
                Sun.shadows = s.Shadows ? LightShadows.Soft : LightShadows.None;
                Sun.shadowStrength = s.ShadowStrength;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.AmbientSky;
            RenderSettings.ambientEquatorColor = s.AmbientEquator;
            RenderSettings.ambientGroundColor = s.AmbientGround;
            RenderSettings.fogColor = s.FogColor;

            if ((int)preset < Skies.Length && Skies[(int)preset]) RenderSettings.skybox = Skies[(int)preset];
            else ApplySky(s);
            ApplyExposure(s.PostExposure);
            if (Floodlights && Floodlights.activeSelf != s.FloodLights) Floodlights.SetActive(s.FloodLights);
            Shader.SetGlobalFloat(DarknessId, s.Darkness);
            Darkness = s.Darkness;

            bool changed = _hasApplied && preset != Applied;
            Applied = preset;
            _hasApplied = true;
            // La sonde est rendue au premier passage puis à chaque changement d'heure (pas à chaque image).
            if (Probe && Probe.isActiveAndEnabled && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && (changed || !_probeRendered))
            {
                Probe.RenderProbe();
                _probeRendered = true;
            }
        }

        bool _probeRendered;

        /// <summary>Copie du ciel de la scène (l'asset reste intact) : exposition, disque solaire coupé la nuit.</summary>
        void ApplySky(SkyState s)
        {
            var current = RenderSettings.skybox;
            if (!_sky || current != _sky)
            {
                // Premier passage, ou le ciel de la scène a été remplacé entre-temps : on recopie le nouveau.
                if (!current || !current.HasProperty(ExposureId)) return;
                if (_sky) Release(_sky);
                var source = current;
                _skySource = source;
                _sky = new Material(source) { name = source.name + " (heure)" };
                RenderSettings.skybox = _sky;
            }
            _sky.SetFloat(ExposureId, s.SkyExposure);
            if (_sky.HasProperty(SunDiskId))
            {
                // Énumération à mots-clés du ciel procédural : changer la valeur ne suffit pas.
                _sky.SetFloat(SunDiskId, s.SunDisk ? 2f : 0f);
                SetKeyword(_sky, "_SUNDISK_NONE", !s.SunDisk);
                SetKeyword(_sky, "_SUNDISK_SIMPLE", false);
                SetKeyword(_sky, "_SUNDISK_HIGH_QUALITY", s.SunDisk);
            }
        }

        /// <summary>Apply sert aussi hors jeu (captures de l'éditeur) : Destroy n'y est pas permis.</summary>
        static void Release(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }

        /// <summary>Exposition du post-traitement, sur une copie du profil (Volume.profile en crée une).</summary>
        void ApplyExposure(float exposure)
        {
            if (!Volume) return;
            if (!_volumeReady)
            {
                _volumeReady = true;
                if (Volume.sharedProfile) Volume.profile.TryGet(out _colorAdjust);
            }
            if (_colorAdjust) _colorAdjust.postExposure.Override(exposure);
        }

        public override void OnDestroy()
        {
            if (_sky)
            {
                if (RenderSettings.skybox == _sky) RenderSettings.skybox = _skySource;
                Release(_sky);
            }
            if (_volumeReady && Volume && Volume.HasInstantiatedProfile()) Release(Volume.profile);
            base.OnDestroy();
        }
    }
}
