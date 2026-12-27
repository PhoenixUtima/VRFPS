using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;

namespace VRFPS.Urban
{
    /// <summary>
    /// Meubles des bâtiments, mobilier des rues, et leurs collisions. Chaque modèle n'existe qu'une fois et se redessine par lots, dedans seulement près du joueur : les fondre dans la ville
    /// prendrait des centaines de mégaoctets. Les collisions sont des boîtes, partout, comme pour les murs.
    /// </summary>
    public sealed class CityFurnishing : MonoBehaviour
    {
        /// <summary>Chez soi, et chez les voisins par une fenêtre : là, seulement les gros meubles à peu près à sa hauteur (m). En zoomant, plus loin.</summary>
        const float Far = 24f, FarOnPhone = 14f, NextDoor = 16f, NextDoorOnPhone = 9f, NextDoorHeight = 5f, SmallShare = 0.5f;
        /// <summary>Dehors : gros mobilier et petits objets ; leur ombre (m).</summary>
        const float Street = 190f, StreetOnPhone = 80f, StreetSmall = 70f, StreetSmallOnPhone = 32f, ShadowUntil = 28f;
        /// <summary>Marge autour du regard : la tête tourne encore entre le tri et l'image.</summary>
        const float Margin = 2.5f;

        sealed class Look
        {
            public Mesh Mesh;
            public Material[] Mats;
            public bool Small;
            /// <summary>Plus grande dimension (m).</summary>
            public float Size;
            /// <summary>Places à dessiner, par niveau de détail ; dehors, celles qui font de l'ombre à part.</summary>
            public readonly List<Matrix4x4>[] At = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        }

        struct Item { public Matrix4x4 Place; public Vector3 At; public Look Look; public int Index; public byte List; }

        sealed class Group
        {
            public Vector3 Middle;
            public float Radius;
            public CityBuilding Building;
            public readonly List<Item> Items = new List<Item>();
        }

        readonly Dictionary<(FurnitureKind, int), Look> _looks = new Dictionary<(FurnitureKind, int), Look>();
        readonly List<Group> _groups = new List<Group>();
        readonly List<Item> _near = new List<Item>();
        readonly Plane[] _view = new Plane[6];
        Matrix4x4[] _batch = new Matrix4x4[64];
        Material[] _materials;
        List<Object> _owned;
        FurnitureModels _models;
        float _nextGather;

        // ---------- Meubles d'intérieur, un par un ----------

        /// <summary>Meubles d'intérieur dans l'ordre du plan : même numéro sur toutes les machines.</summary>
        readonly List<Furnished> _inside = new List<Furnished>();
        readonly List<List<Collider>> _boxes = new List<List<Collider>>();
        readonly HashSet<int> _lifted = new HashSet<int>();
        readonly Dictionary<Collider, (FurnitureKind kind, int index)> _of = new Dictionary<Collider, (FurnitureKind, int)>();

        public int Inside => _inside.Count;
        public Furnished Get(int index) => _inside[index];
        /// <summary>Sa place d'origine (monde).</summary>
        public Pose Home(int index) => new Pose(transform.position + _inside[index].At, Quaternion.Euler(0f, _inside[index].Yaw, 0f));

        /// <summary>Meuble auquel cette collision appartient ; numéro −1 : dehors, il ne bouge pas.</summary>
        public bool Find(Collider c, out FurnitureKind kind, out int index)
        {
            bool found = _of.TryGetValue(c, out var f);
            (kind, index) = found ? f : (default, -1);
            return found;
        }

        /// <summary>Ces collisions sont celles d'un meuble déplacé.</summary>
        public void Claim(Collider c, int index) => _of[c] = (_inside[index].Kind, index);
        public void Forget(Collider c) => _of.Remove(c);

        /// <summary>Retire un meuble de sa place d'origine (il est ailleurs), ou l'y remet.</summary>
        public void Lift(int index, bool away)
        {
            if (away ? !_lifted.Add(index) : !_lifted.Remove(index)) return;
            foreach (var c in _boxes[index]) c.enabled = !away;
            _nextGather = 0f;
        }

        /// <summary>Un modèle tout fait pour quelques pièces ; il disparaît avec la ville.</summary>
        public GameObject Show(string name, Transform parent, List<CityPiece> pieces)
        {
            var mats = new List<CityMat>();
            var mesh = CityMesher.Bake(name, pieces, mats);
            _owned.Add(mesh);
            return CityMesher.Show(name, parent, mesh, mats.ConvertAll(m => _materials[(int)m]).ToArray());
        }

        /// <summary>Le même, fait dans Blender : garni, nu, ou un des objets posés dessus. Faux : ce meuble n'a pas de modèle.</summary>
        public bool ModelOf(FurnitureKind kind, int look, out FurnitureModels.Entry model)
        {
            bool has = _models && _models.Has(kind);
            model = has ? _models.Of(kind, look) : default;
            return has;
        }

