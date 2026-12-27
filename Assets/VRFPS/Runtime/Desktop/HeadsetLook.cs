using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Rendu caméra au casque, si le joueur le veut (<see cref="SettingId.Immersion"/>, coupé au départ) : le même que <see cref="FilmLook"/>, sauf la
    /// courbure de l'image et le balancement de la vue. La courbure décalerait les deux yeux l'un de l'autre et la main de ce qu'elle touche.
    /// Léger : couleurs, grain, coins sombres. Complet : avec les franges, les clairs qui bavent et la pluie sur l'objectif.
    /// </summary>
    public sealed class HeadsetLook : MonoBehaviour
    {
        /// <summary>Essais : comme si on était au casque.</summary>
        public static bool Always;
        /// <summary>0 : net, 1 : léger, 2 : complet. Toujours 0 hors du casque.</summary>
        public static int Level { get; private set; }

        HolsterRig _holsters;
        Camera _eye;
        Volume _volume;
        VolumeProfile _profile;
        LensRain _rain;
        int _made;

        /// <summary>Force de l'effet, 0 à 1.</summary>
        public float Weight => _volume ? _volume.weight : 0f;

        public static void Attach(PlayerAvatar avatar) => avatar.gameObject.AddComponent<HeadsetLook>()._holsters = avatar.GetComponent<HolsterRig>();

        void Update()
        {
            if (!_eye) _eye = Camera.main;
            Level = _holsters && _eye && (_eye.stereoEnabled || Always) ? _holsters.Personal(SettingId.Immersion) : 0;
            if (Level != 0 && Level != _made) Make(Level);
            if (_volume)
            {
                _volume.weight = Mathf.MoveTowards(_volume.weight, Level == 0 ? 0f : 1f, Time.unscaledDeltaTime * 4f);
                _volume.enabled = _volume.weight > 0f;
                float grey = (_made == 2 ? -24f : -14f) - (Range.TimeOfDay.Current ? Range.TimeOfDay.Current.Muted : 0f);
                if (_color && _color.saturation.value != grey) _color.saturation.Override(grey);
            }
            if (Level == 2 && !_rain && !Always) _rain = gameObject.AddComponent<LensRain>();
            else if (Level != 2 && _rain) { Destroy(_rain); _rain = null; }
        }

        ColorAdjustments _color;

        void Make(int level)
        {
            _made = level;
            if (_profile) Destroy(_profile);
            bool full = level == 2;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var grain = _profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(full ? 0.5f : 0.25f);
            grain.response.Override(0.6f);
            var corners = _profile.Add<Vignette>();
            corners.intensity.Override(full ? 0.34f : 0.2f);
            corners.smoothness.Override(0.45f);
            var color = _color = _profile.Add<ColorAdjustments>();
            color.saturation.Override(full ? -24f : -14f);
            color.contrast.Override(full ? 8f : 5f);
            color.colorFilter.Override(new Color(0.96f, 1f, 0.985f));
            var lift = _profile.Add<LiftGammaGain>();
            lift.lift.Override(new Vector4(0.97f, 1f, 1.03f, 0.012f));
            lift.gamma.Override(new Vector4(1f, 1f, 1f, full ? 0.09f : 0.04f));
            if (full)
            {
                _profile.Add<ChromaticAberration>().intensity.Override(0.12f);
                var bloom = _profile.Add<Bloom>();
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.45f);
                bloom.scatter.Override(0.68f);
            }
            if (!_volume)
            {
                _volume = new GameObject("Rendu caméra au casque").AddComponent<Volume>();
                _volume.transform.SetParent(transform, false);
                _volume.priority = 40f; // sous le voile des blessures, comme à l'écran
                _volume.weight = 0f;
            }
            _volume.sharedProfile = _profile;
        }

        void OnDestroy()
        {
            Level = 0;
            if (_volume) Destroy(_volume.gameObject);
            if (_profile) Destroy(_profile);
        }
    }
}
