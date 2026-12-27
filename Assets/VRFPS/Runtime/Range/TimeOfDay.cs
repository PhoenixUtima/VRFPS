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
        /// <summary>Ce que l'heure et le temps retirent aux couleurs, en plus du rendu de la caméra (points de saturation).</summary>
        public float Muted { get; private set; }

        readonly NetworkVariable<byte> _net = new NetworkVariable<byte>((byte)SunMath.Default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Temps qu'il fait, posé par la ville sur chaque machine.</summary>
        public WeatherKind Weather { get; set; }
        /// <summary>Lueur d'un éclair, 0 à 1.</summary>
        public float Lightning { get; set; }

        bool _hasApplied;
        WeatherKind _dressed;
        float _lit;
        Vector2 _fog;
        SkyState _state;
        Material _grey;
        Material _sky, _skySource;
        ColorAdjustments _colorAdjust;
        bool _volumeReady;

        void OnEnable()
        {
            Current = this;
            if (_hasApplied) Shader.SetGlobalFloat(SkyGreyId, Muted / 50f);
        }

        void OnDisable()
        {
            if (Current != this) return;
            Current = null;
            Shader.SetGlobalFloat(SkyGreyId, 0f); // la planque garde ses ciels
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
            if (!_hasApplied || target != Applied || Weather != _dressed) Apply(target);
            if (Lightning != _lit) Glow();
        }

        public void Apply(DayPreset preset)
        {
            var s = _state = WeatherRules.Dress(SunMath.Get(preset), Weather);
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

            if ((int)preset < Skies.Length && Skies[(int)preset]) RenderSettings.skybox = Weather == WeatherKind.Clear ? Skies[(int)preset] : Overcast(Skies[(int)preset], s);
            else ApplySky(s);
            ApplyExposure(s.PostExposure, s.Muted);
            Muted = s.Muted;
            Shader.SetGlobalFloat(SkyGreyId, s.Muted / 50f);
            if (Floodlights && Floodlights.activeSelf != s.FloodLights) Floodlights.SetActive(s.FloodLights);
            Shader.SetGlobalFloat(DarknessId, s.Darkness);
            Darkness = s.Darkness;

            Haze();
            bool changed = _hasApplied && (preset != Applied || Weather != _dressed);
            _dressed = Weather;
            _lit = 0f;
            Applied = preset;
            _hasApplied = true;
            // La sonde est rendue au premier passage puis à chaque changement d'heure (pas à chaque image).
            if (Probe && Probe.isActiveAndEnabled && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && (changed || !_probeRendered))
            {
                Probe.RenderProbe();
                _probeRendered = true;
                // Ce qui est dessiné par paquets (poteaux, vitres, mobilier) ne prend pas la sonde mais le reflet général, qui restait celui de 17 h : la nuit, le métal brillait.
                if (Probe.texture)
                {
                    RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                    RenderSettings.customReflectionTexture = Probe.texture;
                }
            }
        }

        bool _probeRendered;

        /// <summary>Brume du temps qu'il fait ; par temps clair, celle de la scène.</summary>
        void Haze()
        {
            if (_dressed == WeatherKind.Clear && Weather != WeatherKind.Clear) _fog = new Vector2(RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            else if (Weather == WeatherKind.Clear && _dressed == WeatherKind.Clear) return;
            var f = Weather == WeatherKind.Clear ? _fog : WeatherRules.Fog(Weather);
            RenderSettings.fogStartDistance = f.x;
            RenderSettings.fogEndDistance = f.y;
        }

        static readonly int SkyGreyId = Shader.PropertyToID("_VRFPS_SkyGrey"), HazeId = Shader.PropertyToID("_Haze");

        /// <summary>Ciel bouché : la photo disparaît presque toute dans la brume.</summary>
        Material Overcast(Material sky, SkyState s)
        {
            if (_grey) Release(_grey);
            _grey = new Material(sky) { name = sky.name + " (couvert)" };
            if (_grey.HasProperty(HazeId)) _grey.SetFloat(HazeId, 7f);
            _grey.SetFloat(ExposureId, sky.GetFloat(ExposureId) * 0.35f);
            return _grey;
        }

        /// <summary>Un éclair : tout le ciel s'allume, le sol un peu.</summary>
        void Glow()
        {
            _lit = Lightning;
            var light = new Color(0.62f, 0.7f, 0.9f) * _lit;
            RenderSettings.ambientSkyColor = _state.AmbientSky + light * 1.1f;
            RenderSettings.ambientEquatorColor = _state.AmbientEquator + light * 0.7f;
            RenderSettings.fogColor = _state.FogColor + light * 0.55f;
        }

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
        void ApplyExposure(float exposure, float muted)
        {
            if (!Volume) return;
            if (!_volumeReady)
            {
                _volumeReady = true;
                if (Volume.sharedProfile) Volume.profile.TryGet(out _colorAdjust);
            }
            if (!_colorAdjust) return;
            _colorAdjust.postExposure.Override(exposure);
            _colorAdjust.saturation.Override(-12f - muted);
        }

        public override void OnDestroy()
        {
            if (_grey) Release(_grey);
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
