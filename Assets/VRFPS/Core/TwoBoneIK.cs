using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Résultat d'une chaîne à deux os : coude (ou genou), bout atteint et étirement appliqué aux os.</summary>
    public readonly struct TwoBoneResult
    {
        public Vector3 Joint { get; }
        /// <summary>Bout de la chaîne (poignet, cheville) : la cible si elle est à portée.</summary>
        public Vector3 End { get; }
        /// <summary>Facteur appliqué aux deux os (1 sans étirement, au plus <see cref="TwoBoneIK.MaxStretch"/>).</summary>
        public float Stretch { get; }

        public TwoBoneResult(Vector3 joint, Vector3 end, float stretch)
        {
            Joint = joint;
            End = end;
            Stretch = stretch;
        }
    }

    /// <summary>
    /// Chaîne à deux os (bras, jambe) résolue analytiquement. Les os peuvent s'étirer de 5 % au plus pour atteindre la
    /// cible ; au-delà, le bout s'arrête à cette portée, dans la direction de la cible. L'articulation du milieu reste
    /// toujours du côté du pôle (jamais de coude retourné).
    /// </summary>
    public static class TwoBoneIK
    {
        public const float MaxStretch = 1.05f;

        /// <param name="root">Épaule ou hanche.</param>
        /// <param name="target">Poignet ou cheville visé.</param>
        /// <param name="pole">Direction (pas un point) vers laquelle l'articulation du milieu doit pointer.</param>
        /// <param name="maxStretch">Étirement permis (1 : aucun).</param>
        public static TwoBoneResult Solve(Vector3 root, Vector3 target, float lenA, float lenB, Vector3 pole, float maxStretch = MaxStretch)
        {
            var toTarget = target - root;
            float dist = toTarget.magnitude;
            var axis = dist > 1e-6f ? toTarget / dist : Fallback(pole);
            float reach = lenA + lenB;

            float stretch = 1f;
            if (dist > reach)
            {
                stretch = Mathf.Min(dist / reach, maxStretch);
                lenA *= stretch;
                lenB *= stretch;
                reach *= stretch;
            }
            float minReach = Mathf.Abs(lenA - lenB) + 1e-4f;
            float d = Mathf.Clamp(dist, minReach, reach);
            var end = root + axis * d;

            var side = Vector3.ProjectOnPlane(pole, axis);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.ProjectOnPlane(Fallback(axis), axis);
            side.Normalize();

            // Triangle racine - articulation - bout : distance de l'articulation le long de l'axe, puis hauteur.
            float along = (lenA * lenA - lenB * lenB + d * d) / (2f * d);
            float height = Mathf.Sqrt(Mathf.Max(0f, lenA * lenA - along * along));
            var joint = root + axis * along + side * height;
            return new TwoBoneResult(joint, end, stretch);
        }

        /// <summary>Une direction non parallèle à <paramref name="v"/> (cas dégénérés).</summary>
        static Vector3 Fallback(Vector3 v)
        {
            var a = Mathf.Abs(Vector3.Dot(v.normalized, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.up;
            return a;
        }
    }
}
