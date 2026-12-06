using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    public enum RadialSound { Open, Close, Hover, Select, Denied }

    /// <summary>
    /// Menu en rond holographique, ouvert et fermé avec une animation (ressort, cases en cascade). Deux usages :
    /// - au joystick (<see cref="Open"/>) : petit, au-dessus de la main gauche, on pousse vers une case puis on relâche
    ///   (voir <see cref="RadialSelection"/>) ;
    /// - à la main (<see cref="OpenAt"/>) : fixe dans le monde, la case survolée par une main est indiquée par l'appelant
    ///   (<see cref="SetHover"/>), qui gère aussi la prise.
    /// </summary>
    public class RadialMenu : MonoBehaviour
    {
        public const float Radius = 0.085f;
        public const float SlotSize = 0.062f;
        public const float IconSize = 0.05f;
        public const float HeightAboveHand = 0.13f;
        public const float OpenSeconds = 0.2f;
        public const float CloseSeconds = 0.13f;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        static readonly Color Cyan = new Color(0.25f, 0.85f, 1f, 0.6f);
        static readonly Color Amber = new Color(1f, 0.7f, 0.25f, 0.7f);
        static readonly Color Grey = new Color(0.5f, 0.55f, 0.6f, 0.3f);

        public struct Item
        {
            public string Label;
            public string Detail;
            public GameObject Icon;
            public bool Enabled;
            /// <summary>Objet actuellement en main / monté : liseré ambre.</summary>
            public bool Current;
        }

        /// <summary>Un menu au joystick est ouvert (le joystick gauche ne sert plus au déplacement).</summary>
        public static bool StickMenuOpen => s_StickOpen > 0;
        static int s_StickOpen;

        /// <summary>Pour les sons de l'interface.</summary>
        public static event Action<RadialMenu, RadialSound> AnySound;

        class SlotView
        {
            public Transform Root;
            public Renderer Disc;
            public Transform Icon;
            public TextMeshPro Label;
            public Item Item;
            public float Highlight;
        }

        readonly List<SlotView> _slots = new List<SlotView>();
        MaterialPropertyBlock _block;
        Material _material;
        Transform _anchor, _head, _content, _back;
        TextMeshPro _center;
        RadialSelection _selection;
        float _anim, _target;
        int _confirmed = -1, _hover = -1;
        bool _open, _stick, _fixed;
        float _radius = Radius, _slotSize = SlotSize, _iconSize = IconSize;

        /// <summary>Accepte les entrées (faux dès que la fermeture commence).</summary>
        public bool IsOpen => _open;
        /// <summary>Visible (y compris pendant l'animation de fermeture).</summary>
        public bool IsVisible => gameObject.activeSelf;
        public int Count => _slots.Count;
        public int Highlighted => _stick ? _selection?.Highlighted ?? -1 : _hover;
        public float Openness => _anim;

        public static RadialMenu Create(string name, Material material)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var m = go.AddComponent<RadialMenu>();
            m._material = material ? material : FallbackMaterial();
            return m;
        }

        static Material FallbackMaterial()
        {
            var s = Shader.Find("VRFPS/HoloDisc");
            return s ? new Material(s) : null;
        }

        /// <summary>Direction du joystick qui désigne la case i (pour les tests et les icônes).</summary>
        public static Vector2 StickToward(int index, int count)
        {
            float a = index * 360f / count * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        /// <summary>Menu au joystick, petit, qui suit la main gauche.</summary>
        public void Open(Transform anchor, Transform head, IReadOnlyList<Item> items)
        {
            _anchor = anchor;
            _fixed = false;
            Build(head, items, true, Radius, SlotSize, IconSize);
        }

        /// <summary>Menu à attraper à la main, fixe dans le monde à la pose donnée (avant = du joueur vers le menu).</summary>
        public void OpenAt(Pose pose, Transform head, IReadOnlyList<Item> items, float radius, float slotSize, float iconSize)
        {
            _anchor = null;
            _fixed = true;
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Build(head, items, false, radius, slotSize, iconSize);
        }

        void Build(Transform head, IReadOnlyList<Item> items, bool stick, float radius, float slotSize, float iconSize)
        {
            Clear();
            _head = head;
            _radius = radius; _slotSize = slotSize; _iconSize = iconSize;
            _hover = -1;
            _selection = new RadialSelection(items.Count);
            _content = new GameObject("Content").transform;
            _content.SetParent(transform, false);

            _back = Disc("Back", _content, (_radius + _slotSize * 0.75f) * 2f, new Color(0.2f, 0.7f, 1f, 0.35f), 0.08f).transform;
            _back.localPosition = new Vector3(0f, 0f, 0.004f);

            float textScale = _slotSize / SlotSize;
            _center = Text("Center", _content, Vector3.zero, 0.14f * textScale, new Color(0.75f, 0.97f, 1f));
            _center.rectTransform.sizeDelta = new Vector2(_radius * 1.3f, 0.05f * textScale);

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                _selection.SetEnabled(i, it.Enabled);
                var s = new SlotView { Item = it };
                s.Root = new GameObject("Slot " + it.Label).transform;
                s.Root.SetParent(_content, false);
                s.Disc = Disc("Disc", s.Root, _slotSize, Cyan, 0.2f);
                if (it.Icon) s.Icon = MakeIcon(it.Icon, s.Root, _iconSize);
                s.Label = Text("Label", s.Root, new Vector3(0f, -_slotSize * 0.62f, -0.001f), 0.075f * textScale, Color.white);
                s.Label.rectTransform.sizeDelta = new Vector2(_slotSize * 1.6f, 0.03f * textScale);
                s.Label.text = it.Label;
                _slots.Add(s);
            }

            _confirmed = -1;
            _anim = 0f;
            _target = 1f;
            if (_open && _stick) s_StickOpen = Mathf.Max(0, s_StickOpen - 1);
            _stick = stick;
            if (_stick) s_StickOpen++;
            _open = true;
            gameObject.SetActive(true);
            Follow(true);
            UpdateVisuals(0f);
            AnySound?.Invoke(this, RadialSound.Open);
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            if (_stick) s_StickOpen = Mathf.Max(0, s_StickOpen - 1);
            _target = 0f;
            AnySound?.Invoke(this, RadialSound.Close);
        }

        /// <summary>Joystick gauche : surligne, valide ou refuse. Renvoie l'évènement (validation à traiter par l'appelant).</summary>
        public RadialEvent Step(Vector2 stick)
        {
            if (!_open || !_stick || _selection == null) return RadialEvent.None;
            var e = _selection.Step(stick);
            switch (e.Kind)
            {
                case RadialEventKind.Hover: AnySound?.Invoke(this, RadialSound.Hover); break;
                case RadialEventKind.Confirm: _confirmed = e.Index; AnySound?.Invoke(this, RadialSound.Select); break;
                case RadialEventKind.Denied: AnySound?.Invoke(this, RadialSound.Denied); break;
            }
            return e;
        }

        /// <summary>Menu à la main : case survolée (−1 : aucune).</summary>
        public void SetHover(int index)
        {
            if (!_open || _stick || index == _hover) return;
            _hover = index;
            if (index >= 0) AnySound?.Invoke(this, RadialSound.Hover);
        }

        /// <summary>Menu à la main : la case a été prise (éclat), à fermer ensuite par l'appelant.</summary>
        public void Flash(int index)
        {
            _confirmed = index;
            AnySound?.Invoke(this, RadialSound.Select);
        }

        public void Deny() => AnySound?.Invoke(this, RadialSound.Denied);

        /// <summary>Position monde de la case i, menu entièrement ouvert.</summary>
        public Vector3 SlotPosition(int index)
        {
            var d = StickToward(index, _slots.Count);
            return transform.TransformPoint(new Vector3(d.x, d.y, 0f) * _radius);
        }

        /// <summary>Case la plus proche du point, à portée (−1 sinon).</summary>
        public int Nearest(Vector3 point, float reach)
        {
            int best = -1;
            float bestD = reach;
            for (int i = 0; i < _slots.Count; i++)
            {
                float d = Vector3.Distance(SlotPosition(i), point);
                if (d <= bestD) { best = i; bestD = d; }
            }
            return best;
        }

        void Update()
        {
            float speed = _target > _anim ? 1f / OpenSeconds : 1f / CloseSeconds;
            _anim = Mathf.MoveTowards(_anim, _target, speed * Time.deltaTime);
            Follow(false);
            UpdateVisuals(Time.deltaTime);
            if (_anim <= 0f && _target <= 0f)
            {
                Clear();
                gameObject.SetActive(false);
            }
        }

        void Follow(bool snap)
        {
            if (_fixed || !_anchor || !_head) return;
            var goal = _anchor.position + Vector3.up * HeightAboveHand;
            transform.position = snap ? goal : Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-Time.deltaTime / 0.06f));
            var face = transform.position - _head.position;
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face, Vector3.up);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            t = Mathf.Clamp01(t);
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        void UpdateVisuals(float dt)
        {
            if (!_content) return;
            bool opening = _target > 0f;
            float k = opening ? EaseOutBack(_anim) : Mathf.SmoothStep(0f, 1f, _anim);
            _content.localScale = Vector3.one * Mathf.Max(0.001f, k);
            _content.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * -25f);
            if (_back) _back.localRotation = Quaternion.Euler(0f, 0f, Time.time * 8f);

            _block ??= new MaterialPropertyBlock();
            int hi = Highlighted;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                // Cascade : chaque case sort du centre un peu après la précédente.
                float t = Mathf.Clamp01(_anim * 1.35f - i * 0.07f);
                float out_ = opening ? EaseOutBack(t) : t;
                var dir = StickToward(i, _slots.Count);
                s.Root.localPosition = new Vector3(dir.x, dir.y, 0f) * (_radius * out_);

                bool lit = i == hi || i == _confirmed;
                s.Highlight = Mathf.MoveTowards(s.Highlight, lit ? 1f : 0f, dt / 0.08f);
                float pulse = i == _confirmed ? 1f + 0.15f * Mathf.Sin(Time.time * 40f) : 1f;
                s.Root.localScale = Vector3.one * Mathf.Max(0.001f, t * (1f + 0.28f * s.Highlight) * pulse);

                var c = !s.Item.Enabled ? Grey : s.Item.Current ? Amber : Cyan;
                c = Color.Lerp(c, new Color(0.7f, 1f, 1f, 0.95f), s.Highlight * (s.Item.Enabled ? 1f : 0.3f));
                _block.SetColor(ColorId, c);
                _block.SetFloat(FillId, 0.18f + 0.25f * s.Highlight);
                s.Disc.SetPropertyBlock(_block);
                s.Label.color = s.Item.Enabled ? Color.Lerp(new Color(0.65f, 0.95f, 1f), Color.white, s.Highlight) : new Color(0.55f, 0.58f, 0.6f);
                if (s.Icon) s.Icon.localRotation = Quaternion.Euler(-15f, 90f + (lit ? Time.time * 90f : 0f), 0f);
            }

            if (_center)
            {
                var shown = hi >= 0 ? _slots[hi].Item : default;
                _center.text = hi >= 0 ? $"<b>{shown.Label}</b>\n<size=75%>{shown.Detail}</size>" : "";
            }
        }

        Renderer Disc(string name, Transform parent, float size, Color color, float fill)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size, size, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var b = new MaterialPropertyBlock();
            b.SetColor(ColorId, color);
            b.SetFloat(FillId, fill);
            r.SetPropertyBlock(b);
            return r;
        }

        static TextMeshPro Text(string name, Transform parent, Vector3 pos, float size, Color color)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = pos;
            t.rectTransform.sizeDelta = new Vector2(SlotSize * 1.6f, 0.03f);
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>Icône : modèle réduit centré sur un pivot (le pivot tourne pour la case surlignée).</summary>
        static Transform MakeIcon(GameObject prefab, Transform parent, float iconSize)
        {
            var pivot = new GameObject("Icon").transform;
            pivot.SetParent(parent, false);
            var icon = Instantiate(prefab, pivot, false);
            foreach (var c in icon.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var b in icon.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
            foreach (var r in icon.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            icon.SetActive(true);
            icon.transform.localPosition = Vector3.zero;
            icon.transform.localRotation = Quaternion.identity;
            icon.transform.localScale = Vector3.one;
            var rs = icon.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var local = pivot.InverseTransformVector(b.size);
                float size = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
                if (size > 1e-5f)
                {
                    float s = iconSize / size;
                    var center = pivot.InverseTransformPoint(b.center);
                    icon.transform.localScale = Vector3.one * s;
                    icon.transform.localPosition = -center * s;
                }
            }
            return pivot;
        }

        void Clear()
        {
            if (_content) Destroy(_content.gameObject);
            _content = null;
            _slots.Clear();
            _center = null;
            _back = null;
        }

        void OnDestroy()
        {
            if (_open && _stick) s_StickOpen = Mathf.Max(0, s_StickOpen - 1);
            _open = false;
        }
    }
}
