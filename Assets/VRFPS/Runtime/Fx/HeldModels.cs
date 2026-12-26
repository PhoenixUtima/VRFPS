using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Fx
{
    /// <summary>Petits objets faits dans Blender (tools/blender/mains.py) que le jeu montre par code : grenades, soins, marteau, planche.</summary>
    public sealed class HeldModels : ScriptableObject
    {
        public const string ResourcePath = "VRFPS/HeldModels";

        [Serializable]
        public struct Entry { public string Name; public Mesh Mesh; public Material Look; }

        public Entry[] All = new Entry[0];

        static Dictionary<string, Entry> s_by;

        /// <summary>Forme et matière de cet objet ; faux : il n'a pas de modèle.</summary>
        public static bool Find(string name, out Mesh mesh, out Material[] look)
        {
            if (s_by == null)
            {
                s_by = new Dictionary<string, Entry>();
                var lib = Resources.Load<HeldModels>(ResourcePath);
                if (lib) foreach (var e in lib.All) s_by[e.Name] = e;
            }
            bool has = s_by.TryGetValue(name, out var found) && found.Mesh;
            mesh = has ? found.Mesh : null;
            look = has ? new[] { found.Look } : null;
            return has;
        }

        /// <summary>Éditeur : relire après une génération.</summary>
        public static void Forget() => s_by = null;
    }
}
