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
    /// Santé d'un joueur, tenue par l'hôte. Chez lui, l'image rougit quand il est touché. À zéro, son corps s'écroule
    /// (<see cref="FallenBody"/>, chez tous) et il le voit de l'extérieur (<see cref="DeathView"/>), puis revient avec ses armes.
    /// </summary>
    public partial class PlayerHealth : NetworkBehaviour, ICombatant
    {
        /// <summary>Durée hors combat, avant le retour (s).</summary>
        public const float OutSeconds = DeathRules.Seconds;
        /// <summary>En ville, un corps reste à terre après le retour de son joueur (s).</summary>
        const float CorpseSeconds = 12f;

        static readonly Color Edge = new Color(0.55f, 0.015f, 0.01f), Hurt = new Color(1f, 0.42f, 0.36f), Dark = new Color(0.01f, 0.002f, 0.002f);

        /// <summary>D'où est parti le dernier tir reçu. Avant la santé : chez tous, il est à jour quand elle tombe à zéro.</summary>
        readonly NetworkVariable<Vector3> _shotFrom = new NetworkVariable<Vector3>();
        /// <summary>Mode de jeu : où il revient (x, y, z, lacet), choisi par l'hôte. Avant la santé, même raison.</summary>
        readonly NetworkVariable<Vector4> _home = new NetworkVariable<Vector4>();
        readonly NetworkVariable<float> _health = new NetworkVariable<float>(Vitality.Max);
        readonly NetworkVariable<byte> _armor = new NetworkVariable<byte>();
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
        Vignette _edges;
        float _cutAt = float.NegativeInfinity, _watchUntil;
        float _fellAt = float.NegativeInfinity, _backAt = float.NegativeInfinity;
        bool _hidden;
        readonly System.Collections.Generic.List<Renderer> _seen = new System.Collections.Generic.List<Renderer>();

        /// <summary>Son corps à terre, sur cette machine.</summary>
        public FallenBody Fallen { get; private set; }
        /// <summary>Vue extérieure, chez lui, tant qu'il est hors combat.</summary>
        public DeathView View { get; private set; }

        public float Health => _health.Value;
        /// <summary>Points des plaques portées.</summary>
        public float Armor => _armor.Value;
        public bool Out => _health.Value <= 0f;
        /// <summary>Force du voile rouge chez ce joueur (0 = image normale).</summary>
        public float Veil { get; private set; }

        public Pose Eyes => new Pose(_avatar.Head.position, _avatar.Head.rotation);
        public Vector3 Aside => _posture && _posture.Aside != 0f ? _posture.BodyYaw * new Vector3(_posture.Aside, 0f, 0f) : Vector3.zero;
        public Vector3 Lying => _posture && _posture.Lying.Amount > 0.5f ? _posture.BodyYaw * Quaternion.Euler(-_posture.Lying.Slope, 0f, 0f) * Vector3.back : Vector3.zero;
        VRFPS.Weapons.HolsterRig _posture;
        public float FeetY => _body && _body.Built ? _body.Pose.FloorY : _avatar.Head.position.y - BodyDims.ReferenceEye;
        public bool Alive => IsSpawned && !_vitality.Out && Ballistics.CombatOn;

        public bool IsBot => false;
        public ulong Id => NetworkObjectId;

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _posture = GetComponent<VRFPS.Weapons.HolsterRig>();
            _body = GetComponent<PlayerBody>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Ballistics.Register(this);
            _health.OnValueChanged += OnHealth;
            if (!IsOwner) return;
            CameraTag.Reset();
            Tape = DeathTape.Attach(this);
        }

        public override void OnNetworkDespawn()
        {
            Ballistics.Unregister(this);
            _health.OnValueChanged -= OnHealth;
            if (_volume) Destroy(_volume.gameObject);
            if (Marks) Destroy(Marks.gameObject);
            if (Fallen) Destroy(Fallen.gameObject);
            if (View) View.End();
            if (_profile) Destroy(_profile);
        }

        public void ServerHit(float damage, Vector3 from, ICombatant shooter = null, bool vest = false)
        {
            float before = _vitality.Health + _vitality.Armor;
            _shotFrom.Value = from;
            bool falls = _vitality.Hit(damage, Time.time, vest);
            if (falls) _outUntil = MatchDirector.Wanted ? float.PositiveInfinity : Time.time + OutSeconds;
            Share();
            if (falls) MatchDirector.ServerDown(this, shooter);
            if (_vitality.Health + _vitality.Armor >= before || (_markedAt == Time.frameCount && _markedFrom == from)) return; // une cartouche : un message, pas un par plomb
            _markedAt = Time.frameCount;
            _markedFrom = from;
            if (_vitality.Out || (from - Eyes.position).sqrMagnitude < 0.0025f) return; // brûlé par le cercle : pas de côté
            HurtFromRpc(from);
        }

        /// <summary>Hôte : bandage ou plaque posé. Faux : il ne servait à rien.</summary>
        public bool ServerCare(CareKind kind)
        {
            if (!(kind == CareKind.Bandage ? _vitality.Heal() : _vitality.AddPlate())) return false;
            Share();
            return true;
        }

        void Share()
        {
            byte armor = (byte)Mathf.CeilToInt(_vitality.Armor);
            if (_armor.Value != armor) _armor.Value = armor;
            if (_health.Value != _vitality.Health) _health.Value = _vitality.Health;
        }

        public void ServerReturn(Pose at, float health = Vitality.Max)
        {
            var home = new Vector4(at.position.x, at.position.y, at.position.z, at.rotation.eulerAngles.y);
            bool up = !_vitality.Out;
            _home.Value = home;
            if (health < Vitality.Max) _vitality.Raise(health); else _vitality.Restore();
            Share();
            if (up) PlaceRpc(home);
        }

        [Rpc(SendTo.Owner)]
        void PlaceRpc(Vector4 home) => SessionBootstrap.Settle(ToPose(home));

        static Pose ToPose(Vector4 home) => new Pose(home, Quaternion.Euler(0f, home.w, 0f));

        [Rpc(SendTo.Owner)]
        void HurtFromRpc(Vector3 from)
        {
            if (Out) return; // à terre : il se voit tomber de l'extérieur
            if (!Marks) Marks = HurtMarks.Create(_avatar.Head);
            Marks.Add(from);
        }

        void OnHealth(float before, float now)
        {
            if (IsOwner && now < before)
            {
                _flash = 1f;
                float lost = (before - now) / Vitality.Max;
                if (now > 0f && lost > 0.04f) Desktop.CameraGlitch.Hit(lost); // le feu et le cercle rongent sans secouer
            }
            if (before > 0f && now <= 0f) Fall();
            else if (before <= 0f && now > 0f) Return();
        }

        /// <summary>Joueur de cette machine : ses dernières secondes.</summary>
        public DeathTape Tape { get; private set; }
        Weapons.WeaponRig _rig;
        /// <summary>Arme qu'on voit dans cette main.</summary>
        public Weapons.WeaponView HeldIn(HandSide hand) => (_rig ? _rig : _rig = GetComponent<Weapons.WeaponRig>()) ? _rig.ViewIn(hand) : null;

        void Fall()
        {
            if (Fallen) Destroy(Fallen.gameObject);
            var rig = GetComponent<Weapons.WeaponRig>();
            if (IsOwner && Tape) Tape.Mark(Desktop.Preferences.Film || !FindAnyObjectByType<Desktop.DesktopPlayer>() ? DeathRules.ReplayShort : DeathRules.Replay);
            bool replay = IsOwner && Tape && Tape.Length > 0f && _body && _body.Built;
            // D'abord par sa propre caméra, qui tombe et casse ; la vue de dehors vient après.
            _broken = IsOwner ? CameraBreak.Begin(FindAnyObjectByType<PlayerInputs>(), FeetY, MatchDirector.Drops ? new Weapons.WeaponView[0] : new[] { rig.ViewIn(HandSide.Left), rig.ViewIn(HandSide.Right) }) : null;
            float later = _broken ? BreakRules.Whole : 0f;
            if (_body && _body.Built)
                Fallen = FallenBody.Create(_body, MatchDirector.Drops && !replay ? new Weapons.WeaponView[0] : new[] { rig.ViewIn(HandSide.Left), rig.ViewIn(HandSide.Right) }, _shotFrom.Value, IsOwner ? later + DeathRules.FallDelay : 0f);
            Hide(true);
            if (!IsOwner) return;
            _fellAt = Time.time;
            _cutAt = _fellAt + later;
            if (Marks) Marks.Clear();
            if (replay && Fallen) Fallen.Await(MatchDirector.Drops);
            _replay = replay;
            _fellFrom = new Vector3(Eyes.position.x, FeetY, Eyes.position.z);
            if (!_broken) { Desktop.CameraGlitch.Kick(1f, true); Outside(); return; }
            if (Fallen) Fallen.Unseen(true);
        }

        CameraBreak _broken;
        bool _replay;
        Vector3 _fellFrom;

        /// <summary>Une autre caméra prend la suite : ses dernières secondes, puis son corps.</summary>
        void Outside()
        {
            if (_broken) _broken.End();
            _broken = null;
            if (Fallen) Fallen.Unseen(false);
            CameraTag.Next(Random.value);
            _cutAt = Time.time;
            var hud = GetComponent<UI.AimHud>();
            View = DeathView.Begin(_fellFrom, _shotFrom.Value, hud ? hud.OverlayMaterial : null, _replay ? Tape.Path(_fellFrom) : null);
            if (!_replay || !Fallen) return;
            Tape.Begin(Fallen, _shotFrom.Value);
            if (View) View.Follow = Tape.Playing ? Fallen.Torso : null;
        }

        void Return()
        {
            if (Tape) Tape.Live();
            Hide(false);
            if (Fallen) Destroy(Fallen.gameObject, City.Playing && !(MatchDirector.Active && Fallen.Near(_home.Value)) ? CorpseSeconds : 0f); // relevé sur place : plus de corps
            if (!IsOwner) return;
            _backAt = Time.time;
            if (_broken) _broken.Cancel();
            _broken = null;
            if (View && View.Riding) CameraTag.Next(Random.value); // de nouveau la sienne
            if (View) View.End();
            View = null;
            GoHome();
        }

        /// <summary>Le personnage debout disparaît le temps que son corps soit à terre (ses armes restent les siennes).</summary>
        void Hide(bool on)
        {
            _hidden = on;
            GetComponentsInChildren(true, _seen);
            foreach (var r in _seen) r.forceRenderingOff = on;
        }

        void LateUpdate()
        {
            if (_hidden) Hide(true); // pièces apparues entre-temps
        }

        void GoHome()
        {
            var rig = FindAnyObjectByType<PlayerInputs>();
            if (!rig || !SessionBootstrap.Home.HasValue) return;
            if (MatchDirector.Active)
            {
                SessionBootstrap.Settle(ToPose(_home.Value));
                return;
            }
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
                Share();
            }
            if (!IsOwner) return;
            if (Out && _broken && Time.time >= _cutAt) Outside();
            if (Out && View) View.Replaying = Tape && Tape.Playing;
            if (Out && View && MatchDirector.Active) Watch();
            ShowVeil();
        }

        /// <summary>Le retour est loin : regarder un coéquipier debout. À l'écran par sa caméra, jusqu'à ce qu'il tombe ou qu'on en demande un autre ; au casque par vues fixes.</summary>
        float _lostAt;

        void Watch()
        {
            const float each = 7f, tooFar = 14f;
            if (Time.time < _fellAt + DeathRules.Seconds || (!View.Watching && !MatchDirector.Current.LongWait(Id))) return;
            bool lost = View.Lost, asked = View.Riding && Asked();
            if (!lost && !asked && View.Riding) return;
            if (!lost && !asked && View.Watching && Time.time < _watchUntil && View.WatchedWithin(tooFar)) return;
            if (!lost) _lostAt = 0f;
            else if (_lostAt == 0f)
            {
                _lostAt = Time.time;
                if (View.Riding) Desktop.CameraGlitch.Kick(1f, true); // sa caméra lâche
            }
            if (lost && Time.time < _lostAt + 0.4f) return;
            if (!lost && !asked && View.Watching && Time.time < _cutAt + 2f) return;
            var next = MatchDirector.Current.NextToWatch(Id, View.Watched);
            _watchUntil = Time.time + each;
            if (next == null && !View.Watching) return;
            if (next != null && !lost && next.Id == View.Watched?.Id && View.Riding) return; // il n'y a que lui
            _cutAt = Time.time;
            if (next == null) { View.Home(); CameraTag.Next(Random.value); return; }
            View.Watch(next);
            if (View.Riding && MatchDirector.Current.Find(next.Id, out var who)) CameraTag.Show(CameraTag.Of(who.Seat));
        }

        /// <summary>« Un autre coéquipier » : clic ou toucher. Les essais posent <see cref="NextAsked"/>.</summary>
        public static bool NextAsked;
        static bool Asked()
        {
            bool now = NextAsked || UnityEngine.InputSystem.Mouse.current?.leftButton.wasPressedThisFrame == true
                || UnityEngine.InputSystem.Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true;
            NextAsked = false;
            return now && !Desktop.FlatMenu.IsOpen;
        }

        void ShowVeil()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 2.5f);
            float hurt = Mathf.Clamp01((1f - _health.Value / Vitality.Max) * 0.8f + _flash * 0.35f);
            // À terre : noir le temps de changer de vue, image un peu éteinte, noir avant le retour ; puis l'image revient.
            float dark = Out ? DeathRules.Dark(Time.time - _cutAt, MatchDirector.Active ? float.PositiveInfinity : DeathRules.Seconds - (_cutAt - _fellAt)) : 1f - Mathf.Clamp01((Time.time - _backAt) / DeathRules.BackFade);
            Veil = Mathf.Max(Out ? 0f : hurt, dark);
            bool rides = Out && View && View.Riding && !View.Lost; // l'image de sa caméra, telle quelle
            if (Out && !rides) Veil = Mathf.Max(Veil, 0.12f);
            if (Veil <= 0f)
            {
                if (_volume) _volume.weight = 0f;
                return;
            }
            if (!_volume)
            {
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _color = _profile.Add<ColorAdjustments>();
                _edges = _profile.Add<Vignette>();
                _volume = new GameObject("HurtVeil").AddComponent<Volume>();
                _volume.priority = 50f;
                _volume.sharedProfile = _profile;
            }
            _edges.active = false;
            if (Out)
            {
                // Couleurs éteintes et contraste dur, dès que l'image revient.
                _color.colorFilter.Override(Color.Lerp(Color.white, Dark, Veil));
                _color.saturation.Override(rides ? 0f : -65f);
                _color.contrast.Override(rides ? 0f : 22f);
                _volume.weight = 1f;
                return;
            }
            _color.saturation.Override(0f);
            _color.contrast.Override(0f);
            if (VRFPS.UI.HudEye.Centered && dark <= 0f)
            {
                // À l'écran, le rouge reste sur les bords : le milieu, où l'on vise, garde ses couleurs. Au casque, l'image entière, comme avant.
                _color.colorFilter.Override(Color.Lerp(Color.white, Hurt, hurt * 0.12f));
                _edges.active = true;
                _edges.color.Override(Color.Lerp(Color.black, Edge, Mathf.Clamp01(hurt * 4f)));
                _edges.intensity.Override(Mathf.Lerp(0.36f, 0.58f, hurt));
                _edges.smoothness.Override(Mathf.Lerp(0.38f, 0.5f, hurt));
                _volume.weight = 1f;
                return;
            }
            _color.colorFilter.Override(dark > 0f ? Dark : Hurt);
            _volume.weight = Veil;
        }
    }
}
