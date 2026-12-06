using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>
    /// Panneau holographique local : une rangée d'emplacements attrapables à la gâchette latérale.
    /// Apparaît à 0,25 m devant la main gauche, tourné vers la tête, puis reste en place
    /// pour que l'une ou l'autre main puisse y attraper un objet.
    /// </summary>
    public class HoloPanel : MonoBehaviour
    {
        public const float Distance = 0.25f;
        public const float SlotSpacing = 0.11f;
        public const float SlotSize = 0.09f;
        public const float SlotReach = 0.06f;
        public const float AutoCloseDistance = 1.5f;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public struct Slot
        {
            public string Label;
            public GameObject Icon;
            public float IconScale;
            public Quaternion IconRotation;
            public bool Grabbable;
        }

        readonly List<Transform> _slots = new List<Transform>();
        readonly List<bool> _grabbable = new List<bool>();
        Material _material;
        Vector3 _openHead;

        public bool IsOpen => gameObject.activeSelf;
        public int Count => _slots.Count;

        public static HoloPanel Create(string name, Material material)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var p = go.AddComponent<HoloPanel>();
            p._material = material ? material : FallbackMaterial();
            return p;
        }

        static Material FallbackMaterial()
        {
            var s = Shader.Find("VRFPS/Holo");
            return s ? new Material(s) : null;
        }

        public void Open(Vector3 leftHand, Pose head, IReadOnlyList<Slot> slots)
        {
            Clear();
            var fwd = Vector3.ProjectOnPlane(head.rotation * Vector3.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            var pos = leftHand + fwd.normalized * Distance + Vector3.up * 0.05f;
            var face = Vector3.ProjectOnPlane(pos - head.position, Vector3.up);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face : fwd, Vector3.up));
            _openHead = head.position;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                var slot = new GameObject("Slot " + s.Label).transform;
                slot.SetParent(transform, false);
                slot.localPosition = new Vector3((i - (slots.Count - 1) / 2f) * SlotSpacing, 0f, 0f);
                _slots.Add(slot);
                _grabbable.Add(s.Grabbable);

                if (_material)
                {
                    var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    bg.name = "Back";
                    Destroy(bg.GetComponent<Collider>());
                    bg.transform.SetParent(slot, false);
                    bg.transform.localPosition = new Vector3(0f, 0f, 0.01f);
                    bg.transform.localScale = new Vector3(SlotSize, SlotSize, 1f);
                    var r = bg.GetComponent<Renderer>();
                    r.sharedMaterial = _material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var block = new MaterialPropertyBlock();
                    block.SetColor(ColorId, s.Grabbable ? new Color(0.25f, 0.85f, 1f, 0.55f) : new Color(0.5f, 0.5f, 0.5f, 0.25f));
                    r.SetPropertyBlock(block);
                }

                if (s.Icon)
                {
                    var icon = Instantiate(s.Icon, slot, false);
                    foreach (var c in icon.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (var b in icon.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
                    icon.transform.localPosition = Vector3.zero;
                    icon.transform.localRotation = s.IconRotation;
                    icon.transform.localScale = Vector3.one * s.IconScale;
                    icon.SetActive(true);
                }

                var label = new GameObject("Label").AddComponent<TextMeshPro>();
                label.transform.SetParent(slot, false);
                label.transform.localPosition = new Vector3(0f, -SlotSize * 0.62f, 0f);
                label.rectTransform.sizeDelta = new Vector2(SlotSpacing, 0.03f);
                label.fontSize = 0.12f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = s.Grabbable ? new Color(0.6f, 0.95f, 1f) : new Color(0.55f, 0.55f, 0.55f);
                label.text = s.Label;
            }
            gameObject.SetActive(true);
        }

        public void Close()
        {
            gameObject.SetActive(false);
            Clear();
        }

        void Clear()
        {
            foreach (var s in _slots) if (s) Destroy(s.gameObject);
            _slots.Clear();
            _grabbable.Clear();
        }

        public Vector3 SlotPosition(int i) => _slots[i].position;
        public bool IsGrabbable(int i) => i >= 0 && i < _grabbable.Count && _grabbable[i];

        /// <summary>Emplacement le plus proche de la paume à portée (−1 si aucun), attrapable ou non.</summary>
        public int Nearest(Vector3 palm)
        {
            int best = -1;
            float bestD = SlotReach;
            for (int i = 0; i < _slots.Count; i++)
            {
                float d = Vector3.Distance(_slots[i].position, palm);
                if (d <= bestD) { best = i; bestD = d; }
            }
            return best;
        }

        /// <summary>Se ferme si le joueur s'est éloigné.</summary>
        public void AutoClose(Vector3 head)
        {
            if (IsOpen && Vector3.Distance(head, _openHead) > AutoCloseDistance) Close();
        }
    }
}
