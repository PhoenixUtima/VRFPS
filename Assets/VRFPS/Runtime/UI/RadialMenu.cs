using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    public enum RadialSound { Open, Close, Hover, Select, Denied }

    /// <summary>
    /// Petit menu en rond holographique, au-dessus de la main gauche et tourné vers la tête.
    /// S'ouvre et se ferme avec une animation (ressort, apparition des cases en cascade).
    /// On choisit au joystick gauche : pousser vers une case, relâcher pour valider (voir <see cref="RadialSelection"/>).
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

        /// <summary>Un menu est ouvert (le joystick gauche ne sert plus au déplacement).</summary>
        public static bool AnyOpen => s_OpenCount > 0;
        static int s_OpenCount;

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
        int _confirmed = -1;
        bool _open;

        /// <summary>Accepte les entrées (faux dès que la fermeture commence).</summary>
        public bool IsOpen => _open;
        /// <summary>Visible (y compris pendant l'animation de fermeture).</summary>
        public bool IsVisible => gameObject.activeSelf;
        public int Count => _slots.Count;
        public int Highlighted => _selection?.Highlighted ?? -1;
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

        public void Open(Transform anchor, Transform head, IReadOnlyList<Item> items)
        {
            Clear();
            _anchor = anchor;
            _head = head;
            _selection = new RadialSelection(items.Count);
            _content = new GameObject("Content").transform;
            _content.SetParent(transform, false);

            _back = Disc("Back", _content, (Radius + SlotSize * 0.75f) * 2f, new Color(0.2f, 0.7f, 1f, 0.35f), 0.08f).transform;
            _back.localPosition = new Vector3(0f, 0f, 0.004f);

            _center = Text("Center", _content, Vector3.zero, 0.14f, new Color(0.75f, 0.97f, 1f));
            _center.rectTransform.sizeDelta = new Vector2(Radius * 1.3f, 0.05f);

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                _selection.SetEnabled(i, it.Enabled);
                var s = new SlotView { Item = it };
                s.Root = new GameObject("Slot " + it.Label).transform;
                s.Root.SetParent(_content, false);
                s.Disc = Disc("Disc", s.Root, SlotSize, Cyan, 0.2f);
                if (it.Icon) s.Icon = MakeIcon(it.Icon, s.Root);
                s.Label = Text("Label", s.Root, new Vector3(0f, -SlotSize * 0.62f, -0.001f), 0.075f, Color.white);
                s.Label.text = it.Label;
                _slots.Add(s);
            }

            _confirmed = -1;
            _anim = 0f;
            _target = 1f;
            if (!_open) s_OpenCount++;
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
            s_OpenCount = Mathf.Max(0, s_OpenCount - 1);
            _target = 0f;
            AnySound?.Invoke(this, RadialSound.Close);
        }

        /// <summary>Joystick gauche : surligne, valide ou refuse. Renvoie l'évènement (validation à traiter par l'appelant).</summary>
        public RadialEvent Step(Vector2 stick)
        {
            if (!_open || _selection == null) return RadialEvent.None;
            var e = _selection.Step(stick);
            switch (e.Kind)
            {
                case RadialEventKind.Hover: AnySound?.Invoke(this, RadialSound.Hover); break;
                case RadialEventKind.Confirm: _confirmed = e.Index; AnySound?.Invoke(this, RadialSound.Select); break;
                case RadialEventKind.Denied: AnySound?.Invoke(this, RadialSound.Denied); break;
            }
            return e;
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
            if (!_anchor || !_head) return;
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
                s.Root.localPosition = new Vector3(dir.x, dir.y, 0f) * (Radius * out_);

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
        static Transform MakeIcon(GameObject prefab, Transform parent)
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
                    float s = IconSize / size;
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
            if (_open) s_OpenCount = Mathf.Max(0, s_OpenCount - 1);
            _open = false;
        }
    }
}
