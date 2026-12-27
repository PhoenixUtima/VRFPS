using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Player.Hands;
using VRFPS.Weapons;
using Random = UnityEngine.Random;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>
    /// Adversaire tenu par l'hôte : il se promène, tire sur le premier joueur ou bot qu'il voit, tombe, puis revient
    /// ailleurs. L'objet est posé au sol entre ses pieds ; son corps (le même que celui des joueurs), ses gants et son arme
    /// sont sous <see cref="Visual"/>, posés sur chaque machine d'après le regard partagé.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class Bot : NetworkBehaviour, ICombatant
    {
        public const float DownSeconds = 5f;
        /// <summary>Son corps reste à terre un peu après qu'il est reparti d'ailleurs (s, depuis la chute).</summary>
        const float CorpseSeconds = 10f;
        const float WalkSpeed = 2.2f, FightSpeed = 1.2f, TurnPerSecond = 240f, LookEvery = 0.15f, SearchSeconds = 8f;
        static readonly WeaponId[] Arms = { WeaponId.Rifle, WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg };
        static readonly int[] Outfits = { 4, 5, 2, 1 }; // noir, bleu marine, sable, olive

        public Transform Visual;
        public WeaponView[] WeaponPrefabs;

        readonly NetworkVariable<byte> _number = new NetworkVariable<byte>();
        readonly NetworkVariable<byte> _gun = new NetworkVariable<byte>();
        /// <summary>D'où est parti le tir qui l'abat. Avant <see cref="_down"/> : chez tous, il est à jour quand le bot tombe.</summary>
        readonly NetworkVariable<Vector3> _shotFrom = new NetworkVariable<Vector3>();
        /// <summary>Hors du terrain (survie : pas encore son tour), sans corps à terre. Avant <see cref="_down"/>, même raison.</summary>
        readonly NetworkVariable<bool> _benched = new NetworkVariable<bool>();
        readonly NetworkVariable<bool> _down = new NetworkVariable<bool>();
        /// <summary>Survie : sa sorte. Se reconnaît à la tenue.</summary>
        readonly NetworkVariable<byte> _kind = new NetworkVariable<byte>();
        /// <summary>Regard : (lacet, tangage) en degrés.</summary>
        readonly NetworkVariable<Vector2> _look = new NetworkVariable<Vector2>();
        /// <summary>Arme levée vers la cible (sinon canon vers le sol).</summary>
        readonly NetworkVariable<bool> _armed = new NetworkVariable<bool>();
        readonly NetworkVariable<bool> _limps = new NetworkVariable<bool>();

        readonly Vitality _vitality = new Vitality();
        BotSkill _skill = new BotSkill();
        BotLevel _level = BotLevel.Normal;
        readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
        readonly List<byte> _kinds = new List<byte>();
        BotBrain _brain;
        NavMeshAgent _agent;
        FighterPuppet _puppet;
        ICombatant _target, _glimpsed;
        float _glimpsedFor;
        Vector3 _lastSeen;
        float _lastSeenAt = float.NegativeInfinity, _nextLook, _nextMove, _upAt;
        Vector2 _shownLook;
        float _shownArmed, _aimedAt, _dazzle;
        /// <summary>Ébloui par une lampe, 0 à 1 (hôte).</summary>
        public float Dazzled => _dazzle;
        bool _warm;
        /// <summary>En ville il presse le pas : la carte est grande.</summary>
        const float CityPace = 1.4f;
        float _cityPace = 1f;

        /// <summary>Une balle vient de partir (hôte).</summary>
        public event Action Fired;
        /// <summary>Ne voit plus rien : il se promène sans tirer.</summary>
        public bool Blind { get; set; }
        float _whiteUntil;
        bool Sightless => Blind || Time.time < _whiteUntil;

        /// <summary>Hôte : une aveuglante vient d'éclater dans ses yeux, avec cette force (0 à 1). Il ne voit plus rien, puis vise mal un moment.</summary>
        public void ServerDazzle(float force)
        {
            if (force < 0.1f) return;
            _whiteUntil = Mathf.Max(_whiteUntil, Time.time + GrenadeRules.BotBlind * force);
            _dazzle = 1f;
            _glimpsed = null;
            _glimpsedFor = 0f;
            _ghost = null;
        }
        public WeaponView Gun => _puppet?.Gun;
        public PlayerBody Body => _puppet?.Body;
        /// <summary>Pieds plantés (bruit des pas, traces de chaleur).</summary>
        public FeetState Feet => _puppet != null ? _puppet.Feet : default;
        /// <summary>Chez tous : un bot a tiré (arme, bouche du canon, direction).</summary>
        public static event System.Action<WeaponId, Vector3, Vector3> AnyShot;
        public WeaponId Weapon => (WeaponId)_gun.Value;
        /// <summary>Hôte : numéro de l'arme qu'il va chercher (<see cref="LootDirector"/>), ou -1.</summary>
        public int Seeking { get; private set; } = -1;
        /// <summary>Armes qu'il n'a pas pu atteindre cette manche.</summary>
        readonly HashSet<int> _given = new HashSet<int>();
        float _seekSince, _takeAt, _nextSeek;
        /// <summary>Temps d'arrêt devant la caisse, et temps au bout duquel il renonce (s).</summary>
        const float TakeSeconds = 0.9f, GiveUpSeconds = 90f;
        public BotKind Kind => (BotKind)_kind.Value;
        public bool Down => _down.Value;
        /// <summary>Son dernier corps à terre, sur cette machine.</summary>
        public FallenBody Fallen { get; private set; }
        public float Health => _vitality.Health;
        public Pose Eyes => new Pose(transform.position + Vector3.up * BodyDims.ReferenceEye, Quaternion.Euler(_look.Value.y, _look.Value.x, 0f));
        public float FeetY => transform.position.y;
        public bool Alive => IsSpawned && !_vitality.Out;
        public bool IsBot => true;
        public ulong Id => NetworkObjectId;

        /// <summary>Hôte, avant l'apparition : son numéro choisit son arme et sa tenue.</summary>
        public void ServerSetup(int number)
        {
            _number.Value = (byte)number;
            _gun.Value = (byte)Arms[number % Arms.Length];
        }

        /// <summary>Hôte, début de manche : un pistolet. Il va chercher mieux dans les bâtiments (<see cref="SeekArm"/>).</summary>
        public void ServerStartKit()
        {
            ServerBecome(BotKind.Soldier);
        }

        /// <summary>Hôte, avant qu'il (re)vienne : il change de sorte, d'arme et d'adresse.</summary>
        public void ServerBecome(BotKind kind)
        {
            if (_kind.Value != (byte)kind || _brain == null)
            {
                _kind.Value = (byte)kind;
                _skill = BotKinds.Skill(kind, _level);
                _brain = null;
            }
            Take(BotKinds.Arm(kind));
            _given.Clear();
            Seeking = -1;
        }

        /// <summary>Santé et plaques de sa sorte, à son arrivée.</summary>
        void Refill()
        {
            _vitality.Restore();
            if (BotKinds.Health(Kind) < Vitality.Max) _vitality.Raise(BotKinds.Health(Kind));
            for (int i = 0; i < BotKinds.Plates(Kind); i++) _vitality.AddPlate();
            _healed = false;
        }

        /// <summary>L'hôte a changé leur niveau : tout de suite, même en plein combat.</summary>
        void Train()
        {
            var level = (BotLevel)VRFPS.Session.SessionSettings.CurrentValues.Get(SettingId.BotLevel);
            if (level == _level) return;
            _level = level;
            _skill = BotKinds.Skill(Kind, level);
            _brain = new BotBrain(WeaponCatalog.Get(Weapon), _skill, 31 * _number.Value + 7);
        }
        /// <summary>Son adresse du moment (hôte).</summary>
        public BotSkill Skill => _skill;

        void Take(WeaponId weapon)
        {
            if (Weapon == weapon && _brain != null) return;
            _gun.Value = (byte)weapon;
            _brain = new BotBrain(WeaponCatalog.Get(weapon), _skill, 31 * _number.Value + 7);
        }

        public override void OnNetworkSpawn()
        {
            BuildVisual();
            _down.OnValueChanged += OnDown;
            _gun.OnValueChanged += OnGun;
            _kind.OnValueChanged += OnKind;
            if (_down.Value) Visual.gameObject.SetActive(false); // arrivé pendant qu'il est à terre
            _shownLook = _look.Value;
            VRFPS.Audio.FootstepSound.Attach(gameObject, () => _puppet != null ? _puppet.Feet : default);
            if (!IsServer) return;
            _brain = new BotBrain(WeaponCatalog.Get(Weapon), _skill, 31 * _number.Value + 7);
            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = WalkSpeed;
            _agent.angularSpeed = 0f;
            _agent.updateRotation = false;
            _agent.acceleration = 6f;
            _agent.radius = 0.35f;
            _cityPace = City.Playing ? CityPace : 1f;
            _agent.stoppingDistance = 0.4f;
            Ballistics.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            Ballistics.Unregister(this);
            _down.OnValueChanged -= OnDown;
            _gun.OnValueChanged -= OnGun;
            _kind.OnValueChanged -= OnKind;
            if (Fallen) Destroy(Fallen.gameObject);
        }

        /// <summary>Chez tous : son corps articulé s'écroule à la place du bot debout, qui reparaît ailleurs.</summary>
        void OnDown(bool before, bool down)
        {
            if (down && !_benched.Value && _puppet.Body.Built)
            {
                if (Fallen) Destroy(Fallen.gameObject);
                Fallen = FallenBody.Create(_puppet.Body, MatchDirector.Drops ? new WeaponView[0] : new[] { Gun }, _shotFrom.Value, 0f);
                Destroy(Fallen.gameObject, MatchDirector.Wanted ? Mathf.Max(CorpseSeconds, RescueRules.Window + 2f) : CorpseSeconds);
            }
            else if (!down && Fallen && Fallen.Near(transform.position)) Destroy(Fallen.gameObject); // relevé sur place
            Visual.gameObject.SetActive(!down);
            if (down) return;
            _puppet.Plant();
            _shownLook = _look.Value;
            _shownArmed = 0f;
        }

        /// <summary>Hôte : le pose là, sans glissade chez les autres.</summary>
        public void ServerPlace(Vector3 position, float yaw)
        {
            if (NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas)) position = hit.position;
            _agent.Warp(position);
            GetComponent<NetworkTransform>().Teleport(position, Quaternion.identity, Vector3.one);
            _look.Value = new Vector2(Mathf.Repeat(yaw, 360f), 0f);
            _target = null;
            _lastSeenAt = float.NegativeInfinity;
            _nextMove = 0f;
            _rescuing = 0;
            _healUntil = 0f;
        }

        public void ServerHit(float damage, Vector3 from, ICombatant shooter = null, bool vest = false)
        {
            _hurtAt = Time.time;
            _healUntil = 0f;
            if (!_vitality.Hit(damage, Time.time, vest))
            {
                if (shooter != null) ServerHears(from);
                return;
            }
            _shotFrom.Value = from;
            _benched.Value = false;
            Stop();
            MatchDirector.ServerDown(this, shooter);
        }

        /// <summary>Hôte : le retire du terrain sans qu'il tombe.</summary>
        public void ServerBench()
        {
            if (_down.Value) return;
            _vitality.Hit(float.MaxValue, Time.time);
            _benched.Value = true;
            Stop();
        }

        public void ServerReturn(Pose at, float health = Vitality.Max)
        {
            ServerPlace(at.position, at.rotation.eulerAngles.y);
            if (health < Vitality.Max) _vitality.Raise(health); else Refill();
            _down.Value = false;
        }

        void Stop()
        {
            _down.Value = true;
            _armed.Value = false;
            _target = null;
            _rescuing = 0;
            _upAt = MatchDirector.Wanted ? float.PositiveInfinity : Time.time + DownSeconds;
            if (_agent.isOnNavMesh)
            {
                _agent.ResetPath();
                _agent.velocity = Vector3.zero;
            }
        }

        // ---------- Hôte : décisions ----------

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            Train();
            float now = Time.time;
            if (_down.Value)
            {
                if (now < _upAt) return;
                ServerPlace(BotDirector.FreeSpot(this), Random.Range(0f, 360f));
                Refill();
                _down.Value = false;
                return;
            }
            _dazzle = Mathf.Max(0f, _dazzle - Time.deltaTime / LampRules.Recover);
            if (Sightless) _target = null;
            else if (now >= _nextLook)
            {
                _nextLook = now + LookEvery;
                _dazzle = Mathf.Max(_dazzle, VRFPS.Sights.SideBeam.InEyes(this, Eyes, out _));
                var seen = Nearest();
                _glimpsedFor = seen != null && ReferenceEquals(seen, _glimpsed) ? _glimpsedFor + LookEvery : 0f;
                _glimpsed = seen;
                // De loin, il lui faut un moment pour remarquer quelqu'un ; celui qu'il vise déjà, il ne le perd pas.
                _target = seen != null && (ReferenceEquals(seen, _target)
                    || _glimpsedFor >= BotBrain.NoticeSeconds(_skill, Vector3.Distance(seen.Eyes.position, Eyes.position))) ? seen : null;
            }
            if (_target != null && !_target.Alive) _target = null;
            if (_target != null) _ghost = _target;
            else if (_ghost != null && (!_ghost.Alive || Exposure.PostureOf(_ghost) != Posture.Lying || now - _lastSeenAt > BotSkill.FiresBlind)) _ghost = null;
            if (_target != null) { _lastSeen = Chest(_target); _lastSeenAt = now; }
            else if (!Sightless && _glimpsed != null && _glimpsed.Alive) { _lastSeen = Chest(_glimpsed); _lastSeenAt = now; } // quelque chose a bougé là : il s'y tourne
            Walk(now);
            BreakThrough(now);
            Look();
            bool blindly = _target == null && _ghost != null && !Sightless && Ballistics.Clear(Eyes.position, _lastSeen); // il s'est couché : il tire là où il était
            if (_brain.Tick(now, _target != null || blindly) && _armed.Value && now >= _aimedAt) Shoot(now); // pas avant la joue sur la crosse
        }

        static Vector3 Chest(ICombatant c) => c.Eyes.position + Vector3.down * Mathf.Min(0.4f, (c.Eyes.position.y - c.FeetY) * 0.4f);

        /// <summary>Posture, mouvement, herbe, tir récent (<see cref="Exposure"/>), lampe et nuit ; quelqu'un de déjà visé se suit de plus loin.</summary>
        float Visibility(ICombatant c, out float heard) => Exposure.Share(_skill, c, ReferenceEquals(c, _target), out heard) * VRFPS.Sights.SideBeam.Seen(c, Eyes.position)
            * VRFPS.Urban.CityLights.Seen(new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z));

        /// <summary>Hôte : un adversaire vient de tirer de là. Occupé à rien, il se tourne et va voir.</summary>
        public void ServerHears(Vector3 shot, float loud = 1f)
        {
            if (_down.Value || Sightless || _target != null || (shot - transform.position).sqrMagnitude > _skill.HearShot * _skill.HearShot * loud * loud) return;
            _lastSeen = shot;
            _lastSeenAt = Time.time;
        }

        /// <summary>
        /// Hôte : ce bruit porte jusque-là (m), et deux fois moins loin à travers un mur. Les bots ennemis qui l'entendent vont voir ; de loin, ils ne
        /// savent pas au juste d'où il vient. <paramref name="from"/> null : tous l'entendent.
        /// </summary>
        public static void Noise(ICombatant from, Vector3 at, float reach)
        {
            reach *= VRFPS.Core.WeatherRules.Hearing(CityWeather.Now);
            foreach (var c in Ballistics.Combatants)
            {
                if (!(c is Bot b) || !b.IsServer || !b.Alive || b._target != null || (from != null && !Ballistics.Enemies(from, c))) continue;
                float d = Vector3.Distance(at, b.Eyes.position);
                if (d > reach || (d > reach * MuffledBy && !Ballistics.Clear(b.Eyes.position, at + Vector3.up * 0.1f))) continue;
                b.ServerHears(at + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * (d * 0.15f), 2f);
            }
        }

        const float MuffledBy = 0.5f;

        ICombatant Nearest()
        {
            ICombatant best = null;
            float bestDistance = float.PositiveInfinity;
            var eyes = Eyes;
            foreach (var c in Ballistics.Combatants)
            {
                if (ReferenceEquals(c, this) || !c.Alive || !Ballistics.Enemies(this, c)) continue;
                float d = Vector3.Distance(c.Eyes.position, eyes.position);
                if (d >= bestDistance || !BotBrain.CanNotice(_skill, eyes, c.Eyes.position, Visibility(c, out float heard), heard)) continue;
                // Couché, une bordure ou un débris suffit à cacher la tête : le dos dépasse peut-être.
                if (!Ballistics.Clear(eyes.position, Chest(c)) && !Ballistics.Clear(eyes.position, c.Eyes.position)
                    && (c.Lying == Vector3.zero || !Ballistics.Clear(eyes.position, c.Eyes.position + c.Lying * 0.6f))) continue;
                if (d > VRFPS.Core.WeatherRules.Sight(CityWeather.Now) || SmokeCloud.Hides(eyes.position, Chest(c))) continue;
                best = c;
                bestDistance = d;
            }
            return best;
        }

        ICombatant _ghost;
        float _fleeUntil;
        const float FleeSpeed = 4.2f;

        void Walk(float now)
        {
            if (Unstick(now) || !_agent.isOnNavMesh) return;
            if (now >= _fleeUntil && ThrownGrenade.Fear(Eyes.position) is Vector3 grenade)
            {
                // Une grenade à ses pieds : il court à l'opposé, et reprend ensuite.
                _fleeUntil = now + 2.5f;
                _nextMove = _fleeUntil;
                _agent.speed = FleeSpeed;
                var away = Vector3.ProjectOnPlane(transform.position - grenade, Vector3.up);
                Go(transform.position + (away.sqrMagnitude > 0.01f ? away.normalized : transform.forward) * 9f, 5f);
            }
            if (Fires.Fear(new Vector3(transform.position.x, FeetY, transform.position.z)) is Vector3 fire && now >= _fleeUntil - 0.8f)
            {
                // Pris dans les flammes : il en sort au plus court.
                _fleeUntil = now + 1.2f;
                _nextMove = _fleeUntil;
                _agent.speed = FleeSpeed;
                var out_ = Vector3.ProjectOnPlane(transform.position - fire, Vector3.up);
                Go(transform.position + (out_.sqrMagnitude > 0.01f ? out_.normalized : transform.forward) * 4f, 3f);
            }
            if (now < _fleeUntil) return;
            float pace = BotKinds.Pace(Kind);
            if (_target != null && Kind == BotKind.Runner && !MatchDirector.Hurries(this))
            {
                // Il court dessus en zigzag, et ne s'arrête qu'au contact.
                _agent.speed = WalkSpeed * _cityPace * pace;
                if (now < _nextMove) return;
                _nextMove = now + 0.6f;
                var gap = Vector3.ProjectOnPlane(_lastSeen - transform.position, Vector3.up);
                Go(gap.magnitude < 3f ? transform.position + Vector3.Cross(Vector3.up, gap.normalized) * Random.Range(-2f, 2f)
                    : _lastSeen - gap.normalized * 2f + Vector3.Cross(Vector3.up, gap.normalized) * Random.Range(-3f, 3f), 3f);
                return;
            }
            if (_target != null && !MatchDirector.Hurries(this))
            {
                // En combat : petits déplacements de côté, sans foncer.
                _agent.speed = FightSpeed;
                if (now < _nextMove) return;
                _nextMove = now + Random.Range(1.5f, 3.5f);
                var side = Vector3.Cross(Vector3.up, (_lastSeen - transform.position).normalized);
                Go(transform.position + side * Random.Range(-4f, 4f), 1.5f);
                return;
            }
            _agent.speed = WalkSpeed * _cityPace * pace;
            if (Rescue(now) || Heal(now)) return;
            float heard = Vector3.Distance(_lastSeen, transform.position);
            if (now - _lastSeenAt < SearchSeconds && heard < BotNeeds.NoiseWithin && heard > 2f && Kind != BotKind.Marksman && !MatchDirector.Hurries(this))
            {
                // Un bruit tout près passe avant le reste.
                if (now < _nextMove) return;
                _nextMove = now + 1f;
                Go(_lastSeen, 4f);
                return;
            }
            if (SeekArm(now)) return;
            if (now < _nextMove) return;
            if (MatchDirector.GoalFor(this) is Vector3 goal)
            {
                _nextMove = now + Random.Range(2f, 3.5f);
                Go(goal, 3f);
                return;
            }
            if (now - _lastSeenAt < SearchSeconds)
            {
                _nextMove = now + 1f;
                Go(_lastSeen, 4f);
                return;
            }
            if (_agent.pathPending || _agent.remainingDistance > _agent.stoppingDistance + 0.1f) return;
            _nextMove = now + Random.Range(0.5f, 2.5f);
            Go(BotDirector.RandomPoint(), 4f);
        }

        /// <summary>
        /// Au pistolet, il va prendre une arme : la choisit, marche jusqu'à sa caisse, s'arrête, la ramasse. Un ennemi en vue passe avant ; une
        /// arme partie entre-temps, il en choisit une autre. Faux : rien à chercher, il fait autre chose.
        /// </summary>
        bool SeekArm(float now)
        {
            var loot = LootDirector.Current;
            float within = Weapon == WeaponId.Pistol && loot && loot.Placed ? MatchDirector.ArmSearch(this) : 0f;
            if (within <= 0f) { Seeking = -1; return false; }
            if (Seeking >= 0 && (!loot.Free(Seeking) || !MatchDirector.InsideCircle(loot[Seeking].At))) Seeking = -1;
            if (Seeking >= 0 && now - _seekSince > GiveUpSeconds) { _given.Add(Seeking); Seeking = -1; }
            if (Seeking < 0)
            {
                if (now < _nextSeek) return false;
                _nextSeek = now + 1f;
                Seeking = loot.ServerWeaponFor(this, _given, within);
                if (Seeking < 0) return false;
                _seekSince = now;
                _takeAt = 0f;
                _nextMove = 0f;
            }
            var front = loot.Front(Seeking);
            var gap = front - transform.position;
            if (new Vector2(gap.x, gap.z).sqrMagnitude > 0.8f * 0.8f || Mathf.Abs(gap.y) > 1f)
            {
                _takeAt = 0f;
                if (now < _nextMove) return true;
                _nextMove = now + 2f; // redemandé : un combat a pu l'en détourner
                Go(front, 1.2f);
                return true;
            }
            if (_takeAt == 0f) { _takeAt = now + TakeSeconds; _agent.ResetPath(); }
            if (now < _takeAt) return true;
            if (loot.ServerTakeFor(this, Seeking, out var weapon)) Take(weapon);
            Seeking = -1;
            _nextMove = 0f;
            return true;
        }

        // ---------- Alliés, soins, planches ----------

        ulong _rescuing;
        float _hurtAt = float.NegativeInfinity, _healUntil, _nextKick;
        bool _healed, _stopped;
        Vector3 _was;

        /// <summary>Hôte : un autre bot s'occupe déjà de cet allié.</summary>
        public static bool Rescued(ulong id, Bot than)
        {
            foreach (var c in Ballistics.Combatants) if (c is Bot b && b != than && b._rescuing == id && b.Alive) return true;
            return false;
        }

        /// <summary>Allié à terre tout près : il y va et le relève, dans le même temps qu'un joueur.</summary>
        bool Rescue(float now)
        {
            _rescuing = 0;
            if (Blind || MatchDirector.Hurries(this) || !(MatchDirector.FallenAlly(this, BotNeeds.RescueWithin) is Fighter f)) return false;
            _rescuing = f.Id;
            var gap = f.Fell - transform.position;
            if (new Vector2(gap.x, gap.z).sqrMagnitude > 1.4f * 1.4f)
            {
                _agent.speed *= 1.3f;
                if (now < _nextMove && _agent.hasPath) return true;
                _nextMove = now + 1f;
                Go(f.Fell, 2f);
                return true;
            }
            _agent.ResetPath();
            MatchDirector.ServerHelp(this, f.Id, Time.deltaTime);
            return true;
        }

        /// <summary>Presque à terre et tranquille : il s'arrête et se soigne, une fois par vie.</summary>
        bool Heal(float now)
        {
            if (_healUntil > 0f)
            {
                if (now < _healUntil) return true;
                _healUntil = 0f;
                _healed = true;
                _vitality.Raise(BotNeeds.HealTo);
                return false;
            }
            if (Blind || !BotNeeds.Heals(_vitality.Health, _healed, now - _hurtAt) || MatchDirector.Hurries(this)) return false;
            _healUntil = now + BotNeeds.HealSeconds;
            _agent.ResetPath();
            return true;
        }

        /// <summary>Des planches barrent son chemin : il s'arrête devant et les casse à coups de pied.</summary>
        void BreakThrough(float now)
        {
            // Replacé ailleurs, il fait plus de trois mètres d'un coup : ce n'est pas un pas.
            if ((transform.position - _was).sqrMagnitude < 9f && Barricades.Crossed(_was, transform.position, out float stop))
            {
                transform.position = Vector3.Lerp(_was, transform.position, stop);
                _agent.nextPosition = transform.position;
            }
            _was = transform.position;
            int at = _agent.isOnNavMesh && _agent.hasPath ? Barricades.InWay(transform.position, _agent.steeringTarget - transform.position) : -1;
            if (_stopped != at >= 0) { _stopped = at >= 0; if (_agent.isOnNavMesh) _agent.isStopped = _stopped; if (_stopped) _nextKick = now + 0.4f; }
            if (at < 0) return;
            _agent.velocity = Vector3.zero;
            if (now < _nextKick) return;
            _nextKick = now + BoardRules.KickEvery;
            Barricades.ServerKick(at, BoardRules.Kick * BotKinds.KickFactor(Kind));
        }

        void Go(Vector3 to, float tolerance)
        {
            _goingAt = Time.time;
            bool ground = NavMesh.SamplePosition(to, out var hit, tolerance, NavMesh.AllAreas);
            _going = ground ? hit.position : to;
            if (ground) _agent.SetDestination(hit.position);
        }

        // ---------- Se dégager ----------

        Vector3 _going, _stillAt, _stuckAt;
        float _goingAt = float.NegativeInfinity, _stillSince, _detourUntil;
        int _detours;
        /// <summary>Hôte : fois où ce bot s'est dégagé (essais, journal).</summary>
        public int Freed { get; private set; }

        /// <summary>
        /// Il voudrait avancer et reste sur place : tombé hors du sol où l'on marche, on l'y repose ; sinon il fait un détour, et après plusieurs
        /// détours pour rien il repart d'un endroit libre. Vrai : ne rien décider d'autre pour l'instant.
        /// </summary>
        bool Unstick(float now)
        {
            if ((transform.position - _stillAt).sqrMagnitude > BotNeeds.StillWithin * BotNeeds.StillWithin)
            {
                _stillAt = transform.position;
                _stillSince = now;
            }
            if (!_agent.isOnNavMesh)
            {
                if (now - _stillSince < BotNeeds.LostAfter) return true;
                _stillSince = now;
                Freed++;
                ServerPlace(NavMesh.SamplePosition(transform.position, out var near, 4f, NavMesh.AllAreas) ? near.position : BotDirector.FreeSpot(this), _look.Value.x);
                return true;
            }
            if (now < _detourUntil) return true;
            var gap = _going - transform.position;
            bool there = new Vector2(gap.x, gap.z).sqrMagnitude < BotNeeds.ThereWithin * BotNeeds.ThereWithin && Mathf.Abs(gap.y) < 2f;
            // En combat, au soin, sur une caisse ou devant des planches, rester là est voulu ; et sans demande récente aussi.
            if (there || _target != null || _healUntil > 0f || _takeAt > 0f || _rescuing != 0 || _stopped || (!_agent.hasPath && now - _goingAt > 5f)) { _stillSince = now; return false; }
            if (now - _stillSince < BotNeeds.StuckAfter) return false;
            _stillSince = now;
            Freed++;
            if ((transform.position - _stuckAt).sqrMagnitude > 12f * 12f) { _stuckAt = transform.position; _detours = 0; }
            // Le but hors d'atteinte (joueur perché) n'est pas une raison de disparaître : seulement quand lui-même ne peut aller nulle part.
            if (++_detours > BotNeeds.Detours && Trapped())
            {
                _detours = 0;
                Debug.Log($"[VRFPS] bot {NetworkObjectId} coincé à {transform.position}, replacé");
                ServerPlace(BotDirector.FreeSpot(this), _look.Value.x);
                return true;
            }
            _detourUntil = now + BotNeeds.DetourSeconds;
            _nextMove = _detourUntil;
            var aside = Vector3.ProjectOnPlane(Random.onUnitSphere, Vector3.up).normalized * Random.Range(3f, 7f);
            if (NavMesh.SamplePosition(transform.position + aside, out var hit, 3f, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
            return true;
        }

        /// <summary>D'ici, aucun chemin ne mène ailleurs ; ou il y en a un et il ne le suit pas.</summary>
        bool Trapped()
        {
            if (_agent.hasPath && _agent.pathStatus == NavMeshPathStatus.PathComplete) return true;
            var path = new NavMeshPath();
            for (int i = 0; i < 3; i++)
                if (NavMesh.CalculatePath(transform.position, BotDirector.RandomPoint(), NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return false;
            return true;
        }

        void Look()
        {
            bool armed = _target != null;
            if (_armed.Value != armed) { _armed.Value = armed; _aimedAt = Time.time + WeaponWeight.AimSeconds(Weapon); }
            Vector3 to;
            if (armed) to = _lastSeen - Eyes.position;
            else if (Seeking >= 0 && _takeAt > 0f && LootDirector.Current) to = LootDirector.Current[Seeking].At + Vector3.up * LootDirector.CrateHeight - Eyes.position;
            else if (Time.time - _lastSeenAt < 1.5f) to = _lastSeen - Eyes.position; // d'où vient ce tir ?
            else if (_agent.velocity.sqrMagnitude > 0.05f) to = Vector3.ProjectOnPlane(_agent.velocity, Vector3.up);
            else return;
            var want = Quaternion.LookRotation(to).eulerAngles;
            var look = _look.Value;
            float step = TurnPerSecond * Time.deltaTime;
            look.x = Mathf.MoveTowardsAngle(look.x, want.y, step);
            look.y = Mathf.MoveTowardsAngle(look.y, want.x, step);
            _look.Value = new Vector2(Mathf.Repeat(look.x, 360f), Mathf.DeltaAngle(0f, look.y));
        }

        void Shoot(float now)
        {
            var spec = WeaponCatalog.Get(Weapon);
            var origin = Eyes.position + Vector3.down * 0.12f; // au ras du regard : ce qu'il voit, il peut le toucher
            var aim = _brain.Aim(now, _lastSeen - origin, _agent.velocity.magnitude / FightSpeed, _dazzle);
            _points.Clear();
            _normals.Clear();
            _kinds.Clear();
            for (int i = 0; i < spec.Pellets; i++)
            {
                var off = Random.insideUnitCircle * spec.SpreadDeg;
                var dir = Quaternion.LookRotation(aim) * Quaternion.Euler(off.y, off.x, 0f) * Vector3.forward;
                Ballistics.Pellet(spec, origin, dir, this, ulong.MaxValue, _points, _normals, _kinds);
            }
            MatchDirector.ServerShot(this, _kinds);
            ShotRpc(origin, aim, _points.ToArray(), _normals.ToArray(), _kinds.ToArray());
            Fired?.Invoke();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ShotRpc(Vector3 origin, Vector3 direction, Vector3[] points, Vector3[] normals, byte[] kinds)
        {
            if (Gun) _puppet.PointAt(direction);
            if (Gun && Gun.Cover) Gun.Cover.Show(Gun.Item, true);
            var muzzle = Gun && Gun.Muzzle ? Gun.Muzzle.position : origin;
            FxManager.Ensure().Shot(Gun, Weapon, muzzle, direction, transform);
            VRFPS.Audio.SfxPlayer.Ensure().PlayShot(Weapon, muzzle, 1f);
            AnyShot?.Invoke(Weapon, muzzle, direction);
            NearMiss.Shot(Weapon, origin, direction, points);
            for (int i = 0; i < points.Length; i++)
                WeaponFiring.RaiseImpact(new ImpactInfo(Weapon, points[i], normals[i], (ImpactSurface)kinds[i], origin));
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void RadioRpc(byte phrase, byte camp) => KillRadio.Say(this, this, false, phrase, camp);

        // ---------- Tous : apparence ----------

        void BuildVisual()
        {
            _puppet = new FighterPuppet(Visual);
            Dress();
            _puppet.Body.Figure = _number.Value % 2;
            BuildGun();
        }

        void Dress()
        {
            int own = BotKinds.Outfit(Kind);
            _puppet.Body.OutfitColor = OutfitPalette.Color(own >= 0 ? own : Outfits[_number.Value % Outfits.Length]);
        }

        void OnKind(byte before, byte now) => Dress();
        void OnGun(byte before, byte now) => BuildGun();

        void BuildGun()
        {
            _warm = false;
            _puppet.Arm(WeaponPrefabs[(int)Weapon]);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !Gun || _down.Value) return;
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-18f * dt);
            _shownLook = new Vector2(Mathf.LerpAngle(_shownLook.x, _look.Value.x, k), Mathf.LerpAngle(_shownLook.y, _look.Value.y, k));
            _shownArmed = Mathf.MoveTowards(_shownArmed, _armed.Value ? 1f : 0f, dt / WeaponWeight.AimSeconds(Weapon));
            if (IsServer) _limps.Value = HeartRules.Limps(_vitality.Health);
            _puppet.Hurt = _limps.Value;
            _puppet.Pose(transform.position, _shownLook, _shownArmed, dt);
            if (!_warm)
            {
                // Corps construit à la première pose : chaud dans la lunette thermique, sauf l'arme.
                _warm = true;
                foreach (var r in Visual.GetComponentsInChildren<Renderer>(true))
                    VRFPS.Sights.HeatSource.Set(r, r.transform.IsChildOf(Gun.transform) ? 0f : VRFPS.Sights.PlayerHeat.Of(r));
            }
        }
    }
}
