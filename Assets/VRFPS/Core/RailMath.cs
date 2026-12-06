using UnityEngine;

namespace VRFPS.Core
{
    public static class RailMath
    {
        public const float SnapDistance = 0.06f;

        /// <summary>Si le viseur est assez près du rail, renvoie sa position le long du rail (m depuis railStart).</summary>
        public static bool TrySnap(Vector3 opticPos, Vector3 railStart, Vector3 railEnd, out float railPos)
        {
            var axis = railEnd - railStart;
            float len = axis.magnitude;
            float t = len > 1e-6f ? Mathf.Clamp01(Vector3.Dot(opticPos - railStart, axis) / (len * len)) : 0f;
            railPos = t * len;
            return Vector3.Distance(opticPos, railStart + axis * t) <= SnapDistance;
        }
    }
}
