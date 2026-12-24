using TMPro;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Pièces des écrans construits par code (tablette, menu de démarrage) : panneaux et textes, joueur du côté −z.</summary>
    public static class PanelKit
    {
        public static readonly int ColorId = Shader.PropertyToID("_Color"), GlowId = Shader.PropertyToID("_EdgeGlow"), EdgeId = Shader.PropertyToID("_Edge"),
            AspectId = Shader.PropertyToID("_Aspect");

        public static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        public static readonly int CutId = Shader.PropertyToID("_Cut");

        // Charbon, blanc cassé, et l'ambre du guidon pour ce qui se choisit : les trois couleurs du logo (docs/da).
        public static readonly Color Accent = new Color(0.94f, 0.54f, 0.14f);
        public static readonly Color Back = new Color(0.045f, 0.052f, 0.058f, 0.93f);
        public static readonly Color ButtonOn = new Color(0.13f, 0.145f, 0.155f, 0.96f);
        public static readonly Color ButtonOff = new Color(0.085f, 0.09f, 0.095f, 0.75f);
        public static readonly Color Selected = new Color(0.62f, 0.30f, 0.05f, 0.97f);
        public static readonly Color TextOn = new Color(0.93f, 0.90f, 0.85f);
        public static readonly Color TextOff = new Color(0.46f, 0.45f, 0.43f);

        /// <summary>Panneau avec sa propre copie du matériau, à détruire par l'appelant.</summary>
        public static Renderer Quad(string name, Transform parent, Vector2 center, Vector2 size, float z, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); // captures de l'éditeur
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, center.y, z);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<Renderer>();
            if (material)
            {
                r.sharedMaterial = new Material(material); // un matériau par panneau : couleur et bord propres
                r.sharedMaterial.SetColor(EdgeColorId, Accent);
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static TextMeshPro Text(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = new Vector3(pos.x, pos.y, -0.001f);
            t.rectTransform.sizeDelta = size;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = TextOn;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
    }
}
