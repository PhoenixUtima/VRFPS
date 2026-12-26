using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range les pièces de tools/blender/modeles/Kit dans l'asset que la ville charge.</summary>
    public static class CityKitBuilder
    {
        const string From = "tools/blender/modeles/Kit/", At = "Assets/VRFPS/Resources/" + CityKit.ResourcePath + ".asset";

        public static void Build()
        {
            var all = new List<CityKit.Entry>();
            foreach (CityPart part in Enum.GetValues(typeof(CityPart)))
                if (part != CityPart.None && File.Exists($"{From}{part}.vm")) all.Add(Read(part));
            var asset = AssetDatabase.LoadAssetAtPath<CityKit>(At);
            Directory.CreateDirectory(Path.GetDirectoryName(At)!);
            if (!asset) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<CityKit>(), At);
            asset.All = all.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            CityKit.Forget();
        }

        /// <summary>« Pièce taille x y z marge x y z », une par ligne (facade.py).</summary>
        static (Vector3 size, Vector3 margin) Measures(CityPart part)
        {
            foreach (var line in File.ReadAllLines(From + "kit.txt"))
            {
                var w = line.Split(' ');
                if (w[0] != part.ToString()) continue;
                float F(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture);
                return (new Vector3(F(1), F(2), F(3)), new Vector3(F(4), F(5), F(6)));
            }
            throw new InvalidDataException("kit.txt : " + part);
        }

        static CityKit.Entry Read(CityPart part)
        {
            var (size, margin) = Measures(part);
            using var r = new BinaryReader(File.OpenRead($"{From}{part}.vm"));
            r.ReadBytes(4);
            int verts = r.ReadInt32(), subs = r.ReadInt32();
            var v = new Vector3[verts];
            var n = new Vector3[verts];
            for (int i = 0; i < verts; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).normalized;
                r.ReadSingle(); r.ReadSingle();
            }
            var made = new CityKit.Entry { Part = part, Size = size, Margin = margin, Subs = new CityKit.Sub[subs] };
            for (int s = 0; s < subs; s++)
            {
                var sub = new CityKit.Sub { Slot = r.ReadInt32() };
                var t = new int[r.ReadInt32()];
                for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32();
                for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                var seen = new Dictionary<int, int>();
                var pv = new List<Vector3>();
                var pn = new List<Vector3>();
                var axis = new List<byte>();
                var face = Vector3.zero;
                for (int i = 0; i < t.Length; i++)
                {
                    // Avant de renuméroter les sommets de la facette.
                    if (i % 3 == 0) face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    if (!seen.TryGetValue(t[i], out int at))
                    {
                        // Les sommets sont déjà séparés par axe : la première facette dit le leur.
                        float x = Mathf.Abs(face.x), y = Mathf.Abs(face.y), z = Mathf.Abs(face.z);
                        seen[t[i]] = at = pv.Count;
                        pv.Add(v[t[i]]);
                        pn.Add(n[t[i]]);
                        axis.Add((byte)(x >= y && x >= z ? 0 : y >= z ? 1 : 2));
                    }
                    t[i] = at;
                }
                sub.V = pv.ToArray();
                sub.N = pn.ToArray();
                sub.Axis = axis.ToArray();
                sub.I = t;
                made.Subs[s] = sub;
            }
            return made;
        }
    }
}
