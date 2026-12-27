using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Combat
{
    /// <summary>Explosion d'une grenade : l'hôte blesse, souffle portes, vitres et meubles ; chaque machine montre le feu et garde les traces sur le décor.</summary>
    public static class Blast
    {
        const int Shards = 34;
        const float ShardReach = 9f;
        static readonly Collider[] s_near = new Collider[64];

        /// <summary>Éclats : les mêmes directions chez tous.</summary>
        static IEnumerable<Vector3> Ways()
        {
            for (int i = 0; i < Shards; i++)
            {
                float y = Mathf.Lerp(-0.35f, 0.95f, (i + 0.5f) / Shards), a = i * 2.39996f, r = Mathf.Sqrt(1f - y * y);
                yield return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
        }

        // ---------- Hôte ----------

        public static void Strike(Vector3 ground, PlayerHealth thrower, float power = 1f)
        {
            var at = ground + Vector3.up * 0.12f;
            var by = thrower ? thrower : null;
            if (Ballistics.CombatOn)
                foreach (var c in new List<ICombatant>(Ballistics.Combatants))
                {
                    bool self = ReferenceEquals(c, by);
                    if (!c.Alive || (!self && !Ballistics.Enemies(by, c))) continue;
                    var eyes = c.Eyes.position;
                    var feet = new Vector3(eyes.x, c.FeetY + 0.15f, eyes.z);
                    var chest = Vector3.Lerp(feet, eyes, 0.7f);
                    float far = Mathf.Min(Vector3.Distance(at, chest), Vector3.Distance(at, feet));
                    if (far >= GrenadeRules.Blast * power) continue;
                    float open = (Ballistics.Clear(at, chest) ? 0.5f : 0f) + (Ballistics.Clear(at, eyes) ? 0.3f : 0f) + (Ballistics.Clear(at, feet) ? 0.2f : 0f);
                    float hurt = GrenadeRules.Damage(far, open, power);
                    if (hurt > 0f) c.ServerHit(hurt, at, self ? null : by, true); // sa propre grenade ne marque pas de point
                }
            for (int i = 0; i < CityOpenings.Count; i++)
            {
                var p = CityOpenings.Get(i);
                if (CityOpenings.StateOf(i) != LeafState.Closed || p.Kind == OpeningKind.Gate) continue;
                if ((City.Center + p.Foot + Vector3.up - at).magnitude < (p.Kind == OpeningKind.Window ? GrenadeRules.GlassBlast : GrenadeRules.DoorBlast) * power) CityOpenings.ServerBlow(i);
            }
            foreach (var way in Ways()) CityOpenings.ServerShootGlass(at, way, ShardReach); // vitres des voitures aussi
            CityLights.ServerBlast(at, StreetLamps.Blast * power);
            StreetWatch.ServerBlast(at, StreetLamps.Blast * power);
            StreetVoice.ServerBlast(at, StreetLamps.Blast * power);
            FurnitureMover.ServerBlast(at, GrenadeRules.FurnitureBlast * power);
            Barricades.ServerBlast(at, GrenadeRules.FurnitureBlast * power);
            int n = Physics.OverlapSphereNonAlloc(at, GrenadeRules.Blast * 0.6f, s_near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var hit = new HashSet<IShootable>();
            for (int i = 0; i < n; i++)
            {
                var target = s_near[i].GetComponentInParent<IShootable>();
                if (target == null || !hit.Add(target)) continue;
                var p = s_near[i].bounds.center;
                target.ApplyHit(GrenadeRules.Damage(Vector3.Distance(at, p), 1f, power), p, thrower ? thrower.OwnerClientId : ulong.MaxValue);
            }
            Bot.Noise(by, at, 70f);
            BirdLife.ServerHeard(at, StreetBirds.Blast);
        }

        /// <summary>Hôte : l'aveuglante. Les bots des deux camps qui la voient perdent leur cible ; elle ne blesse pas et ne casse que les vitres toutes proches.</summary>
        public static void Dazzle(Vector3 ground, PlayerHealth thrower)
        {
            var at = ground + Vector3.up * 0.12f;
            foreach (var c in Ballistics.Combatants)
                if (c is Bot b && b.Alive) b.ServerDazzle(Dazed.Seen(b.Eyes, at));
            foreach (var way in Ways()) CityOpenings.ServerShootGlass(at, way, 1.5f);
            Bot.Noise(thrower ? thrower : null, at, 60f);
            BirdLife.ServerHeard(at, StreetBirds.Shot);
        }

        // ---------- Chez tous ----------

        /// <summary>L'éclat blanc de l'aveuglante : court, sans feu ni trace.</summary>
        public static void ShowFlash(Vector3 ground)
        {
            var at = ground + Vector3.up * 0.12f;
            Ready();
            Sfx.PlayPropagated(SoundId.ShotSniper, at, 1f); // claquement sec
            Sfx.PlayPropagated(SoundId.Explosion, at, 0.35f);
            for (int i = 0; i < 6; i++) Puffs.Puff(s_fire, at + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 2f, Random.Range(1.6f, 3f), Random.Range(0.06f, 0.14f), new Color32(255, 255, 255, 255));
            for (int i = 0; i < 7; i++) Puffs.Puff(s_smoke, at + Random.insideUnitSphere * 0.2f, Random.insideUnitSphere * 0.9f + Vector3.up * 0.5f, Random.Range(0.7f, 1.3f), Random.Range(1f, 2.2f), new Color32(196, 196, 192, 150));
            if (!Application.isMobilePlatform) Lit(at, Color.white, 110f, 22f, 0.12f);
            Dazed.Flash(at);
            Dazed.Boom(at, GrenadeRules.EarsFlash);
        }

        static void Lit(Vector3 at, Color color, float strong, float reach, float seconds)
        {
            var light = new GameObject("Éclair").AddComponent<Light>();
            light.transform.position = at + Vector3.up * 0.4f;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = strong;
            light.range = reach;
            light.shadows = LightShadows.None;
            Object.Destroy(light.gameObject, seconds);
        }

        static ParticleSystem s_fire, s_smoke, s_ball;
        static Transform s_root;

        static void Ready()
        {
            if (s_root) return;
            var lib = FxLibrary.Load();
            {
                s_root = new GameObject("Explosions").transform;
                s_fire = Puffs.Emitter("Feu", s_root, lib ? lib.Glow : null, 80, false);
                // Boule de feu qui cache ce qu'il y a derrière : les lueurs seules disparaissent en plein soleil.
                s_ball = Puffs.Emitter("Boule", s_root, lib ? lib.Smoke : null, 60, true);
                if (lib)
                {
                    var paint = new Material(lib.Smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Boule de feu" };
                    paint.SetColor("_BaseColor", new Color(2.2f, 1.25f, 0.7f, 1f)); // plus clair que le jour, sans virer au jaune pâle
                    s_ball.GetComponent<ParticleSystemRenderer>().sharedMaterial = paint;
                }
                s_smoke = Puffs.Emitter("Fumée", s_root, lib ? lib.Smoke : null, 160, true);
            }
        }

        /// <param name="power">1 pour une grenade ; moins pour celle à impact.</param>
        public static void Show(Vector3 ground, float power = 1f)
        {
            FurnitureMover.Boom(ground);
            bool phone = Application.isMobilePlatform;
            Ready();
            var at = ground + Vector3.up * 0.25f;
            Sfx.PlayPropagated(SoundId.Explosion, at, 0.85f * Mathf.Sqrt(power));
            Shake.From(at, 3f * power, 26f * power, 0.7f);
            Desktop.CameraGlitch.Blast(at);
            Dazed.Boom(at, GrenadeRules.EarsBlast * power);

            for (int i = 0; i < 14; i++) Puffs.Puff(s_fire, at + Random.insideUnitSphere * 0.8f, (Random.insideUnitSphere * 7f + Vector3.up * 3f) * power, Random.Range(2f, 4.4f) * power, Random.Range(0.14f, 0.36f), i % 3 == 0 ? Puffs.Flame : Puffs.Hot);
            for (int i = 0; i < (phone ? 9 : 16); i++)
            {
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.8f;
                Puffs.Puff(s_ball, at + way * 0.7f, (way * 6f + Vector3.up * 1.5f) * power, Random.Range(1.6f, 3f) * power, Random.Range(0.22f, 0.55f), i % 3 == 0 ? new Color32(255, 170, 70, 255) : i % 3 == 1 ? new Color32(255, 92, 14, 255) : new Color32(120, 34, 8, 255));
            }
            var dust = new Color32(118, 108, 94, 235);
            for (int i = 0; i < (phone ? 12 : 26); i++)
            {
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y);
                Puffs.Puff(s_smoke, at + way * 0.5f, way * (Random.Range(1f, 5f) * power) + Vector3.up * 0.6f, Random.Range(1.6f, 3.6f) * power, Random.Range(1.2f, 3.4f), i % 3 == 0 ? Puffs.Soot : dust);
            }
            if (FxManager.Ensure() is FxManager fx) fx.Debris(at, Mathf.RoundToInt((phone ? 14 : 34) * power));
            if (!phone) Lit(at, new Color(1f, 0.72f, 0.4f), 60f * power, 14f * power, 0.09f);
            Traces.Leave(at, Ways(), ShardReach * power, power);
        }
    }

    /// <summary>
    /// Traces d'explosion : le noir de la charge, moulé sur le sol et les murs proches, et les trous des éclats. Elles restent tant que la ville est
    /// là ; les plus vieilles s'effacent quand il y en a beaucoup.
    /// </summary>
    public sealed class Traces : MonoBehaviour
    {
        const int Most = 16, MostOnPhone = 7, Cells = 9;
        static readonly List<Traces> s_all = new List<Traces>();
        static Material s_burn, s_hole;
        public static int Count => s_all.Count;

        readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _burn = new List<int>(), _holes = new List<int>();
        Mesh _mesh;
        City _city;

        public static void Leave(Vector3 at, IEnumerable<Vector3> shards, float reach, float size = 1f)
        {
            s_all.RemoveAll(t => !t);
            while (s_all.Count >= (Application.isMobilePlatform ? MostOnPhone : Most)) { Destroy(s_all[0].gameObject); s_all.RemoveAt(0); }
            var t = new GameObject("Traces").AddComponent<Traces>();
            t._city = City.Current;
            // Le sol, puis les murs et le plafond autour : plus c'est loin, plus la tache est petite.
            if (Look(at, Vector3.down, 1.6f, out var floor)) t.Burn(floor, 1.7f * size);
            for (int i = 0; i < 9; i++)
            {
                var way = i == 8 ? Vector3.up : Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!Look(at + Vector3.up * 0.3f, way, 2.4f, out var wall)) continue;
                bool again = false;
                foreach (var (p, n) in t._walls) again |= Vector3.Dot(n, wall.normal) > 0.9f && Mathf.Abs(Vector3.Dot(wall.point - p, n)) < 0.1f;
                if (again) continue; // le même mur
                t._walls.Add((wall.point, wall.normal));
                t.Burn(wall, Mathf.Lerp(1.5f, 0.6f, wall.distance / 2.4f) * size);
            }
            int k = 0;
            foreach (var way in shards) if (Look(at, way, reach, out var hit)) t.Hole(hit, 0.035f + 0.03f * (k++ * 7 % 5) / 4f);
            t.Make();
            s_all.Add(t);
        }

        readonly List<(Vector3, Vector3)> _walls = new List<(Vector3, Vector3)>();

        /// <summary>Le décor qui ne bouge pas : ni portes, ni meubles, ni ce qui roule.</summary>
        static bool Look(Vector3 from, Vector3 way, float far, out RaycastHit hit)
        {
            if (!Ballistics.Scenery(from, way, far, out hit) || hit.rigidbody || hit.collider.GetComponentInParent<IShootable>() != null) return false;
            if (hit.collider.TryGetComponent<PassageCollider>(out _)) return false;
            var rooms = City.Current && City.Current.Ready ? City.Current.Furnishing : null;
            return !(rooms && rooms.Find(hit.collider, out _, out _));
        }

        /// <summary>Tache moulée : une grille de points posés un à un sur la surface ; ce qui dépasse d'un bord n'existe pas.</summary>
        void Burn(RaycastHit on, float half)
        {
            var n = on.normal;
            var u = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            u = Quaternion.AngleAxis(Random.Range(0f, 360f), n) * u;
            var v = Vector3.Cross(n, u);
            var index = new int[Cells * Cells];
            for (int i = 0; i < index.Length; i++)
            {
                var uv = new Vector2(i % Cells, i / Cells) / (Cells - 1);
                var p = on.point + (u * (uv.x * 2f - 1f) + v * (uv.y * 2f - 1f)) * half;
                index[i] = -1;
                if (!Look(p + n * 0.3f, -n, 0.55f, out var hit) || Vector3.Dot(hit.normal, n) < 0.6f) continue;
                index[i] = Point(hit.point + hit.normal * 0.011f, hit.normal, uv);
            }
            for (int y = 0; y + 1 < Cells; y++)
                for (int x = 0; x + 1 < Cells; x++)
                {
                    int a = index[y * Cells + x], b = index[y * Cells + x + 1], c = index[(y + 1) * Cells + x + 1], d = index[(y + 1) * Cells + x];
                    if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                    Quad(_burn, a, b, c, d);
                }
        }

        void Hole(RaycastHit on, float half)
        {
            var n = on.normal;
            var u = Quaternion.AngleAxis(Random.Range(0f, 360f), n) * Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up).normalized * half;
            var v = Vector3.Cross(n, u);
            var p = on.point + n * 0.013f;
            Quad(_holes, Point(p - u - v, n, Vector2.zero), Point(p + u - v, n, Vector2.right), Point(p + u + v, n, Vector2.one), Point(p - u + v, n, Vector2.up));
        }

        int Point(Vector3 p, Vector3 n, Vector2 uv) { _at.Add(p); _out.Add(n); _uv.Add(uv); return _at.Count - 1; }

        void Quad(List<int> into, int a, int b, int c, int d)
        {
            if (Vector3.Dot(Vector3.Cross(_at[b] - _at[a], _at[c] - _at[a]), _out[a]) < 0f) (b, d) = (d, b);
            into.AddRange(new[] { a, b, c, a, c, d });
        }

        void Make()
        {
            if (!s_burn)
            {
                var lib = FxLibrary.Load();
                if (!lib) return;
                s_burn = new Material(lib.GroundMark) { name = "Trace d'explosion" };
                s_burn.SetTexture("_BaseMap", Soot());
                s_burn.SetColor("_BaseColor", new Color(0.035f, 0.032f, 0.03f, 0.94f));
                s_hole = new Material(lib.SteelMark) { name = "Éclat" };
                s_hole.SetColor("_BaseColor", new Color(0.5f, 0.48f, 0.45f, 0.95f));
            }
            _mesh = new Mesh { name = "Traces", subMeshCount = 2 };
            _mesh.SetVertices(_at);
            _mesh.SetNormals(_out);
            _mesh.SetUVs(0, _uv);
            var white = new Color32[_at.Count];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            _mesh.SetColors(white);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(_burn, 0);
            _mesh.SetTriangles(_holes, 1);
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { s_burn, s_hole };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Suie en étoile : noire au milieu, en rayons et en taches vers le bord.</summary>
        static Texture2D Soot()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Suie", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float x = (i % n + 0.5f) / n * 2f - 1f, y = (i / n + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float rays = Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + 20f, Mathf.Sin(a) * 2.2f + 20f) * 0.6f + Mathf.PerlinNoise(Mathf.Cos(a) * 6f + 40f, Mathf.Sin(a) * 6f + 40f) * 0.4f;
                float grain = Mathf.PerlinNoise(x * 9f + 60f, y * 9f + 60f);
                float edge = 0.5f + rays * 0.55f + (grain - 0.5f) * 0.35f;
                float ink = Mathf.SmoothStep(0f, 1f, (edge - d) / 0.62f) * Mathf.Lerp(0.6f, 1f, Mathf.PerlinNoise(x * 22f + 90f, y * 22f + 90f)) * Mathf.Clamp01((0.98f - d) * 8f);
                px[i] = new Color32(255, 255, 255, (byte)(255f * ink));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        void Update() { if (_city != City.Current) Destroy(gameObject); } // autre ville, ou retour au stand
        void OnDestroy() { if (_mesh) Destroy(_mesh); s_all.Remove(this); }
    }
}
