using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>
    /// Santé d'un joueur, tenue par l'hôte. Chez lui, l'image rougit quand il est touché et s'assombrit à zéro ; il revient
    /// ensuite à son poste avec ses armes.
    /// </summary>
    public class PlayerHealth : NetworkBehaviour, ICombatant
    {
        /// <summary>Écran sombre avant le retour au poste (s).</summary>
        public const float OutSeconds = 3f;

        static readonly Color Hurt = new Color(1f, 0.42f, 0.36f), Dark = new Color(0.16f, 0.02f, 0.02f);

        readonly NetworkVariable<float> _health = new NetworkVariable<float>(Vitality.Max);
        readonly Vitality _vitality = new Vitality();
        PlayerAvatar _avatar;
        PlayerBody _body;
        float _outUntil, _flash;
        int _markedAt = -1;
        Vector3 _markedFrom;
        /// <summary>Taches de sang du côté des tirs reçus (chez ce joueur, dès le premier).</summary>
        public HurtMarks Marks { get; private set; }
        Volume _volume;
        VolumeProfile _profile;
        ColorAdjustments _color;

        public float Health => _health.Value;
        public bool Out => _health.Value <= 0f;
        /// <summary>Force du voile rouge chez ce joueur (0 = image normale).</summary>
        public float Veil { get; private set; }

        public Pose Eyes => new Pose(_avatar.Head.position, _avatar.Head.rotation);
        public float FeetY => _body && _body.Built ? _body.Pose.FloorY : _avatar.Head.position.y - BodyDims.ReferenceEye;
        public bool Alive => IsSpawned && !_vitality.Out && Ballistics.CombatOn;

        public bool IsBot => false;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _body = GetComponent<PlayerBody>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Ballistics.Register(this);
            _health.OnValueChanged += OnHealth;
        }

        public override void OnNetworkDespawn()
        {
            Ballistics.Unregister(this);
            _health.OnValueChanged -= OnHealth;
            if (_volume) Destroy(_volume.gameObject);
            if (Marks) Destroy(Marks.gameObject);
            if (_profile) Destroy(_profile);
        }

        public void ServerHit(float damage, Vector3 from)
        {
            float before = _vitality.Health;
            if (_vitality.Hit(damage, Time.time)) _outUntil = Time.time + OutSeconds;
            _health.Value = _vitality.Health;
            if (_vitality.Health >= before || (_markedAt == Time.frameCount && _markedFrom == from)) return; // une cartouche : un message, pas un par plomb
            _markedAt = Time.frameCount;
            _markedFrom = from;
            HurtFromRpc(from);
        }

        [Rpc(SendTo.Owner)]
        void HurtFromRpc(Vector3 from)
        {
            if (!Marks) Marks = HurtMarks.Create(_avatar.Head);
            Marks.Add(from);
        }

        void OnHealth(float before, float now)
        {
            if (!IsOwner) return;
            if (now < before) _flash = 1f;
            if (before <= 0f && now > 0f)
            {
                if (Marks) Marks.Clear();
                GoHome();
            }
        }

        static void GoHome()
        {
            var rig = FindAnyObjectByType<PlayerInputs>();
            if (!rig || !SessionBootstrap.Home.HasValue) return;
            if (!City.Playing)
            {
                SessionBootstrap.Settle(new Pose(SessionBootstrap.Home.Value, rig.transform.rotation));
                return;
            }
            // En ville : un autre abri de départ, loin de tout le monde.
            var others = new System.Collections.Generic.List<Vector3>();
            foreach (var a in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None)) if (!a.IsOwner) others.Add(a.Head.position);
            foreach (var b in FindObjectsByType<Bot>(FindObjectsSortMode.None)) others.Add(b.transform.position);
            SessionBootstrap.Settle(City.Current.FarthestSpawn(others));
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                // Plus de bots : on se remet tout de suite, plus rien ne blesse.
                if (_vitality.Out ? Time.time >= _outUntil : !Ballistics.CombatOn) _vitality.Restore();
                _vitality.Recover(Time.time, Time.deltaTime);
                if (_health.Value != _vitality.Health) _health.Value = _vitality.Health;
            }
            if (IsOwner) ShowVeil();
        }

        void ShowVeil()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 2.5f);
            float hurt = Mathf.Clamp01((1f - _health.Value / Vitality.Max) * 0.8f + _flash * 0.35f);
            Veil = Out ? 1f : hurt;
            if (Veil <= 0f)
            {
                if (_volume) _volume.weight = 0f;
                return;
            }
            if (!_volume)
            {
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _color = _profile.Add<ColorAdjustments>();
                _volume = new GameObject("HurtVeil").AddComponent<Volume>();
                _volume.priority = 50f;
                _volume.sharedProfile = _profile;
            }
            _color.colorFilter.Override(Out ? Dark : Hurt);
            _volume.weight = Veil;
        }
    }
}
