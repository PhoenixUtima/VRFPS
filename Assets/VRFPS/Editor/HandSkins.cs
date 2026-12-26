using System.IO;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Player.Hands;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Gant fait dans Blender (tools/blender/gant.py) : la peau d'un seul tenant est liée aux 16 os de <see cref="HandSkeleton"/>,
    /// avec un passage doux à chaque articulation. Le gauche est le miroir du droit. Sans modèle, on garde le gant fait par code.
    /// </summary>
    public static class HandSkins
    {
        const string Model = "Assets/VRFPS/Meshes/Held/Gant.asset";

        public static void Assign(GameObject playerRoot)
        {
            if (!BlenderModels.TryLoad(Model, out var source, out var look)) return;
            foreach (var hand in playerRoot.GetComponentsInChildren<HandVisual>(true))
            {
                hand.Skin.sharedMesh = Skinned(source, hand.Side);
                hand.Skin.sharedMaterial = look;
                hand.Skin.quality = SkinQuality.Auto;
            }
        }

        /// <summary>Main de photo ou d'essai : lui passer le gant déjà enregistré du joueur.</summary>
        public static HandVisual Dress(HandVisual hand)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{GloveAssets.MeshDir}/GlovePro_{hand.Side}.asset");
            if (!mesh || !BlenderModels.TryLoad(Model, out _, out var look)) return hand;
            hand.Skin.sharedMesh = mesh;
            hand.Skin.sharedMaterial = look;
            hand.Skin.quality = SkinQuality.Auto;
            return hand;
        }

        static Mesh Skinned(Mesh source, HandSide side)
        {
            string path = $"{GloveAssets.MeshDir}/GlovePro_{side}.asset";
            Directory.CreateDirectory(GloveAssets.MeshDir);
            var v = source.vertices;
            var n = source.normals;
            var uv = source.uv;
            var t = BlenderModels.Triangles(source);
            var weights = Weights(v);
            if (side == HandSide.Left)
            {
                for (int i = 0; i < v.Length; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            var toRoot = HandSkeleton.BindToRoot(side);
            var bind = new Matrix4x4[HandSkeleton.BoneCount];
            for (int i = 0; i < bind.Length; i++) bind[i] = toRoot[i].inverse;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool known = mesh;
            if (known) mesh.Clear(); else mesh = new Mesh();
            mesh.name = "GlovePro_" + side;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = uv;
            mesh.triangles = t;
            mesh.boneWeights = weights;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            BlenderModels.Lighter(mesh);
            if (known) EditorUtility.SetDirty(mesh); else AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Poids de chaque point (main droite, doigts tendus) : la chaîne de doigt la plus proche, fondue vers la paume à sa base et d'une phalange à l'autre.</summary>
        public static BoneWeight[] Weights(Vector3[] points)
        {
            var bones = HandSkeleton.Get(HandSide.Right);
            var toRoot = HandSkeleton.BindToRoot(HandSide.Right);
            var into = new Matrix4x4[5];
            for (int c = 0; c < 5; c++) into[c] = toRoot[First(c)].inverse;
            var all = new BoneWeight[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                int best = -1;
                float near = float.MaxValue;
                Vector3 at = default;
                for (int c = 0; c < 5; c++)
                {
                    var p = into[c].MultiplyPoint3x4(points[i]);
                    int b = First(c);
                    float length = bones[b].Length + bones[b + 1].Length + bones[b + 2].Length;
                    float d = (p - new Vector3(0f, 0f, Mathf.Clamp(p.z, 0f, length))).magnitude - bones[b + 1].R0;
                    if (d < near) (near, best, at) = (d, c, p);
                }
                int first = First(best);
                bool thumb = best == 4;
                // Part du doigt : nulle dans la paume, entière passé la base ; un point loin du doigt reste à la paume.
                float finger = thumb ? Soft(0.002f, 0.030f, at.z) * (1f - Soft(0.005f, 0.012f, near)) : Soft(-0.007f, 0.009f, at.z) * (1f - Soft(0.005f, 0.010f, near));
                float l1 = bones[first].Length, l2 = l1 + bones[first + 1].Length, half = bones[first + 1].R0 * 0.75f;
                float a = Soft(l1 - half, l1 + half, at.z), z = Soft(l2 - half, l2 + half, at.z);
                var shares = new[]
                {
                    (bone: HandSkeleton.Palm, share: 1f - finger), (bone: first, share: finger * (1f - a)),
                    (bone: first + 1, share: finger * a * (1f - z)), (bone: first + 2, share: finger * a * z),
                };
                System.Array.Sort(shares, (x, y) => y.share.CompareTo(x.share)); // l'os qui compte le plus d'abord : le téléphone n'en garde que deux
                all[i] = new BoneWeight
                {
                    boneIndex0 = shares[0].bone, weight0 = shares[0].share, boneIndex1 = shares[1].bone, weight1 = shares[1].share,
                    boneIndex2 = shares[2].bone, weight2 = shares[2].share, boneIndex3 = shares[3].bone, weight3 = shares[3].share,
                };
            }
            return all;
        }

        static int First(int chain) => chain == 4 ? HandSkeleton.ThumbCmc : HandSkeleton.FingerBone(chain, 0);

        static float Soft(float from, float to, float v)
        {
            float t = Mathf.Clamp01((v - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
