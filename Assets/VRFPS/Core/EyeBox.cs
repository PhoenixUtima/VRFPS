using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Zone où l'œil doit se trouver pour bien voir dans un viseur. Distances en m, angles en degrés.</summary>
    public readonly struct EyeBoxParams
    {
        public readonly float EyeRelief;
        public readonly float ReliefTolerance;
        public readonly float Radius;
        public readonly float MaxAngleDeg;

        public EyeBoxParams(float eyeRelief, float reliefTolerance, float radius, float maxAngleDeg)
        {
            EyeRelief = eyeRelief; ReliefTolerance = reliefTolerance; Radius = radius; MaxAngleDeg = maxAngleDeg;
        }

        /// <summary>Lunette : dégagement oculaire 8 cm, très exigeante.</summary>
        public static EyeBoxParams Scope => new EyeBoxParams(0.08f, 0.04f, 0.015f, 12f);
        /// <summary>Point rouge / holo : tolérant.</summary>
        public static EyeBoxParams Reflex => new EyeBoxParams(0.30f, 0.30f, 0.03f, 15f);

        public static EyeBoxParams For(Optic optic) =>
            optic == Optic.Scope4x || optic == Optic.Scope8x ? Scope : Reflex;
    }

    public static class EyeBox
    {
        public const float HudThreshold = 0.5f;

        /// <summary>0 = l'œil ne voit pas dans le viseur, 1 = parfaitement aligné.</summary>
        public static float Alignment(Vector3 eyePos, Vector3 eyeForward, Vector3 lensCenter, Vector3 lensForward,
            EyeBoxParams p)
        {
            var f = lensForward.normalized;
            var d = eyePos - lensCenter;
            float behind = Vector3.Dot(d, -f);
            if (behind <= 0f) return 0f;

            float lateral = (d + f * behind).magnitude;
            float aLateral = 1f - SmoothStep(0f, p.Radius, lateral);
            float aRelief = 1f - SmoothStep(0f, p.ReliefTolerance, Mathf.Abs(behind - p.EyeRelief));
            float aAngle = 1f - SmoothStep(p.MaxAngleDeg * 0.5f, p.MaxAngleDeg, Vector3.Angle(eyeForward, f));
            return aLateral * aRelief * aAngle;
        }

        /// <summary>Décalage de l'œil dans le plan de la lentille (x droite, y haut, en m).</summary>
        public static Vector2 LateralOffset(Vector3 eyePos, Vector3 lensCenter, Quaternion lensRot)
        {
            var local = Quaternion.Inverse(lensRot) * (eyePos - lensCenter);
            return new Vector2(local.x, local.y);
        }

        static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
