using UnityEngine;

namespace VRFPS.Player
{
    /// <summary>Déplacement fluide (joystick gauche, relatif au regard) + rotation par crans (joystick droit). Pas de téléportation.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class RigLocomotion : MonoBehaviour
    {
        public PlayerInputs Inputs;
        public Transform Head;
        /// <summary>Allure de marche (m/s) ; la course la double (<see cref="VRFPS.Core.RunRules"/>).</summary>
        public float Speed = VRFPS.Core.RunRules.Walk;
        public float SnapAngle = 45f;
        public float Deadzone = 0.15f;
        public float Gravity = 9.81f;

        /// <summary>Suspendu quand le joystick droit sert à autre chose.</summary>
        public bool TurnSuspended { get; set; }

        /// <summary>Avance des mains sur le meuble qu'elles poussent (m) : plus il traîne, moins on avance dans ce sens.</summary>
        public Vector3 Strain { get; set; }

        /// <summary>Allié à terre qu'on traîne (monde) : on recule lentement, on n'avance pas sur lui. Nul : rien.</summary>
        public Vector3? Hauls { get; set; }

        CharacterController _cc;
        /// <summary>Vitesse du corps en ce moment (m/s), chute comprise.</summary>
        public Vector3 Velocity => _cc && _cc.enabled ? _cc.velocity : Vector3.zero;
        float _vy;
        bool _turnArmed = true;
        readonly VRFPS.Core.RunRules _run = new VRFPS.Core.RunRules();
        public bool Running => _run.Running;
        readonly VRFPS.Core.HeadHeading _heading = new VRFPS.Core.HeadHeading();

        /// <summary>Direction de marche, joystick vers l'avant : cap de la tête, juste même tête baissée de plus de 90°.</summary>
        public Vector3 Forward => Quaternion.Euler(0f, _heading.Yaw, 0f) * Vector3.forward;
        Vector2 _body; // point du corps au sol (repère du rig), voir BodyAnchor
        bool _bodyKnown;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.minMoveDistance = 0f; // sinon, en rampant, une image très courte ne fait pas avancer du tout
        }

        /// <summary>Au casque, part du balancement du corps que la vue suit : assez pour sentir ses pas, assez peu pour ne pas être malade.</summary>
        const float HeadsetBob = 0.65f;
        Transform _offset;
        Vector2 _bob;

        void LateUpdate()
        {
            if (!Head || VRFPS.UI.HudEye.Centered) return; // au clavier : DesktopPlayer s'en charge
            if (!_offset)
            {
                var origin = GetComponent<Unity.XR.CoreUtils.XROrigin>();
                if (!origin || !origin.CameraFloorOffsetObject) return;
                _offset = origin.CameraFloorOffsetObject.transform;
            }
            // Seulement en marchant au joystick : dans sa pièce, la vraie tête bouge déjà.
            var me = VRFPS.Net.PlayerAvatar.Local;
            bool walks = me && Inputs && !Inputs.Suspended && !VRFPS.Desktop.Preferences.Steady && Inputs.Move.magnitude >= Deadzone;
            var wanted = walks ? me.GetComponent<VRFPS.Net.PlayerBody>().Feet.Bob * HeadsetBob : Vector2.zero;
            if (wanted == _bob) return;
            var next = Vector2.MoveTowards(_bob, wanted, 0.2f * Time.deltaTime);
            var turn = Quaternion.Euler(0f, _heading.Yaw - transform.eulerAngles.y, 0f);
            _offset.localPosition += turn * (Vector3)(next - _bob);
            if (next == Vector2.zero) _offset.localPosition = new Vector3(0f, _offset.localPosition.y, 0f);
            _bob = next;
        }

        // ---------- Franchir une fenêtre ----------

        VRFPS.Urban.CityOpenings.Vault? _vault;
        float _vaultFor, _push;
        Vector3 _vaultAt;
        /// <summary>En train de passer une fenêtre.</summary>
        public bool Vaulting => _vault.HasValue;

        Vector3 Feet => transform.TransformPoint(new Vector3(_body.x, 0f, _body.y));

