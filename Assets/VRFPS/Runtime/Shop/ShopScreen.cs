using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.UI;

namespace VRFPS.Shop
{
    /// <summary>Écran du magasin : textes et boutons remis à jour ensemble. Se vise comme les autres écrans : rayon au casque, regard au clavier, doigt au téléphone.</summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        sealed class Item { public ScreenButton Button; public TextMeshPro Text; public Renderer Face; public Func<string> Label; public Func<bool> On; public Func<Color> Paint; }

        readonly List<Item> _items = new List<Item>();
        readonly List<(TextMeshPro text, Func<string> say)> _words = new List<(TextMeshPro, Func<string>)>();
        readonly List<(string label, ScreenButton button)> _zones = new List<(string, ScreenButton)>();
        readonly List<Material> _owned = new List<Material>();
        Material _panel;

        /// <summary>Après chaque remise à jour : ce qui se dessine autrement qu'avec des textes.</summary>
        public Action Refreshed;

        /// <summary>Écran sans fond ni panneau : seulement ce qui se touche.</summary>
        public static ShopScreen Bare(GameObject frame, Vector2 size)
        {
            frame.AddComponent<PointerScreen>().Size = size;
            return frame.AddComponent<ShopScreen>();
        }

        /// <summary>Place qui se touche, sans rien dessiner.</summary>
        public ScreenButton Zone(Vector3 at, Vector2 size, string label, Action press)
        {
            var root = new GameObject(label).transform;
            root.SetParent(transform, false);
            root.localPosition = at;
            var b = root.gameObject.AddComponent<ScreenButton>();
            b.Size = size;
            b.Pressed = () => { press(); Refresh(); };
            _zones.Add((label, b));
            return b;
        }

        /// <summary>Enlève une place posée par <see cref="Zone"/>.</summary>
        public void Drop(ScreenButton b)
        {
            _zones.RemoveAll(z => z.button == b);
            if (b) Destroy(b.gameObject);
        }

        /// <summary>Matière à détruire avec l'écran.</summary>
        public void Own(Material m) => _owned.Add(m);

        public static ShopScreen On(GameObject frame, Vector2 size, Material panel)
        {
            var s = frame.AddComponent<ShopScreen>();
            s._panel = panel;
            frame.AddComponent<PointerScreen>().Size = size;
            var back = PanelKit.Quad("Fond", frame.transform, Vector2.zero, size, 0.004f, panel);
            var m = back.sharedMaterial;
            s._owned.Add(m);
            m.SetColor(PanelKit.ColorId, new Color(PanelKit.Back.r, PanelKit.Back.g, PanelKit.Back.b, 1f));
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            m.renderQueue = m.shader.renderQueue - 5;
            return s;
        }

        public void Words(Vector2 at, Vector2 size, float font, Func<string> say, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal)
        {
            var t = PanelKit.Text("Texte", transform, at, size, font, align);
            t.transform.localPosition = new Vector3(at.x, at.y, -0.008f);
            t.color = color;
            t.fontStyle = style;
            t.enableAutoSizing = true;
            t.fontSizeMax = font;
            t.fontSizeMin = font * 0.6f;
            _words.Add((t, say));
        }

        /// <param name="paint">Couleur de la case elle-même (échantillon) ; null : bouton ordinaire.</param>
        public void Add(Vector2 at, Vector2 size, float font, Func<string> label, Func<bool> on, Action press, Func<Color> paint = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var root = new GameObject("Bouton").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(at.x, at.y, -0.002f);
            var b = root.gameObject.AddComponent<ScreenButton>();
            b.Size = size;
            b.Pressed = () => { press(); Refresh(); };
            var face = PanelKit.Quad("Face", root, Vector2.zero, size, 0f, _panel);
            face.sharedMaterial.SetFloat(PanelKit.AspectId, size.x / size.y);
            _owned.Add(face.sharedMaterial);
            b.Face = face;
            var t = PanelKit.Text("Texte", root, Vector2.zero, size - new Vector2(0.03f, 0f), font, align);
            t.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            t.richText = true;
            _items.Add(new Item { Button = b, Text = t, Face = face, Label = label, On = on, Paint = paint });
        }

        public void Refresh()
        {
            foreach (var (text, say) in _words) { var s = say(); if (text.text != s) text.text = s; }
            foreach (var i in _items)
            {
                var s = i.Label();
                if (i.Text.text != s) i.Text.text = s;
                bool on = i.On();
                i.Face.material.SetColor(PanelKit.ColorId, i.Paint != null ? i.Paint() : on ? PanelKit.Selected : PanelKit.ButtonOn);
                if (i.Paint != null) i.Text.color = i.Paint().grayscale > 0.32f ? Color.black : Color.white;
            }
            Refreshed?.Invoke();
        }

        /// <summary>Appuie sur le premier bouton dont le texte commence ainsi (essais).</summary>
        public bool Press(string label)
        {
            foreach (var i in _items) if (i.Label().StartsWith(label)) { i.Button.Pressed(); return true; }
            foreach (var (name, b) in _zones) if (b.gameObject.activeSelf && name.StartsWith(label)) { b.Pressed(); return true; }
            return false;
        }

        void OnDestroy()
        {
            foreach (var i in _items) if (i.Face) Destroy(i.Face.material);
            foreach (var m in _owned) if (m) Destroy(m);
        }
    }
}
