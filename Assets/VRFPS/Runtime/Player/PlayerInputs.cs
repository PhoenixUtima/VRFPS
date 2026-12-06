using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VRFPS.Core;

namespace VRFPS.Player
{
    /// <summary>
    /// Entrées des manettes (liaisons par usage OpenXR : marche avec Quest, Index, Vive et le simulateur).
    /// X/Y = boutons main gauche, A/B = main droite.
    /// </summary>
    public class PlayerInputs : MonoBehaviour
    {
        public Transform Head;
        public Transform LeftHand;
        public Transform RightHand;

        public event Action<HandSide> GripPressed, GripReleased, TriggerPressed, TriggerReleased;
        public event Action ReloadPressed, FireModePressed, WeaponPanelPressed, OpticPanelPressed;

        readonly InputAction[] _grip = new InputAction[2];
        readonly InputAction[] _trigger = new InputAction[2];
        readonly InputAction[] _tracked = new InputAction[2];
        InputAction _x, _y, _a, _b, _move, _turn;

        public Vector2 Move => _move?.ReadValue<Vector2>() ?? Vector2.zero;
        public Vector2 Turn => _turn?.ReadValue<Vector2>() ?? Vector2.zero;
        public bool GripHeld(HandSide h) => _grip[(int)h]?.IsPressed() ?? false;
        public bool TriggerHeld(HandSide h) => _trigger[(int)h]?.IsPressed() ?? false;
        public bool IsTracked(HandSide h) => _tracked[(int)h] == null || _tracked[(int)h].ReadValue<float>() > 0.5f;

        public Transform Hand(HandSide h) => h == HandSide.Left ? LeftHand : RightHand;
        public Pose HandPose(HandSide h) { var t = Hand(h); return new Pose(t.position, t.rotation); }
        public Pose HeadPose => new Pose(Head.position, Head.rotation);

        static string Dev(HandSide h) => h == HandSide.Left ? "<XRController>{LeftHand}" : "<XRController>{RightHand}";

        void Awake()
        {
            foreach (HandSide h in new[] { HandSide.Left, HandSide.Right })
            {
                var hand = h;
                _grip[(int)h] = Button($"Grip{h}", $"{Dev(h)}/{{GripButton}}",
                    () => GripPressed?.Invoke(hand), () => GripReleased?.Invoke(hand));
                _trigger[(int)h] = Button($"Trigger{h}", $"{Dev(h)}/{{TriggerButton}}",
                    () => TriggerPressed?.Invoke(hand), () => TriggerReleased?.Invoke(hand));
                _tracked[(int)h] = new InputAction($"Tracked{h}", InputActionType.PassThrough, $"{Dev(h)}/isTracked");
            }
            _x = Button("X", $"{Dev(HandSide.Left)}/{{PrimaryButton}}", () => WeaponPanelPressed?.Invoke(), null);
            _y = Button("Y", $"{Dev(HandSide.Left)}/{{SecondaryButton}}", () => OpticPanelPressed?.Invoke(), null);
            _a = Button("A", $"{Dev(HandSide.Right)}/{{PrimaryButton}}", () => FireModePressed?.Invoke(), null);
            _b = Button("B", $"{Dev(HandSide.Right)}/{{SecondaryButton}}", () => ReloadPressed?.Invoke(), null);
            _move = new InputAction("Move", InputActionType.Value, $"{Dev(HandSide.Left)}/{{Primary2DAxis}}", expectedControlType: "Vector2");
            _turn = new InputAction("Turn", InputActionType.Value, $"{Dev(HandSide.Right)}/{{Primary2DAxis}}", expectedControlType: "Vector2");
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
            foreach (var a in new[] { _x, _y, _a, _b, _move, _turn }) if (a != null) f(a);
        }
    }
}
