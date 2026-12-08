using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Plaque porte-chargeurs sur la poitrine, visible chez tous les joueurs d'après le miroir des munitions : une poche
    /// par type (<see cref="PlayerMagazines.Pouches"/>), le chargeur que la main prendrait dans chacune avec un compteur,
    /// et les chargeurs tenus en main. Placée comme les étuis, d'après la tête et le cap du corps.
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class ChestRig : NetworkBehaviour
    {
        /// <summary>Largeur du modèle de la plaque (m), mise à l'échelle selon le nombre de poches.</summary>
        public const float PlateWidth = 0.30f;

        public GameObject Plate;
        /// <summary>
        /// Poche (origine : là où se pose le haut du chargeur, un peu au-dessus de l'ouverture), avec un enfant « Glow »
        /// inactif.
        /// </summary>
        public GameObject Pouch;
        /// <summary>Modèles de chargeur, par <see cref="AmmoType"/> (Shell12 reste vide).</summary>
        public MagazineView[] MagazinePrefabs = new MagazineView[4];

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerMagazines _mags;
        Transform _plate;
        IReadOnlyList<ChestPouch> _builtFor;

        struct PouchShown { public AmmoType Type; public Transform View; public TextMeshPro Label; }
        readonly List<PouchShown> _pouches = new List<PouchShown>();
        readonly Dictionary<ItemId, MagazineView> _magViews = new Dictionary<ItemId, MagazineView>();
        readonly HashSet<ItemId> _wanted = new HashSet<ItemId>();
        readonly List<ItemId> _gone = new List<ItemId>();

        public Transform PlateView => _plate;
        public int PouchViewCount => _pouches.Count;

        public Transform PouchView(AmmoType t)
        {
            foreach (var p in _pouches) if (p.Type == t) return p.View;
            return null;
        }

        /// <summary>Chargeur affiché dans la poche : celui que la main prendrait (le plus plein).</summary>
        public MagazineView PouchMagView(AmmoType t)
        {
            var m = Shown(t);
            return m != null && _magViews.TryGetValue(m.Id, out var v) ? v : null;
        }

        public MagazineView HandMagView(HandSide hand)
        {
            var m = _mags ? _mags.Mirror.InHand(hand) : null;
            return m != null && _magViews.TryGetValue(m.Id, out var v) ? v : null;
        }

        /// <summary>« ×n » à partir de deux chargeurs, « ∞ » en créatif, sinon null.</summary>
        public string PouchLabel(AmmoType t)
        {
            if (!_mags || PouchView(t) == null) return null;
            if (_mags.Mirror.Settings.Mode == GameMode.Creative) return "∞";
            int n = _mags.Mirror.PouchMags(t).Count;
            return n >= 2 ? $"×{n}" : null;
        }

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _mags = GetComponent<PlayerMagazines>();
        }

        /// <summary>Chargeur de la poche que la main prendrait : le plus plein, à égalité le plus petit rang.</summary>
        MagazineState Shown(AmmoType t)
        {
            if (!_mags) return null;
            MagazineState best = null;
            foreach (var m in _mags.Mirror.PouchMags(t)) if (best == null || m.Rounds > best.Rounds) best = m;
            return best;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head || !_mags) return;
            var head = _avatar.Head.position;
            var yaw = _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);
            var pouches = _mags.Pouches;
            if (!ReferenceEquals(pouches, _builtFor)) RebuildPouches(pouches);
            PosePlate(head, yaw, pouches.Count);

            _wanted.Clear();
            for (int i = 0; i < _pouches.Count; i++)
            {
                var p = _pouches[i];
                var pose = ChestLayout.PouchPose(pouches[i], head, yaw);
                p.View.SetPositionAndRotation(pose.position, pose.rotation);
                if (p.Label) p.Label.text = PouchLabel(p.Type) ?? "";
                var m = Shown(p.Type);
                if (m == null) continue;
                var v = ViewFor(m);
                if (v) v.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
            foreach (HandSide hand in new[] { HandSide.Left, HandSide.Right })
            {
                var m = _mags.Mirror.InHand(hand);
                if (m == null) continue;
                var v = ViewFor(m);
                if (v) HoldAt(v, _avatar.GripFrame(hand));
            }
            _gone.Clear();
            foreach (var kv in _magViews) if (!_wanted.Contains(kv.Key)) _gone.Add(kv.Key);
            foreach (var id in _gone)
            {
                if (_magViews[id]) Destroy(_magViews[id].gameObject);
                _magViews.Remove(id);
            }
        }

        /// <summary>Copie affichée de ce chargeur (réutilisée par numéro), ou null sans modèle.</summary>
        MagazineView ViewFor(MagazineState m)
        {
            _wanted.Add(m.Id);
            if (_magViews.TryGetValue(m.Id, out var v) && v && v.Type == m.Type) return v;
            if (v) Destroy(v.gameObject);
            var prefab = (int)m.Type < MagazinePrefabs.Length ? MagazinePrefabs[(int)m.Type] : null;
            if (!prefab) { _magViews.Remove(m.Id); return null; }
            v = Instantiate(prefab, transform);
            v.name = $"Magazine {m.Type} {m.Id}";
            v.Item = m.Id;
            StripColliders(v.gameObject);
            _magViews[m.Id] = v;
            return v;
        }

        /// <summary>Le point de prise du chargeur sur le repère de prise de la main.</summary>
        static void HoldAt(MagazineView v, Transform frame)
        {
            var root = v.transform;
            if (!v.GripPoint) { root.SetPositionAndRotation(frame.position, frame.rotation); return; }
            var localRot = Quaternion.Inverse(root.rotation) * v.GripPoint.rotation;
            var localPos = root.InverseTransformPoint(v.GripPoint.position);
            var rot = frame.rotation * Quaternion.Inverse(localRot);
            root.SetPositionAndRotation(frame.position - rot * Vector3.Scale(root.lossyScale, localPos), rot);
        }

        void PosePlate(Vector3 head, Quaternion yaw, int pouchCount)
        {
            if (!Plate) return;
            if (!_plate)
            {
                _plate = Instantiate(Plate, transform).transform;
                _plate.name = "ChestPlate";
                StripColliders(_plate.gameObject);
            }
            var center = head + yaw * new Vector3(0f, -ChestLayout.PlateDrop - 0.05f, ChestLayout.PlateForward - 0.02f);
            _plate.SetPositionAndRotation(center, yaw);
            float width = Mathf.Max(2, pouchCount) * ChestLayout.PouchPitch + 0.075f;
            _plate.localScale = new Vector3(width / PlateWidth, 1f, 1f);
        }

        void RebuildPouches(IReadOnlyList<ChestPouch> pouches)
        {
            _builtFor = pouches;
            foreach (var p in _pouches) if (p.View) Destroy(p.View.gameObject);
            _pouches.Clear();
            if (!Pouch) return;
            foreach (var cp in pouches)
            {
                var view = Instantiate(Pouch, transform).transform;
                view.name = "Pouch " + cp.Type;
                StripColliders(view.gameObject);
                _pouches.Add(new PouchShown { Type = cp.Type, View = view, Label = CreateLabel(view) });
            }
        }

        /// <summary>Compteur sur le bord avant de la poche, tourné vers les yeux du porteur qui baisse la tête.</summary>
        static TextMeshPro CreateLabel(Transform pouch)
        {
            var text = new GameObject("Count").AddComponent<TextMeshPro>();
            text.transform.SetParent(pouch, false);
            text.transform.localPosition = new Vector3(0f, -0.035f, 0.024f);
            text.transform.localRotation = Quaternion.Euler(72f, 0f, 0f);
            text.rectTransform.sizeDelta = new Vector2(0.06f, 0.03f);
            text.fontSize = 0.2f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.92f, 0.9f, 0.82f);
            return text;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        public override void OnNetworkDespawn()
        {
            if (_plate) Destroy(_plate.gameObject);
            _plate = null;
            foreach (var p in _pouches) if (p.View) Destroy(p.View.gameObject);
            _pouches.Clear();
            foreach (var v in _magViews.Values) if (v) Destroy(v.gameObject);
            _magViews.Clear();
            _builtFor = null;
        }
    }
}