        /// <summary>Meubles en tout (journal, essais).</summary>
        public int Count { get; private set; }

        public IEnumerable<int> Raise(CityPlan plan, CityFurniture all, Material[] materials, FurnitureModels models, List<Object> owned)
        {
            _materials = materials;
            _models = models;
            _owned = owned;
            for (int i = 0; i < plan.Buildings.Count; i++)
            {
                var b = plan.Buildings[i];
                Stand(all.Indoors[i], b);
                Stand(all.Around[i], null);
                yield return i;
            }
            // Les rues par petits groupes.
            for (int i = 0; i < all.Streets.Count; i += 16)
            {
                Stand(all.Streets.GetRange(i, Mathf.Min(16, all.Streets.Count - i)), null);
                yield return i;
            }
        }

        void Stand(List<Furnished> list, CityBuilding inside)
        {
            if (list.Count == 0) return;
            Count += list.Count;
            var g = new Group { Building = inside };
            var sum = Vector3.zero;
            // Un seul objet porte les boîtes d'un bâtiment : les quarts de tour n'échangent que largeur et profondeur.
            float yaw = list[0].Yaw;
            var body = new GameObject("Meubles");
            body.transform.SetParent(transform, false);
            body.transform.SetLocalPositionAndRotation(list[0].At, Quaternion.Euler(0f, yaw, 0f));
            foreach (var f in list)
            {
                int index = -1;
                if (inside != null)
                {
                    index = _inside.Count;
                    _inside.Add(f);
                    _boxes.Add(new List<Collider>());
                }
                var turn = Quaternion.Euler(0f, f.Yaw, 0f);
                var at = transform.position + f.At;
                var lying = FurnitureMoves.Lying(f.Kind, f.Tip); // debout : rien ne change
                if (inside != null || (_models && _models.Has(f.Kind))) g.Items.Add(new Item { At = at, Place = Matrix4x4.TRS(at + turn * lying.position, turn * lying.rotation, Vector3.one), Look = LookOf(f), Index = index });
                sum += at;
                float quarter = Mathf.DeltaAngle(yaw, f.Yaw) / 90f;
                bool square = Mathf.Abs(quarter - Mathf.Round(quarter)) < 0.001f;
                var on = body;
                if (!square && !Furniture.Soft(f.Kind))
                {
                    on = new GameObject("Meuble");
                    on.transform.SetParent(body.transform, false);
                    on.transform.SetPositionAndRotation(at, turn);
                }
                foreach (var solid in Furniture.Solids(f.Kind))
                {
                    var wide = lying.rotation * solid.size;
                    var part = new Bounds(lying.position + lying.rotation * solid.center, new Vector3(Mathf.Abs(wide.x), Mathf.Abs(wide.y), Mathf.Abs(wide.z)));
                    var box = on.AddComponent<BoxCollider>();
                    _of[box] = (f.Kind, index);
                    if (index >= 0) _boxes[index].Add(box);
                    if (!square) { box.center = part.center; box.size = part.size; continue; }
                    var local = Quaternion.Euler(0f, Mathf.Round(quarter) * 90f, 0f);
                    box.center = Quaternion.Euler(0f, -yaw, 0f) * (f.At - list[0].At) + local * part.center;
                    box.size = Mathf.RoundToInt(quarter) % 2 == 0 ? part.size : new Vector3(part.size.z, part.size.y, part.size.x);
                }
            }
            if (g.Items.Count == 0) return; // dessiné avec la ville
            g.Middle = sum / list.Count;
            foreach (var i in g.Items) g.Radius = Mathf.Max(g.Radius, Vector3.Distance(i.At, g.Middle));
            _groups.Add(g);
        }

        Look LookOf(in Furnished f)
        {
            var key = (f.Kind, (int)f.Look);
            if (_looks.TryGetValue(key, out var l)) return l;
            var size = Furniture.Size(f.Kind);
            float most = Mathf.Max(size.x, size.y, size.z);
            l = new Look { Size = most, Small = most < 1f || f.Kind == FurnitureKind.Litter };
            if (ModelOf(f.Kind, f.Look, out var model)) { l.Mesh = model.Full; l.Mats = new[] { model.Look }; }
            else
            {
                var mats = new List<CityMat>();
                _owned.Add(l.Mesh = CityMesher.Bake($"Meuble {f.Kind} {f.Look}", Furniture.Model(f.Kind, f.Look), mats));
                l.Mats = mats.ConvertAll(m => _materials[(int)m]).ToArray();
            }
            return _looks[key] = l;
        }

