using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem.XR.Haptics;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    public static class Haptics
    {
        public static void Pulse(HandSide hand, float amplitude, float duration)
        {
            var device = hand == HandSide.Left ? XRController.leftHand : XRController.rightHand;
            if (device == null) return;
            var cmd = SendHapticImpulseCommand.Create(0, amplitude, duration);
            device.ExecuteCommand(ref cmd);
        }
    }
}
