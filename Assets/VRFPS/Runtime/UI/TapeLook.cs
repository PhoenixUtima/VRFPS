using TMPro;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Image de caméscope du menu de la partie : écriture à chasse fixe, franges rouge et bleu, petits dessins faits ici.</summary>
    public static class TapeLook
    {
        /// <summary>Police libre Inconsolata (licence OFL, à côté du fichier).</summary>
        public const string FontPath = "VRFPS/Polices/Inconsolata-Bold";
        const string TypedPath = "VRFPS/Polices/CourierPrime-Bold", TypedLightPath = "VRFPS/Polices/CourierPrime-Regular", ScreenPath = "VRFPS/Polices/VT323-Regular", HandPath = "VRFPS/Polices/Kalam-Bold";
        public static readonly Color Red = new Color(0.85f, 0.14f, 0.11f), Blue = new Color(0.24f, 0.75f, 0.82f);

        static TMP_FontAsset s_font, s_typed, s_typedLight, s_screen, s_hand;
        static Texture2D s_arrow, s_disc, s_fade;

        public static TMP_FontAsset Font
        {
            get
            {
                return s_font ? s_font : s_font = Load(FontPath);
            }
        }

        /// <summary>Machine à écrire : police libre Courier Prime (licence OFL, à côté du fichier).</summary>
        public static TMP_FontAsset Typed => s_typed ? s_typed : s_typed = Load(TypedPath);
        public static TMP_FontAsset TypedLight => s_typedLight ? s_typedLight : s_typedLight = Load(TypedLightPath);

        /// <summary>Petits écrans du décor : police libre VT323 (licence OFL, à côté du fichier).</summary>
        public static TMP_FontAsset Screen => s_screen ? s_screen : s_screen = Load(ScreenPath);

        /// <summary>Écrit à la main : police libre Kalam (licence OFL, à côté du fichier).</summary>
        public static TMP_FontAsset Hand => s_hand ? s_hand : s_hand = Load(HandPath);

        static TMP_FontAsset Load(string path)
        {
            var source = Resources.Load<Font>(path);
            var font = source ? TMP_FontAsset.CreateFontAsset(source) : null;
            if (font) font.hideFlags = HideFlags.DontSave;
            return font;
        }

        delegate float Shade(float x, float y);

        static Texture2D Draw(string name, int w, int h, Shade alpha)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h))));
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Bande qui se perd sur ses bords, derrière un message ; à détruire par celui qui la demande.</summary>
        public static Texture2D Band() => Draw("Bande", 128, 32, (x, y) => Mathf.Exp(-Mathf.Pow((x - 0.5f) * 2f / 0.66f, 4f) - Mathf.Pow((y - 0.5f) * 2f / 0.68f, 6f)));

        /// <summary>Triangle qui montre la droite ; disque ; dégradé qui s'efface vers la droite.</summary>
        public static Texture2D Arrow => s_arrow ? s_arrow : s_arrow = Draw("Triangle", 64, 64, (x, y) => (1f - x - 2f * Mathf.Abs(y - 0.5f)) * 40f);
        public static Texture2D Disc => s_disc ? s_disc : s_disc = Draw("Disque", 64, 64, (x, y) => (0.48f - new Vector2(x - 0.5f, y - 0.5f).magnitude) * 50f);
        public static Texture2D Fade => s_fade ? s_fade : s_fade = Draw("Dégradé", 64, 1, (x, y) => 1f - x);

        /// <summary>Lignes de l'image : une sur trois plus sombre, au pixel près ; à détruire par l'appelant.</summary>
        public static Texture2D Lines(int pixels)
        {
            var t = Draw("Lignes", 1, Mathf.Max(3, pixels), (x, y) => (int)(y * pixels) % 3 == 0 ? 1f : 0f);
            t.filterMode = FilterMode.Point;
            return t;
        }
    }

    /// <summary>Texte de caméscope : le vrai, et derrière lui ses deux franges. Il se tord un instant quand il grésille ; sa place ne bouge pas.</summary>
    public sealed class TapeText
    {
        const float Fringe = 0.00045f;
        public readonly TextMeshPro Main;
        readonly TextMeshPro _red, _blue;
        bool _bent;

        public TapeText(string name, Transform parent, Vector2 at, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            _red = Make(name + " rouge", parent, at, size, fontSize, align, 0.0006f);
            _blue = Make(name + " bleu", parent, at, size, fontSize, align, 0.0006f);
            Main = Make(name, parent, at, size, fontSize, align, 0f);
            Bend(0f, 0, 0f);
        }

        /// <summary>Franges d'un texte qui existe déjà, gardé tel quel ; <see cref="Follow"/> avant de le faire grésiller.</summary>
        public TapeText(TextMeshPro main)
        {
            Main = main;
            _red = Copy(main, " rouge");
            _blue = Copy(main, " bleu");
        }

        static TextMeshPro Copy(TextMeshPro main, string name)
        {
            var t = new GameObject(main.name + name).AddComponent<TextMeshPro>();
            t.transform.SetParent(main.transform.parent, false);
            t.enabled = false;
            return t;
        }

        public void Follow()
        {
            foreach (var t in new[] { _red, _blue })
            {
                t.text = Main.text;
                t.font = Main.font;
                t.fontSize = Main.fontSize;
                t.fontStyle = Main.fontStyle;
                t.characterSpacing = Main.characterSpacing;
                t.alignment = Main.alignment;
                t.textWrappingMode = Main.textWrappingMode;
                t.overflowMode = Main.overflowMode;
                t.rectTransform.sizeDelta = Main.rectTransform.sizeDelta;
                t.transform.localPosition = Main.transform.localPosition;
            }
        }

        static TextMeshPro Make(string name, Transform parent, Vector2 at, Vector2 size, float fontSize, TextAlignmentOptions align, float back)
        {
            var t = PanelKit.Text(name, parent, at, size, fontSize, align);
            if (TapeLook.Font) t.font = TapeLook.Font;
            t.characterSpacing = 6f;
            t.transform.localPosition += new Vector3(0f, 0f, back);
            return t;
        }

        public void Write(string text)
        {
            if (Main.text == text) return;
            Main.text = _red.text = _blue.text = text;
        }

        /// <summary>Couleur du texte ; <paramref name="fringes"/> : force des franges au repos, 0 à 1.</summary>
        public void Paint(Color c, float fringes)
        {
            Main.color = c;
            float light = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            _red.color = Faint(TapeLook.Red * light, 0.5f * fringes * c.a);
            _blue.color = Faint(TapeLook.Blue * light, 0.4f * fringes * c.a);
            _red.enabled = _blue.enabled = fringes > 0f;
        }

        static Color Faint(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Grésille : franges écartées, haut et bas des lettres décalés. <paramref name="power"/> 0 : droit.</summary>
        public void Bend(float power, int step, float scale)
        {
            float wide = Fringe + power * 0.0016f * scale;
            var at = Main.transform.localPosition;
            _red.transform.localPosition = new Vector3(at.x - wide, at.y, at.z + 0.0006f);
            _blue.transform.localPosition = new Vector3(at.x + wide, at.y, at.z + 0.0006f);
            if (power <= 0f && !_bent) return;
            _bent = power > 0f;
            foreach (var t in new[] { Main, _red, _blue })
            {
                if (!t.isActiveAndEnabled) continue;
                t.ForceMeshUpdate();
                if (!_bent) continue;
                var info = t.textInfo;
                for (int i = 0; i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    var v = info.meshInfo[c.materialReferenceIndex].vertices;
                    float low = Noise(step * 7) * 0.0030f * power * scale, high = Noise(step * 7 + 3) * 0.0030f * power * scale;
                    v[c.vertexIndex].x += low;
                    v[c.vertexIndex + 3].x += low;
                    v[c.vertexIndex + 1].x += high;
                    v[c.vertexIndex + 2].x += high;
                }
                t.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            }
        }

        static float Noise(int n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f + 4.1f) * 43758.547f, 2f) - 1f;
    }
}
