using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;

namespace VRFPS.Combat
{
    /// <summary>Radio portée par un combattant : dit « ennemi abattu » (<see cref="RadioRules"/>), entendue autour de lui, discrète.</summary>
    public sealed class KillRadio : MonoBehaviour
    {
        const string Folder = "VRFPS/Radio/";
        /// <summary>Volume chez soi, et chez les autres tout contre lui.</summary>
        const float Mine = 0.30f, Theirs = 0.5f, OpenTone = 7000f, WallTone = 900f;

        ICombatant _who;
        AudioSource _mouth;
        AudioLowPassFilter _wall;
        ResourceRequest _coming;
        bool _mine;
        float _nextWall, _open = 1f, _clear = 1f;

        /// <summary>Dernière phrase dite ici (voix et numéro), et par qui : pour les essais.</summary>
        public static (ulong who, string line) Last { get; private set; }

        static readonly Dictionary<ulong, (float at, int line)> s_said = new Dictionary<ulong, (float, int)>();

        /// <summary>Hôte : sa radio parle-t-elle maintenant ? Donne la phrase et le camp de la voix.</summary>
        public static bool ServerPick(ICombatant by, out byte phrase, out byte camp)
        {
            phrase = camp = 0;
            if (by == null || !by.Alive) return false;
            bool before = s_said.TryGetValue(by.Id, out var said);
            if (before && Time.time >= said.at && Time.time - said.at < RadioRules.Every) return false;
            phrase = (byte)RadioRules.Next(before ? said.line : -1, Random.value);
            s_said[by.Id] = (Time.time, phrase);
            camp = MatchDirector.Current && MatchDirector.Current.Find(by.Id, out var f) && f.Side < MatchModes.FirstSolo ? f.Side : (byte)(by.Id & 1);
            Bot.Noise(by, by.Eyes.position, RadioRules.Reach);
            return true;
        }

        /// <summary>Partout : la radio de celui-ci parle.</summary>
        public static void Say(Component owner, ICombatant who, bool mine, byte phrase, byte camp)
        {
            if (!owner.TryGetComponent<KillRadio>(out var r)) r = owner.gameObject.AddComponent<KillRadio>();
            r.Speak(who, mine, phrase, camp);
        }

        void Speak(ICombatant who, bool mine, byte phrase, byte camp)
        {
            (_who, _mine) = (who, mine);
            var body = GetComponentInChildren<VRFPS.Net.PlayerBody>(true);
            // Au casque, sa vraie taille ; à l'écran et chez les bots, tout le monde a la même.
            float tall = body && Mathf.Abs(body.Dims.Factor - 1f) > 0.004f ? body.Dims.Factor * BodyDims.ReferenceEye + 0.11f : 0f;
            string line = RadioRules.Voice(camp, body ? body.Figure : 0, who.Id, tall) + "-" + (phrase + 1);
            Last = (who.Id, line);
            if (!_mouth) Build();
            _mouth.Stop();
            _nextWall = 0f;
            _coming = Resources.LoadAsync<AudioClip>(Folder + line);
            enabled = true;
        }

        void Build()
        {
            var go = new GameObject("Radio");
            go.transform.SetParent(transform, false);
            _mouth = go.AddComponent<AudioSource>();
            _mouth.playOnAwake = false;
            _mouth.dopplerLevel = 0f;
            _mouth.rolloffMode = AudioRolloffMode.Linear;
            _mouth.minDistance = 0.8f;
            _mouth.maxDistance = RadioRules.Reach;
            _wall = go.AddComponent<AudioLowPassFilter>();
        }

        void Update()
        {
            if (!_mouth || (_who as Object) == null) { enabled = false; return; }
            _mouth.transform.position = _who.Eyes.position + Vector3.down * 0.3f;
            var ear = Camera.main;
            if (!_mine && ear && Time.time >= _nextWall)
            {
                _nextWall = Time.time + 0.2f;
                float d = Vector3.Distance(ear.transform.position, _mouth.transform.position);
                _clear = d > RadioRules.Reach || Ballistics.Clear(ear.transform.position, _who.Eyes.position) ? 1f : d < RadioRules.Reach * 0.5f ? 0.4f : 0f;
                if (!_mouth.isPlaying) _open = _clear;
            }
            _open = Mathf.MoveTowards(_open, _mine ? 1f : _clear, Time.deltaTime * 6f);
            _mouth.volume = (_mine ? Mine : Theirs) * _open * Sfx.MasterVolume;
            _wall.cutoffFrequency = Mathf.Lerp(WallTone, OpenTone, _open);
            if (_coming != null)
            {
                if (!_coming.isDone) return;
                _mouth.clip = _coming.asset as AudioClip;
                _coming = null;
                if (!_mouth.clip) { enabled = false; return; }
                _mouth.spatialBlend = _mine ? 0f : 1f;
                _mouth.Play();
                return;
            }
            if (!_mouth.isPlaying) { _mouth.clip = null; enabled = false; }
        }
    }
}
