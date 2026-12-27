using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Combat
{
    /// <summary>
    /// Ce qu'une explosion toute proche fait au joueur de cette machine : tout s'étouffe, un sifflement doux, puis l'ouïe revient. L'aveuglante ajoute
    /// l'écran blanc. Un seul éclat, jamais de clignotement ; au casque il est plus doux et la vue ne bouge pas.
    /// </summary>
    public sealed class Dazed : MonoBehaviour
    {
        const float Whistle = 0.045f;
        static Dazed s_one;
        static AudioClip s_tone;

        float _deafAt = -99f, _deaf, _whiteAt = -99f, _white;
        AudioLowPassFilter _muffle;
        AudioSource _tone;
        Volume _look;
        VolumeProfile _profile;

        /// <summary>En ce moment, 0 à 1.</summary>
        public static float Deaf => s_one ? GrenadeRules.DeafAt(Time.time - s_one._deafAt, s_one._deaf) : 0f;
        public static float White => s_one ? GrenadeRules.White(Time.time - s_one._whiteAt, s_one._white, !UI.HudEye.Centered) : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { s_one = null; s_tone = null; }

        static Dazed One()
        {
            if (s_one) return s_one;
            s_one = new GameObject("Étourdi").AddComponent<Dazed>();
            DontDestroyOnLoad(s_one.gameObject);
            return s_one;
        }

        /// <summary>Une charge vient d'éclater là, chez tous : chacun ne regarde que ses propres oreilles.</summary>
        public static void Boom(Vector3 at, float reach)
        {
            var eye = Camera.main;
            if (!eye) return;
            var head = eye.transform.position;
            float far = Vector3.Distance(at, head);
            float force = far < reach ? GrenadeRules.Deafens(far, reach, Ballistics.Clear(at, head)) : 0f;
            if (force <= Deaf) return;
            var me = One();
            (me._deaf, me._deafAt) = (force, Time.time);
        }

        /// <summary>L'éclat de l'aveuglante, là.</summary>
        public static void Flash(Vector3 at)
        {
            var eye = Camera.main;
            if (!eye) return;
            float force = Seen(new Pose(eye.transform.position, eye.transform.rotation), at);
            if (force <= 0.02f || force <= White) return;
            var me = One();
            (me._white, me._whiteAt) = (force, Time.time);
        }

        /// <summary>Force de l'éclat pour ces yeux : rien à travers un mur, presque rien dans la fumée.</summary>
        public static float Seen(Pose eyes, Vector3 at)
        {
            float far = Vector3.Distance(at, eyes.position);
            if (far >= GrenadeRules.FlashFar || !Ballistics.Clear(at, eyes.position)) return 0f;
            return GrenadeRules.Flash(far, Vector3.Angle(eyes.rotation * Vector3.forward, at - eyes.position)) * (SmokeCloud.Hides(eyes.position, at) ? 0.3f : 1f);
        }

        void Update()
        {
            if (UI.LoadingScreen.Covering) (_deaf, _white) = (0f, 0f); // la partie est finie
            Ears();
            Eyes();
        }

        void Ears()
        {
            int choice = Desktop.Preferences.Ears;
            float deaf = Deaf;
            bool on = deaf > 0f && choice > 0;
            if (on && !_muffle)
            {
                var ears = FindAnyObjectByType<AudioListener>();
                if (ears && !ears.TryGetComponent(out _muffle)) _muffle = ears.gameObject.AddComponent<AudioLowPassFilter>();
            }
            if (_muffle)
            {
                _muffle.enabled = on;
                if (on) _muffle.cutoffFrequency = GrenadeRules.DeafCutoff(deaf * (choice == 1 ? 0.6f : 1f));
            }
            if (!on) { if (_tone && _tone.isPlaying) _tone.Stop(); return; }
            if (!_tone)
            {
                _tone = gameObject.AddComponent<AudioSource>();
                (_tone.loop, _tone.playOnAwake, _tone.spatialBlend, _tone.bypassListenerEffects, _tone.priority) = (true, false, 0f, true, 0);
                _tone.clip = Tone();
            }
            _tone.volume = Whistle * deaf * (choice == 1 ? 0.45f : 1f);
            if (!_tone.isPlaying) _tone.Play();
        }

        /// <summary>Deux aigus voisins : ils battent lentement, comme un vrai acouphène. Une seconde ronde, sans raccord.</summary>
        static AudioClip Tone()
        {
            if (s_tone) return s_tone;
            const int rate = 48000;
            var b = new float[rate * 2];
            for (int i = 0; i < b.Length; i++)
            {
                double t = i / (double)rate * 2.0 * System.Math.PI;
                b[i] = (float)(0.55 * System.Math.Sin(t * 4300) + 0.35 * System.Math.Sin(t * 4303) + 0.10 * System.Math.Sin(t * 6150.5));
            }
            s_tone = AudioClip.Create("Sifflement", b.Length, 1, rate, false);
            s_tone.SetData(b, 0);
            return s_tone;
        }

        void Eyes()
        {
            float white = White;
            if (white <= 0f) { if (_look && _look.enabled) _look.enabled = false; return; }
            if (!_look)
            {
                // Une image trop exposée : le décor se noie dans le blanc, et en ressort peu à peu.
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var color = _profile.Add<ColorAdjustments>();
                color.postExposure.Override(7f);
                color.contrast.Override(-90f);
                color.saturation.Override(-80f);
                color.colorFilter.Override(Color.white);
                _profile.Add<LiftGammaGain>().lift.Override(new Vector4(1f, 1f, 1f, 0.9f)); // la nuit aussi : le noir devient blanc
                _look = gameObject.AddComponent<Volume>();
                _look.priority = 60f; // par-dessus le voile des blessures
                _look.sharedProfile = _profile;
            }
            _look.enabled = true;
            _look.weight = white;
        }

        void OnDestroy() { if (_profile) Destroy(_profile); }
    }
}
