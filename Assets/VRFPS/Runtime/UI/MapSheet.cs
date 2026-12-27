using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>
    /// Page « Créer une partie », sur la carte de la table : mots tapés à la machine, choix entouré au crayon gras, mot visé souligné, place du
    /// tampon en pointillé, et le coup de tampon qui lance la partie. Tout est dans le repère de la page (<see cref="StartMenu"/>).
    /// </summary>
    public sealed class MapSheet : MonoBehaviour
    {
        public Material Panel;
        [Tooltip("Encres du tampon, dans l'ordre de Camps.Names.")]
        public Texture2D[] Inks = new Texture2D[0];
        public Transform Stamp;
        public Material DustLook;

        /// <summary>L'outil touche, se décolle, est reparti ; la partie se charge (s).</summary>
        public const float Strike = 0.25f, Peel = 0.43f, Gone = 0.83f, Over = 1.05f;
        /// <summary>Le papier, juste derrière la page (la photo la plus relevée reste derrière la page).</summary>
        public const float Deep = 0.0090f;
        const float Unit = 0.1582f; // cent points de la maquette
        static readonly Color Wax = new Color(0.50f, 0.085f, 0.055f, 0.92f), Lead = new Color(0.05f, 0.04f, 0.035f, 0.80f), Dash = new Color(0.08f, 0.065f, 0.05f, 0.62f);
        static readonly Vector2 InkSize = new Vector2(0.522f, 0.435f);

        sealed class Stroke
        {
            public Mesh Mesh;
            public MeshRenderer Look;
            public int Parts;
            public float Born = -9f;
        }

        readonly List<Stroke> _rings = new List<Stroke>();
        readonly Dictionary<StartAction, int> _chosen = new Dictionary<StartAction, int>();
        readonly List<Material> _owned = new List<Material>();
        Stroke _line, _frame;
        Renderer _mark;
        ParticleSystem _dust;
        Texture2D _wax;
        float _struck = -9f, _tilt;
        bool _hit, _open;
        Vector2 _place;

        public bool Striking => Time.unscaledTime - _struck < Over;
        /// <summary>L'image encaisse le coup : décalage (m, en travers et vers la table) et inclinaison (°). À l'écran seulement, jamais au casque.</summary>
        public Vector3 Jolt { get; private set; }
        public float Roll { get; private set; }

        void OnDestroy()
        {
            foreach (var m in _owned) if (m) Destroy(m);
            foreach (var s in _rings) if (s.Mesh) Destroy(s.Mesh);
            if (_line != null) Destroy(_line.Mesh);
            if (_frame != null) Destroy(_frame.Mesh);
            if (_wax) Destroy(_wax);
        }

        // ---------- Traits ----------

        /// <summary>Crayon gras : bords rongés, grain du papier. Se répète le long du trait.</summary>
        Texture2D WaxImage()
        {
            const int w = 256, h = 16;
            var dice = new System.Random(5);
            var grain = new float[w * h];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)dice.NextDouble();
            float At(int x, int y) => grain[Mathf.Clamp(y, 0, h - 1) * w + (x % w + w) % w];
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Crayon gras", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float soft = (At(x, y) + At(x - 1, y) + At(x + 1, y) + At(x, y - 1) + At(x, y + 1)) / 5f;
                    float edge = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float a = Mathf.Clamp01(edge * 3.0f - soft * 1.9f) * Mathf.Clamp01(1.75f - soft * 1.7f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(true, false);
            return t;
        }

        Material Paint(Color color, Texture2D image)
        {
            var m = new Material(Panel);
            _owned.Add(m);
            m.SetTexture("_MainTex", image);
            m.SetColor(PanelKit.ColorId, color);
            m.SetFloat(PanelKit.EdgeId, 0f);
            m.SetFloat(PanelKit.GlowId, 0f);
            return m;
        }

        Stroke NewStroke(string name, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = new Stroke { Mesh = new Mesh { name = name } };
            go.AddComponent<MeshFilter>().sharedMesh = s.Mesh;
            s.Look = go.AddComponent<MeshRenderer>();
            s.Look.sharedMaterial = look;
            s.Look.shadowCastingMode = ShadowCastingMode.Off;
            s.Look.receiveShadows = false;
            return s;
        }

        /// <summary>Ruban qui suit ces points ; un point « brisé » (NaN) lève le crayon.</summary>
        static void Lay(Stroke s, List<Vector2> path, float width, float z)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float along = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (float.IsNaN(path[i].x)) continue;
                bool first = i == 0 || float.IsNaN(path[i - 1].x), last = i == path.Count - 1 || float.IsNaN(path[i + 1].x);
                var way = ((last ? path[i] : path[i + 1]) - (first ? path[i] : path[i - 1])).normalized;
                var side = new Vector2(-way.y, way.x) * width / 2f;
                if (!first)
                {
                    along += (path[i] - path[i - 1]).magnitude / (width * 14f);
                    int n = v.Count;
                    t.AddRange(new[] { n - 2, n - 1, n, n, n - 1, n + 1 });
                }
                v.Add(new Vector3(path[i].x + side.x, path[i].y + side.y, z));
                v.Add(new Vector3(path[i].x - side.x, path[i].y - side.y, z));
                uv.Add(new Vector2(along, 1f));
                uv.Add(new Vector2(along, 0f));
            }
            s.Mesh.Clear();
            s.Mesh.SetVertices(v);
            s.Mesh.SetUVs(0, uv);
            s.Mesh.SetTriangles(t, 0);
            s.Mesh.RecalculateBounds();
            s.Parts = t.Count;
        }

        /// <summary>Trace la première partie du trait seulement.</summary>
        static void Reveal(Stroke s, float part)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(s.Parts / 6f * part), 0, s.Parts / 6) * 6;
            s.Mesh.SetSubMesh(0, new SubMeshDescriptor(0, n), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        /// <summary>Tour de crayon autour d'un mot : jamais deux fois le même, et ses bouts se croisent.</summary>
        public static List<Vector2> Ring(Vector2 center, Vector2 size)
        {
            int seed = Mathf.RoundToInt(center.x * 1000f) * 13 + Mathf.RoundToInt(center.y * 1000f) * 7;
            float a = ((seed % 11 + 11) % 11 - 5) / 100f;
            var p = new[]
            {
                new Vector2(0.3f + a, 0.06f), new Vector2(0.75f, -0.05f), new Vector2(1.02f, 0.12f), new Vector2(1f, 0.52f + a),
                new Vector2(0.98f, 0.92f + 2f * a), new Vector2(0.72f, 1.03f), new Vector2(0.42f, 1f),
                new Vector2(0.12f, 0.97f), new Vector2(-0.03f, 0.84f), new Vector2(0.005f, 0.46f),
                new Vector2(0.04f, 0.08f), new Vector2(0.22f, 0.02f), new Vector2(0.52f + a, 0.045f),
            };
            var path = new List<Vector2>();
            for (int c = 0; c < 4; c++)
                for (int i = c == 0 ? 0 : 1; i <= 18; i++)
                {
                    float k = i / 18f, u = 1f - k;
                    var q = u * u * u * p[c * 3] + 3f * u * u * k * p[c * 3 + 1] + 3f * u * k * k * p[c * 3 + 2] + k * k * k * p[c * 3 + 3];
                    path.Add(center + new Vector2((q.x - 0.5f) * size.x, (0.5f - q.y) * size.y));
                }
            return path;
        }

        static List<Vector2> Dashes(Vector2 center, Vector2 size)
        {
            var path = new List<Vector2>();
            var c = new[] { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
            for (int s = 0; s < 4; s++)
            {
                Vector2 a = center + c[s] * size / 2f, b = center + c[(s + 1) % 4] * size / 2f;
                int n = Mathf.RoundToInt((b - a).magnitude / 0.0155f);
                for (int i = 0; i < n; i++)
                {
                    path.Add(Vector2.Lerp(a, b, (i + 0.2f) / n));
                    path.Add(Vector2.Lerp(a, b, (i + 0.8f) / n));
                    path.Add(new Vector2(float.NaN, 0f));
                }
            }
            return path;
        }

        // ---------- Page ----------

        void Make()
        {
            if (_line != null) return;
            _wax = WaxImage();
            _line = NewStroke("Souligné", Paint(Lead, _wax));
            _frame = NewStroke("Place du tampon", Paint(Dash, Texture2D.whiteTexture));
            _mark = PanelKit.Quad("Encre", transform, Vector2.zero, InkSize, Deep - 0.0006f, Panel);
            _owned.Add(_mark.sharedMaterial);
            _mark.sharedMaterial.SetFloat(PanelKit.EdgeId, 0f);
            _mark.sharedMaterial.SetFloat(PanelKit.GlowId, 0f);
            _mark.sharedMaterial.SetColor(PanelKit.ColorId, new Color(0.92f, 0.86f, 0.82f, 0.95f));
            _mark.enabled = false;
            if (Stamp) Stamp.gameObject.SetActive(false);
        }

        /// <summary>Place du trait qui entoure ce choix.</summary>
        static (Vector2 center, Vector2 size) Around(StartItem it) => it.Action == StartAction.Map
            ? (it.Center + new Vector2(0f, 0.004f), new Vector2(0.304f, 0.262f)) : (it.Center + new Vector2(0f, 0.002f), new Vector2(it.Size.x, 0.079f));

        public void Show(IReadOnlyList<StartItem> items, bool animate)
        {
            Make();
            int n = 0;
            bool frame = false;
            foreach (var it in items)
            {
                if (it.Action == StartAction.Launch)
                {
                    frame = true;
                    _place = it.Center;
                    Lay(_frame, Dashes(it.Center, it.Size), 0.0030f, Deep);
                }
                if (!it.Button || !it.Selected) continue;
                if (n == _rings.Count) _rings.Add(NewStroke("Anneau" + n, Paint(Wax, _wax)));
                var s = _rings[n++];
                var (center, size) = Around(it);
                // Une photo se relève : le trait passe devant elle.
                Lay(s, Ring(center, size), it.Action == StartAction.Map ? 0.0080f : 0.0074f, it.Action == StartAction.Map ? 0.0005f : Deep - 0.0003f);
                s.Look.gameObject.SetActive(true);
                bool fresh = animate && _open && _chosen.TryGetValue(it.Action, out int before) && before != it.Index;
                _chosen[it.Action] = it.Index;
                s.Born = fresh ? Time.unscaledTime : -9f;
                if (fresh) Reveal(s, 0f);
            }
            for (int i = n; i < _rings.Count; i++) _rings[i].Look.gameObject.SetActive(false);
            _frame.Look.gameObject.SetActive(frame);
            _line.Look.gameObject.SetActive(false);
            if (frame) _mark.enabled = false; // carte neuve ; pendant le chargement, l'encre reste
            _open = true;
        }

        public void Hide()
        {
            _open = false;
            if (_line == null) return;
            foreach (var s in _rings) s.Look.gameObject.SetActive(false);
            _frame.Look.gameObject.SetActive(false);
            _line.Look.gameObject.SetActive(false);
            _mark.enabled = false;
        }

        /// <summary>Mot visé : un trait de crayon dessous ; la place du tampon : son cadre se marque.</summary>
        public void Point(StartItem? over, float textWidth)
        {
            if (_line == null) return;
            bool launch = over is StartItem l && l.Action == StartAction.Launch, on = over.HasValue && over.Value.Enabled && !launch;
            _frame.Look.sharedMaterial.SetColor(PanelKit.ColorId, launch ? new Color(Dash.r, Dash.g, Dash.b, 1f) : Dash);
            _line.Look.gameObject.SetActive(on);
            if (!on) return;
            var it = over.Value;
            float w = Mathf.Max(0.03f, textWidth) / 2f + 0.006f, y = it.Center.y - (it.Action == StartAction.Map ? it.Size.y / 2f - 0.002f : 0.026f);
            var path = new List<Vector2>();
            for (int i = 0; i <= 14; i++)
            {
                float k = i / 14f;
                path.Add(new Vector2(it.Center.x + Mathf.Lerp(-w, w, k), y + 0.0016f * Mathf.Sin(k * 5f + it.Center.x * 40f) + 0.002f * k));
            }
            Lay(_line, path, 0.0042f, Deep - 0.0002f);
        }

        // ---------- Tampon ----------

        public void Hit(int camp)
        {
            Make();
            _struck = Time.unscaledTime;
            _hit = false;
            _tilt = Random.Range(2f, 5f);
            _line.Look.gameObject.SetActive(false);
            _mark.enabled = false;
            _mark.sharedMaterial.SetTexture("_MainTex", camp >= 0 && camp < Inks.Length ? Inks[camp] : null);
            Audio.Sfx.Play2D(Audio.SoundId.Stamp);
        }

        // Place (en unités de la maquette, vers le joueur en troisième) et inclinaisons de l'outil, comme dans docs/preparation/maquettes/rendu.py.
        static readonly (Vector3 at, Vector3 turn) Away = (new Vector3(0.4f, -2.37f, 3.4f), new Vector3(26f, -20f, 14f)), High = (new Vector3(-0.05f, 0.48f, 2.55f), new Vector3(-17f, 9f, 7f)),
            Held = (new Vector3(-0.07f, 0.55f, 2.72f), new Vector3(-20f, 10f, 7f)), Edge = (new Vector3(0.02f, -0.09f, 0.22f), new Vector3(11f, -5f, 3f)),
            Leaves = (new Vector3(0.8f, -3.17f, 3.3f), new Vector3(30f, -22f, 10f));

        static (Vector3 at, Vector3 turn) Pose(float t, float tilt)
        {
            float F(float a, float b) => Mathf.Clamp01((t - a) / (b - a));
            (Vector3, Vector3) Mix((Vector3 at, Vector3 turn) a, (Vector3 at, Vector3 turn) b, float k) => (Vector3.Lerp(a.at, b.at, k), Vector3.Lerp(a.turn, b.turn, k));
            var flat = (Vector3.zero, new Vector3(0f, 0f, tilt));
            if (t < 0.150f) return Mix(Away, High, 1f - Mathf.Pow(1f - F(0f, 0.150f), 2.2f));
            if (t < 0.195f) return Mix(High, Held, Mathf.Sin(F(0.150f, 0.195f) * Mathf.PI / 2f));
            if (t < Strike) return Mix(Held, flat, Mathf.Pow(F(0.195f, Strike), 2.1f));
            if (t < Peel) return flat;
            if (t < Peel + 0.09f) return Mix(flat, Edge, Mathf.Pow(F(Peel, Peel + 0.09f), 1.4f));
            return Mix(Edge, Leaves, Mathf.Pow(F(Peel + 0.09f, Gone), 1.7f));
        }

        void Update()
        {
            foreach (var s in _rings)
            {
                if (s.Born < 0f) continue;
                float part = (Time.unscaledTime - s.Born) / 0.3f;
                if (part >= 1f) s.Born = -9f; // fini, même si l'image a sauté
                Reveal(s, 1f - (1f - Mathf.Min(1f, part)) * (1f - Mathf.Min(1f, part)));
            }
            Step(Time.unscaledTime - _struck);
        }

        /// <summary>Coup de tampon, tant de secondes après l'appui. Public pour les captures.</summary>
        public void Step(float t)
        {
            bool tool = Stamp && t >= 0f && t < Gone;
            if (Stamp && Stamp.gameObject.activeSelf != tool) Stamp.gameObject.SetActive(tool);
            if (tool)
            {
                var (at, turn) = Pose(t, _tilt);
                Stamp.localPosition = new Vector3(_place.x + at.x * Unit, _place.y + at.y * Unit, Deep - 0.001f - at.z * Unit);
                Stamp.localRotation = Quaternion.Euler(-turn.x, -turn.y, turn.z);
            }
            if (t >= Strike && t < Over && !_hit)
            {
                _hit = true;
                _mark.transform.localPosition = new Vector3(_place.x, _place.y, Deep - 0.0006f);
                _mark.transform.localRotation = Quaternion.Euler(0f, 0f, _tilt);
                _mark.enabled = true;
                if (Application.isPlaying) Puff();
            }
            float u = (t - Strike) * 1000f, w = (t - Peel) * 1000f - 50f, a = u < 0f || t > Over ? 0f : Mathf.Exp(-u / 75f), b = w < 0f || t > Over ? 0f : Mathf.Exp(-w / 70f);
            const float point = 0.00098f; // un point de la maquette, sur la vraie table (m)
            Jolt = new Vector3(7f * a * Mathf.Cos(u / 13f) * point, (9f * a * Mathf.Cos(u / 15.5f) - 2.6f * b * Mathf.Sin(w / 22f)) * point, 0.020f * a + 0.004f * b);
            Roll = 0.38f * a * Mathf.Cos(u / 17f);
        }

        /// <summary>Poussière chassée de sous le bloc, sur tout son tour.</summary>
        void Puff()
        {
            if (!DustLook) return;
            if (!_dust)
            {
                _dust = new GameObject("Poussière").AddComponent<ParticleSystem>();
                _dust.transform.SetParent(transform, false);
                _dust.Stop();
                var main = _dust.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0.02f;
                main.maxParticles = 128;
                var emission = _dust.emission;
                emission.enabled = false;
                var shape = _dust.shape;
                shape.enabled = false;
                var slow = _dust.limitVelocityOverLifetime;
                slow.enabled = true;
                slow.limit = 0.02f;
                slow.dampen = 0.09f;
                var fade = _dust.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                var look = _dust.GetComponent<ParticleSystemRenderer>();
                look.sharedMaterial = DustLook;
            }
            _dust.Play();
            float s = transform.lossyScale.x;
            for (int i = 0; i < 100; i++)
            {
                bool cloud = i < 26;
                float angle = Random.value * Mathf.PI * 2f, c = Mathf.Cos(angle), d = Mathf.Sin(angle);
                float k = 1f / Mathf.Max(Mathf.Abs(c) / 0.27f, Mathf.Abs(d) / 0.227f);
                _dust.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.TransformPoint(new Vector3(_place.x + c * k, _place.y + d * k, Deep - 0.006f)),
                    velocity = transform.TransformDirection(new Vector3(c, d, -0.25f)) * (cloud ? 0.35f + 0.5f * Random.value : 0.4f + 1.6f * Random.value * Random.value),
                    startSize = (cloud ? 0.08f + 0.08f * Random.value : 0.004f + 0.007f * Random.value) * s,
                    startLifetime = cloud ? 0.35f + 0.25f * Random.value : 0.28f + 0.42f * Random.value,
                    startColor = new Color(0.90f, 0.80f, 0.66f, cloud ? 0.16f : 1f),
                }, 1);
            }
        }

        // ---------- Frappe ----------

        static float Dice(float n)
        {
            float x = Mathf.Sin(n * 91.7f) * 47453.5f;
            return x - Mathf.Floor(x);
        }

        /// <summary>Machine fatiguée : chaque lettre un rien plus haut, de travers ou plus pâle, toujours pareil pour le même mot.</summary>
        public static void Type(TMP_TextInfo info)
        {
            for (int i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                float n = info.characterCount * 31 + info.characterInfo[0].character * 3 + i * 7 + c.character;
                float up = (Dice(n) - 0.5f) * 0.0029f, turn = (Dice(n + 5f) - 0.5f) * 2.2f * Mathf.Deg2Rad, ink = 0.88f + 0.12f * Dice(n + 9f);
                var v = info.meshInfo[c.materialReferenceIndex].vertices;
                var paint = info.meshInfo[c.materialReferenceIndex].colors32;
                Vector3 mid = (v[c.vertexIndex] + v[c.vertexIndex + 2]) / 2f;
                for (int k = c.vertexIndex; k < c.vertexIndex + 4; k++)
                {
                    var d = v[k] - mid;
                    v[k] = mid + new Vector3(d.x - d.y * turn, d.y + d.x * turn + up, d.z);
                    paint[k].a = (byte)(paint[k].a * ink);
                }
            }
        }
    }
}
