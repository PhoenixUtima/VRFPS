using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Voice
{
    /// <summary>
    /// Voix de proximité. Le micro est éteint tant que son joueur ne l'a pas allumé au menu (réglage « Micro ») ; allumé, un témoin reste affiché.
    /// Rien n'est enregistré : chaque paquet part vers l'hôte, qui ne le donne qu'aux joueurs assez proches, puis il est joué et oublié. Les bots
    /// entendent aussi.
    /// </summary>
    public sealed class PlayerVoice : NetworkBehaviour
    {
        /// <summary>Essais : remplace le micro (remplit le tableau). Null : le vrai.</summary>
        public static Action<float[]> Fake;
        /// <summary>Le joueur de cette machine a choisi « En appuyant ».</summary>
        public static bool ByPressing { get; private set; }
        /// <summary>Téléphone : le bouton « Parler » est tenu.</summary>
        public static bool Held;

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerInputs _inputs;
        AudioClip _mic;
        string _device;
        int _at, _index;
        float _openUntil, _fakeAt, _toldUntil, _nextTry;
        bool _asked;
        readonly float[] _frame = new float[VoiceRules.Frame], _heard = new float[VoiceRules.Frame];
        float[] _raw;
        readonly List<ulong> _near = new List<ulong>();
        VoiceMouth _mouth;
        TextMeshPro _sign;
        float _botsAt;

        /// <summary>Paquets reçus de ce joueur (essais).</summary>
        public int Received { get; private set; }
        public bool MicOpen => _mic || (Fake != null && VoiceRules.OpensMic(Choice));
        public bool Talking => IsOwner && Time.time < _openUntil;

        VoiceChoice Choice => _holsters ? (VoiceChoice)_holsters.Personal(SettingId.Voice) : VoiceChoice.Off;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
        }

        public override void OnNetworkDespawn() => Close();

        public override void OnDestroy()
        {
            Close();
            if (_sign) Destroy(_sign.gameObject);
            base.OnDestroy();
        }

        void OnApplicationPause(bool paused) { if (paused) Close(); } // téléphone rangé : le micro s'éteint

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            bool wanted = VoiceRules.OpensMic(Choice);
            ByPressing = Choice == VoiceChoice.Press;
            if (!wanted) Close();
            else if (Fake == null && !_mic && Time.time >= _nextTry) Open();
            if (MicOpen && wanted) Listen();
            Sign(wanted);
        }

        // ---------- Micro ----------

        void Open()
        {
            _nextTry = Time.time + 2f;
            if (Application.isBatchMode) return; // essais automatiques : jamais le vrai micro
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                if (!_asked) UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                _asked = true;
                return;
            }
