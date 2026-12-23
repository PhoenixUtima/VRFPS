using UnityEngine;
using UnityEngine.InputSystem.XR;
using VRFPS.Core;

namespace VRFPS.Player
{
    public partial class PlayerInputs
    {
        /// <summary>Tête et mains pilotées par le code (joueur clavier-souris) au lieu du casque ; null d'ordinaire.</summary>
        public VirtualHands Virtual { get; private set; }

        /// <summary>Le casque et les manettes ne pilotent plus rien : la tête, les mains et les boutons viennent de <see cref="Virtual"/>.</summary>
        public VirtualHands UseVirtual()
        {
            if (Virtual != null) return Virtual;
            foreach (var t in new[] { Head, LeftHand, RightHand })
            {
                var driver = t ? t.GetComponent<TrackedPoseDriver>() : null;
                if (driver) driver.enabled = false;
            }
            return Virtual = new VirtualHands(this);
        }

        /// <summary>Boutons simulés : mêmes événements et mêmes lectures que les manettes.</summary>
        public sealed class VirtualHands
        {
            readonly PlayerInputs _inputs;
            readonly bool[] _grip = new bool[2], _trigger = new bool[2];

            internal VirtualHands(PlayerInputs inputs) => _inputs = inputs;

            /// <summary>Joystick gauche.</summary>
            public Vector2 Move;
            /// <summary>Touche de course tenue.</summary>
            public bool Run;

            public bool Grip(HandSide h) => _grip[(int)h];
            public bool Trigger(HandSide h) => _trigger[(int)h];

            public void SetGrip(HandSide h, bool down)
            {
                if (_grip[(int)h] == down) return;
                _grip[(int)h] = down;
                if (down) _inputs.GripPressed?.Invoke(h);
                else _inputs.GripReleased?.Invoke(h);
            }

            public void SetTrigger(HandSide h, bool down)
            {
                if (_trigger[(int)h] == down) return;
                _trigger[(int)h] = down;
                if (down) _inputs.TriggerPressed?.Invoke(h);
                else _inputs.TriggerReleased?.Invoke(h);
            }

            public void PressFireMode(HandSide h) => _inputs.FireModePressed?.Invoke(h);
            public void PressBoltCatch() => _inputs.BoltCatchPressed?.Invoke();
            public void PressMenu() => _inputs.MenuPressed?.Invoke();
        }
    }
}
