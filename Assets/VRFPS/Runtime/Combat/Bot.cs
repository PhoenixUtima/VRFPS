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
        static readonly WeaponId[] Arms = { WeaponId.Rifle, WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun };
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
        /// <summary>Regard : (lacet, tangage) en degrés.</summary>
        readonly NetworkVariable<Vector2> _look = new NetworkVariable<Vector2>();
        /// <summary>Arme levée vers la cible (sinon canon vers le sol).</summary>
        readonly NetworkVariable<bool> _armed = new NetworkVariable<bool>();

        readonly Vitality _vitality = new Vitality();
        readonly BotSkill _skill = new BotSkill();
        readonly float[] _angles = new float[HandJoint.Count];
        readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
        readonly List<byte> _kinds = new List<byte>();
        BotBrain _brain;
        NavMeshAgent _agent;
        PlayerBody _body;
        HandVisual _left, _right;
        Transform _support;
        FeetState _feet;
        ICombatant _target;
        Vector3 _lastSeen;
        float _lastSeenAt = float.NegativeInfinity, _nextLook, _nextMove, _upAt;
        Vector2 _shownLook;
        float _shownArmed;
        bool _warm;
        /// <summary>En ville il presse le pas : la carte est grande.</summary>
        const float CityPace = 1.4f;
        float _cityPace = 1f;

        /// <summary>Une balle vient de partir (hôte).</summary>
        public event Action Fired;
        /// <summary>Ne voit plus rien : il se promène sans tirer.</summary>
        public bool Blind { get; set; }
        public WeaponView Gun { get; private set; }
        public WeaponId Weapon => (WeaponId)_gun.Value;
        /// <summary>Hôte : numéro de l'arme qu'il va chercher (<see cref="LootDirector"/>), ou -1.</summary>
        public int Seeking { get; private set; } = -1;
        /// <summary>Armes qu'il n'a pas pu atteindre cette manche.</summary>
        readonly HashSet<int> _given = new HashSet<int>();
        float _seekSince, _takeAt, _nextSeek;
        /// <summary>Temps d'arrêt devant la caisse, et temps au bout duquel il renonce (s).</summary>
        const float TakeSeconds = 0.9f, GiveUpSeconds = 90f;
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
            Take(WeaponId.Pistol);
            _given.Clear();
            Seeking = -1;
        }

        void Take(WeaponId weapon)
        {
            if (Weapon == weapon) return;
            _gun.Value = (byte)weapon;
            _brain = new BotBrain(WeaponCatalog.Get(weapon), _skill, 31 * _number.Value + 7);
        }

        public override void OnNetworkSpawn()
        {
            BuildVisual();
            _down.OnValueChanged += OnDown;
            _gun.OnValueChanged += OnGun;
            if (_down.Value) Visual.gameObject.SetActive(false); // arrivé pendant qu'il est à terre
            _shownLook = _look.Value;
            VRFPS.Audio.FootstepSound.Attach(gameObject, transform, 0f);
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
            if (Fallen) Destroy(Fallen.gameObject);
        }

        /// <summary>Chez tous : son corps articulé s'écroule à la place du bot debout, qui reparaît ailleurs.</summary>
        void OnDown(bool before, bool down)
        {
            if (down && !_benched.Value && _body.Built)
            {
                if (Fallen) Destroy(Fallen.gameObject);
                Fallen = FallenBody.Create(_body, new[] { Gun }, _shotFrom.Value, 0f);
                Destroy(Fallen.gameObject, CorpseSeconds);
            }
            Visual.gameObject.SetActive(!down);
            if (down) return;
            _feet = default;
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
        }

        public void ServerHit(float damage, Vector3 from, ICombatant shooter = null)
        {
            if (!_vitality.Hit(damage, Time.time)) return;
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

        public void ServerReturn(Pose at)
        {
            ServerPlace(at.position, at.rotation.eulerAngles.y);
            _vitality.Restore();
            _down.Value = false;
        }

        void Stop()
        {
            _down.Value = true;
            _armed.Value = false;
            _target = null;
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
            float now = Time.time;
            if (_down.Value)
            {
                if (now < _upAt) return;
                ServerPlace(BotDirector.FreeSpot(this), Random.Range(0f, 360f));
                _vitality.Restore();
                _down.Value = false;
                return;
            }
            if (Blind) _target = null;
            else if (now >= _nextLook)
            {
                _nextLook = now + LookEvery;
                _target = Nearest();
            }
            if (_target != null && !_target.Alive) _target = null;
            if (_target != null) { _lastSeen = Chest(_target); _lastSeenAt = now; }
            Walk(now);
            Look();
            if (_brain.Tick(now, _target != null)) Shoot(now);
        }

        static Vector3 Chest(ICombatant c) => c.Eyes.position + Vector3.down * 0.4f;

        ICombatant Nearest()
        {
            ICombatant best = null;
            float bestDistance = float.PositiveInfinity;
            var eyes = Eyes;
            foreach (var c in Ballistics.Combatants)
            {
                if (ReferenceEquals(c, this) || !c.Alive || !Ballistics.Enemies(this, c)) continue;
                float d = Vector3.Distance(c.Eyes.position, eyes.position);
                if (d >= bestDistance || !BotBrain.CanNotice(_skill, eyes, c.Eyes.position)) continue;
                if (!Ballistics.Clear(eyes.position, Chest(c)) && !Ballistics.Clear(eyes.position, c.Eyes.position)) continue;
                best = c;
                bestDistance = d;
            }
            return best;
        }

        void Walk(float now)
        {
            if (!_agent.isOnNavMesh) return;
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
            _agent.speed = WalkSpeed * _cityPace;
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

        void Go(Vector3 to, float tolerance)
        {
            if (NavMesh.SamplePosition(to, out var hit, tolerance, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
        }

        void Look()
        {
            bool armed = _target != null;
            if (_armed.Value != armed) _armed.Value = armed;
            Vector3 to;
            if (armed) to = _lastSeen - Eyes.position;
            else if (Seeking >= 0 && _takeAt > 0f && LootDirector.Current) to = LootDirector.Current[Seeking].At + Vector3.up * LootDirector.CrateHeight - Eyes.position;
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
            var aim = _brain.Aim(now, _lastSeen - origin);
            _points.Clear();
            _normals.Clear();
            _kinds.Clear();
            for (int i = 0; i < spec.Pellets; i++)
            {
                var off = Random.insideUnitCircle * spec.SpreadDeg;
                var dir = Quaternion.LookRotation(aim) * Quaternion.Euler(off.y, off.x, 0f) * Vector3.forward;
                Ballistics.Pellet(spec, origin, dir, this, ulong.MaxValue, _points, _normals, _kinds);
            }
            ShotRpc(origin, aim, _points.ToArray(), _normals.ToArray(), _kinds.ToArray());
            Fired?.Invoke();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ShotRpc(Vector3 origin, Vector3 direction, Vector3[] points, Vector3[] normals, byte[] kinds)
        {
            var muzzle = Gun && Gun.Muzzle ? Gun.Muzzle.position : origin;
            FxManager.Ensure().Shot(Gun, Weapon, muzzle, direction, transform);
            VRFPS.Audio.SfxPlayer.Ensure().PlayShot(Weapon, muzzle, 1f);
            for (int i = 0; i < points.Length; i++)
                WeaponFiring.RaiseImpact(new ImpactInfo(Weapon, points[i], normals[i], (ImpactSurface)kinds[i], origin));
        }

        // ---------- Tous : apparence ----------

        void BuildVisual()
        {
            _body = Visual.GetComponent<PlayerBody>();
            _body.OutfitColor = OutfitPalette.Color(Outfits[_number.Value % Outfits.Length]);
            _body.Figure = _number.Value % 2;
            foreach (var h in Visual.GetComponentsInChildren<HandVisual>(true))
            {
                h.enabled = false; // posés ici, pas d'après l'inventaire d'un joueur
                if (h.Side == HandSide.Left) _left = h; else _right = h;
            }
            BuildGun();
        }

        void OnGun(byte before, byte now)
        {
            if (Gun) Destroy(Gun.gameObject);
            BuildGun();
        }

        void BuildGun()
        {
            _warm = false;
            Gun = WeaponDisplay.BuildCopy(WeaponPrefabs[(int)Weapon], null, default, Visual, true);
            foreach (var c in Gun.GetComponentsInChildren<Collider>(true)) c.enabled = false; // gardés pour la main de soutien
            _support = new GameObject("Support").transform;
            _support.SetParent(Gun.transform, false);
            if (Gun.BarrelZone is CapsuleCollider zone) _support.position = zone.transform.TransformPoint(zone.center);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !Gun || _down.Value) return;
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-18f * dt);
            _shownLook = new Vector2(Mathf.LerpAngle(_shownLook.x, _look.Value.x, k), Mathf.LerpAngle(_shownLook.y, _look.Value.y, k));
            _shownArmed = Mathf.MoveTowards(_shownArmed, _armed.Value ? 1f : 0f, dt * 4f);

            var eyes = new Pose(transform.position + Vector3.up * BodyDims.ReferenceEye, Quaternion.Euler(_shownLook.y, _shownLook.x, 0f));
            var yaw = Quaternion.Euler(0f, _shownLook.x, 0f);
            PoseGun(eyes, yaw);

            var dims = BodyDims.Reference;
            PoseGlove(_right, HandVisual.CrossePose(Gun, HandSide.Right), HandPoseMode.Crosse);
            PoseGlove(_left, SupportHand(), HandPoseMode.Support);
            var (idealL, idealR) = BodySolver.IdealAnkles(eyes, yaw, BodyDims.ReferenceEye, dims, Vector3.zero);
            _feet = FootPlanter.Update(_feet, idealL, idealR, _shownLook.x, dt, dims.Factor);
            _body.Apply(BodySolver.Solve(eyes, yaw, BodyDims.ReferenceEye, dims, PlayerBody.GloveWrist(_left), PlayerBody.GloveWrist(_right),
                Vector3.zero, FeetInput.From(_feet, dims.Factor)), dims, false, false);
            if (!_warm)
            {
                // Corps construit à la première pose : chaud dans la lunette thermique, sauf l'arme.
                _warm = true;
                foreach (var r in Visual.GetComponentsInChildren<Renderer>(true))
                    VRFPS.Sights.HeatSource.Set(r, r.transform.IsChildOf(Gun.transform) ? 0f : HeatModel.Player);
            }
        }

        /// <summary>Arme au repos (canon vers le sol, en travers), ou levée vers ce qu'il regarde.</summary>
        void PoseGun(Pose eyes, Quaternion yaw)
        {
            var grip = Gun.GripPoint.localPosition;
            var muzzle = Gun.transform.InverseTransformPoint(Gun.Muzzle.position);
            Pose Hold(Vector3 at, Vector3 barrel)
            {
                var rot = yaw * Quaternion.LookRotation(barrel);
                return new Pose(eyes.position + yaw * at - rot * grip, rot);
            }
            var rest = Hold(new Vector3(0.12f, -0.42f, 0.26f), new Vector3(-0.5f, -0.6f, 1f));
            var ready = DesktopAim.Hip(eyes, grip, muzzle, true, eyes.position + eyes.rotation * Vector3.forward * 30f);
            float up = Mathf.SmoothStep(0f, 1f, _shownArmed);
            Gun.transform.SetPositionAndRotation(Vector3.Lerp(rest.position, ready.position, up), Quaternion.Slerp(rest.rotation, ready.rotation, up));
        }

        Pose SupportHand()
        {
            if (Gun.SupportHold) return new Pose(Gun.SupportHold.position, HandPoseSnap.UnderGrip(Gun.transform.rotation, -1f));
            if (Gun.BarrelZone is CapsuleCollider zone) return _left.SupportPose(zone, _support);
            return new Pose(_support.position, Gun.transform.rotation);
        }

        void PoseGlove(HandVisual glove, Pose pose, HandPoseMode mode)
        {
            glove.transform.SetPositionAndRotation(pose.position, pose.rotation);
            HandPoses.Solve(mode, new HandFlex(1f, 1f, 1f), _angles, mode == HandPoseMode.Crosse ? Gun.HandFit : null);
            glove.ApplyAngles(_angles);
        }
    }
}
