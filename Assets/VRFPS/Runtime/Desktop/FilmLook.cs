using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Image d'une petite caméra portée : bords courbés, grain, franges de couleur, coins assombris. Seulement au clavier et au téléphone (posé
    /// par <see cref="DesktopPlayer"/>) : au casque, une image déformée donne la nausée. Le milieu de l'image ne bouge pas, la visée reste
    /// juste. S'efface quand on pointe des objets à la souris ou au doigt : ils ne seraient plus sous le pointeur.
    /// </summary>
    public class FilmLook : MonoBehaviour
    {
        const float FadeSeconds = 0.25f;
        public DesktopPlayer Player;
        Volume _volume;
        VolumeProfile _profile;

        /// <summary>Force de l'effet, 0 à 1.</summary>
        public float Weight => _volume ? _volume.weight : 0f;

        void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var lens = _profile.Add<LensDistortion>();
            lens.intensity.Override(-0.24f);
            lens.scale.Override(1.04f);
            var fringe = _profile.Add<ChromaticAberration>();
            fringe.intensity.Override(Application.isMobilePlatform ? 0f : 0.09f); // trois lectures de l'image : trop cher sur téléphone
            var grain = _profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.intensity.Override(0.28f);
            grain.response.Override(0.75f);
            var corners = _profile.Add<Vignette>();
            corners.intensity.Override(0.24f);
            corners.smoothness.Override(0.45f);
            _volume = new GameObject("Rendu caméra").AddComponent<Volume>();
            _volume.transform.SetParent(transform, false);
            _volume.priority = 40f; // sous le voile des blessures
            _volume.weight = 0f;
            _volume.sharedProfile = _profile;
        }

        void Update()
        {
            bool on = Preferences.Film && Player && !Player.Pointing;
            _volume.weight = Mathf.MoveTowards(_volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            _volume.enabled = _volume.weight > 0f;
        }

        void OnDestroy()
        {
            if (_volume) Destroy(_volume.gameObject);
            if (_profile) Destroy(_profile);
        }
    }
}
