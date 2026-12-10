using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Range;
using VRFPS.Session;

namespace VRFPS.UI
{
    /// <summary>
    /// Tablette du menu ≡ : écran plat construit par code (quads + TextMeshPro), fixe dans le monde, touché au doigt.
    /// Repère local : x à droite, y en haut, écran dans le plan z = 0, joueur du côté −z (avant = du joueur vers l'écran).
    /// L'étape 7 réutilise <see cref="TryPressAt"/> pour le laser et les tablettes de poste.
    /// </summary>
    public class MenuTablet : MonoBehaviour
    {
        public const float Width = 0.36f, Height = 0.24f;
        const int MaxRows = 7;
        const float RowTop = 0.058f, RowStep = 0.025f, TabY = 0.095f, HintY = -0.110f;
        /// <summary>Bouton « Recalibrer la taille » à droite de la ligne de consigne (page Joueur, sous la 7e ligne sans la toucher), consigne réduite à gauche.</summary>
        const float RecalX = 0.104f, RecalY = -0.111f, RecalWidth = 0.132f, HintRecalX = -0.07f, HintRecalWidth = 0.20f;
        const float HoverDistance = 0.03f;
        /// <summary>Sur un écran : part de sa hauteur occupée, et décalage devant sa surface (m).</summary>
        const float DockFill = 0.96f, DockOffset = 0.006f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int GlowId = Shader.PropertyToID("_EdgeGlow");
        static readonly int EdgeId = Shader.PropertyToID("_Edge");
        /// <summary>Part de la luminosité gardée en nuit noire (comme les textes du stand).</summary>
        const float NightScale = 0.4f;
        static readonly Color Back = new Color(0.05f, 0.09f, 0.13f, 0.88f);
        static readonly Color ButtonOn = new Color(0.12f, 0.32f, 0.45f, 0.95f);
        static readonly Color ButtonOff = new Color(0.16f, 0.17f, 0.18f, 0.7f);
        static readonly Color TabSelected = new Color(0.2f, 0.55f, 0.75f, 0.95f);
        static readonly Color TextOn = new Color(0.9f, 0.96f, 1f);
        static readonly Color TextOff = new Color(0.5f, 0.53f, 0.56f);

        /// <summary>Pages, lignes et boutons ; <see cref="TabletMenuModel.CanEdit"/> réglé par le propriétaire.</summary>
        public TabletMenuModel Model { get; private set; } = new TabletMenuModel(false);
        /// <summary>Valeurs affichées (réglages de la partie, avec les réglages personnels du joueur).</summary>
        public Func<SessionValues> Values = () => SessionSettings.CurrentValues;
        /// <summary>Réglage personnel demandé (main forte) : à appliquer au joueur local.</summary>
        public event Action<SettingId, int> PersonalChanged;
        /// <summary>Partie en créatif (page « Armes »).</summary>
        public Func<bool> Creative = () => false;
        /// <summary>Ses armes au sol, lues à chaque rafraîchissement (lignes de la page « Armes »).</summary>
        public Func<IReadOnlyList<RecallRow>> Weapons = () => Array.Empty<RecallRow>();
        /// <summary>« Rappel » touché sur une ligne utilisable de la page « Armes » (rang de la ligne).</summary>
        public event Action<int> RecallPressed;
        /// <summary>« Recalibrer la taille » touché (page Joueur) : vrai si la taille a été remesurée.</summary>
        public Func<bool> RecalibratePressed;
        /// <summary>Page « Armes » : distances relues à ce rythme (s).</summary>
        const float WeaponsRefresh = 0.25f;

        public bool IsOpen => gameObject.activeSelf;
        public string HintText => _hint ? _hint.text : "";

        struct Hit
        {
            public TabletButton Button;
            public Vector2 Center, Size;
            public Renderer Quad;
            public TextMeshPro Text;
        }

        readonly List<Hit> _hits = new List<Hit>();
        readonly List<Material> _owned = new List<Material>();
        readonly TextMeshPro[] _labels = new TextMeshPro[MaxRows], _values = new TextMeshPro[MaxRows];
        readonly GameObject[] _rowRoots = new GameObject[MaxRows];
        TextMeshPro _hint;
        Material _material;
        SessionValues _shown;
        float _shownDarkness = -1f;
        bool _shownCanEdit, _shownCreative, _built;
        float _nextWeapons;
        MenuPage _shownPage;
        int _hover = -1;
        Renderer _back;

