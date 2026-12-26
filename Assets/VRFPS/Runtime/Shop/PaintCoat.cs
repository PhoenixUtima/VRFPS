using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Shop
{
    /// <summary>
    /// Couche de peinture sur une arme affichée : un second dessin de ses pièces, seulement si elle est peinte. Suit l'arme partout : en main, à
    /// l'étui, au sol, chez les autres joueurs.
    /// </summary>
    public sealed class PaintCoat : MonoBehaviour
    {
        static readonly int ToWeapon = Shader.PropertyToID("_ToWeapon"), Cuts = Shader.PropertyToID("_Cuts"), Whole = Shader.PropertyToID("_Whole"), Metals = Shader.PropertyToID("_Metals");
        static readonly int[] Paints = { Shader.PropertyToID("_Paint0"), Shader.PropertyToID("_Paint1"), Shader.PropertyToID("_Paint2"), Shader.PropertyToID("_Paint3") };
        static Shader s_shader;

        WeaponView _view;
        Material _body, _magazine;
        readonly List<(Renderer from, MeshRenderer coat)> _coats = new List<(Renderer, MeshRenderer)>();

        public PaintJob Job { get; private set; }

        /// <summary>Peint cette arme, ou lui rend son aspect d'origine.</summary>
        public static void Set(WeaponView view, PaintJob job)
        {
            if (!view) return;
            job = ShopRules.Clean(job);
            if (!view.TryGetComponent(out PaintCoat coat))
            {
                if (job.Bare) return;
                coat = view.gameObject.AddComponent<PaintCoat>();
                coat._view = view;
                coat.Build();
            }
            if (!coat.Job.Equals(job)) coat.Show(job);
        }

        void Build()
        {
            if (!s_shader) s_shader = Shader.Find("VRFPS/WeaponPaint");
            if (!s_shader) return;
            _body = new Material(s_shader) { name = "Peinture" };
            _magazine = new Material(s_shader) { name = "Peinture du chargeur" };
            var cuts = CutsOf(_view);
            _body.SetVector(Cuts, cuts);
            _magazine.SetFloat(Whole, (float)PaintZone.Magazine);
            foreach (var filter in _view.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent(out MeshRenderer from) || Skips(filter.transform)) continue;
                var go = new GameObject("Peinture");
                go.transform.SetParent(filter.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var look = IsMagazine(filter.transform) ? _magazine : _body;
                var all = new Material[filter.sharedMesh.subMeshCount];
                for (int i = 0; i < all.Length; i++) all[i] = look;
                r.sharedMaterials = all;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                _coats.Add((from, r));
            }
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

        bool IsMagazine(Transform t)
        {
            if (_view.Magazine && t.IsChildOf(_view.Magazine.transform)) return true;
            foreach (var o in _view.OtherMagazines) if (o.Model && t.IsChildOf(o.Model.transform)) return true;
            return false;
        }

        /// <summary>Ni l'éclair du tir, ni les repères lumineux, ni la balle dans la chambre.</summary>
        bool Skips(Transform t)
        {
            if (_view.MuzzleFlash && t.IsChildOf(_view.MuzzleFlash.transform)) return true;
            if (_view.MagWellGlow && t.IsChildOf(_view.MagWellGlow.transform)) return true;
            if (_view.ChamberRound && t.IsChildOf(_view.ChamberRound.transform)) return true;
            return t.GetComponentInParent<VRFPS.Sights.OpticView>(true);
        }

        void Show(PaintJob job)
        {
            Job = job;
            if (!_body) return;
            var metals = Vector4.zero;
            for (int z = 0; z < PaintJob.Zones; z++)
            {
                int c = job.Color((PaintZone)z);
                var paint = (Vector4)ShopRules.ColorOf(c).linear;
                paint.w = c == 0 ? 0f : 1f + job.Pattern((PaintZone)z);
                _body.SetVector(Paints[z], paint);
                _magazine.SetVector(Paints[z], paint);
                metals[z] = ShopRules.Metal(c);
            }
            _body.SetVector(Metals, metals);
            _magazine.SetVector(Metals, metals);
        }

        void LateUpdate()
        {
            if (!_body) return;
            var to = transform.worldToLocalMatrix;
            _body.SetMatrix(ToWeapon, to);
            _magazine.SetMatrix(ToWeapon, to);
            foreach (var (from, coat) in _coats)
                if (from && coat.enabled != (from.enabled && !Job.Bare)) coat.enabled = from.enabled && !Job.Bare;
        }

        void OnDestroy()
        {
            if (_body) Destroy(_body);
            if (_magazine) Destroy(_magazine);
        }
    }
}
