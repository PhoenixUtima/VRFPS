using UnityEngine;

namespace VRFPS.Sights
{
    /// <summary>
    /// Objet chaud pour la lunette thermique : pose _Heat dans le bloc de propriétés de ses renderers (et de ceux de ses
    /// enfants), sans toucher aux autres propriétés du bloc. Vu seulement par le renderer thermique (matériau « chaleur »).
    /// </summary>
    public class HeatSource : MonoBehaviour
    {
        public static readonly int HeatId = Shader.PropertyToID("_Heat");
        static MaterialPropertyBlock s_block;
        static readonly System.Collections.Generic.List<Material> s_materials = new System.Collections.Generic.List<Material>();

        [Range(0f, 1f)] public float Heat = 1f;

        Renderer[] _renderers;
        float _applied = float.NaN;

        void OnEnable()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _applied = float.NaN;
            Apply();
        }

        void LateUpdate()
        {
            if (Heat != _applied) Apply();
        }

        void Apply()
        {
            foreach (var r in _renderers) Set(r, Heat);
            _applied = Heat;
        }

        public static void Set(Renderer r, float heat)
        {
            if (!r) return;
            if (s_block == null) s_block = new MaterialPropertyBlock();
            r.GetPropertyBlock(s_block);
            s_block.SetFloat(HeatId, heat);
            r.SetPropertyBlock(s_block);
            if (!r.HasPropertyBlock()) return;
            // Un bloc posé sur une seule matière (couleur de la tenue) cache celui du renderer : la chaleur y va aussi.
            r.GetSharedMaterials(s_materials);
            for (int i = 0; i < s_materials.Count; i++)
            {
                r.GetPropertyBlock(s_block, i);
                if (s_block.isEmpty) continue;
                s_block.SetFloat(HeatId, heat);
                r.SetPropertyBlock(s_block, i);
            }
        }
    }
}
