using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>
    /// Cœur du joueur d'ici : le tracé montré en bas de l'écran ou au poignet, son bruit quand il est blessé, et au casque une petite secousse des
    /// manettes à chaque battement quand c'est grave.
    /// </summary>
    public sealed class HeartBeat : MonoBehaviour
    {
        public static HeartBeat Local { get; private set; }
        static readonly int PointsId = Shader.PropertyToID("_Points"), HeadId = Shader.PropertyToID("_Head"), ColorId = Shader.PropertyToID("_Color");
        static AudioClip s_thump;

        public HeartTrace Trace { get; } = new HeartTrace();
        public HeartState State { get; private set; }
        /// <summary>Santé, 0 à 1.</summary>
        public float Share => Mathf.Clamp01(_health.Health / Vitality.Max);

        PlayerAvatar _avatar;
        PlayerHealth _health;
        BodyNoise _noise;
        AudioSource _voice;
        Camera _eye;

        public static void Attach(PlayerAvatar avatar)
        {
            var b = avatar.gameObject.AddComponent<HeartBeat>();
            b._avatar = avatar;
            b._health = avatar.GetComponent<PlayerHealth>();
            Local = b;
        }

        void OnDestroy() { if (Local == this) Local = null; }

        void Update()
        {
            if (!_health || !_health.IsSpawned) return;
            if (!_noise) _noise = GetComponent<BodyNoise>();
            var d = MatchDirector.Current;
            State = !_health.Out ? HeartState.Beats : d && MatchDirector.Active && d.Find(_avatar.NetworkObjectId, out var me) && !me.Up && me.Rescue > 0 ? HeartState.Down : HeartState.Dead;
            if (!Trace.Tick(Time.deltaTime, Share, _noise ? _noise.Breath.Effort : 0f, State)) return;
            float loud = State == HeartState.Down ? 0.45f : HeartRules.Loud(Share);
            if (loud > 0f)
            {
                if (!_voice)
                {
                    _voice = gameObject.AddComponent<AudioSource>();
                    _voice.playOnAwake = false;
                    _voice.spatialBlend = 0f; // dans sa poitrine : nulle part ailleurs
                }
                _voice.PlayOneShot(Thump(), loud * 0.5f * Sfx.MasterVolume);
            }
            if (!_eye) _eye = Camera.main;
            if (State == HeartState.Beats && Share < HeartRules.FeltUnder && _eye && _eye.stereoEnabled)
                foreach (var h in BothHands.Sides) Haptics.Pulse(h, Mathf.Lerp(0.32f, 0.14f, Share / HeartRules.FeltUnder), 0.05f);
        }

        /// <summary>Tracé dans cette matière, à la couleur de la santé.</summary>
        public void Paint(Material look, float alpha) => Paint(look, Trace, Share, State, alpha);

        public static void Paint(Material look, HeartTrace trace, float s, HeartState state, float alpha)
        {
            var tint = state != HeartState.Beats ? new Color(0.9f, 0.14f, 0.1f) : s > 0.5f ? Color.Lerp(new Color(0.97f, 0.70f, 0.28f), new Color(0.86f, 0.93f, 0.86f), (s - 0.5f) / 0.3f)
                : Color.Lerp(new Color(0.96f, 0.14f, 0.09f), new Color(0.97f, 0.70f, 0.28f), (s - 0.2f) / 0.3f);
            tint.a = alpha;
            look.SetFloatArray(PointsId, trace.Points);
            look.SetFloat(HeadId, trace.Head);
            look.SetColor(ColorId, tint);
        }

        public static Material Look(float aspect, float thick, float back)
        {
            var m = new Material(Resources.Load<Shader>("VRFPS/HeartTrace"));
            m.SetFloat("_Aspect", aspect);
            m.SetFloat("_Thick", thick);
            m.SetFloat("_Back", back);
            return m;
        }

        /// <summary>« Poum-poum » sourd : deux coups graves.</summary>
        static AudioClip Thump()
        {
            if (s_thump) return s_thump;
            const int rate = 22050, n = rate * 45 / 100;
            var data = new float[n];
            void Hit(float at, float pitch, float loud)
            {
                float phase = 0f;
                for (int i = (int)(at * rate); i < n; i++)
                {
                    float t = i / (float)rate - at;
                    phase += 2f * Mathf.PI * (pitch + 45f * Mathf.Exp(-t * 60f)) / rate;
                    data[i] += Mathf.Sin(phase) * loud * Mathf.Min(1f, t * 250f) * Mathf.Exp(-t * 24f);
                }
            }
            Hit(0f, 52f, 0.9f);
            Hit(0.17f, 62f, 0.55f);
            s_thump = AudioClip.Create("Cœur", n, 1, rate, false);
            s_thump.SetData(data, 0);
            return s_thump;
        }
    }
}
