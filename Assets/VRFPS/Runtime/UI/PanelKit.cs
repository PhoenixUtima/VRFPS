using TMPro;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Pièces des écrans construits par code (tablette, menu de démarrage) : panneaux et textes, joueur du côté −z.</summary>
    public static class PanelKit
    {
        public static readonly int ColorId = Shader.PropertyToID("_Color"), GlowId = Shader.PropertyToID("_EdgeGlow"), EdgeId = Shader.PropertyToID("_Edge"),
            AspectId = Shader.PropertyToID("_Aspect");

        public static readonly Color Back = new Color(0.05f, 0.09f, 0.13f, 0.88f);
        public static readonly Color ButtonOn = new Color(0.12f, 0.32f, 0.45f, 0.95f);
        public static readonly Color ButtonOff = new Color(0.16f, 0.17f, 0.18f, 0.7f);
        public static readonly Color Selected = new Color(0.2f, 0.55f, 0.75f, 0.95f);
        public static readonly Color TextOn = new Color(0.9f, 0.96f, 1f);
        public static readonly Color TextOff = new Color(0.5f, 0.53f, 0.56f);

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
            if (material) r.sharedMaterial = new Material(material); // un matériau par panneau : couleur et bord propres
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