        public static MenuTablet Create(string name, Material material = null)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var t = go.AddComponent<MenuTablet>();
            t._material = material ? material : FallbackMaterial();
            return t;
        }

        static Material FallbackMaterial()
        {
            var s = Shader.Find("VRFPS/Panel");
            return s ? new Material(s) : null;
        }

        /// <summary>Écran où la tablette est affichée à la place de son contenu (écran des scores), ou null si elle flotte.</summary>
        public PointerScreen DockedOn { get; private set; }
        /// <summary>Point visé au laser sur la tablette (affichée sur un écran), ou null : son bouton s'éclaire.</summary>
        public Vector3? LaserPoint;

        public void OpenAt(Pose pose)
        {
            if (!_built) Build();
            Undock();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Model.ResetClose();
            gameObject.SetActive(true);
            Refresh();
        }

        /// <summary>Affiche la tablette sur cet écran, à sa place, agrandie à sa hauteur ; on la vise au canon.</summary>
        public void DockOn(PointerScreen screen)
        {
            if (!_built) Build();
            Undock();
            transform.SetParent(screen.transform, false);
            transform.localPosition = new Vector3(0f, 0f, -DockOffset);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * (Mathf.Min(screen.Size.x / Width, screen.Size.y / Height) * DockFill);
            DockedOn = screen;
            screen.ShowMenu(this);
            Model.ResetClose();
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
            LaserPoint = null;
            Undock();
        }

        void Undock()
        {
            if (!DockedOn) return;
            DockedOn.ShowMenu(null);
            DockedOn = null;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            var v = Values();
            float d = Shader.GetGlobalFloat(TimeOfDay.DarknessId);
            bool weapons = Model.Page == MenuPage.Armes && Time.unscaledTime >= _nextWeapons;
            if (v != _shown || Model.CanEdit != _shownCanEdit || Model.Page != _shownPage || d != _shownDarkness
                || Creative() != _shownCreative || weapons) Refresh();
        }

        /// <summary>Bouton sous ce point (projeté sur l'écran) ; <paramref name="depth"/> : distance signée au plan, positive côté joueur.</summary>
        public bool TryHit(Vector3 world, out TabletButton b, out float depth)
        {
            b = default;
            var local = transform.InverseTransformPoint(world);
            depth = -local.z;
            if (!IsOpen) return false;
            int i = IndexAt(local);
            if (i < 0) return false;
            b = _hits[i].Button;
            return true;
        }

