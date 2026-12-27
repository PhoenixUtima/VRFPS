using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>
    /// Alliés à terre, vus par ce joueur : un anneau sur la poitrine du corps, là où poser la main, et un repère au-dessus. Au casque, une main
    /// posée dans l'anneau le relève ; à l'écran, la touche tenue à côté de lui. L'hôte compte le temps (<see cref="MatchGame.Help"/>).
    /// </summary>
    [DefaultExecutionOrder(330)]
    public sealed class Rescuer : MonoBehaviour
    {
        PlayerAvatar _avatar;
        PlayerHealth _health;
        AimHud _hud;
        DesktopPlayer _desktop;
        float _nextSearch;
        readonly Dictionary<ulong, Mark> _marks = new Dictionary<ulong, Mark>();
        readonly List<ulong> _gone = new List<ulong>();
        ulong _sent;
        float _pulseAt;

        /// <summary>À l'écran : la touche est tenue.</summary>
        public bool Press { get; set; }
        /// <summary>À l'écran : allié à terre à portée, devant soi ; 0 : aucun.</summary>
        public ulong Near { get; private set; }
        /// <summary>Où poser la main sur lui (monde).</summary>
        public Vector3 NearAt { get; private set; }
        /// <summary>Allié sur qui on a la main ; 0 : aucun.</summary>
        public ulong Helping => _sent;
        public int Marks => _marks.Count;
        /// <summary>À l'écran : les deux mains sont sur lui et on recule.</summary>
        public bool Pull { get; set; }
        /// <summary>Allié qu'on traîne ; 0 : aucun.</summary>
        public ulong Hauling { get; private set; }
        RigLocomotion _walk;
        PlayerInputs _inputs;
        PlayerLoadout _loadout;

        public static void Attach(PlayerAvatar avatar)
        {
            var r = avatar.gameObject.AddComponent<Rescuer>();
            r._avatar = avatar;
            r._health = avatar.GetComponent<PlayerHealth>();
            r._hud = avatar.GetComponent<AimHud>();
            r._loadout = avatar.GetComponent<PlayerLoadout>();
        }

        void OnDestroy()
        {
            foreach (var m in _marks.Values) m.Remove();
            if (_walk) _walk.Hauls = null;
        }

        /// <summary>Au casque : les deux mains, vides et serrées, sur lui ; ensuite il suffit de ne pas les ouvrir.</summary>
        bool Clutched(ulong id, Vector3 chest)
        {
            if (!_inputs || !_loadout) return false;
            foreach (var h in BothHands.Sides)
                if (!_inputs.GripHeld(h) || !_loadout.HandFree(h) || (Hauling != id && Vector3.Distance(_avatar.Hand(h).position, chest) > RescueRules.Palm * 1.3f)) return false;
            return true;
        }

        /// <summary>Poitrine du corps tel qu'on le voit ici ; sinon là où il est tombé.</summary>
        static Vector3 ChestOf(MatchDirector d, in FighterNet f)
        {
            var body = d.Body(f.Id);
            var fallen = body is PlayerHealth p ? p.Fallen : body is Bot b ? b.Fallen : null;
            return (fallen && fallen.Torso ? fallen.Torso.position - fallen.Torso.transform.up * 0.2f : f.Fell) + Vector3.up * 0.12f;
        }

        void LateUpdate()
        {
            var d = MatchDirector.Current;
            Near = 0;
            ulong touched = 0, hauled = 0;
            Vector3 load = default;
            foreach (var m in _marks.Values) m.Seen = false;
            if (d && MatchDirector.Active && d.State.Phase == GamePhase.Play && !_health.Out && d.Find(_avatar.NetworkObjectId, out var me))
            {
                if (!_desktop && Time.unscaledTime >= _nextSearch) // au casque, il n'y en a jamais : ne pas chercher à chaque image
                {
                    _nextSearch = Time.unscaledTime + 1f;
                    _desktop = FindAnyObjectByType<DesktopPlayer>();
                    if (!_walk) _walk = FindAnyObjectByType<RigLocomotion>();
                    if (!_inputs) _inputs = FindAnyObjectByType<PlayerInputs>();
                }
                var head = _avatar.Head;
                float best = float.PositiveInfinity;
                for (int i = 0; i < d.Fighters.Count; i++)
                {
                    var f = d.Fighters[i];
                    if (f.Up || f.Rescue == 0 || f.Side != me.Side || f.Id == me.Id) continue;
                    var chest = ChestOf(d, f);
                    if (!_marks.TryGetValue(f.Id, out var mark)) _marks[f.Id] = mark = new Mark(_hud ? _hud.OverlayMaterial : null);
                    mark.Show(chest, head, f.Rescue, f.Help / (float)RescueRules.Steps);
                    bool close = Vector3.ProjectOnPlane(chest - head.position, Vector3.up).magnitude < RescueRules.Lost;
                    if (!_desktop && hauled == 0 && close && Clutched(f.Id, chest)) (hauled, load) = (f.Id, chest);
                    if (_desktop && Pull && Hauling == f.Id && close)
                    {
                        // Tenu : il le reste, même s'il se laisse un peu distancer.
                        (hauled, load, Near, NearAt, best) = (f.Id, chest, f.Id, chest, -1f);
                        continue;
                    }
                    if (_desktop)
                    {
                        var to = chest - head.position;
                        var flat = Vector3.ProjectOnPlane(to, Vector3.up);
                        // Devant soi, ou à ses pieds.
                        bool ahead = flat.magnitude < 0.6f || Vector3.Angle(Vector3.ProjectOnPlane(head.forward, Vector3.up), flat) < 45f;
                        if (flat.magnitude > RescueRules.Near || Mathf.Abs(to.y) > 2.2f || !ahead || flat.magnitude >= best) continue;
                        best = flat.magnitude;
                        Near = f.Id;
                        NearAt = chest;
                        continue;
                    }
                    foreach (var h in BothHands.Sides)
                    {
                        if (Vector3.Distance(_avatar.Hand(h).position, chest) > RescueRules.Palm) continue;
                        touched = f.Id;
                        if (Time.time < _pulseAt) continue;
                        _pulseAt = Time.time + 0.4f;
                        Haptics.Pulse(h, 0.2f + 0.4f * f.Help / RescueRules.Steps, 0.06f);
                    }
                }
                if (_desktop && Pull && hauled == 0) (hauled, load) = (Near, NearAt);
                if (_desktop && Press) touched = Near;
                if (hauled != 0) touched = 0; // on le traîne ou on le relève
            }
            foreach (var m in _marks) if (!m.Value.Seen) _gone.Add(m.Key);
            foreach (ulong id in _gone) { _marks[id].Remove(); _marks.Remove(id); }
            _gone.Clear();
            if (_walk) _walk.Hauls = hauled != 0 ? load : (Vector3?)null;
            if (hauled != Hauling)
            {
                Hauling = hauled;
                if (d && d.IsSpawned) d.HaulRpc(hauled);
                if (!_desktop) foreach (var h in BothHands.Sides) Haptics.Pulse(h, 0.4f, 0.06f);
            }
            if (touched == _sent) return;
            _sent = touched;
            if (d && d.IsSpawned) d.HelpRpc(touched);
        }

        /// <summary>Anneau à plat sur le corps, qui se remplit ; et « + » avec les secondes, vus à travers les murs.</summary>
        sealed class Mark
        {
            const int Parts = 40;
            const float Inner = 0.105f, Outer = 0.125f, Degrees = 1.7f;
            static Mesh s_ring;
            static Material s_pale, s_full;
            public bool Seen;
            readonly Transform _ring;
            readonly Mesh _fill;
            readonly TextMeshPro _label;
            readonly GameObject _done;
            int _shown = -1, _left = -1;

            public Mark(Material overlay)
            {
                if (!s_ring) s_ring = Ring(Parts);
                if (!s_pale) { s_pale = Paint(new Color(1f, 1f, 1f, 0.55f)); s_full = Paint(new Color(0.55f, 0.95f, 0.6f, 1f)); }
                _ring = new GameObject("Relever").transform;
                Put(s_ring, s_pale, 0f);
                _done = Put(_fill = new Mesh { name = "Relever" }, s_full, 0.004f);
                _label = new GameObject("Allié à terre").AddComponent<TextMeshPro>();
                if (overlay) _label.fontSharedMaterial = overlay;
                _label.alignment = TextAlignmentOptions.Bottom;
                _label.rectTransform.pivot = new Vector2(0.5f, 0f);
                _label.fontSize = 10f;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.fontStyle = FontStyles.Bold;
                _label.color = new Color(0.7f, 1f, 0.75f);
            }

            GameObject Put(Mesh mesh, Material paint, float up)
            {
                var go = new GameObject("Anneau");
                go.transform.SetParent(_ring, false);
                go.transform.localPosition = Vector3.up * up;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = paint;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }

            static Material Paint(Color c)
            {
                var shader = Shader.Find("VRFPS/Panel") ?? Shader.Find("Universal Render Pipeline/Unlit");
                var m = new Material(shader);
                m.SetColor("_Color", c);
                m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Edge")) m.SetFloat("_Edge", 0f);
                if (m.HasProperty("_EdgeGlow")) m.SetFloat("_EdgeGlow", 0f);
                return m;
            }

            static Mesh Ring(int parts)
            {
                var m = new Mesh { name = "Relever" };
                Fill(m, parts);
                return m;
            }

            /// <summary>Anneau rempli de tant de parts, visible des deux côtés.</summary>
            static void Fill(Mesh m, int parts)
            {
                var at = new List<Vector3>();
                var uv = new List<Vector2>();
                var tri = new List<int>();
                for (int i = 0; i <= parts; i++)
                {
                    float a = i * 2f * Mathf.PI / Parts;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    at.Add(way * Inner);
                    at.Add(way * Outer);
                    uv.Add(Vector2.one * 0.5f);
                    uv.Add(Vector2.one * 0.5f);
                    if (i == parts) break;
                    int p = i * 2;
                    tri.AddRange(new[] { p, p + 1, p + 3, p, p + 3, p + 2, p, p + 3, p + 1, p, p + 2, p + 3 });
                }
                m.Clear();
                m.SetVertices(at);
                m.SetUVs(0, uv);
                m.SetTriangles(tri, 0);
                m.RecalculateBounds();
            }

            public void Show(Vector3 chest, Transform eye, int left, float share)
            {
                Seen = true;
                _ring.position = chest;
                int parts = Mathf.CeilToInt(share * Parts);
                if (parts != _shown)
                {
                    _shown = parts;
                    _done.SetActive(parts > 0);
                    if (parts > 0) Fill(_fill, parts);
                }
                if (left != _left) { _left = left; _label.text = $"+\n<size=60%>{left}</size>"; }
                var at = chest + Vector3.up * 0.45f;
                var way = at - eye.position;
                _label.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way.sqrMagnitude > 1e-4f ? way : Vector3.forward));
                _label.transform.localScale = Vector3.one * Mathf.Max(0.05f, way.magnitude * Mathf.Tan(Degrees * Mathf.Deg2Rad));
            }

            public void Remove()
            {
                if (_ring) Destroy(_ring.gameObject);
                if (_label) Destroy(_label.gameObject);
                Destroy(_fill);
            }
        }
    }
}
