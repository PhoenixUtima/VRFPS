using System.Collections.Generic;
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
        const float AllyDegrees = 0.7f, WallHeight = 70f;
        static readonly int ColorId = Shader.PropertyToID("_Color"), Rise = Shader.PropertyToID("_Rise"), Lines = Shader.PropertyToID("_Lines"),
            Test = Shader.PropertyToID("_Test"), Write = Shader.PropertyToID("_Write");

        public MatchDirector Director;

        sealed class FlagLook { public Transform Root; public Material Cloth; public GoalSmoke Smoke; }

        readonly List<FlagLook> _flags = new List<FlagLook>();
        readonly List<Transform> _allies = new List<Transform>();
        readonly List<Object> _owned = new List<Object>();
        Transform _root, _zone, _wall, _nextRing;
        Material _zoneLook, _ally, _pole;
        GoalSmoke _zoneSmoke, _baseSmoke, _circleSmoke;
        /// <summary>Fumées des buts : drapeaux, puis base, zone et prochain cercle.</summary>
        public IEnumerable<GoalSmoke> Smokes() { foreach (var f in _flags) yield return f.Smoke; if (_root) { yield return _baseSmoke; yield return _zoneSmoke; yield return _circleSmoke; } }
        /// <summary>Drapeau à personne : fumigène ambre, comme sur la maquette choisie.</summary>
        static readonly Color Amber = new Color(0.95f, 0.55f, 0.14f);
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
            _zoneSmoke = new GoalSmoke(_root);
            _baseSmoke = new GoalSmoke(_root);
            _circleSmoke = new GoalSmoke(_root);
        }

        FlagLook MakeFlag()
        {
            var f = new FlagLook { Root = new GameObject("Drapeau").transform, Cloth = Glow(Color.white, 0f, 0f, true), Smoke = new GoalSmoke(_root) };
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

        static Color SideColor(byte side) => Camps.Sign(side);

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
                if (!on) { look.Smoke.Show(false, default, default); continue; }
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
                // Porté, la fumée part au-dessus de sa tête ; celui qui le porte n'a pas la sienne dans les yeux.
                look.Smoke.Show(!own, look.Root.position + Vector3.up * (carrier != null ? 2.4f : 2.2f), f.Side == MatchModes.Nobody ? Amber : SideColor(f.Side));
            }
            var home = mine ? Director.BaseSeen(me) : default;
            _baseSmoke.Show(mine, home, me.Side < MatchModes.FirstSolo ? SideColor(me.Side) : Color.white);
        }

        void ShowZone(MatchStateNet s, FighterNet me)
        {
            bool on = s.Mode == MatchMode.Hold;
            _zone.gameObject.SetActive(on);
            if (!on) { _zoneSmoke.Show(false, default, default); return; }
            var c = s.ZoneSide == MatchModes.Nobody ? new Color(1f, 1f, 1f, 0.55f) : SideColor(s.ZoneSide);
            c.a = 0.9f;
            _zoneLook.SetColor(ColorId, c);
            _zone.position = s.Zone + Vector3.down * 1.5f; // terrain en pente : elle sort toujours du sol
            _zone.localScale = new Vector3(MatchGame.ZoneRadius, 4f, MatchGame.ZoneRadius);
            _zoneSmoke.Show(true, s.Zone, new Color(c.r, c.g, c.b, 1f));
        }

        void ShowCircle()
        {
            bool on = Director.Circle(out var now, out var next, out float moves);
            _wall.gameObject.SetActive(on && now.Radius > 0.1f);
            _nextRing.gameObject.SetActive(on && next.Radius > 0.1f);
            if (!on) { _circleSmoke.Show(false, default, default); return; }
            _wall.position = new Vector3(now.Center.x, City.Center.y - 6f, now.Center.y);
            _wall.localScale = new Vector3(now.Radius, WallHeight, now.Radius);
            _nextRing.position = new Vector3(next.Center.x, City.Center.y - 6f, next.Center.y);
            _nextRing.localScale = new Vector3(next.Radius, 16f, next.Radius);
            // Prochain cercle : fumée blanche en son milieu, tant qu'on n'y est pas.
            var middle = new Vector3(next.Center.x, City.Center.y, next.Center.y);
            if (Physics.Raycast(middle + Vector3.up * 80f, Vector3.down, out var ground, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) middle = ground.point;
            _circleSmoke.Show(next.Radius > 0.1f && _eye && !next.Contains(_eye.transform.position), middle, Color.white);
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

        /// <summary>Chacun pour soi : chaque bot porte une des tenues qu'un joueur peut se faire, jamais la rouge ; les joueurs gardent la leur.</summary>
        public static Color SoloColor(int seat) => OutfitPalette.Color(seat % (OutfitPalette.Count - 1));

        void Dress()
        {
            for (int i = 0; i < Director.Fighters.Count; i++)
            {
                var f = Director.Fighters[i];
                if (!(Director.Body(f.Id) is Component c)) continue;
                var body = c.GetComponentInChildren<PlayerBody>(true);
                // Survie : tous ensemble contre les bots, chacun garde sa tenue.
                if (!body) continue;
                bool camp = f.Side < MatchModes.FirstSolo && !(Director.State.Mode == MatchMode.Survival && !f.Bot);
                body.Side = camp ? f.Side : (byte?)null; // un joueur porte ce qu'il a choisi pour ce camp (PlayerBody)
                if (f.Bot) body.TeamColor = camp ? Camps.Outfit(f.Side, f.Seat) : SoloColor(f.Seat);
                if (f.Bot) body.GearColor = camp ? Camps.Gear(f.Side) : Color.clear;
                body.Armband = camp ? Camps.Armband(f.Side) : (Color?)null;
            }
        }
    }
}
