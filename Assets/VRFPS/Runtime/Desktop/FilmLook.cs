using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Image d'une petite caméra portée : bords très courbés, grain, franges de couleur, coins noirs, couleurs passées et clairs qui bavent.
    /// Seulement au clavier et au téléphone (posé par <see cref="DesktopPlayer"/>, qui fait aussi pencher la vue) : au casque, une image
    /// déformée donne la nausée. Le milieu de l'image ne bouge pas, la visée reste juste. S'efface quand on pointe des objets à la souris ou au
    /// doigt : ils ne seraient plus sous le pointeur. L'œil à la lunette, le décor autour s'assombrit, et devient flou sur PC.
    /// Léger au calme ; blessé, l'image chauffe, bave et se trouble (choix 2B du joueur).
    /// </summary>
    public class FilmLook : MonoBehaviour
    {
        const float FadeSeconds = 0.25f;
        public DesktopPlayer Player;
        Volume _volume, _scope, _hurt;
        VolumeProfile _profile, _scopeProfile, _hurtProfile;
        PlayerHealth _health;
        float _pain;

        /// <summary>Force de l'effet, 0 à 1.</summary>
        /// <summary>Courbure de l'objectif ; les écritures du milieu suivent la même (<see cref="OverlayFilm"/>).</summary>
        public const float LensBend = 0.42f, LensScale = 1.06f;
        public float Weight => _volume ? _volume.weight : 0f;

        /// <summary>Trouble du blessé, 0 à 1.</summary>
        public float Pain => _hurt ? _hurt.weight : 0f;

        ColorAdjustments _color;
        LensDistortion _lens;

        void Awake()
        {
            bool phone = Application.isMobilePlatform;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var lens = _lens = _profile.Add<LensDistortion>();
            lens.intensity.Override(-LensBend);
            lens.scale.Override(LensScale);
            var fringe = _profile.Add<ChromaticAberration>();
            fringe.intensity.Override(phone ? 0.05f : 0.08f);
            var grain = _profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.26f);
            grain.response.Override(0.6f);
            var corners = _profile.Add<Vignette>();
            corners.intensity.Override(0.32f);
            corners.smoothness.Override(0.38f);
            var color = _color = _profile.Add<ColorAdjustments>(); // l'exposition reste celle de l'heure (TimeOfDay)
            color.saturation.Override(-24f);
            color.contrast.Override(8f);
            color.colorFilter.Override(new Color(0.96f, 1f, 0.985f));
            var bloom = _profile.Add<Bloom>();
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.68f);
            // Petit capteur : les noirs restent gris, on devine ce qui est à l'ombre. Pas de flou de mouvement : il baverait sur l'arme tenue.
            var lift = _profile.Add<LiftGammaGain>();
            lift.lift.Override(new Vector4(0.97f, 1f, 1.03f, 0.012f));
            lift.gamma.Override(new Vector4(1f, 1f, 1f, 0.09f));
            _volume = Make("Rendu caméra", _profile, 40f); // sous le voile des blessures

            _scopeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tube = _scopeProfile.Add<Vignette>();
            tube.intensity.Override(0.44f);
            tube.smoothness.Override(0.55f);
            var straight = _scopeProfile.Add<LensDistortion>(); // un oculaire bien rond
            straight.intensity.Override(-0.18f);
            if (!phone)
            {
                var focus = _scopeProfile.Add<DepthOfField>();
                focus.mode.Override(DepthOfFieldMode.Gaussian);
                focus.gaussianStart.Override(0.6f);
                focus.gaussianEnd.Override(3f);
                focus.gaussianMaxRadius.Override(1.3f);
            }
            _hurtProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var split = _hurtProfile.Add<ChromaticAberration>();
            split.intensity.Override(phone ? 0.5f : 0.8f);
            var noise = _hurtProfile.Add<FilmGrain>();
            noise.type.Override(FilmGrainLookup.Medium3);
            noise.intensity.Override(0.7f);
            noise.response.Override(0.45f);
            var dark = _hurtProfile.Add<Vignette>(); // bords bruns, à la place du rouge du voile des blessures
            dark.color.Override(new Color(0.10f, 0.045f, 0.02f));
            dark.intensity.Override(0.5f);
            dark.smoothness.Override(0.55f);
            var warm = _hurtProfile.Add<ColorAdjustments>();
            warm.saturation.Override(-14f);
            warm.contrast.Override(-6f);
            warm.colorFilter.Override(new Color(1f, 0.86f, 0.74f));
            var glare = _hurtProfile.Add<Bloom>();
            glare.threshold.Override(0.62f);
            glare.intensity.Override(1.25f);
            glare.scatter.Override(0.82f);
            _hurt = Make("Caméra d'un blessé", _hurtProfile, 50.5f); // par-dessus le voile des blessures (PlayerHealth)

            _scope = Make("Œil à la lunette", _scopeProfile, 41f);
        }

        Volume Make(string name, VolumeProfile profile, float priority)
        {
            var v = new GameObject(name).AddComponent<Volume>();
            v.transform.SetParent(transform, false);
            v.priority = priority;
            v.weight = 0f;
            v.enabled = false;
            v.sharedProfile = profile;
            return v;
        }

        void Update()
        {
            // Menu de la partie : la caméra tourne toujours ; c'est lui qui courbe alors l'image, lui compris (FlatMenu).
            bool menu = FlatMenu.Current && FlatMenu.Current.Filmed;
            if (_lens.active == menu) _lens.active = !menu;
            bool on = Preferences.Film && Player && (!Player.Pointing || Player.Riding || menu) && !UI.LoadingScreen.Covering; // l'écran de chargement reste droit
            Set(_volume, Mathf.MoveTowards(_volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds));
            float grey = -24f - (Range.TimeOfDay.Current ? Range.TimeOfDay.Current.Muted : 0f);
            if (_color.saturation.value != grey) _color.saturation.Override(grey);
            if (!_health && PlayerAvatar.Local) _health = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            float pain = _health && !_health.Out ? HeartRules.Blur(_health.Health / Vitality.Max) : 0f; // à terre, l'image du mort a le sien
            _pain = Mathf.MoveTowards(_pain, pain, Time.unscaledDeltaTime / (pain > _pain ? 0.3f : 1.2f));
            Set(_hurt, _volume.weight * _pain);
            Set(_scope, _volume.weight * (Player ? Player.Scoping : 0f));
        }

        static void Set(Volume v, float weight)
        {
            v.weight = weight;
            v.enabled = weight > 0f;
        }

        void OnDestroy()
        {
            if (_volume) Destroy(_volume.gameObject);
            if (_scope) Destroy(_scope.gameObject);
            if (_hurt) Destroy(_hurt.gameObject);
            if (_hurtProfile) Destroy(_hurtProfile);
            if (_profile) Destroy(_profile);
            if (_scopeProfile) Destroy(_scopeProfile);
        }
    }
}