        /// <summary>Avance le passage en cours ; il s'arrête si autre chose a déplacé le joueur (retour au départ).</summary>
        void Climb(float dt)
        {
            var v = _vault.Value;
            _vaultFor += dt / VRFPS.Core.VaultRules.Seconds;
            bool moved = (transform.position - _vaultAt).sqrMagnitude > 0.25f;
            if (!moved) transform.position += v.At(_vaultFor) - Feet;
            _vaultAt = transform.position;
            if (!moved && _vaultFor < 1f) return;
            _vault = null;
            _vy = 0f;
            Physics.SyncTransforms();
            _cc.enabled = true;
        }

        void OnDisable()
        {
            if (!_vault.HasValue) return;
            _vault = null;
            _cc.enabled = true;
        }

        bool StartVault(Vector3 velocity, float height, float dt)
        {
            if (!_run.Running || !VRFPS.Urban.CityOpenings.CanVault(Feet, velocity.normalized, height, out var v)) { _push = 0f; return false; }
            _push += dt;
            if (_push < v.Hold) return false;
            _push = 0f;
            v.Begin();
            _vault = v;
            _vaultFor = 0f;
            _vaultAt = transform.position;
            _cc.enabled = false;
            return true;
        }

        void Update()
        {
            if (_vault.HasValue) { Climb(Time.deltaTime); return; }
            if (!Inputs || !Head || Inputs.Suspended) return;
            float dt = Time.deltaTime;

            // La capsule reste sur le point du corps : se pencher ne la déplace pas (sinon elle rentre dans la table et
            // repousse le joueur) ; elle ne suit la tête que quand le joueur marche dans sa pièce au-delà du rayon.
            var headLocal = transform.InverseTransformPoint(Head.position);
            var head2 = new Vector2(headLocal.x, headLocal.z);
            _body = _bodyKnown ? VRFPS.Core.BodyAnchor.Follow(_body, head2) : head2;
            _bodyKnown = true;
            float h = Mathf.Clamp(headLocal.y, 1f, 2.2f);
            _cc.height = h;
            _cc.center = new Vector3(_body.x, h * 0.5f + _cc.skinWidth, _body.y);

            var stick = Inputs.Move;
            if (stick.magnitude < Deadzone) stick = Vector2.zero;
            _heading.Update(Head.rotation, dt);
            var fwd = Forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            var velocity = (fwd * stick.y + right * stick.x) * _run.Update(stick, Inputs.RunPressed, Inputs.RunHeld, true, Speed, dt);
            if (Hauls is Vector3 load)
            {
                var toward = Vector3.ProjectOnPlane(load - Head.position, Vector3.up).normalized;
                velocity -= toward * Mathf.Max(0f, Vector3.Dot(velocity, toward));
                velocity = Vector3.ClampMagnitude(velocity, VRFPS.Core.RescueRules.Pace);
            }
            float lag = Strain.magnitude;
            if (lag > 0.02f)
            {
                var way = Strain / lag;
                float ahead = Vector3.Dot(velocity, way);
                if (ahead > 0f) velocity -= way * (ahead * Mathf.Clamp01(lag / 0.25f));
            }
            if (StartVault(velocity, headLocal.y, dt)) return;
            _vy = _cc.isGrounded ? -1f : _vy - Gravity * dt;
            _cc.Move((velocity + Vector3.up * _vy) * dt);

            float tx = Inputs.Turn.x;
            if (Mathf.Abs(tx) < 0.25f) _turnArmed = true;
            else if (_turnArmed && !TurnSuspended && Mathf.Abs(tx) > 0.75f)
            {
                var bodyWorld = transform.TransformPoint(new Vector3(_body.x, 0f, _body.y));
                transform.RotateAround(Head.position, Vector3.up, Mathf.Sign(tx) * SnapAngle);
                var b = transform.InverseTransformPoint(bodyWorld); // le corps ne bouge pas en tournant
                _body = new Vector2(b.x, b.z);
                _cc.center = new Vector3(_body.x, _cc.center.y, _body.y);
                Physics.SyncTransforms();
                _turnArmed = false;
            }
        }
    }
}