        int IndexAt(Vector3 local)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                var h = _hits[i];
                if (!h.Quad.gameObject.activeInHierarchy) continue;
                if (Mathf.Abs(local.x - h.Center.x) <= h.Size.x * 0.5f && Mathf.Abs(local.y - h.Center.y) <= h.Size.y * 0.5f) return i;
            }
            return -1;
        }

        /// <summary>Centre d'un bouton dans le monde (tests, visée de l'étape 7).</summary>
        public Vector3 ButtonCenter(TabletButton b)
        {
            if (!_built) Build();
            foreach (var h in _hits)
                if (h.Button.Kind == b.Kind && h.Button.Index == b.Index) return transform.TransformPoint(h.Center);
            return transform.position;
        }

        /// <summary>Appuie sur le bouton sous ce point : clic (ou refus si la ligne est grisée), demande, écran rafraîchi.</summary>
        public bool TryPressAt(Vector3 world)
        {
            if (IsOpen) Refresh(); // armes au sol et mode à jour avant de viser un bouton
            if (!TryHit(world, out var b, out _)) return false;
            var v = Values();
            if (b.Kind == TabletButtonKind.Recall)
            {
                bool ok = Model.RecallEnabled(b.Index);
                Sfx.Play2D(ok ? SoundId.MenuSelect : SoundId.MenuDenied);
                if (ok) RecallPressed?.Invoke(b.Index);
                Refresh();
                return true;
            }
            if (b.Kind == TabletButtonKind.Recalibrate)
            {
                bool done = Model.RecalibrateShown && RecalibratePressed != null && RecalibratePressed();
                Sfx.Play2D(done ? SoundId.MenuSelect : SoundId.MenuDenied);
                Refresh();
                return true;
            }
            bool request = Model.Press(b, v, out var id, out var value);
            bool row = b.Kind == TabletButtonKind.Minus || b.Kind == TabletButtonKind.Plus;
            Sfx.Play2D(row && !request ? SoundId.MenuDenied : SoundId.MenuSelect);
            if (request)
            {
                if (SessionRules.IsPersonal(id)) PersonalChanged?.Invoke(id, value);
                else if (SessionSettings.Current) SessionSettings.Current.Request(id, value);
            }
            Refresh();
            return true;
        }

        /// <summary>Surligne le bord du bouton le plus proche d'un doigt (moins de 3 cm de l'écran).</summary>
        public void Hover(Vector3? fingerA, Vector3? fingerB)
        {
            int best = -1;
            for (int k = 0; k < 3; k++)
            {
                var f = k == 0 ? fingerA : k == 1 ? fingerB : LaserPoint;
                if (!f.HasValue) continue;
                var local = transform.InverseTransformPoint(f.Value);
                if (k < 2 && Mathf.Abs(local.z) > HoverDistance) continue;
                int i = IndexAt(local);
                if (i >= 0) best = i;
            }
            if (best == _hover) return;
            _hover = best;
            for (int i = 0; i < _hits.Count; i++) SetGlow(_hits[i].Quad, i == _hover ? 1f : 0.35f);
        }

        public string RowValueText(int row) => row >= 0 && row < MaxRows && _values[row] ? _values[row].text : "";

        void Refresh()
        {
            if (!_built) Build();
            var v = Values();
            _shown = v;
            _shownCanEdit = Model.CanEdit;
            Model.Creative = _shownCreative = Creative();
            Model.Weapons = Weapons() ?? Array.Empty<RecallRow>();
            _nextWeapons = Time.unscaledTime + WeaponsRefresh;
            var rows = Model.Rows(v); // revient à la première page si « Armes » a disparu
            _shownPage = Model.Page;
            bool armes = Model.Page == MenuPage.Armes;
            _shownDarkness = Shader.GetGlobalFloat(TimeOfDay.DarknessId);
            float k = SunMath.NightTint(_shownDarkness, NightScale);
            for (int i = 0; i < MaxRows; i++)
            {
                bool used = i < rows.Count;
                _rowRoots[i].SetActive(used);
                if (!used) continue;
                var r = rows[i];
                _labels[i].text = r.Hint.Length > 0 ? $"{r.Label}  <size=60%>({r.Hint})</size>" : r.Label;
                _values[i].text = r.Value;
                _labels[i].color = _values[i].color = Dim(r.Editable ? TextOn : TextOff, k);
            }
            foreach (var h in _hits)
            {
                bool shown = h.Button.Kind == TabletButtonKind.Tab ? Model.PageVisible((MenuPage)h.Button.Index)
                    : h.Button.Kind == TabletButtonKind.Recall ? armes
                    : h.Button.Kind == TabletButtonKind.Recalibrate ? Model.RecalibrateShown
                    : h.Button.Kind == TabletButtonKind.Close || !armes;
                h.Quad.gameObject.SetActive(shown);
                h.Text.gameObject.SetActive(shown);
                Color c;
                switch (h.Button.Kind)
                {
                    case TabletButtonKind.Tab: c = h.Button.Index == (int)Model.Page ? TabSelected : ButtonOn; break;
                    case TabletButtonKind.Close:
                    case TabletButtonKind.Recalibrate: c = ButtonOn; break;
                    case TabletButtonKind.Recall: c = Model.RecallEnabled(h.Button.Index) ? ButtonOn : ButtonOff; break;
                    default: c = h.Button.Index < rows.Count && rows[h.Button.Index].Editable ? ButtonOn : ButtonOff; break;
                }
                SetColor(h.Quad, Dim(c, k));
                h.Text.color = Dim(TextOn, k);
            }
            _hint.color = Dim(TextOn, k);
            SetColor(_back, Back);
            bool personal = Model.Page == MenuPage.Joueur || Model.Page == MenuPage.Equipement;
            // Page Joueur : la consigne laisse la droite au bouton « Recalibrer la taille ».
            bool recal = Model.RecalibrateShown;
            _hint.transform.localPosition = new Vector3(recal ? HintRecalX : 0f, HintY, -0.001f);
            _hint.rectTransform.sizeDelta = new Vector2(recal ? HintRecalWidth : Width - 0.02f, 0.022f);
            _hint.text = armes ? (rows.Count == 0 ? "Aucune de vos armes au sol"
                    : DockedOn ? "Plus de 10 m : visez « Rappel » et tirez" : "Plus de 10 m : touchez « Rappel »")
                : !(Model.CanEdit || personal) ? "Réglages : hôte seulement"
                : DockedOn ? "Visez + / − et tirez" : "Touchez + / − du bout du doigt";
        }

        void Build()
        {
            _built = true;
            var bg = Quad("Back", Vector2.zero, new Vector2(Width, Height), 0.002f);
            if (bg.sharedMaterial)
            {
                bg.sharedMaterial.SetFloat(EdgeId, 0.012f);
                // Toujours sous les boutons : le tri par distance dessinerait sinon les boutons excentrés avant le fond.
                bg.sharedMaterial.renderQueue = bg.sharedMaterial.shader.renderQueue - 5;
            }
            _back = bg;
            float tabW = 0.047f; // 6 onglets avant la croix (« Armes » en créatif seulement)
            for (int p = 0; p < TabletMenuModel.PageCount; p++)
            {
                var c = new Vector2(-0.152f + p * 0.051f, TabY);
                AddButton(new TabletButton(TabletButtonKind.Tab, p), c, new Vector2(tabW, 0.026f), TabletMenuModel.PageNames[p], 0.07f, transform);
            }
            AddButton(new TabletButton(TabletButtonKind.Close, 0), new Vector2(0.158f, TabY), new Vector2(0.03f, 0.026f), "X", 0.13f, transform);
            for (int i = 0; i < MaxRows; i++)
            {
                float y = RowTop - i * RowStep;
                var root = new GameObject("Row" + i);
                root.transform.SetParent(transform, false);
                _rowRoots[i] = root;
                _labels[i] = Text("Label", root.transform, new Vector2(-0.092f, y), new Vector2(0.16f, 0.024f), 0.11f, TextAlignmentOptions.Left);
                _values[i] = Text("Value", root.transform, new Vector2(0.046f, y), new Vector2(0.10f, 0.024f), 0.11f, TextAlignmentOptions.Center);
                AddButton(new TabletButton(TabletButtonKind.Minus, i), new Vector2(0.118f, y), new Vector2(0.032f, 0.022f), "-", 0.16f, root.transform);
                AddButton(new TabletButton(TabletButtonKind.Plus, i), new Vector2(0.158f, y), new Vector2(0.032f, 0.022f), "+", 0.16f, root.transform);
                AddButton(new TabletButton(TabletButtonKind.Recall, i), new Vector2(0.138f, y), new Vector2(0.072f, 0.022f), "Rappel", 0.1f, root.transform);
            }
            _hint = Text("Hint", transform, new Vector2(0f, HintY), new Vector2(Width - 0.02f, 0.022f), 0.09f, TextAlignmentOptions.Center);
            AddButton(new TabletButton(TabletButtonKind.Recalibrate, 0), new Vector2(RecalX, RecalY), new Vector2(RecalWidth, 0.016f),
                TabletMenuModel.RecalibrateLabel, 0.08f, transform);
        }

        void AddButton(TabletButton b, Vector2 center, Vector2 size, string label, float fontSize, Transform parent)
        {
            var q = Quad(b.Kind + "" + b.Index, center, size, 0f, parent);
            var t = Text("Text" + b.Kind + b.Index, parent, center, size, fontSize, TextAlignmentOptions.Center);
            t.text = label;
            _hits.Add(new Hit { Button = b, Center = center, Size = size, Quad = q, Text = t });
        }

        Renderer Quad(string name, Vector2 center, Vector2 size, float z, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); // captures de l'éditeur
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = new Vector3(center.x, center.y, z);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = go.GetComponent<Renderer>();
            if (_material)
            {
                r.sharedMaterial = new Material(_material); // un matériau par panneau : couleur et bord propres
                _owned.Add(r.sharedMaterial);
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static TextMeshPro Text(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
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

        static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        static void SetColor(Renderer r, Color c)
        {
            if (r.sharedMaterial) r.sharedMaterial.SetColor(ColorId, c);
        }

        static void SetGlow(Renderer r, float g)
        {
            if (r.sharedMaterial) r.sharedMaterial.SetFloat(GlowId, g);
        }

        void OnDestroy()
        {
            foreach (var m in _owned)
                if (m) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
            _owned.Clear();
        }
    }
}