#endif
            if (Microphone.devices.Length == 0) return;
            _device = null; // celui que l'appareil a choisi
            Microphone.GetDeviceCaps(_device, out int low, out int high);
            int rate = high == 0 ? VoiceRules.Rate : Mathf.Clamp(VoiceRules.Rate, low, high);
            _mic = Microphone.Start(_device, true, 1, rate);
            _at = 0;
            _toldUntil = Time.time + 9f;
        }

        void Close()
        {
            if (!_mic) return;
            Microphone.End(_device);
            Destroy(_mic);
            _mic = null;
            _openUntil = 0f;
        }

        void Listen()
        {
            if (Fake != null)
            {
                for (_fakeAt = Mathf.Max(_fakeAt, Time.time - 0.2f); _fakeAt < Time.time; _fakeAt += (float)VoiceRules.Frame / VoiceRules.Rate) { Fake(_frame); Say(); }
                return;
            }
            int size = _mic.samples, take = Mathf.RoundToInt((float)VoiceRules.Frame * _mic.frequency / VoiceRules.Rate);
            int here = Microphone.GetPosition(_device);
            if (_raw == null || _raw.Length != take) _raw = new float[take];
            for (int guard = 0; guard < 8 && (here - _at + size) % size >= take; guard++)
            {
                _mic.GetData(_raw, _at);
                _at = (_at + take) % size;
                for (int i = 0; i < _frame.Length; i++)
                {
                    float p = (float)i * take / _frame.Length;
                    int k = (int)p;
                    _frame[i] = Mathf.Lerp(_raw[k], _raw[Mathf.Min(k + 1, take - 1)], p - k);
                }
                Say();
            }
        }

        bool Pressed()
        {
            if (HudEye.Centered)
            {
                var keys = UnityEngine.InputSystem.Keyboard.current;
                var mouse = UnityEngine.InputSystem.Mouse.current;
                return Held || (keys != null && mouse != null && Desktop.KeyMap.Held(GameKey.Talk, keys, mouse));
            }
            if (!_inputs) _inputs = FindAnyObjectByType<PlayerInputs>();
            return _inputs && _inputs.TalkHeld;
        }

        void Say()
        {
            float loud = VoiceRules.Loudness(_frame, _frame.Length);
            if (Choice == VoiceChoice.Press ? Pressed() : loud > VoiceRules.Speaks) _openUntil = Time.time + VoiceRules.Hang;
            if (Time.time >= _openUntil) return;
            SendRpc(VoiceCodec.Pack(_frame, ref _index));
        }

        // ---------- Réseau ----------

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        void SendRpc(byte[] data, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId || !VoiceCodec.Unpack(data, _heard) || !_avatar.Head) return;
            var at = _avatar.Head.position;
            _near.Clear();
            foreach (var c in NetworkManager.ConnectedClientsList)
            {
                if (c.ClientId == OwnerClientId || !c.PlayerObject || !c.PlayerObject.TryGetComponent(out PlayerAvatar other) || !other.Head) continue;
                if ((other.Head.position - at).sqrMagnitude < VoiceRules.Range * VoiceRules.Range) _near.Add(c.ClientId);
            }
            if (_near.Count > 0) HearRpc(data, RpcTarget.Group(_near, RpcTargetUse.Temp));
            float loud = VoiceRules.Loudness(_heard, _heard.Length);
            if (loud < VoiceRules.Speaks || Time.time < _botsAt) return;
            _botsAt = Time.time + 0.4f;
            if (TryGetComponent(out PlayerHealth health) && !health.Out) Bot.Noise(health, at, VoiceRules.BotsHear(loud));
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        void HearRpc(byte[] data, RpcParams rpc = default)
        {
            var me = PlayerAvatar.Local;
            if (me && me.TryGetComponent(out HolsterRig mine) && (VoiceChoice)mine.Personal(SettingId.Voice) == VoiceChoice.Off) return;
            if (!VoiceCodec.Unpack(data, _heard)) return;
            Received++;
            if (!_mouth) _mouth = VoiceMouth.On(_avatar.Head);
            _mouth.Buffer.Add(_heard, _heard.Length);
        }

        // ---------- Témoin ----------

        /// <summary>Tant que le micro est allumé, on le voit ; en l'allumant, on lit ce que ça fait.</summary>
        void Sign(bool wanted)
        {
            var eye = Camera.main;
            if (!wanted || !eye) { if (_sign) _sign.gameObject.SetActive(false); return; }
            if (!_sign)
            {
                _sign = PanelKit.Text("Micro", eye.transform, Vector2.zero, new Vector2(0.62f, 0.12f), 0.2f, TextAlignmentOptions.BottomLeft);
                _sign.textWrappingMode = TextWrappingModes.Normal;
            }
            _sign.gameObject.SetActive(true);
            // Au clavier, en bas à gauche de l'image ; au casque, plus près du milieu, là où l'œil va sans forcer.
            float half = Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad);
            bool flat = !eye.stereoEnabled;
            _sign.transform.localPosition = flat ? new Vector3(-half * eye.aspect * 0.93f + 0.31f, -half * 0.70f, 1f) : new Vector3(0.05f, -0.34f, 1f);
            string text = !MicOpen ? "MICRO : introuvable ou refusé"
                : Time.time < _toldUntil ? "MICRO ALLUMÉ : les joueurs proches t'entendent. Rien n'est enregistré. Menu ≡, « Micro », pour l'éteindre."
                : Talking ? "● TU PARLES" : "● MICRO";
            if (_sign.text != text) _sign.text = text;
            _sign.color = Talking ? PanelKit.Accent : PanelKit.TextOff;
        }
    }

    /// <summary>Haut-parleur posé sur la tête d'un joueur : la voix vient de lui, baisse avec la distance et s'étouffe derrière un mur.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceMouth : MonoBehaviour
    {
        public readonly VoiceBuffer Buffer = new VoiceBuffer();
        AudioLowPassFilter _wall;
        static AudioClip s_ones;
        int _rate;
        float _next;

        public static VoiceMouth On(Transform head)
        {
            if (!s_ones)
            {
                // Un son constant : Unity le place dans l'espace, la voix le remplit ensuite.
                s_ones = AudioClip.Create("Voix", 4800, 1, 48000, false);
                var ones = new float[4800];
                for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
                s_ones.SetData(ones, 0);
            }
            var go = new GameObject("Voix");
            go.SetActive(false);
            go.transform.SetParent(head, false);
            var a = go.AddComponent<AudioSource>();
            a.clip = s_ones;
            a.loop = true;
            a.spatialBlend = 1f;
            a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 2f;
            a.maxDistance = VoiceRules.Range;
            a.priority = 5;
            var m = go.AddComponent<VoiceMouth>();
            m._rate = AudioSettings.outputSampleRate;
            m._wall = go.AddComponent<AudioLowPassFilter>(); // après la voix
            m._wall.cutoffFrequency = 22000f;
            go.SetActive(true);
            a.Play();
            return m;
        }

        void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.15f;
            var eye = Camera.main;
            if (eye) _wall.cutoffFrequency = Ballistics.Clear(eye.transform.position, transform.position) ? 22000f : 900f;
        }

        void OnAudioFilterRead(float[] data, int channels) => Buffer.Fill(data, channels, _rate);
    }
}
