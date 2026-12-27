using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>
    /// Couche de peinture sur une arme affichée : un second dessin de ses pièces, seulement si elle est peinte. Suit l'arme partout : en main, à
    /// l'étui, au sol, chez les autres joueurs. Elle lit la matière cuite de chaque pièce : son relief, et ce qui ne se peint pas.
    /// </summary>
    public sealed class PaintCoat : MonoBehaviour
    {
        static readonly int ToWeapon = Shader.PropertyToID("_ToWeapon"), Cuts = Shader.PropertyToID("_Cuts"), Whole = Shader.PropertyToID("_Whole"), Metals = Shader.PropertyToID("_Metals"), GripMetal = Shader.PropertyToID("_GripMetal"), WearId = Shader.PropertyToID("_Wear");
        static readonly int[] Paints = { Shader.PropertyToID("_Paint0"), Shader.PropertyToID("_Paint1"), Shader.PropertyToID("_Paint2"), Shader.PropertyToID("_Paint3"), Shader.PropertyToID("_Paint4") };
        static Shader s_shader;

        WeaponView _view;
        /// <summary>Une couche par matière cuite, et à part pour les chargeurs (une seule zone).</summary>
        readonly Dictionary<(Material, bool), Material> _looks = new Dictionary<(Material, bool), Material>();
        static readonly int[] Maps = { Shader.PropertyToID("_BaseMap"), Shader.PropertyToID("_BumpMap"), Shader.PropertyToID("_MetallicGlossMap") };
        readonly List<(Renderer from, MeshRenderer coat)> _coats = new List<(Renderer, MeshRenderer)>();

        public PaintJob Job { get; private set; }

        /// <summary>Peint cette arme, ou lui rend son aspect d'origine.</summary>
        public static void Set(WeaponView view, PaintJob job)
        {
            if (!view) return;
            job = ShopRules.Clean(job);
            bool changed = GripKit.Set(view, job);
            if (!view.TryGetComponent(out PaintCoat coat))
            {
                if (job.Bare && job.Wear == 0) return;
                coat = view.gameObject.AddComponent<PaintCoat>();
                coat._view = view;
            }
            if (changed) coat.Strip();
            if (coat._coats.Count == 0) coat.Build();
            if (changed || !coat.Job.Equals(job)) coat.Show(job);
        }

        /// <summary>Retire la couche : les pièces dessous ont changé.</summary>
        void Strip()
        {
            foreach (var (_, coat) in _coats)
                if (coat) { coat.gameObject.SetActive(false); coat.transform.SetParent(null, false); Destroy(coat.gameObject); }
            _coats.Clear();
        }

        void Build()
        {
            if (!s_shader) s_shader = Shader.Find("VRFPS/WeaponPaint");
            if (!s_shader) return;
            var cuts = CutsOf(_view);
            foreach (var (filter, magazine) in new List<(MeshFilter, bool)>(PartsOf(_view)))
            {
                var from = filter.GetComponent<MeshRenderer>();
                var go = new GameObject("Peinture");
                go.transform.SetParent(filter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var all = from.sharedMaterials;
                for (int i = 0; i < all.Length; i++) all[i] = LookOver(all[i], magazine, cuts);
                r.sharedMaterials = all;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                _coats.Add((from, r));
            }
        }

        Material LookOver(Material own, bool magazine, Vector4 cuts)
        {
            if (_looks.TryGetValue((own, magazine), out var look)) return look;
            look = new Material(s_shader) { name = "Peinture" };
            foreach (int map in Maps) if (own && own.HasProperty(map) && own.GetTexture(map)) look.SetTexture(map, own.GetTexture(map));
            look.SetVector(Cuts, cuts);
            look.SetFloat(Whole, magazine ? (float)PaintZone.Magazine : -1f);
            return _looks[(own, magazine)] = look;
        }

        /// <summary>Crosse derrière la poignée, avant à partir du garde-main. Sans crosse ni garde-main : tout est « corps ».</summary>
        public static Vector4 CutsOf(WeaponView view)
        {
            float back = float.PositiveInfinity, front = float.NegativeInfinity;
            if (view.BodyParts != null)
                foreach (var b in view.BodyParts) { back = Mathf.Min(back, b.min.z); front = Mathf.Max(front, b.max.z); }
            float grip = view.GripPoint ? view.transform.InverseTransformPoint(view.GripPoint.position).z : 0f;
            float guard = view.BarrelPoint ? view.transform.InverseTransformPoint(view.BarrelPoint.position).z : grip + 0.12f;
            bool stock = grip - back > 0.15f;
            return new Vector4(stock ? grip - 0.06f : back - 1f, front - grip > 0.12f ? Mathf.Lerp(grip, guard, 0.55f) : front + 1f, 0f, 0f);
        }

        /// <summary>Zones que cette arme possède, un bit chacune.</summary>
        public static int ZonesOf(WeaponView view)
        {
            var cuts = CutsOf(view);
            var box = WeaponDisplay.LocalBounds(view);
            int zones = 1 << (int)PaintZone.Body | 1 << (int)PaintZone.Grip;
            if (cuts.y < box.max.z) zones |= 1 << (int)PaintZone.Guard;
            if (cuts.x > box.min.z) zones |= 1 << (int)PaintZone.Stock;
            if (view.Magazine) zones |= 1 << (int)PaintZone.Magazine;
            return zones;
        }

        /// <summary>Pièces qui se peignent ; vrai : c'est un chargeur.</summary>
        public static IEnumerable<(MeshFilter part, bool magazine)> PartsOf(WeaponView view)
        {
            foreach (var f in view.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh && f.TryGetComponent(out MeshRenderer _) && !Skips(view, f.transform)) yield return (f, IsMagazine(view, f.transform));
        }

        static bool IsMagazine(WeaponView _view, Transform t)
        {
            if (_view.Magazine && t.IsChildOf(_view.Magazine.transform)) return true;
            foreach (var o in _view.OtherMagazines) if (o.Model && t.IsChildOf(o.Model.transform)) return true;
            return false;
        }

        /// <summary>Ni l'éclair du tir, ni les repères lumineux, ni la balle dans la chambre, ni la bande transparente des chargeurs.</summary>
        static bool Skips(WeaponView _view, Transform t)
        {
            if (t.TryGetComponent(out MagazineWindow _)) return true;
            if (_view.MuzzleFlash && t.IsChildOf(_view.MuzzleFlash.transform)) return true;
            if (_view.MagWellGlow && t.IsChildOf(_view.MagWellGlow.transform)) return true;
            if (_view.ChamberRound && t.IsChildOf(_view.ChamberRound.transform)) return true;
            return t.GetComponentInParent<VRFPS.Sights.OpticView>(true);
        }

        void Show(PaintJob job)
        {
            Job = job;
            var metals = Vector4.zero;
            for (int z = 0; z < PaintJob.Zones; z++)
            {
                int c = job.Color((PaintZone)z);
                var paint = (Vector4)ShopRules.ColorOf(c).linear;
                paint.w = c == 0 ? 0f : 1f + job.Pattern((PaintZone)z);
                foreach (var look in _looks.Values) look.SetVector(Paints[z], paint);
                if (z < 4) metals[z] = ShopRules.Metal(c); else foreach (var look in _looks.Values) look.SetFloat(GripMetal, ShopRules.Metal(c));
            }
            foreach (var look in _looks.Values) { look.SetVector(Metals, metals); look.SetFloat(WearId, job.Wear / 15f); }
        }

        bool Seen => !Job.Bare || Job.Wear > 0;

        void LateUpdate()
        {
            if (_looks.Count == 0) return;
            var to = transform.worldToLocalMatrix;
            foreach (var look in _looks.Values) look.SetMatrix(ToWeapon, to);
            foreach (var (from, coat) in _coats)
                if (from && coat.enabled != (from.enabled && Seen)) coat.enabled = from.enabled && Seen;
        }

        void OnDestroy()
        {
            foreach (var look in _looks.Values) if (look) Destroy(look);
        }
    }
}
