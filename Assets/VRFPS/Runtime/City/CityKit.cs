using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Pièces de façade, d'intérieur et de rue modelées dans Blender (tools/blender/facade.py), que <see cref="CityMesher"/> étire et fond dans la ville.</summary>
    public sealed class CityKit : ScriptableObject
    {
        public const string ResourcePath = "VRFPS/CityKit";
        /// <summary>Matières d'une forme : première et seconde matière de la pièce, puis les CityMat à partir de 2.</summary>
        public const int First = 0, Second = 1, Fixed = 2;

        [Serializable]
        public sealed class Sub
        {
            public int Slot;
            public Vector3[] V, N;
            /// <summary>Axe que regarde chaque facette : il choisit la projection de la texture.</summary>
            public byte[] Axis;
            public int[] I;
        }

        [Serializable]
        public sealed class Entry
        {
            public CityPart Part;
            /// <summary>Taille du modèle, et bord qui garde sa taille quand la pièce s'allonge.</summary>
            public Vector3 Size, Margin;
            public Sub[] Subs;
        }

        public Entry[] All = new Entry[0];

        static Entry[] s_by;

        public static Entry Find(CityPart part)
        {
            if (s_by == null)
            {
                s_by = new Entry[Enum.GetValues(typeof(CityPart)).Length];
                var kit = Resources.Load<CityKit>(ResourcePath);
                if (kit) foreach (var e in kit.All) s_by[(int)e.Part] = e;
            }
            return s_by[(int)part];
        }

        /// <summary>Éditeur : relire après une génération.</summary>
        public static void Forget() => s_by = null;

        /// <summary>Cote du modèle ramenée à la taille voulue : les bords gardent leur forme, le milieu s'étire. Trop petit pour les deux bords : tout rétrécit.</summary>
        public static float Stretch(float v, float model, float margin, float wanted)
        {
            if (wanted <= 2f * margin || model - 2f * margin < 0.001f) return v * wanted / model;
            float inner = model * 0.5f - margin;
            if (Mathf.Abs(v) <= inner) return v * (wanted * 0.5f - margin) / inner;
            return v + Mathf.Sign(v) * (wanted - model) * 0.5f;
        }
    }
}
