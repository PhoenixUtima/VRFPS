using System;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>Modèles des meubles faits dans Blender (tools/blender/meubles.py) : un maillage et une matière par sorte et par aspect.</summary>
    public sealed class FurnitureModels : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("Meuble garni.")]
            public Mesh Full;
            [Tooltip("Sans ce qui est posé dessus ; vide : rien n'est posé dessus.")]
            public Mesh Bare;
            public Mesh[] Things;
            public Material Look;
        }

        [Tooltip("FurnitureKind × Furniture.Looks.")]
        public Entry[] All;

        public bool Has(FurnitureKind kind) => All != null && All.Length > (int)kind * Furniture.Looks && All[(int)kind * Furniture.Looks].Full;
        public ref readonly Entry Of(FurnitureKind kind, int look) => ref All[(int)kind * Furniture.Looks + look % Furniture.Looks];

        /// <summary>Niveau de détail à cette distance (m), pour un objet de cette taille.</summary>
        public static int Detail(float distance, float size) => distance < 5f * size ? 0 : distance < 16f * size ? 1 : 2;
    }
}
