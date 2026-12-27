using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.EditorTools
{
    /// <summary>Range la cassette faite dans Blender (tools/blender/cassette.py) dans un prefab que la ville copie.</summary>
    public static class CassetteBuilder
    {
        public static void Build()
        {
            if (!BlenderModels.TryLoad("Assets/VRFPS/Meshes/Range/Cassette.asset", out var mesh, out var look)) { Debug.LogError("[VRFPS] modèle absent : Cassette"); return; }
            var go = new GameObject("Cassette");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = look;
            PrefabUtility.SaveAsPrefabAsset(go, $"Assets/VRFPS/Resources/{CassetteHunt.Model}.prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("CASSETTE OK");
        }

        /// <summary>
        /// Chiffre les enregistrements (.superpowers/cassettes) dans .superpowers/cassettes-chiffrees, à publier tels quels, et met leurs poids et empreintes
        /// dans la liste. Les codes, tirés au hasard une fois pour toutes, restent dans un fichier que git ignore ; copie : .superpowers/codes-cassettes.bytes.
        /// </summary>
        public static void Seal()
        {
            const string from = ".superpowers/cassettes/", to = ".superpowers/cassettes-chiffrees/", spare = ".superpowers/codes-cassettes.bytes";
            string list = $"Assets/VRFPS/Resources/{CassetteHunt.ListPath}.txt", codes = $"Assets/VRFPS/Resources/{CassetteHunt.CodesPath}.bytes";
            var all = Cassettes.Read(File.ReadAllText(list));
            var keys = File.Exists(spare) ? File.ReadAllBytes(spare) : new byte[all.Max(c => c.Number) * TapeCode.KeyBytes];
            if (!File.Exists(spare)) { using var dice = RandomNumberGenerator.Create(); dice.GetBytes(keys); File.WriteAllBytes(spare, keys); }
            File.WriteAllBytes(codes, keys);
            if (Directory.Exists(to)) Directory.Delete(to, true);
            Directory.CreateDirectory(to);
            foreach (var c in all)
                for (int k = 0; k < 2; k++)
                {
                    var shut = TapeCode.Seal(File.ReadAllBytes($"{from}{c.Id}-{(k == 0 ? 'a' : 'b')}.ogg"), TapeCode.Of(keys, c.Number), c.Number, k == 1);
                    using var sha = SHA256.Create();
                    (c.Size[k], c.Print[k]) = (shut.Length, string.Concat(sha.ComputeHash(shut).Select(b => b.ToString("x2"))));
                    File.WriteAllBytes(to + c.File(k == 1), shut);
                }
            var lines = File.ReadAllText(list).Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (Cassettes.Read(lines[i]).FirstOrDefault() is Cassette was) { var c = all.First(q => q.Number == was.Number); lines[i] = $"{c.Number}|{c.Title}|{c.Size[0]}|{c.Print[0]}|{c.Size[1]}|{c.Print[1]}"; }
            File.WriteAllText(list, string.Join("\n", lines));
            AssetDatabase.Refresh();
            Debug.Log($"CASSETTES CHIFFREES {all.Count}");
        }
    }
}
