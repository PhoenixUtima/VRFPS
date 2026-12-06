using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Audio
{
    /// <summary>
    /// Banque des sons générés (Resources/VRFPS/SoundBank.asset), écrite par SoundBankBuilder.
    /// Chaque entrée porte ses variantes et ses réglages de lecture.
    /// </summary>
    public class SoundBank : ScriptableObject
    {
        public const string ResourcePath = "VRFPS/SoundBank";
        public const string AssetPath = "Assets/VRFPS/Resources/VRFPS/SoundBank.asset";

        [Serializable]
        public class Entry
        {
            public SoundId Id;
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Range(0f, 2f)] public float Volume = 1f;
            /// <summary>Faux : son 2D (interface, vent).</summary>
            public bool Spatial = true;
            /// <summary>Distance sous laquelle le son est à plein volume (atténuation logarithmique au-delà).</summary>
            public float MinDistance = 2f;
            public float MaxDistance = 100f;
            /// <summary>Variation aléatoire de hauteur (± fraction) et de volume (± fraction) à chaque lecture.</summary>
            public float PitchJitter = 0.03f;
            public float VolumeJitter = 0.08f;
            /// <summary>Importance pour la limite de voix : plus grand = plus prioritaire.</summary>
            public int Importance = 50;
            /// <summary>Exemplaires simultanés au plus (0 = sans limite) : au-delà, le plus ancien est remplacé.</summary>
            public int MaxInstances = 3;
            public bool Loop;
        }

        public List<Entry> Entries = new List<Entry>();

        Dictionary<SoundId, Entry> _map;

        public Entry Get(SoundId id)
        {
            if (_map == null || _map.Count != Entries.Count)
            {
                _map = new Dictionary<SoundId, Entry>();
                foreach (var e in Entries) if (e != null) _map[e.Id] = e;
            }
            return _map.TryGetValue(id, out var entry) ? entry : null;
        }

        void OnValidate() => _map = null;
    }
}
