using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range les meubles faits dans Blender dans un seul asset, que la ville dessine.</summary>
    public static class FurnitureModelsBuilder
    {
        const string Dir = "Assets/VRFPS/Meshes/Furniture/", At = Dir + "Furniture.asset";

        public static FurnitureModels Build()
        {
            var kinds = (FurnitureKind[])System.Enum.GetValues(typeof(FurnitureKind));
            var all = new FurnitureModels.Entry[kinds.Length * Furniture.Looks];
            foreach (var k in kinds)
            {
                for (int l = 0; l < Furniture.Looks; l++)
                {
                    bool own = BlenderModels.Has($"{Dir}{k}_{l}.asset"); // une forme par aspect
                    int slot = (int)k * Furniture.Looks + l;
                    if (!own && l > 0) all[slot] = all[slot - 1];
                    else if (!Load(own ? $"{k}_{l}" : k.ToString(), out all[slot])) break;
                    if (!own && l > 0) all[slot].Look = BlenderModels.Coat("Meuble_" + k, "_" + l);
                }
            }
            var asset = AssetDatabase.LoadAssetAtPath<FurnitureModels>(At);
            if (!asset) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<FurnitureModels>(), At);
            asset.All = all;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>Refait les meubles sans refaire la scène.</summary>
        public static void Patch() { Build(); AssetDatabase.SaveAssets(); Debug.Log("MEUBLES OK"); }

        static bool Load(string name, out FurnitureModels.Entry e)
        {
            e = default;
            if (!BlenderModels.TryLoad($"{Dir}{name}.asset", out var mesh, out var look)) return false;
            e.Look = look;
            e.Full = mesh;
            var things = new List<Mesh>();
            while (BlenderModels.TryLoad($"{Dir}{name}_objet{things.Count}.asset", out var thing, out _)) things.Add(thing);
            if (things.Count == 0) return true;
            e.Bare = mesh;
            e.Things = things.ToArray();
            // Garni : tout en un seul dessin.
            var parts = new List<CombineInstance>();
            foreach (var m in new List<Mesh>(things) { mesh }) parts.Add(new CombineInstance { mesh = Plain(m), transform = Matrix4x4.identity });
            var full = new Mesh { indexFormat = IndexFormat.UInt32 };
            full.CombineMeshes(parts.ToArray(), true, false);
            e.Full = BlenderModels.Keep(full, $"{Dir}{name}_garni.asset");
            foreach (var p in parts) Object.DestroyImmediate(p.mesh);
            Object.DestroyImmediate(full);
            return true;
        }

        /// <summary>Copie sans niveaux de détail : seulement la forme complète.</summary>
        static Mesh Plain(Mesh m)
        {
            var c = new Mesh { indexFormat = m.indexFormat };
            c.SetVertices(m.vertices);
            c.SetNormals(m.normals);
            c.SetTangents(m.tangents);
            c.SetUVs(0, m.uv);
            c.SetTriangles(BlenderModels.Triangles(m), 0);
            return c;
        }
    }
}
