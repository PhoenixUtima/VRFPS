using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRFPS.Fx;

namespace VRFPS.EditorTools
{
    /// <summary>Range les petits objets tenus en main dans l'asset que le jeu charge.</summary>
    public static class HeldModelsBuilder
    {
        static readonly string[] s_names = { "Grenade", "Grenade_goupille", "Grenade_cuillere", "Fumigene", "Fumigene_goupille", "Fumigene_cuillere", "Aveuglante", "Aveuglante_goupille", "Aveuglante_cuillere", "Impact", "Impact_goupille", "Impact_cuillere", "Bandage", "Plaque", "Marteau", "Planche", "PoigneeAvant" };

        public static void Build()
        {
            var all = new List<HeldModels.Entry>();
            foreach (var n in s_names)
                if (BlenderModels.TryLoad($"Assets/VRFPS/Meshes/Held/{n}.asset", out var mesh, out var look)) all.Add(new HeldModels.Entry { Name = n, Mesh = mesh, Look = look });
            const string at = "Assets/VRFPS/Resources/" + HeldModels.ResourcePath + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<HeldModels>(at);
            if (!asset) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<HeldModels>(), at);
            asset.All = all.ToArray();
            EditorUtility.SetDirty(asset);
            HeldModels.Forget();
        }
    }
}
