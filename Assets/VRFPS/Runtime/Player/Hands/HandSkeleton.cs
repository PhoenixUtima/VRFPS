using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Player.Hands
{
    /// <summary>
    /// Squelette d'une main gantée (16 os). Repère de la racine = repère de prise de l'avatar :
    /// origine au centre du poing fermé, +Y = axe du poing (côté pouce), +Z = avant (direction du tir).
    /// Main droite décrite « en poignée de main » : paume vers −X, dos vers +X. La gauche en est le symétrique.
    /// Dans le repère de chaque doigt : +Z = le long du segment, +Y = dos du doigt ; la flexion tourne autour de +X.
    /// </summary>
    public static class HandSkeleton
    {
        public const int BoneCount = 16;
        public const int Palm = 0, ThumbCmc = 1, ThumbMcp = 2, ThumbIp = 3;
        public static int FingerBone(int finger, int joint) => 4 + finger * 3 + joint;

        public struct Bone
        {
            public string Name;
            public int Parent;
            public Vector3 LocalPos;
            public Quaternion BaseRot;
            /// <summary>Longueur du segment porté par l'os (0 pour la paume) et rayons au début / à la fin.</summary>
            public float Length, R0, R1;
        }

        /// <summary>Centre de la paume dans le repère de la racine (main droite).</summary>
        public static readonly Vector3 PalmOffset = new Vector3(0.031f, -0.004f, -0.012f);

        static readonly string[] FingerNames = { "Index", "Majeur", "Annulaire", "Auriculaire" };
        // Articulations MCP dans le repère de la paume (dos = +X, pouce = +Y, doigts = +Z).
        static readonly Vector3[] Knuckles =
        {
            new Vector3(-0.001f, 0.0285f, 0.040f), new Vector3(0.001f, 0.009f, 0.044f),
            new Vector3(-0.001f, -0.010f, 0.041f), new Vector3(-0.004f, -0.0275f, 0.033f),
        };
        static readonly float[] Splay = { 3.5f, 0f, -3.5f, -8f }; // écart des doigts (vers le pouce = positif)
        // Raccourcis (×0,82) après l'essai au casque : « doigts trop longs ».
        static readonly float[,] Lengths = { { 0.037f, 0.0215f, 0.018f }, { 0.040f, 0.0245f, 0.019f }, { 0.0375f, 0.023f, 0.018f }, { 0.0295f, 0.0172f, 0.0156f } };
        static readonly float[,] Radii = { { 0.0103f, 0.0095f, 0.0087f }, { 0.0107f, 0.0099f, 0.0090f }, { 0.0101f, 0.0094f, 0.0086f }, { 0.0091f, 0.0084f, 0.0078f } };

        // Pouce : base près du poignet, côté paume ; direction de repos le long de l'index, ongle vers le haut-dehors.
        static readonly Vector3 ThumbBase = new Vector3(-0.004f, 0.022f, -0.034f);
        static readonly Vector3 ThumbDir = new Vector3(-0.30f, 0.30f, 0.90f);
        static readonly Vector3 ThumbDorsal = new Vector3(0.55f, 0.80f, 0.05f);
        static readonly float[] ThumbLengths = { 0.0405f, 0.029f, 0.0246f };
        static readonly float[] ThumbRadii = { 0.0128f, 0.0112f, 0.0103f };

        static Bone[] _right, _left;

        public static Bone[] Get(HandSide side)
        {
            _right ??= BuildRight();
            if (side == HandSide.Right) return _right;
            return _left ??= Mirror(_right);
        }

        static Bone[] BuildRight()
        {
            var b = new Bone[BoneCount];
            b[Palm] = new Bone { Name = "Paume", Parent = -1, LocalPos = PalmOffset, BaseRot = Quaternion.identity };

            var thumbRot = Quaternion.LookRotation(ThumbDir.normalized, ThumbDorsal);
            for (int j = 0; j < 3; j++)
            {
                b[ThumbCmc + j] = new Bone
                {
                    Name = "Pouce" + (j + 1),
                    Parent = j == 0 ? Palm : ThumbCmc + j - 1,
                    LocalPos = j == 0 ? ThumbBase : new Vector3(0f, 0f, ThumbLengths[j - 1]),
                    BaseRot = j == 0 ? thumbRot : Quaternion.identity,
                    Length = ThumbLengths[j],
                    R0 = ThumbRadii[j],
                    R1 = j < 2 ? ThumbRadii[j + 1] : ThumbRadii[j] * 0.88f,
                };
            }

            for (int f = 0; f < 4; f++)
            {
                var dir = Quaternion.AngleAxis(-Splay[f], Vector3.right) * Vector3.forward; // écart autour de l'axe dos/paume (+ = vers le pouce)
                var rot = Quaternion.LookRotation(dir, Vector3.right);
                for (int j = 0; j < 3; j++)
                {
                    b[FingerBone(f, j)] = new Bone
                    {
                        Name = FingerNames[f] + (j + 1),
                        Parent = j == 0 ? Palm : FingerBone(f, j - 1),
                        LocalPos = j == 0 ? Knuckles[f] : new Vector3(0f, 0f, Lengths[f, j - 1]),
                        BaseRot = j == 0 ? rot : Quaternion.identity,
                        Length = Lengths[f, j],
                        R0 = Radii[f, j],
                        R1 = j < 2 ? Radii[f, j + 1] : Radii[f, j] * 0.86f,
                    };
                }
            }
            return b;
        }

        /// <summary>Symétrie par rapport au plan YZ (x → −x) : positions et rotations conjuguées.</summary>
        static Bone[] Mirror(Bone[] src)
        {
            var b = (Bone[])src.Clone();
            for (int i = 0; i < b.Length; i++)
            {
                b[i].LocalPos = MirrorPos(src[i].LocalPos);
                b[i].BaseRot = MirrorRot(src[i].BaseRot);
            }
            return b;
        }

        public static Vector3 MirrorPos(Vector3 p) => new Vector3(-p.x, p.y, p.z);
        public static Quaternion MirrorRot(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

        /// <summary>Matrices os → racine dans la pose de liaison (doigts tendus, angles nuls).</summary>
        public static Matrix4x4[] BindToRoot(HandSide side)
        {
            var bones = Get(side);
            var m = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++)
            {
                var local = Matrix4x4.TRS(bones[i].LocalPos, bones[i].BaseRot, Vector3.one);
                m[i] = bones[i].Parent < 0 ? local : m[bones[i].Parent] * local;
            }
            return m;
        }

        /// <summary>
        /// Rotation locale d'un os pour des angles de pose (<see cref="HandJoint"/>). Sans allocation.
        /// La flexion tourne autour de +X local ; l'écartement du pouce autour de +Y local (signe inversé à gauche).
        /// </summary>
        public static Quaternion LocalRotation(Bone[] bones, int bone, float[] angles, HandSide side)
        {
            var q = bones[bone].BaseRot;
            if (bone == Palm) return q;
            if (bone == ThumbCmc)
            {
                float spreadSign = side == HandSide.Right ? -1f : 1f;
                return q * Quaternion.Euler(0f, spreadSign * angles[HandJoint.ThumbSpread], 0f)
                         * Quaternion.Euler(angles[HandJoint.ThumbCmc], 0f, 0f);
            }
            if (bone == FingerBone(0, 0))
            {
                // Écart de l'index vers le pouce, puis flexion.
                float spreadSign = side == HandSide.Right ? -1f : 1f;
                return q * Quaternion.Euler(0f, spreadSign * angles[HandJoint.IndexSpread], 0f) * Quaternion.Euler(angles[bone], 0f, 0f);
            }
            return q * Quaternion.Euler(angles[bone], 0f, 0f); // os 2..15 ↔ angles 2..15
        }
    }
}
