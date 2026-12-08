using UnityEngine;

namespace VRFPS.Player
{
    /// <summary>Déplacement fluide (joystick gauche, relatif au regard) + rotation par crans (joystick droit). Pas de téléportation.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class RigLocomotion : MonoBehaviour
    {
        public PlayerInputs Inputs;
        public Transform Head;
        public float Speed = 2f;
        public float SnapAngle = 45f;
        public float Deadzone = 0.15f;
        public float Gravity = 9.81f;

        /// <summary>Suspendu quand le joystick droit sert à autre chose.</summary>
        public bool TurnSuspended { get; set; }

        CharacterController _cc;
        float _vy;
        bool _turnArmed = true;
        Vector2 _body; // point du corps au sol (repère du rig), voir BodyAnchor
        bool _bodyKnown;

        void Awake() => _cc = GetComponent<CharacterController>();

        void Update()
        {
            if (!Inputs || !Head) return;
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
            if (stick.magnitude < Deadzone || VRFPS.UI.RadialMenu.StickMenuOpen) stick = Vector2.zero; // menu ouvert : le joystick gauche choisit
            var fwd = Vector3.ProjectOnPlane(Head.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, fwd);
            var velocity = (fwd * stick.y + right * stick.x) * Speed;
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
