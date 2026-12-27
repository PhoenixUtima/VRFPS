using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Sights;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Joueur clavier-souris : tient le rôle du casque et des manettes. Chaque image, place la tête d'après le regard et
    /// les mains d'après l'arme tenue (à la hanche, ou en joue) ou le geste en cours (<c>DesktopPlayer.Gestures</c>) ; le
    /// reste du jeu ne voit que des mains et des gâchettes. <see cref="DesktopControls"/> lit les touches.
    /// </summary>
    [DefaultExecutionOrder(-50)] // avant le déplacement et les prises : elles lisent les mains de cette image
    public partial class DesktopPlayer : MonoBehaviour
    {
        public const float StandingEyes = 1.65f, CrouchedEyes = 1.05f, CrouchSpeed = 3f;
        /// <summary>L'arme a du poids : en bougeant, elle n'est pas parfaitement dans l'axe de l'œil.</summary>
        readonly WeaponWeight _weight = new WeaponWeight();
        RigLocomotion _walk;
        const float ToastSeconds = 2.5f;

        // Main qui porte un objet ou montre un écran, par rapport aux yeux (x du côté de la main).
        static readonly Vector3 FreeGunHand = new Vector3(0.20f, -0.28f, 0.42f), FreeOtherHand = new Vector3(0.22f, -0.38f, 0.32f);

        /// <summary>La même, penchée au plus (degrés).</summary>
        const float FreeHandPitch = 30f;

        PlayerInputs _inputs;
        PlayerInputs.VirtualHands _pad;
        Transform _rigRoot;
        float _yaw, _pitch, _eyes = StandingEyes, _aim;

        // Pièces du joueur réseau local.
        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;
        WeaponRig _rig;
        HolsterRig _holsters;
        ChestRig _chest;
        ShellBandolier _shells;
        MagWellHands _wells;
        ActionGrip _action;
        RailMount _rail;
        OpticMount _optics;
        MenuHands _menu;
        WeaponFiring _firing;

        /// <summary>Où va une main : pose visée (monde), atteinte en <see cref="Seconds"/> depuis <see cref="From"/> (repère du rig).</summary>
        struct Reach { public Func<Pose> Goal; public Pose From; public float Elapsed, Seconds; }
        readonly Reach[] _reach = new Reach[2];

        /// <summary>Pose voulue de l'arme tenue par sa poignée, cette image.</summary>
        Pose _weapon;
        WeaponView _view;
        /// <summary>Arme relevée faute de place devant : 0 (non) à 1 (canon vers le haut).</summary>
        float _raise;
        /// <summary>L'arme ne recule jamais plus que cela devant un mur (m) : sinon elle entrerait dans le joueur.</summary>
        public const float MaxWallPush = 0.10f;
        const float RaiseSeconds = 0.15f, RaiseStep = 0.25f;
        Vector3 _supportLocal;
        /// <summary>À l'écran, le balancement de la marche se sent moins qu'au casque : amplifié (de côté, en hauteur), et la vue penche (degrés par m).</summary>
        static readonly Vector2 ScreenBob = new Vector2(1.9f, 1.8f);
        const float BobRoll = 28f;
        /// <summary>Balancement de la tête au rythme des pas (m).</summary>
        Vector2 _bob;
        /// <summary>
        /// Champ de l'image (degrés) : au repos, avec la caméra portée, en joue, l'œil collé à une lunette. En joue, on se concentre sur le viseur :
        /// un écran montre bien moins large que l'œil. Le grossissement de la lunette elle-même ne change pas.
        /// </summary>
        public const float PlainFov = 70f, FilmFov = 78f, SightFov = 58f, ScopeFov = 46f, FillFov = 50f;
        Camera _camera;
        /// <summary>Penchement de la caméra portée (degrés), et le cap de l'image d'avant.</summary>
        float _lean, _leanSpeed, _lastYaw;
        /// <summary>L'œil est à la lunette : 0 à 1.</summary>
        public float Scoping { get; private set; }

        /// <summary>
        /// Caméra portée sur le corps : elle penche dans les virages et les pas de côté, et respire un peu. Autour de l'axe du regard seulement :
        /// la visée ne bouge pas.
        /// </summary>
        void StepView(float dt)
        {
            bool film = Preferences.Film && (!Pointing || Riding);
            float turn = dt > 0f ? Mathf.DeltaAngle(_lastYaw, _yaw) / dt : 0f;
            _lastYaw = _yaw;
            float t = Time.time;
            float goal = film && !Preferences.Steady
                ? (-1.8f * Mathf.Clamp(Move.x, -1f, 1f) - Mathf.Clamp(turn * 0.014f, -2.6f, 2.6f) + (Mathf.PerlinNoise(t * 0.45f, 3f) - 0.5f) * 1.6f) * Mathf.Lerp(1f, 0.25f, _aim)
                : 0f;
            _lean = Mathf.SmoothDamp(_lean, goal, ref _leanSpeed, 0.16f, 200f, Mathf.Max(dt, 1e-4f));
            var optic = _aim > 0f && _view && _optics ? _optics.OpticOn(_view.Item) : null;
            Scoping = optic && optic.IsScope ? _aim : 0f;
            if (!_camera) return;
            float rest = film ? FilmFov : PlainFov;
            float fov = Filling ? FillFov : Pointing || !_view ? rest : Mathf.Lerp(rest, optic && optic.IsScope ? ScopeFov : SightFov, CheekWeld.Head(_aim));
            _camera.fieldOfView = Mathf.MoveTowards(_camera.fieldOfView, fov, 220f * dt);
        }

        PlayerBody _body;
        string _toast;
        float _toastUntil;

        // ---------- Commandes (DesktopControls, tests) ----------

        /// <summary>Déplacement : x à droite, y en avant.</summary>
        public Vector2 Move;
        public bool Fire, Aim, Crouch, Sprint;
        /// <summary>Gâchette de la seconde arme, quand chaque main tient la sienne.</summary>
        public bool FireOther;

        /// <summary>Tourne le regard (degrés) : x vers la droite, y vers le haut.</summary>
        public void Look(Vector2 degrees)
        {
            _yaw = Mathf.Repeat(_yaw + degrees.x, 360f);
            _pitch = LookRules.Pitch(_pitch, degrees.y, Prone);
        }

        public void LookAt(Vector3 point)
        {
            var e = Quaternion.LookRotation(point - Eye.position).eulerAngles;
            _yaw = e.y - _rigRoot.eulerAngles.y;
            _pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -LookRules.Up(Prone), LookRules.Down);
            ApplyHead();
        }

        /// <summary>Posé à une nouvelle place : il regarde droit devant, comme elle est tournée.</summary>
        public void FaceAhead()
        {
            _yaw = _pitch = _lastYaw = _peek = 0f;
            Peek = 0;
            _lookBefore = Vector2.zero;
            ApplyHead();
        }

        public void Menu() => _pad.PressMenu();
        public void OpenMenu() { if (_menu) _menu.Open(); }
        public void BoltCatch() => _pad.PressBoltCatch();
        public void FireMode() => _pad.PressFireMode(GunHand);

        bool _frozen;
        Vector2 _lookBefore;
        /// <summary>Hors combat, vue posée ailleurs : seul le regard bouge ; mains et gestes reprennent ensuite où ils en étaient.</summary>
        public bool Frozen
        {
            get => _frozen;
            set
            {
                if (_frozen == value) return;
                _frozen = value;
                Inspecting = false;
                CloseBag();
                StopFilling();
                _stopReload = true;
                if (value) { _lookBefore = new Vector2(_yaw, _pitch); return; }
                (_yaw, _pitch) = (_lookBefore.x, _lookBefore.y);
                ApplyHead();
            }
        }

        // ---------- État (affichage, tests) ----------

        public Pose Eye => new Pose(_inputs.Head.position, _inputs.Head.rotation);
        public bool Ready => _avatar;
        /// <summary>En joue, 0 à 1.</summary>
        public float Aiming => _aim;
        public string Toast => Time.unscaledTime < _toastUntil ? _toast : null;

        void Say(string text)
        {
            _toast = text;
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }

        // ---------- Branchement ----------

        /// <summary>Le clavier et la souris prennent la place du casque sur ce rig (une seule fois).</summary>
        public static DesktopPlayer Attach(PlayerInputs inputs)
        {
            if (!inputs) return null;
            var p = inputs.GetComponent<DesktopPlayer>();
            if (p) return p;
            p = inputs.gameObject.AddComponent<DesktopPlayer>();
            p.Init(inputs);
            if (TouchControls.Wanted) inputs.gameObject.AddComponent<TouchControls>().Player = p;
            else inputs.gameObject.AddComponent<DesktopControls>().Player = p;
            inputs.gameObject.AddComponent<DesktopOverlay>().Player = p;
            inputs.gameObject.AddComponent<FlatMenu>().Player = p;
            inputs.gameObject.AddComponent<FilmLook>().Player = p;
            inputs.gameObject.AddComponent<LensRain>().Player = p;
            inputs.gameObject.AddComponent<CameraGlitch>();
            return p;
        }

        void Init(PlayerInputs inputs)
        {
            _inputs = inputs;
            _pad = inputs.UseVirtual();
            HudEye.Centered = true;
            Preferences.OnScreen();
            _rigRoot = inputs.transform;
            var origin = inputs.GetComponent<XROrigin>();
            if (origin)
            {
                // Sans casque, XROrigin remonterait la caméra de sa hauteur par défaut.
                origin.enabled = false;
                if (origin.CameraFloorOffsetObject) origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
                if (origin.Camera) (_camera = origin.Camera).fieldOfView = PlainFov;
            }
            ApplyHead();
            foreach (var h in Hands)
            {
                _reach[(int)h] = new Reach { Goal = () => Resting(h) };
                Place(h, Resting(h));
            }
        }

        void OnDestroy() => HudEye.Centered = false;

        /// <summary>On montre des objets à la souris ou au doigt : arme inspectée, rechargement, inventaire, menu de démarrage.</summary>
        /// <summary>À terre, il voit par la caméra d'un coéquipier : même image que la sienne.</summary>
        public bool Riding { get; set; }
        public bool Pointing => !_avatar || _frozen || FlatMenu.IsOpen || Inspecting || Reloading || Bagging || Filling;

        static readonly HandSide[] Hands = { HandSide.Left, HandSide.Right };
        static HandSide Other(HandSide h) => h == HandSide.Left ? HandSide.Right : HandSide.Left;

        /// <summary>Main de tir : celle de la poignée, sinon la main forte du joueur.</summary>
        HandSide GunHand
        {
            get
            {
                var strong = _holsters && _holsters.LeftHanded ? HandSide.Left : HandSide.Right;
                return _loadout && !_loadout.Held.GrippedBy(strong).HasValue && _loadout.Held.GrippedBy(Other(strong)).HasValue ? Other(strong) : strong;
            }
        }
        HandSide FreeHand => Other(GunHand);

        void FindPlayer()
        {
            var local = PlayerAvatar.Local;
            if (ReferenceEquals(local, _avatar)) return;
            _avatar = local;
            StopGestures(); // l'ancien joueur n'existe plus : son geste non plus
            _kitSeen = 0;
            _wantArm = false;
            if (!local) return;
            _loadout = local.GetComponent<PlayerLoadout>();
            _mags = local.GetComponent<PlayerMagazines>();
            _rig = local.GetComponent<WeaponRig>();
            _rig.MaxWallPush = MaxWallPush;
            _holsters = local.GetComponent<HolsterRig>();
            _chest = local.GetComponent<ChestRig>();
            _shells = local.GetComponent<ShellBandolier>();
            _wells = local.GetComponent<MagWellHands>();
            if (_wells) _wells.OnDemand = true;
            if (_chest) _chest.HoldByTheBase = true;
            _action = local.GetComponent<ActionGrip>();
            _rail = local.GetComponent<RailMount>();
            _optics = local.GetComponent<OpticMount>();
            _menu = local.GetComponent<MenuHands>();
            _firing = local.GetComponent<WeaponFiring>();
            _body = local.GetComponent<PlayerBody>();
            _bag = local.GetComponent<PlayerBag>();
            _loose = local.GetComponent<LooseRounds>();
            _grenades = local.GetComponent<PlayerGrenades>();
            _care = local.GetComponent<PlayerCare>();
            _boards = local.GetComponent<PlayerBoards>();
            _life = local.GetComponent<VRFPS.Combat.PlayerHealth>();
            _rescuer = local.GetComponent<VRFPS.Combat.Rescuer>();
            _places = local.GetComponent<VRFPS.Combat.PlaceMarks>();
            UseBagByKey();
        }

        // ---------- Chaque image ----------

        void Update()
        {
            FindPlayer();
            float dt = Time.deltaTime;
            StepProne(dt);
            if (Prone && _pitch < -LookRules.UpProne) _pitch = Mathf.MoveTowards(_pitch, -LookRules.UpProne, 90f * dt); // couché, le cou plie moins
            var bob = _avatar && !_frozen && !Preferences.Steady ? Vector2.Scale(_body.Feet.Bob, ScreenBob) * Mathf.Lerp(1f, 0.2f, _aim) : Vector2.zero;
            _bob = Vector2.MoveTowards(_bob, bob, 1.4f * dt);
            StepLean(dt);
            StepArms(dt);
            StepReach(dt);
            StepScatter(dt);
            StepView(dt);
            ApplyHead();
            WatchKit();
            if (_frozen) return;
            _pad.Move = _raising && !Hauling ? Vector2.zero : Vector2.ClampMagnitude(Move, 1f); // penché sur un allié : il range d'abord son arme, puis recule avec lui
            _pad.Run = Sprint && !Crouch && !Aim;
            if (!_walk) _walk = FindAnyObjectByType<RigLocomotion>();
            if (_walk) _walk.Speed = Prone ? CrawlSpeed : Sprint && Aim && !Crouch ? RunRules.AimedHurry : RunRules.Walk;
            if (Inspecting && (!_view || Aim)) Inspecting = false;
            _inspect = Mathf.MoveTowards(_inspect, Inspecting || Reloading || Bagging ? 1f : 0f, dt / InspectSeconds);
            StepCant(dt);
            StepInspect();
            StepAim(dt);
            PoseWeapon();
            foreach (var h in Hands) StepHand(h, dt);
            var gun = GunHand;
            _pad.SetTrigger(Other(gun), FireOther && _second && !InThrow.HasValue && !Striking && !Inspecting && !Reloading && !Bagging && !_passing);
            _pad.SetTrigger(gun, TriggerFree() && Fire && !Striking && !Filling && !Inspecting && !Reloading && !Bagging && !_passing);
            if (!Ready) return;
            WatchAction();
            StepReady();
            StepStrike();
            StepCare();
            StepRaise();
            StepNail();
            // L'objet tenu a disparu sans geste (nouvelle manche, prise refusée) : la main s'ouvre, sinon la prise suivante n'aurait pas lieu.
            if (!Busy) foreach (var h in Hands) if (!HoldsAnything(h)) _pad.SetGrip(h, false);
        }

        /// <summary>Épaule ou baisse l'arme, et fait vivre son poids.</summary>
        void StepAim(float dt)
        {
            var id = _view ? _view.Id : WeaponId.Pistol;
            float before = _aim;
            _aim = Mathf.MoveTowards(_aim, Aim && !Striking && !_second && (!Busy || _auto) ? 1f : 0f, dt / WeaponWeight.AimSeconds(id));
            if (_holsters) _holsters.Shoulder(_view ? _aim : 0f, _view && _aim > 0f && _aim >= before);
            if (!_view) { _weight.Rest(); return; }
            _weight.Step(new Vector2(_yaw, -_pitch), _body.Feet.Velocity, _body.Feet.Bob, id, Crouch, dt, Prone);
            if (_aim >= 1f && before < 1f) _weight.Seat(id);
        }

        void ApplyHead()
        {
            float cheek = Cheek;
            _inputs.Head.localPosition = HeadAt(cheek);
            var shake = Fx.Shake.Angles * (Preferences.Steady ? 0.35f : 1f);
            _inputs.Head.localRotation = Quaternion.Euler(_pitch + shake.x, _yaw + shake.y, -_bob.x * BobRoll + _lean - _peek * (Preferences.Steady ? SteadyLeanRoll : LeanRoll) + shake.z);
            _upright = _inputs.Head.rotation;
            if (_view && !Preferences.Steady && WeaponCatalog.Get(_view.Id).LongGun)
                _inputs.Head.localRotation *= Quaternion.Euler(0f, 0f, (GunHand == HandSide.Right ? -CheekWeld.Roll : CheekWeld.Roll) * cheek);
        }

        /// <summary>Joue sur la crosse, 0 à 1 ; un mur relève l'arme : la tête se redresse.</summary>
        float Cheek => CheekWeld.Head(_aim) * (1f - _raise);

        Vector3 HeadAt(float cheek) => new Vector3(0f, _eyes - Mathf.Abs(_peek) * LeanDrop, 0f)
            + Quaternion.Euler(0f, _yaw, 0f) * (new Vector3(_bob.x + _peek * LeanOut, _bob.y, 0f) + CheekOffset(cheek));

        /// <summary>Regard sans la tête penchée sur la crosse : l'arme, elle, reste droite.</summary>
        Quaternion _upright = Quaternion.identity;
        /// <summary>Là où l'œil sera, joue posée : l'arme y va d'abord, la tête la rejoint.</summary>
        Pose AimedEye => new Pose(HeadWorld(1f), _upright);
        Vector3 HeadWorld(float cheek) => _inputs.Head.parent ? _inputs.Head.parent.TransformPoint(HeadAt(cheek)) : HeadAt(cheek);

        void PoseWeapon()
        {
            AimWeapon();
            PoseSecond();
            if (!_view) { _raise = _inspect = 0f; return; }
            if (_inspect > 0f)
            {
                var near = TiltedPose();
                float k = Mathf.SmoothStep(0f, 1f, _inspect);
                _weapon = new Pose(Vector3.Lerp(_weapon.position, near.position, k), Quaternion.Slerp(_weapon.rotation, near.rotation, k));
                _raise = 0f;
                return;
            }
            _raise = Mathf.MoveTowards(_raise, RaiseNeeded(), Time.deltaTime / RaiseSeconds);
            _weapon = Raised(_weapon, _raise);
            _weapon.position += ArmShift(GunHand) * (1f - _aim);
            _weapon = Struck(_weapon);
        }

        /// <summary>Plus petit relèvement qui dégage l'arme du décor ; devant un écran, aucun : le laser doit l'atteindre.</summary>
        float RaiseNeeded()
        {
            var eye = Eye;
            if (ScreenPoint(eye.position, eye.rotation * Vector3.forward).HasValue) return 0f;
            float best = 0f, least = float.PositiveInfinity;
            for (float r = 0f; r <= 1f; r += RaiseStep)
            {
                float push = _rig.WallPushAt(_view, Raised(_weapon, r));
                // Rabaisser demande un peu plus de place que rester levé : pas de va-et-vient au bord d'un obstacle.
                if (push < (r < _raise ? 0.005f : 0.03f)) return r;
                if (push >= least) continue;
                least = push;
                best = r;
            }
            return best;
        }

        Pose Raised(Pose pose, float amount) => amount <= 0f ? pose
            : DesktopAim.Raise(new Pose(HeadWorld(0f), _upright), pose, _view.GripPoint.localPosition, GunHand == HandSide.Right, amount);

        /// <summary>Arme pointée vers le milieu de l'image, à la hanche ou en joue, sans regarder ce qui la gêne.</summary>
        void AimWeapon()
        {
            var view = Ready && MainGrip?.GripHand != null && MainItem is ItemId item ? _rig.ViewOf(item) : null;
            if (view != _view)
            {
                _view = view;
                if (view) _supportLocal = SupportPoint(view);
                _selector = view ? view.GetComponentInChildren<FireSelector>() : null;
                _tilt = 0f;
            }
            if (!view) return;
            var eye = Eye;
            var grip = view.GripPoint.localPosition;
            var hip = DesktopAim.Hip(eye, grip, view.transform.InverseTransformPoint(view.Muzzle.position), GunHand == HandSide.Right, LookPoint());
            hip = ShowSelector(hip, grip);
            if (_aim <= 0f || !_rig.SightLine(view, out var sight, out var forward)) { _weapon = hip; return; }
            eye = AimedEye;
            var optic = _optics ? _optics.OpticOn(view.Item) : null;
            var sightLocal = view.transform.InverseTransformPoint(sight);
            var sights = DesktopAim.Sights(eye, sightLocal, view.transform.InverseTransformDirection(forward),
                DesktopAim.SightDistance(optic ? optic.Type : Optic.None, WeaponCatalog.Get(view.Id).LongGun, sightLocal, grip));
            bool right = GunHand == HandSide.Right;
            sights = _weight.Apply(eye, sights, right);
            float k = CheekWeld.Gun(_aim);
            var between = new Pose(Vector3.Lerp(hip.position, sights.position, k), Quaternion.Slerp(hip.rotation, sights.rotation, k));
            _weapon = WeaponWeight.Shouldering(eye, between, grip, right, k);
        }

        FireSelector _selector;
        float _tilt, _tiltUntil;

        /// <summary>
        /// Mode de tir changé, arme à la hanche : il la penche un instant pour voir le sélecteur, sur son flanc gauche, tourner sous son pouce. Le
        /// canon garde sa direction.
        /// </summary>
        Pose ShowSelector(Pose hip, Vector3 grip)
        {
            if (_selector && _selector.Hold > 0f) _tiltUntil = Time.time + 0.28f;
            bool shown = Time.time < _tiltUntil;
            _tilt = Mathf.MoveTowards(_tilt, shown ? 1f : 0f, Time.deltaTime / (shown ? 0.13f : 0.28f));
            if (_tilt <= 0f) return hip;
            float k = Mathf.SmoothStep(0f, 1f, _tilt);
            var hold = hip.position + hip.rotation * grip;
            var turn = hip.rotation * Quaternion.Euler(0f, 0f, -42f * k);
            return new Pose(hold + hip.rotation * new Vector3(GunHand == HandSide.Right ? -0.05f : 0.05f, 0.055f, 0.03f) * k - turn * grip, turn);
        }

        /// <summary>Point de la main de soutien (repère de l'arme, pièces au repos) : le garde-main, ou sous la poignée.</summary>
        static Vector3 SupportPoint(WeaponView v)
        {
            var p = v.BarrelPoint.position;
            Physics.SyncTransforms();
            if (WeaponView.SurfaceDistance(v.BarrelZone, p) > 0.01f) p = v.BarrelZone.bounds.center;
            return v.transform.InverseTransformPoint(p);
        }

        /// <summary>Point regardé : écran ou tablette, sinon décor, sinon loin devant.</summary>
        public Vector3 LookPoint()
        {
            var eye = Eye;
            var dir = eye.rotation * Vector3.forward;
            if (ScreenPoint(eye.position, dir) is Vector3 s) return s;
            return eye.position + dir * Mathf.Max(1.5f, LookHit(eye, 200f, QueryTriggerInteraction.Ignore, out _) ?? 100f);
        }

        Vector3? ScreenPoint(Vector3 from, Vector3 dir)
        {
            var t = _menu ? _menu.Tablet : null;
            if (t && t.IsOpen && !t.DockedOn && ScreenRay.Hit(from, dir, new Pose(t.transform.position, t.transform.rotation),
                new Vector2(MenuTablet.Width, MenuTablet.Height), out var p, out _)) return p;
            foreach (var screen in PointerScreen.All)
                if (ScreenRay.Hit(from, dir, screen.Pose, screen.Size * screen.Scale, out p, out _)) return p;
            return null;
        }

        readonly RaycastHit[] _hits = new RaycastHit[32];

        /// <summary>Distance du premier objet du décor sous le regard (ni soi, ni son rig), ou null.</summary>
        float? LookHit(Pose eye, float max, QueryTriggerInteraction triggers, out RaycastHit hit)
        {
            hit = default;
            float? best = null;
            int n = Physics.RaycastNonAlloc(eye.position, eye.rotation * Vector3.forward, _hits, max, Physics.DefaultRaycastLayers, triggers);
            for (int i = 0; i < n; i++)
            {
                var t = _hits[i].transform;
                if (t.IsChildOf(_rigRoot) || (_avatar && t.IsChildOf(_avatar.transform))) continue;
                if (best.HasValue && _hits[i].distance >= best) continue;
                best = _hits[i].distance;
                hit = _hits[i];
            }
            return best;
        }

        // ---------- Mains ----------

        Pose Local(Pose w) => new Pose(_rigRoot.InverseTransformPoint(w.position), Quaternion.Inverse(_rigRoot.rotation) * w.rotation);
        Pose World(Pose l) => new Pose(_rigRoot.TransformPoint(l.position), _rigRoot.rotation * l.rotation);

        void Place(HandSide h, Pose world) => _inputs.Hand(h).SetPositionAndRotation(world.position, world.rotation);

        void StepHand(HandSide h, float dt)
        {
            ref var r = ref _reach[(int)h];
            r.Elapsed += dt;
            var goal = r.Goal();
            if (r.Elapsed < r.Seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, r.Elapsed / r.Seconds);
                var from = World(r.From);
                goal = new Pose(Vector3.Lerp(from.position, goal.position, k), Quaternion.Slerp(from.rotation, goal.rotation, k));
            }
            Place(h, Punch(h, goal));
        }

        void SetGoal(HandSide h, Func<Pose> goal, float seconds)
        {
            var t = _inputs.Hand(h);
            _reach[(int)h] = new Reach { Goal = goal, Seconds = seconds, From = Local(new Pose(t.position, t.rotation)) };
        }

        void Rest(HandSide h, float seconds = 0.15f) => SetGoal(h, () => Resting(h), seconds);

        /// <summary>Main sans geste en cours : sur l'arme si elle la tient, pointée vers l'écran regardé (laser), devant soi avec un objet, sinon le long du corps.</summary>
        Pose Resting(HandSide h)
        {
            if (_view && MainGrip is GripModel g)
            {
                if (g.GripHand == h) return HandOnGrip(h);
                if (g.BarrelHand == h) return OnWeapon(h, _supportLocal);
            }
            if (_second && h != GunHand) return HandForFrame(h, new Pose(_secondPose.position + _secondPose.rotation * _second.GripPoint.localPosition, _secondPose.rotation));
            var eye = Eye;
            var offset = h == GunHand ? FreeGunHand : FreeOtherHand;
            if (h == HandSide.Left) offset.x = -offset.x;
            var ahead = eye.rotation * Vector3.forward;
            if (ScreenPoint(eye.position, ahead) is Vector3 screen)
            {
                offset.z = Mathf.Min(offset.z, Vector3.Dot(screen - eye.position, ahead) - DesktopAim.ScreenClearance - 0.05f); // toujours devant l'écran, pas derrière
                var from = eye.position + eye.rotation * offset;
                return new Pose(from, Upright(h, Quaternion.LookRotation(screen - from, eye.rotation * Vector3.up)));
            }
            if (!_avatar || (!CarriesObject(h) && !ArmOut(h))) return Hanging(h);
            // En regardant ses pieds ou le ciel, les mains restent devant la poitrine, avant-bras et poignet droits.
            float pitch = Mathf.Clamp(_pitch, -FreeHandPitch, FreeHandPitch);
            var chest = _rigRoot.rotation * Quaternion.Euler(pitch * 0.4f, _yaw, 0f);
            return new Pose(eye.position + chest * offset + ArmShift(h), Upright(h, _rigRoot.rotation * Quaternion.Euler(pitch, _yaw, 0f)));
        }

        /// <summary>Rotation de la main pour que le gant, lui, pointe ainsi : il est monté de travers sur la manette (<see cref="PlayerAvatar.GripEuler"/>).</summary>
        Quaternion Upright(HandSide h, Quaternion glove) =>
            _avatar ? glove * Quaternion.Inverse(Quaternion.Inverse(_avatar.Hand(h).rotation) * _avatar.GripFrame(h).rotation) : glove;

        /// <summary>Pose de la main pour que son repère de prise soit à cette pose.</summary>
        Pose HandForFrame(HandSide h, Pose frame)
        {
            var hand = _avatar.Hand(h);
            var f = _avatar.GripFrame(h);
            var rot = frame.rotation * Quaternion.Inverse(Quaternion.Inverse(hand.rotation) * f.rotation);
            return new Pose(frame.position - rot * (Quaternion.Inverse(hand.rotation) * (f.position - hand.position)), rot);
        }

        Pose HandOnGrip(HandSide h) =>
            HandForFrame(h, new Pose(_weapon.position + _weapon.rotation * _view.GripPoint.localPosition, _weapon.rotation));

        /// <summary>Paume sur un point de l'arme tenue (repère de l'arme).</summary>
        Pose OnWeapon(HandSide h, Vector3 local) =>
            new Pose(_weapon.position + _weapon.rotation * local, HandForFrame(h, _weapon).rotation);

        /// <summary>De même, l'arme là où le décor la repousse : pour une main qui vient toucher une de ses pièces.</summary>
        Pose OnShownWeapon(HandSide h, Vector3 local)
        {
            var p = OnWeapon(h, local);
            return new Pose(p.position + (_view ? _rig.WallShift(_view) : Vector3.zero), p.rotation);
        }

        /// <summary>Paume sur un point attaché au corps (étui, poche), donné tel qu'affiché à l'image d'avant.</summary>
        Pose OnBody(Vector3 shown)
        {
            var eye = Eye;
            return new Pose(eye.position + (shown - _avatar.Head.position), Upright(GunHand, eye.rotation));
        }
    }
}
