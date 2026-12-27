using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Player
{
    /// <summary>
    /// Entrées des manettes (liaisons par usage OpenXR : marche avec Quest, Index, Vive et le simulateur).
    /// A/B = main droite ; X et Y (main gauche) ne servent plus (armes et viseurs se prennent dans le monde).
    /// </summary>
    public partial class PlayerInputs : MonoBehaviour
    {
        public Transform Head;
        public Transform LeftHand;
        public Transform RightHand;

        public event Action<HandSide> GripPressed, GripReleased, TriggerPressed, TriggerReleased;
        public event Action BoltCatchPressed, MenuPressed;
        /// <summary>A (main droite) ou X (main gauche) : mode de tir de l'arme dont cette main tient la poignée.</summary>
        public event Action<HandSide> FireModePressed;

        readonly InputAction[] _grip = new InputAction[2];
        readonly InputAction[] _trigger = new InputAction[2];
        readonly InputAction[] _tracked = new InputAction[2];
        InputAction _a, _x, _b, _menu, _move, _turn, _run, _talk;

        bool _suspended;
        readonly bool[] _frozenGrip = new bool[2];

        /// <summary>
        /// Commandes coupées (joueur hors combat, vue ailleurs que dans son corps) : ni marche, ni détente, ni boutons ; ce que
        /// chaque main tient y reste. À la reprise, une main ouverte entre-temps lâche alors ce qu'elle tenait.
        /// </summary>
        public bool Suspended
        {
            get => _suspended;
            set { _cut = value; Suspend(); }
        }
        /// <summary>Coupées par autre chose que le menu : il n'est plus dans son corps.</summary>
        public bool Cut => _cut;

        /// <summary>
        /// Au casque, menu ouvert : on est au poste de l'opérateur (<see cref="VRFPS.UI.OperatorDesk"/>). Son corps reste où il est ; seuls le bouton ≡ et
        /// la visée du menu marchent encore.
        /// </summary>
        public bool AtDesk
        {
            get => _atDesk;
            set { _atDesk = value; Suspend(); }
        }
        bool _cut, _atDesk;

        /// <summary>Gâchette lue même au poste, pour le menu.</summary>
        public bool RawTrigger(HandSide h) => Virtual != null ? Virtual.Trigger(h) : _trigger[(int)h]?.IsPressed() ?? false;

        void Suspend()
        {
            bool value = _cut || _atDesk;
            if (_suspended == value) return;
            if (value)
                foreach (var h in BothHands.Sides)
                {
                    _frozenGrip[(int)h] = GripHeld(h);
                    if (TriggerHeld(h)) RaiseTrigger(h, false);
                }
            _suspended = value;
            if (!value)
                foreach (var h in BothHands.Sides)
                    if (_frozenGrip[(int)h] && !GripHeld(h)) RaiseGrip(h, false);
        }

        void RaiseGrip(HandSide h, bool down) { if (!_suspended) (down ? GripPressed : GripReleased)?.Invoke(h); }
        void RaiseTrigger(HandSide h, bool down) { if (!_suspended) (down ? TriggerPressed : TriggerReleased)?.Invoke(h); }
        void RaiseFireMode(HandSide h) { if (!_suspended) FireModePressed?.Invoke(h); }
        void RaiseBoltCatch() { if (!_suspended) BoltCatchPressed?.Invoke(); }
        void RaiseMenu() { if (!_cut) MenuPressed?.Invoke(); }

        public Vector2 Move => _suspended ? Vector2.zero : Virtual != null ? Virtual.Move : _move?.ReadValue<Vector2>() ?? Vector2.zero;
        /// <summary>Joystick gauche enfoncé à cette image : lance ou arrête la course.</summary>
        public bool RunPressed => !_suspended && Virtual == null && _run != null && _run.WasPressedThisFrame();
        /// <summary>Joystick droit enfoncé : parler (réglage « Micro » sur « En appuyant »).</summary>
        public bool TalkHeld => Virtual == null && _talk != null && _talk.IsPressed();
        /// <summary>Touche de course tenue (clavier).</summary>
        public bool RunHeld => !_suspended && Virtual != null && Virtual.Run;
        public Vector2 Turn => _suspended || Virtual != null ? Vector2.zero : _turn?.ReadValue<Vector2>() ?? Vector2.zero;
        public bool GripHeld(HandSide h) => _suspended ? _frozenGrip[(int)h] : Virtual != null ? Virtual.Grip(h) : _grip[(int)h]?.IsPressed() ?? false;
        public bool TriggerHeld(HandSide h) => !_suspended && (Virtual != null ? Virtual.Trigger(h) : _trigger[(int)h]?.IsPressed() ?? false);
        public bool IsTracked(HandSide h) => Virtual != null || _tracked[(int)h] == null || _tracked[(int)h].ReadValue<float>() > 0.5f;

        public Transform Hand(HandSide h) => h == HandSide.Left ? LeftHand : RightHand;
        public Pose HandPose(HandSide h) { var t = Hand(h); return new Pose(t.position, t.rotation); }
        public Pose HeadPose => new Pose(Head.position, Head.rotation);

        // Valeurs analogiques pour les mains articulées (gâchettes 0..1, pouce posé sur joystick/boutons).
        readonly InputAction[] _gripAxis = new InputAction[2];
        readonly InputAction[] _triggerAxis = new InputAction[2];
        readonly InputAction[] _thumbTouch = new InputAction[2];
        readonly InputAction[] _triggerTouch = new InputAction[2];

        /// <summary>Gâchette latérale analogique (0..1) ; sans axe sur la manette : 0 ou 1 selon le bouton.</summary>
        public float GripValue(HandSide h) => Analog(Virtual != null ? null : _gripAxis[(int)h], GripHeld(h));
        /// <summary>Gâchette analogique (0..1) ; sans axe sur la manette : 0 ou 1 selon le bouton.</summary>
        public float TriggerValue(HandSide h) => Analog(Virtual != null ? null : _triggerAxis[(int)h], TriggerHeld(h));
        /// <summary>Pouce posé sur le joystick ou un bouton (capteurs de contact OpenXR).</summary>
        public bool ThumbTouched(HandSide h)
        {
            var a = _thumbTouch[(int)h];
            if (a == null || Virtual != null) return false;
            var controls = a.controls;
            for (int i = 0; i < controls.Count; i++)
                if (controls[i] is UnityEngine.InputSystem.Controls.ButtonControl b && b.isPressed) return true;
            return false;
        }
        /// <summary>Index posé sur la gâchette (capteur de contact OpenXR ; faux si la manette n'en a pas).</summary>
        public bool TriggerTouched(HandSide h)
        {
            var a = _triggerTouch[(int)h];
            if (a == null || Virtual != null) return false;
            var controls = a.controls;
            for (int i = 0; i < controls.Count; i++)
                if (controls[i] is UnityEngine.InputSystem.Controls.ButtonControl b && b.isPressed) return true;
            return false;
        }
        /// <summary>La manette a au moins un capteur de contact pour le pouce.</summary>
        public bool HasThumbTouch(HandSide h) => Virtual == null && _thumbTouch[(int)h] != null && _thumbTouch[(int)h].controls.Count > 0;

        static float Analog(InputAction a, bool pressed) =>
            a != null && a.controls.Count > 0 ? Mathf.Clamp01(a.ReadValue<float>()) : pressed ? 1f : 0f;

        void CreateAnalogActions()
        {
            foreach (HandSide h in BothHands.Sides)
            {
                _gripAxis[(int)h] = new InputAction($"GripValue{h}", InputActionType.Value, $"{Dev(h)}/{{Grip}}", expectedControlType: "Axis");
                _triggerAxis[(int)h] = new InputAction($"TriggerValue{h}", InputActionType.Value, $"{Dev(h)}/{{Trigger}}", expectedControlType: "Axis");
                var touch = new InputAction($"ThumbTouch{h}", InputActionType.PassThrough);
                touch.AddBinding($"{Dev(h)}/{{Primary2DAxisTouch}}");
                touch.AddBinding($"{Dev(h)}/{{PrimaryTouch}}");
                touch.AddBinding($"{Dev(h)}/{{SecondaryTouch}}");
                _thumbTouch[(int)h] = touch;
                var trig = new InputAction($"TriggerTouch{h}", InputActionType.PassThrough);
                trig.AddBinding($"{Dev(h)}/{{TriggerTouch}}");
                trig.AddBinding($"{Dev(h)}/triggerTouched");
                _triggerTouch[(int)h] = trig;
            }
        }

        static string Dev(HandSide h) => h == HandSide.Left ? "<XRController>{LeftHand}" : "<XRController>{RightHand}";

        void Awake()
        {
            foreach (HandSide h in BothHands.Sides)
            {
                var hand = h;
                _grip[(int)h] = Button($"Grip{h}", $"{Dev(h)}/{{GripButton}}",
                    () => RaiseGrip(hand, true), () => RaiseGrip(hand, false));
                _trigger[(int)h] = Button($"Trigger{h}", $"{Dev(h)}/{{TriggerButton}}",
                    () => RaiseTrigger(hand, true), () => RaiseTrigger(hand, false));
                _tracked[(int)h] = new InputAction($"Tracked{h}", InputActionType.PassThrough, $"{Dev(h)}/isTracked");
            }
            _a = Button("A", $"{Dev(HandSide.Right)}/{{PrimaryButton}}", () => RaiseFireMode(HandSide.Right), null);
            _x = Button("X", $"{Dev(HandSide.Left)}/{{PrimaryButton}}", () => RaiseFireMode(HandSide.Left), null);
            _b = Button("B", $"{Dev(HandSide.Right)}/{{SecondaryButton}}", RaiseBoltCatch, null);
            _menu = Button("Menu", $"{Dev(HandSide.Left)}/{{MenuButton}}", RaiseMenu, null); // ≡
            _talk = Button("Talk", $"{Dev(HandSide.Right)}/{{Primary2DAxisClick}}", null, null);
            _run = Button("Run", $"{Dev(HandSide.Left)}/{{Primary2DAxisClick}}", null, null);
            _move = new InputAction("Move", InputActionType.Value, $"{Dev(HandSide.Left)}/{{Primary2DAxis}}", expectedControlType: "Vector2");
            _turn = new InputAction("Turn", InputActionType.Value, $"{Dev(HandSide.Right)}/{{Primary2DAxis}}", expectedControlType: "Vector2");
            CreateAnalogActions();
        }

        static InputAction Button(string name, string binding, Action pressed, Action released)
        {
            var a = new InputAction(name, InputActionType.Button, binding);
            if (pressed != null) a.performed += _ => pressed();
            if (released != null) a.canceled += _ => released();
            return a;
        }

        void OnEnable() => ForEach(a => a.Enable());
        void OnDisable() => ForEach(a => a.Disable());
        void OnDestroy() => ForEach(a => a.Dispose());

        void ForEach(Action<InputAction> f)
        {
            foreach (var a in _grip) if (a != null) f(a);
            foreach (var a in _trigger) if (a != null) f(a);
            foreach (var a in _tracked) if (a != null) f(a);
            foreach (var a in new[] { _a, _x, _b, _menu, _move, _turn, _run, _talk }) if (a != null) f(a);
            foreach (var a in _gripAxis) if (a != null) f(a);
            foreach (var a in _triggerAxis) if (a != null) f(a);
            foreach (var a in _thumbTouch) if (a != null) f(a);
            foreach (var a in _triggerTouch) if (a != null) f(a);
        }
    }
}
