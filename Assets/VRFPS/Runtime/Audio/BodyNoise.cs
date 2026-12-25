using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Audio
{
    /// <summary>
    /// Bruits du corps d'un joueur : son souffle, entendu de tous d'après sa course (rien ne voyage : chaque machine le voit courir), et, chez
    /// l'hôte, ce que les bots entendent de ses pas et de ce souffle.
    /// </summary>
    public sealed class BodyNoise : MonoBehaviour
    {
        /// <summary>Plus vite que cela, il a été déplacé, il ne court pas (m/s).</summary>
        const float Jump = 7f;

        readonly FootstepTracker _steps = new FootstepTracker();
        public Breath Breath { get; } = new Breath();
        PlayerAvatar _avatar;
        PlayerHealth _health;
        Player.BodyHeight _height;
        AudioSource _voice;
        Vector3 _last;
        float _speed, _phase;
        bool _out;

        public static void Attach(PlayerAvatar avatar)
        {
            var n = avatar.gameObject.AddComponent<BodyNoise>();
            n._avatar = avatar;
            n._health = avatar.GetComponent<PlayerHealth>();
            n._height = avatar.GetComponent<Player.BodyHeight>();
            n._last = avatar.Head.position;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || !_avatar.IsSpawned) return;
            var head = _avatar.Head.position;
            var moved = head - _last;
            _last = head;
            moved.y = 0f;
            float speed = moved.magnitude / dt;
            if (speed < Jump) _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-6f * dt));
            bool down = _health && _health.Out;
            Breath.Tick(down ? 0f : _speed, dt);
            bool host = _avatar.IsServer && _health;
            if (_steps.Feed(head, dt) && host && !down && !FootstepSound.Quiet(_height)) Bot.Noise(_health, head, _speed > Breath.RunsAt ? Breath.RunStep : Breath.WalkStep);

            if (Breath.Loud <= 0f || down) { _phase = 0f; _out = false; return; }
            _phase += dt / Breath.Cycle;
            if (!_out && _phase >= 0.45f) { _out = true; Say(1, 1f); if (host) Bot.Noise(_health, head, Breath.Reach); }
            if (_phase < 1f) return;
            _phase = 0f;
            _out = false;
            Say(0, 0.6f);
        }

        void Say(int which, float volume)
        {
            if (!_voice)
            {
                // Sa propre bouche est tout près : le son vient de la tête, un peu plus bas.
                _voice = new GameObject("Souffle").AddComponent<AudioSource>();
                _voice.transform.SetParent(_avatar.Head, false);
                _voice.transform.localPosition = new Vector3(0f, -0.09f, 0.06f);
                _voice.playOnAwake = false;
                _voice.spatialBlend = _avatar.IsOwner ? 0f : 1f;
                _voice.minDistance = 0.8f;
                _voice.maxDistance = 25f;
                _voice.dopplerLevel = 0f;
            }
            _voice.pitch = Mathf.Lerp(0.92f, 1.12f, Breath.Effort) * Random.Range(0.96f, 1.04f);
            _voice.PlayOneShot(Air(which), volume * Mathf.Lerp(0.12f, _avatar.IsOwner ? 0.5f : 0.9f, Breath.Loud) * Sfx.MasterVolume);
        }

        static readonly AudioClip[] s_air = new AudioClip[2];

        /// <summary>De l'air qui entre (0, clair) ou qui sort (1, plus grave et plus long), fait ici.</summary>
        static AudioClip Air(int which)
        {
            if (s_air[which]) return s_air[which];
            const int rate = 22050;
            float length = which == 0 ? 0.42f : 0.55f;
            var data = new float[Mathf.RoundToInt(rate * length)];
            var rng = new CityRandom(211 + which);
            // Deux résonances de bouche ouverte, parcourues de bruit.
            var tones = which == 0 ? new[] { (1450f, 260f, 0.9f), (2900f, 500f, 0.55f) } : new[] { (620f, 170f, 1f), (1500f, 330f, 0.5f) };
            var a = new float[4];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length, noise = rng.Range(-1f, 1f), sum = noise * 0.03f;
                for (int k = 0; k < 2; k++)
                {
                    var (hz, wide, gain) = tones[k];
                    float r = Mathf.Exp(-Mathf.PI * wide / rate), y = noise * (1f - r) + 2f * r * Mathf.Cos(2f * Mathf.PI * hz / rate) * a[k * 2] - r * r * a[k * 2 + 1];
                    a[k * 2 + 1] = a[k * 2];
                    a[k * 2] = y;
                    sum += y * gain;
                }
                float shape = which == 0 ? Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) : Mathf.Min(1f, t * 12f) * Mathf.Pow(1f - t, 1.4f);
                data[i] = sum * shape;
            }
            float peak = 0f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < data.Length; i++) data[i] *= 0.8f / peak;
            s_air[which] = AudioClip.Create(which == 0 ? "Inspire" : "Expire", data.Length, 1, rate, false);
            s_air[which].SetData(data, 0);
            return s_air[which];
        }

        void OnDestroy() { if (_voice) Destroy(_voice.gameObject); }
    }
}
