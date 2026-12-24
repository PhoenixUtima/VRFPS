using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>Ce que la manche ajoute au décor, sur chaque machine : drapeaux, zone, mur du cercle, repères au loin, couleurs d'équipe.</summary>
    public sealed class MatchScenery : MonoBehaviour
    {
        const float LabelDegrees = 1.5f, AllyDegrees = 0.7f, WallHeight = 70f;
        static readonly int ColorId = Shader.PropertyToID("_Color"), Rise = Shader.PropertyToID("_Rise"), Lines = Shader.PropertyToID("_Lines"),
            Test = Shader.PropertyToID("_Test"), Write = Shader.PropertyToID("_Write");

        public MatchDirector Director;

        sealed class FlagLook { public Transform Root; public Material Cloth; public TextMeshPro Label; }

        readonly List<FlagLook> _flags = new List<FlagLook>();
        readonly List<Transform> _allies = new List<Transform>();
        readonly List<Object> _owned = new List<Object>();
        Transform _root, _zone, _wall, _nextRing;
        Material _zoneLook, _ally, _pole;
        TextMeshPro _zoneLabel, _baseLabel, _circleLabel;
        Mesh _tube, _diamond, _cloth;
        Camera _eye;
        float _nextColors;

        void OnDestroy()
        {
            foreach (var o in _owned) Destroy(o);
            if (_root) Destroy(_root.gameObject);
        }

        // ---------- Fabrication ----------

        Material Glow(Color c, float rise, float lines, bool solid = false, bool through = false)
        {
            var m = new Material(Resources.Load<Shader>("MatchGlow"));
            m.SetColor(ColorId, c);
            m.SetFloat(Rise, rise);
            m.SetFloat(Lines, lines);
            m.SetFloat(Write, solid ? 1f : 0f);
            m.SetFloat(Test, through ? 8f : 4f);
            _owned.Add(m);
            return m;
        }

        Transform Part(string name, Mesh mesh, Material look, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Tube ouvert de rayon 1 et de hauteur 1.</summary>
        static Mesh Tube(int sides)
        {
            var v = new Vector3[(sides + 1) * 2];
            var uv = new Vector2[v.Length];
            var t = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                for (int k = 0; k < 2; k++)
                {
                    v[i * 2 + k] = new Vector3(Mathf.Cos(a), k, Mathf.Sin(a));
                    uv[i * 2 + k] = new Vector2((float)i / sides, k);
                }
                if (i == sides) break;
                int n = i * 6, p = i * 2;
                (t[n], t[n + 1], t[n + 2], t[n + 3], t[n + 4], t[n + 5]) = (p, p + 1, p + 2, p + 2, p + 1, p + 3);
            }
            var m = new Mesh { name = "Tube", vertices = v, uv = uv, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        static Mesh Flat(string name, params Vector3[] corners)
        {
            var m = new Mesh { name = name, vertices = corners, uv = new Vector2[corners.Length], triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            m.RecalculateBounds();
            return m;
        }

        void Prepare()
        {
            _root = new GameObject("Manche").transform;
            _owned.Add(_tube = Tube(96));
            _owned.Add(_diamond = Flat("Allié", new Vector3(0f, -0.5f), new Vector3(-0.35f, 0f), new Vector3(0f, 0.5f), new Vector3(0.35f, 0f)));
            _owned.Add(_cloth = Flat("Tissu", new Vector3(0f, 1.55f), new Vector3(0f, 2.3f), new Vector3(1.05f, 2.2f), new Vector3(1.05f, 1.62f)));
            _pole = Glow(new Color(0.5f, 0.5f, 0.52f), 0f, 0f, true);
            _ally = Glow(new Color(0.35f, 0.75f, 1f, 0.85f), 0f, 0f, through: true);
            _zoneLook = Glow(Color.white, 0.85f, 0f);
            _zone = Part("Zone", _tube, _zoneLook, _root);
            _wall = Part("Cercle", _tube, Glow(new Color(0.6f, 0.3f, 1f, 0.42f), 0.5f, 1f), _root);
            _nextRing = Part("Prochain cercle", _tube, Glow(new Color(1f, 1f, 1f, 0.7f), 1f, 0f), _root);
            _zoneLabel = Label();
            _baseLabel = Label();
            _circleLabel = Label();
        }

        TextMeshPro Label()
        {
            var t = new GameObject("Repère").AddComponent<TextMeshPro>();
            t.transform.SetParent(_root, false);
            var hud = PlayerAvatar.Local ? PlayerAvatar.Local.GetComponent<AimHud>() : null;
            if (hud && hud.OverlayMaterial) t.fontSharedMaterial = hud.OverlayMaterial;
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(12f, 2f);
            t.fontSize = 10f;
            t.fontStyle = FontStyles.Bold;
            MatchHud.Outline(t);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.gameObject.SetActive(false);
            return t;
        }

        FlagLook MakeFlag()
        {
            var f = new FlagLook { Root = new GameObject("Drapeau").transform, Cloth = Glow(Color.white, 0f, 0f, true), Label = Label() };
            f.Root.SetParent(_root, false);
            var pole = Part("Hampe", _tube, _pole, f.Root);
            pole.localScale = new Vector3(0.025f, 2.35f, 0.025f);
            Part("Tissu", _cloth, f.Cloth, f.Root);
            return f;
        }

        // ---------- Chaque image ----------

        void LateUpdate()
        {
            if (!MatchDirector.Active || !City.Playing || !PlayerAvatar.Local)
            {
                if (_root) _root.gameObject.SetActive(false);
                return;
            }
            if (!_root) Prepare();
            _root.gameObject.SetActive(true);
            if (!_eye) _eye = Camera.main;
            var s = Director.State;
            Director.Find(PlayerAvatar.Local.NetworkObjectId, out var me);
            ShowFlags(s, me);
            ShowZone(s, me);
            ShowCircle();
            ShowAllies(me);
            if (Time.time < _nextColors) return;
            _nextColors = Time.time + 0.5f;
            Dress();
        }

        static Color SideColor(byte side) => side == 0 ? MatchDirector.Blue : side == 1 ? MatchDirector.Red : MatchDirector.Gold;

        void ShowFlags(MatchStateNet s, FighterNet me)
        {
            int n = Director.Flags.Count;
            while (_flags.Count < n) _flags.Add(MakeFlag());
            bool mine = false;
            for (int i = 0; i < _flags.Count; i++)
            {
                var look = _flags[i];
                bool on = i < n;
                look.Root.gameObject.SetActive(on);
                if (!on) { look.Label.gameObject.SetActive(false); continue; }
                var f = Director.Flags[i];
                look.Cloth.SetColor(ColorId, SideColor(f.Side));
                bool own = f.Carrier == me.Id && f.Carrier != 0;
                mine |= own;
                var carrier = f.Carrier != 0 ? Director.Body(f.Carrier) : null;
                if (carrier != null)
                {
                    var turn = Quaternion.Euler(0f, carrier.Eyes.rotation.eulerAngles.y, 0f);
                    var at = new Vector3(carrier.Eyes.position.x, carrier.FeetY + 0.55f, carrier.Eyes.position.z);
                    look.Root.SetPositionAndRotation(at - turn * Vector3.forward * 0.32f, turn * Quaternion.Euler(-12f, 90f, 0f));
                }
                else look.Root.SetPositionAndRotation(f.At, Quaternion.Euler(0f, 25f, 0f));
                string what = f.Side == MatchModes.Nobody ? "DRAPEAU" : f.Side == me.Side ? "TON DRAPEAU" : "DRAPEAU ADVERSE";
                Mark(look.Label, look.Root.position + Vector3.up * 2.9f, what, SideColor(f.Side), !own);
            }
            var home = Vector3.zero;
            if (mine)
            {
                home = MyBase(me);
                Mark(_baseLabel, home + Vector3.up * 2.5f, "TA BASE", Color.white, true);
            }
            else _baseLabel.gameObject.SetActive(false);
        }

        /// <summary>Où rapporter le drapeau : là où est (ou était) le sien, ou devant son abri en solo.</summary>
        Vector3 MyBase(FighterNet me)
        {
            for (int i = 0; i < Director.Flags.Count; i++) if (Director.Flags[i].Side == me.Side) return Director.Flags[i].Home;
            return SessionBootstrap.LastPlace;
        }

        void ShowZone(MatchStateNet s, FighterNet me)
        {
            bool on = s.Mode == MatchMode.Hold;
            _zone.gameObject.SetActive(on);
            if (!on) { _zoneLabel.gameObject.SetActive(false); return; }
            var c = s.ZoneSide == MatchModes.Nobody ? new Color(1f, 1f, 1f, 0.55f) : SideColor(s.ZoneSide);
            c.a = 0.9f;
            _zoneLook.SetColor(ColorId, c);
            _zone.position = s.Zone + Vector3.down * 1.5f; // terrain en pente : elle sort toujours du sol
            _zone.localScale = new Vector3(MatchGame.ZoneRadius, 4f, MatchGame.ZoneRadius);
            Mark(_zoneLabel, s.Zone + Vector3.up * 3.5f, "ZONE", new Color(c.r, c.g, c.b, 1f), true);
        }

        void ShowCircle()
        {
            bool on = Director.Circle(out var now, out var next, out float moves);
            _wall.gameObject.SetActive(on && now.Radius > 0.1f);
            _nextRing.gameObject.SetActive(on && next.Radius > 0.1f);
            if (!on) { _circleLabel.gameObject.SetActive(false); return; }
            _wall.position = new Vector3(now.Center.x, City.Center.y - 6f, now.Center.y);
            _wall.localScale = new Vector3(now.Radius, WallHeight, now.Radius);
            _nextRing.position = new Vector3(next.Center.x, City.Center.y - 6f, next.Center.y);
            _nextRing.localScale = new Vector3(next.Radius, 16f, next.Radius);
            var middle = new Vector3(next.Center.x, 0f, next.Center.y);
            Mark(_circleLabel, middle + Vector3.up * 12f, "PROCHAIN CERCLE", Color.white, _eye && !next.Contains(_eye.transform.position));
        }

        void ShowAllies(FighterNet me)
        {
            int n = 0;
            if (me.Side < MatchModes.FirstSolo && _eye)
                for (int i = 0; i < Director.Fighters.Count; i++)
                {
                    var f = Director.Fighters[i];
                    if (f.Side != me.Side || f.Id == me.Id || !f.Up) continue;
                    var body = Director.Body(f.Id);
                    if (body == null) continue;
                    if (n == _allies.Count) _allies.Add(Part("Allié", _diamond, _ally, _root));
                    var mark = _allies[n++];
                    mark.gameObject.SetActive(true);
                    var at = body.Eyes.position + Vector3.up * 0.45f;
                    var to = at - _eye.transform.position;
                    if (to.sqrMagnitude < 0.01f) continue;
                    mark.SetPositionAndRotation(at, Quaternion.LookRotation(to));
                    mark.localScale = Vector3.one * Mathf.Max(0.12f, to.magnitude * Mathf.Tan(AllyDegrees * Mathf.Deg2Rad));
                }
            for (; n < _allies.Count; n++) _allies[n].gameObject.SetActive(false);
        }

        /// <summary>Texte et distance, de même taille à toute distance, à travers les murs.</summary>
        void Mark(TextMeshPro label, Vector3 at, string what, Color color, bool on)
        {
            on &= _eye && (at - _eye.transform.position).sqrMagnitude > 36f; // tout près, on le voit bien
            label.gameObject.SetActive(on);
            if (!on) return;
            var eye = _eye.transform.position;
            var to = at - eye;
            float far = Mathf.Max(0.5f, to.magnitude);
            label.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to));
            float zoom = _eye.stereoEnabled ? 1f : Mathf.Min(1f, _eye.fieldOfView / 60f); // la lunette ne le grossit pas
            label.transform.localScale = Vector3.one * (far * Mathf.Tan(LabelDegrees * Mathf.Deg2Rad) * zoom);
            label.color = Color.Lerp(color, Color.white, 0.35f);
            int meters = Mathf.RoundToInt(far);
            if (label.name == what && label.havePropertiesChanged == false && _shown.TryGetValue(label, out int was) && was == meters) return;
            label.name = what;
            _shown[label] = meters;
            label.SetText(what + "\n<size=70%>{0} m</size>", meters);
        }

        readonly Dictionary<TextMeshPro, int> _shown = new Dictionary<TextMeshPro, int>();

        /// <summary>Chacun pour soi : chaque bot a sa couleur ; les joueurs gardent leur tenue.</summary>
        public static Color SoloColor(int seat) => Color.HSVToRGB(seat * 0.381966f % 1f, 0.5f, seat % 2 == 0 ? 0.72f : 0.5f);

        void Dress()
        {
            for (int i = 0; i < Director.Fighters.Count; i++)
            {
                var f = Director.Fighters[i];
                if (!(Director.Body(f.Id) is Component c)) continue;
                var body = c.GetComponentInChildren<PlayerBody>(true);
                if (body) body.TeamColor = f.Side < MatchModes.FirstSolo ? Color.Lerp(SideColor(f.Side), Color.gray, 0.25f)
                    : f.Bot ? SoloColor(f.Seat) : (Color?)null;
            }
        }
    }
}