        void Update()
        {
            if (_looks.Count == 0 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var eye = Camera.main;
            if (!eye) return;
            if (Time.time >= _nextGather)
            {
                _nextGather = Time.time + 0.25f;
                float zoom = eye.stereoEnabled ? 1f : Mathf.Clamp(60f / Mathf.Max(5f, eye.fieldOfView), 1f, 3f);
                Gather(eye.transform.position, (Application.isMobilePlatform ? FarOnPhone : Far) * zoom, (Application.isMobilePlatform ? NextDoorOnPhone : NextDoor) * zoom);
            }
            Sort(eye);
            foreach (var l in _looks.Values) for (int d = 0; d < l.At.Length; d++)
            {
                var places = l.At[d];
                if (places.Count == 0) continue;
                if (_batch.Length < places.Count) _batch = new Matrix4x4[Mathf.NextPowerOfTwo(places.Count)];
                places.CopyTo(_batch);
                for (int s = 0; s < l.Mats.Length; s++)
                {
                    var how = new RenderParams(l.Mats[s])
                    {
                        worldBounds = new Bounds(City.Center, new Vector3(400f, 200f, 400f)), receiveShadows = true, lightProbeUsage = LightProbeUsage.BlendProbes,
                        reflectionProbeUsage = ReflectionProbeUsage.BlendProbes, shadowCastingMode = d >= 3 ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        forceMeshLod = (short)Mathf.Min(d % 3, l.Mesh.lodCount - 1),
                    };
                    for (int first = 0; first < places.Count; first += 500) Graphics.RenderMeshInstanced(how, l.Mesh, s, _batch, Mathf.Min(500, places.Count - first), first);
                }
            }
        }

        /// <summary>Range ce qui est dans le regard avec ses semblables.</summary>
        void Sort(Camera eye)
        {
            foreach (var l in _looks.Values) foreach (var a in l.At) a.Clear();
            if (eye) GeometryUtility.CalculateFrustumPlanes(eye.cullingMatrix, _view);
            foreach (var i in _near)
            {
                bool seen = true;
                for (int k = 0; eye && seen && k < 4; k++) seen = _view[k].GetDistanceToPoint(i.At) > -Margin;
                if (seen) i.Look.At[i.List].Add(i.Place);
            }
        }

        void Gather(Vector3 eye, float own, float next)
        {
            _near.Clear();
            foreach (var g in _groups)
            {
                if (g.Building == null) { GatherStreet(g, eye, own); continue; }
                bool home = g.Building.Ground.Distance(new Vector2(eye.x - City.Center.x, eye.z - City.Center.z)) <= 0f;
                float far = home ? own : next;
                if ((g.Middle - eye).sqrMagnitude > (far + g.Radius) * (far + g.Radius)) continue;
                // Chez soi : son étage et ceux d'à côté, les planchers cachent le reste.
                float storeys = home ? g.Building.StoreyHeight * 1.6f : NextDoorHeight;
                foreach (var i in g.Items)
                {
                    if ((!home && i.Look.Small) || _lifted.Contains(i.Index)) continue;
                    float reach = i.Look.Small ? far * SmallShare : far;
                    if ((i.At - eye).sqrMagnitude < reach * reach && Mathf.Abs(i.At.y + 1.5f - eye.y) < storeys) Keep(i, Vector3.Distance(i.At, eye) * Far / own, false);
                }
            }
        }

        /// <summary>Dehors : de loin, seulement ce qui se voit encore, et allégé.</summary>
        void GatherStreet(Group g, Vector3 eye, float own)
        {
            bool phone = Application.isMobilePlatform;
            float zoom = own / (phone ? FarOnPhone : Far), big = (phone ? StreetOnPhone : Street) * zoom, small = (phone ? StreetSmallOnPhone : StreetSmall) * zoom;
            if ((g.Middle - eye).sqrMagnitude > (big + g.Radius) * (big + g.Radius)) return;
            foreach (var i in g.Items)
            {
                float far = (i.At - eye).magnitude;
                if (far < (i.Look.Small ? small : big)) Keep(i, far / zoom, far < ShadowUntil && !phone);
            }
        }

        void Keep(Item i, float distance, bool shadow)
        {
            i.List = (byte)(FurnitureModels.Detail(distance, Mathf.Clamp(i.Look.Size, 0.6f, 2f)) + (shadow ? 3 : 0));
            _near.Add(i);
        }

        /// <summary>Éditeur (captures) : de vrais objets autour de ce point.</summary>
        public void Freeze(Vector3 eye, float far)
        {
            Gather(eye, far, far);
            Sort(null);
            foreach (var l in _looks.Values)
                foreach (var a in l.At) foreach (var m in a) CityMesher.Show("Meuble vu", transform, l.Mesh, l.Mats).transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
        }
    }
}
