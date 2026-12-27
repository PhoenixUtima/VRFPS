using System.IO;
using UnityEditor;
using UnityEngine;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Combattants articulés (homme, femme) : lit les maillages préparés par <c>tools/combattants.py</c> (Editor/Fighters/*.bytes) et en fait
    /// des maillages liés aux pièces de <see cref="VRFPS.Net.PlayerBody.SkinParts"/>, plus leur matériau (tissu teinté à la couleur du joueur).
    /// </summary>
    public static class FighterMeshes
    {
        const string Source = "Assets/VRFPS/Editor/Fighters/";
        public static readonly string[] Names = { "Man", "Woman" };
        static readonly string[] Groups = { "Body", "Head", "BodyFar", "HeadFar" };

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(BodyMeshBuilder.Folder)) AssetDatabase.CreateFolder("Assets/VRFPS/Meshes", "Body");
            foreach (var n in Names)
            {
                using var r = new BinaryReader(File.OpenRead(Source + n + ".bytes"));
                int bones = r.ReadInt32(), meshes = r.ReadInt32();
                var binds = new Matrix4x4[bones];
                for (int b = 0; b < bones; b++)
                    for (int i = 0; i < 16; i++) binds[b][i / 4, i % 4] = r.ReadSingle();
                for (int m = 0; m < meshes; m++) MeshKit.Save(Read(r, binds, "Fighter" + n + Groups[m]), $"{BodyMeshBuilder.Folder}/Fighter{n}{Groups[m]}.asset");
                Material(n);
                Material(n + "Head");
            }
            AssetDatabase.SaveAssets();
        }

        static Mesh Read(BinaryReader r, Matrix4x4[] binds, string name)
        {
            int nv = r.ReadInt32(), nt = r.ReadInt32();
            Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var p = new Vector3[nv];
            var n = new Vector3[nv];
            var uv = new Vector2[nv];
            var w = new BoneWeight[nv];
            for (int i = 0; i < nv; i++) p[i] = V3();
            for (int i = 0; i < nv; i++) n[i] = V3();
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < nv; i++) { w[i].boneIndex0 = r.ReadInt32(); w[i].boneIndex1 = r.ReadInt32(); w[i].boneIndex2 = r.ReadInt32(); w[i].boneIndex3 = r.ReadInt32(); }
            for (int i = 0; i < nv; i++) { w[i].weight0 = r.ReadSingle(); w[i].weight1 = r.ReadSingle(); w[i].weight2 = r.ReadSingle(); w[i].weight3 = r.ReadSingle(); }
            var t = new int[nt * 3];
            for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32();
            var mesh = new Mesh { name = name, vertices = p, normals = n, uv = uv, boneWeights = w, bindposes = binds, triangles = t };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            BlenderModels.Lighter(mesh);
            return mesh;
        }

        static Texture2D Photo(string n, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTextures.Dir}/Fighter{n}_{kind}.jpg");

        public static Material Material(string n)
        {
            var m = Materials.WithShader("Fighter" + n, "VRFPS/Fighter");
            m.SetTexture("_BaseMap", Photo(n, "A"));
            m.SetTexture("_BumpMap", Photo(n, "N"));
            m.SetTexture("_MetallicGlossMap", Photo(n, "M"));
            m.SetTexture("_BandMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProceduralTextures.Dir}/Fighter{n}_B.png")); // la tête n'en a pas
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
