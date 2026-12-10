using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Cotes du corps de l'avatar (plan 2026-12-10, étape 3), pour un joueur de référence dont les yeux sont à
    /// <see cref="ReferenceEye"/> debout, mises à l'échelle par la hauteur debout mesurée (<see cref="Scale"/>).
    /// Repère du corps : x à droite, y en haut, z devant. Toutes les longueurs sont en mètres, déjà mises à l'échelle.
    /// </summary>
    public readonly struct BodyDims
    {
        /// <summary>Hauteur des yeux debout du corps de référence (m), la même que celle des étuis.</summary>
        public const float ReferenceEye = HolsterLayout.StandingEyeHeight;
        /// <summary>Bornes de l'échelle (yeux debout entre 1,40 et 1,90 m, comme la mesure de <c>HolsterRig</c>).</summary>
        public const float MinFactor = 1.4f / ReferenceEye, MaxFactor = 1.9f / ReferenceEye;

        /// <summary>Rapport à la référence (1 pour des yeux à 1,65 m).</summary>
        public float Factor { get; }

        BodyDims(float factor) => Factor = factor;

        /// <summary>Corps de référence (yeux à 1,65 m).</summary>
        public static BodyDims Reference => new BodyDims(1f);

        /// <summary>Corps d'un joueur dont les yeux sont à <paramref name="standingEye"/> debout (borné 1,40–1,90 m).</summary>
        public static BodyDims Scale(float standingEye) =>
            new BodyDims(Mathf.Clamp(standingEye / ReferenceEye, MinFactor, MaxFactor));

        // ---- Cotes de référence (×1) ----
        public static readonly Vector3 RefNeckFromEyes = new Vector3(0f, -0.20f, -0.07f);
        public const float RefTorsoLength = 0.40f, RefTorsoWidth = 0.36f, RefTorsoDepth = 0.22f;
        public static readonly Vector3 RefShoulderFromNeck = new Vector3(0.19f, -0.04f, 0f);
        public const float RefUpperArm = 0.30f, RefForearm = 0.27f;
        /// <summary>Épaisseur du bassin : pas donnée par le plan, prise un peu sous celle du torse.</summary>
        public const float RefPelvisHeight = 0.15f, RefPelvisWidth = 0.34f, RefPelvisDepth = 0.20f;
        public static readonly Vector3 RefHipFromPelvisTop = new Vector3(0.10f, -0.08f, 0f);
        public const float RefThigh = 0.45f, RefShin = 0.44f, RefAnkleHeight = 0.08f, RefFootLength = 0.26f;
        public static readonly Vector3 RefBackpackOnTorso = new Vector3(0f, -0.32f, -0.11f);
        /// <summary>Bas de la tête (sous le casque) dans le repère de la tête, origine aux yeux : haut du cou.</summary>
        public static readonly Vector3 RefNeckTopFromEyes = new Vector3(0f, -0.10f, -0.07f);

        /// <summary>Longueur du cou du maillage (bas de la tête → base du cou) ; il s'étire jusqu'au col.</summary>
        public const float RefNeckLength = 0.10f;

        // ---- Cotes mises à l'échelle ----
        public Vector3 NeckFromEyes => RefNeckFromEyes * Factor;
        public Vector3 NeckTopFromEyes => RefNeckTopFromEyes * Factor;
        public float TorsoLength => RefTorsoLength * Factor;
        public float TorsoWidth => RefTorsoWidth * Factor;
        public float TorsoDepth => RefTorsoDepth * Factor;
        public Vector3 ShoulderFromNeck => RefShoulderFromNeck * Factor;
        public float UpperArm => RefUpperArm * Factor;
        public float Forearm => RefForearm * Factor;
        public float ArmReach => (RefUpperArm + RefForearm) * Factor;
        public float PelvisHeight => RefPelvisHeight * Factor;
        public float PelvisWidth => RefPelvisWidth * Factor;
        public float PelvisDepth => RefPelvisDepth * Factor;
        public Vector3 HipFromPelvisTop => RefHipFromPelvisTop * Factor;
        public float Thigh => RefThigh * Factor;
        public float Shin => RefShin * Factor;
        public float AnkleHeight => RefAnkleHeight * Factor;
        public float FootLength => RefFootLength * Factor;
        public Vector3 BackpackOnTorso => RefBackpackOnTorso * Factor;
        /// <summary>Haut du bassin au-dessus du sol, jambes tendues (hanche + cuisse + tibia + cheville).</summary>
        public float PelvisTopStanding => (-RefHipFromPelvisTop.y + RefThigh + RefShin + RefAnkleHeight) * Factor;
    }
}
