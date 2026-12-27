using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Image d'une petite caméra portée : bords très courbés, grain, franges de couleur, coins noirs, couleurs passées et clairs qui bavent.
    /// Seulement au clavier et au téléphone (posé par <see cref="DesktopPlayer"/>, qui fait aussi pencher la vue) : au casque, une image
    /// déformée donne la nausée. Le milieu de l'image ne bouge pas, la visée reste juste. S'efface quand on pointe des objets à la souris ou au
    /// doigt : ils ne seraient plus sous le pointeur. L'œil à la lunette, le décor autour s'assombrit, et devient flou sur PC.
    /// </summary>
    public class FilmLook : MonoBehaviour
    {
        const float FadeSeconds = 0.25f;
        public DesktopPlayer Player;
        Volume _volume, _scope;
        VolumeProfile _profile, _scopeProfile;

        /// <summary>Force de l'effet, 0 à 1.</summary>
        public float Weight => _volume ? _volume.weight : 0f;

        void Awake()
        {
            bool phone = Application.isMobilePlatform;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var lens = _profile.Add<LensDistortion>();
            lens.intensity.Override(-0.42f);
            lens.scale.Override(1.06f);
            var fringe = _profile.Add<ChromaticAberration>();
            fringe.intensity.Override(phone ? 0.10f : 0.16f);
            var grain = _profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.55f);
            grain.response.Override(0.6f);
            var corners = _profile.Add<Vignette>();
            corners.intensity.Override(0.36f);
            corners.smoothness.Override(0.38f);
            var color = _profile.Add<ColorAdjustments>(); // l'exposition reste celle de l'heure (TimeOfDay)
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
            bool on = Preferences.Film && Player && (!Player.Pointing || Player.Riding) && !UI.LoadingScreen.Covering; // l'écran de chargement reste droit
            Set(_volume, Mathf.MoveTowards(_volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds));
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
            if (_profile) Destroy(_profile);
            if (_scopeProfile) Destroy(_scopeProfile);
        }
    }
}
