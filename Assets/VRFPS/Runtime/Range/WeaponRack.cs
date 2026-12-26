using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Range
{
    /// <summary>
    /// Râtelier mural d'un poste (objet local, pas réseau) : un emplacement par modèle, avec une copie de l'arme
    /// debout, canon vers le haut et poignée vers le tireur. Main fermée sur un emplacement → un exemplaire neuf en main
    /// (<see cref="PlayerLoadout.TakeFromRack"/>) ; arme lâchée devant l'emplacement de son modèle → reposée
    /// (<see cref="PlayerLoadout.ReturnToRack"/>). Copie grisée quand le joueur local ne peut pas en prendre.
    /// </summary>
    public class WeaponRack : MonoBehaviour
    {
        public static readonly List<WeaponRack> All = new List<WeaponRack>();

        /// <summary>Écart entre deux armes debout (plus que <see cref="RackRules.ReturnReach"/>).</summary>
        public const float SlotSpacing = 0.26f;
        /// <summary>Colonnes : une par arme longue, le pistolet au-dessus de la mitraillette, plus courte.</summary>
        public const int Columns = 6;
        /// <summary>Hauteur de la tablette où posent les crosses ; de la poignée du pistolet.</summary>
        public const float Shelf = 0.55f, PistolGrip = 1.35f;
        /// <summary>Largeur du cadre.</summary>
        public const float Width = Columns * SlotSpacing + 0.06f;
        /// <summary>Assombrissement d'une copie qu'on ne peut pas prendre.</summary>
        public const float GreyFactor = 0.3f;

        /// <summary>Point de prise (poignée de la copie), un par <see cref="WeaponId"/>, dans l'ordre du catalogue.</summary>
        public Transform[] Slots = new Transform[0];

        WeaponView[] _copies;
        bool[] _greyed;
        PlayerLoadout _local;
        float _nextSearch;
        MaterialPropertyBlock _block;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static int ModelCount => Enum.GetValues(typeof(WeaponId)).Length;

        /// <summary>
        /// Poignée d'une arme, dans le repère du râtelier. Armes debout : canon vers le haut, crosse sur la tablette, poignée vers le tireur
        /// (côté −z local).
        /// </summary>
        public static Vector3 GripOf(WeaponId w)
        {
            // Colonne, et longueur de l'arme derrière sa poignée.
            var (column, back) = w switch
            {
                WeaponId.Pistol => (0, PistolGrip - Shelf),
                WeaponId.Smg => (0, 0.274f),
                WeaponId.Carbine => (1, 0.314f),
                WeaponId.Rifle => (2, 0.314f),
                WeaponId.Dmr => (3, 0.314f),
                WeaponId.Shotgun => (4, 0.314f),
                WeaponId.Sniper => (5, 0.374f),
                _ => throw new ArgumentOutOfRangeException(nameof(w), w, "arme sans place au râtelier"),
            };
            return new Vector3((column - (Columns - 1) * 0.5f) * SlotSpacing, Shelf + back, 0f);
        }

        /// <summary>Emplacements, un par arme.</summary>
        public void CreateSlots()
        {
            int n = ModelCount;
            Slots = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var s = new GameObject($"Slot {(WeaponId)i}").transform;
                s.SetParent(transform, false);
                s.localPosition = GripOf((WeaponId)i);
                s.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                Slots[i] = s;
            }
        }

        /// <summary>Râtelier nu (emplacements, sans maillage) pour les tests.</summary>
        public static WeaponRack CreateForTests(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("WeaponRack");
            go.transform.SetPositionAndRotation(position, rotation);
            var rack = go.AddComponent<WeaponRack>();
            rack.CreateSlots();
            return rack;
        }

        /// <summary>Modèle de l'emplacement le plus proche de la paume, à moins de <paramref name="reach"/>.</summary>
        public WeaponId? SlotAt(Vector3 palm, float reach)
        {
            WeaponId? best = null;
            float bestD = reach;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i]) continue;
                float d = Vector3.Distance(Slots[i].position, palm);
                if (d <= bestD) { bestD = d; best = (WeaponId)i; }
            }
            return best;
        }

        /// <summary>Paume à moins de <paramref name="reach"/> de l'emplacement de ce modèle.</summary>
        public bool Near(Vector3 palm, WeaponId model, float reach)
        {
            int i = (int)model;
            return i < Slots.Length && Slots[i] && Vector3.Distance(Slots[i].position, palm) <= reach;
        }

        /// <summary>Emplacement à portée sur n'importe quel râtelier.</summary>
        public static WeaponId? AnySlotAt(Vector3 palm, float reach)
        {
            foreach (var r in All) if (r && r.SlotAt(palm, reach) is WeaponId m) return m;
            return null;
        }

        public static bool AnyNear(Vector3 palm, WeaponId model, float reach)
        {
            foreach (var r in All) if (r && r.Near(palm, model, reach)) return true;
            return false;
        }

        /// <summary>Copie exposée de ce modèle (null avant le premier <see cref="Refresh"/>).</summary>
        public WeaponView CopyOf(WeaponId model) => _copies != null && (int)model < _copies.Length ? _copies[(int)model] : null;

        public bool IsGreyed(WeaponId model) => _greyed != null && (int)model < _greyed.Length && _greyed[(int)model];

        void Update()
        {
            if ((!_local || !_local.IsSpawned) && Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 0.5f;
                _local = null;
                foreach (var l in FindObjectsByType<PlayerLoadout>(FindObjectsSortMode.None))
                    if (l.IsSpawned && l.IsOwner) { _local = l; break; }
            }
            if (_local) Refresh(_local);
        }

        /// <summary>Copies (une fois, d'après les prefabs du joueur local) et gris selon ce qu'il peut prendre.</summary>
        public void Refresh(PlayerLoadout local)
        {
            if (!local) return;
            if (_copies == null)
            {
                var rig = local.GetComponent<WeaponRig>();
                var mount = local.GetComponent<OpticMount>();
                if (!rig) return;
                BuildCopies(rig.Prefabs, mount ? mount.Prefabs : null, false);
                AddLamp();
            }
            for (int i = 0; i < _greyed.Length; i++) SetGreyed(i, !local.CanTakeFromRack((WeaponId)i));
        }

        /// <summary>Pose une copie de chaque modèle sur son emplacement, viseur d'origine monté, poignée sur le point de prise.</summary>
        public void BuildCopies(WeaponView[] prefabs, OpticView[] optics, bool keepColliders)
        {
            if (_copies != null)
                foreach (var c in _copies) if (c) DestroyCopy(c.gameObject);
            _copies = new WeaponView[Slots.Length];
            _greyed = new bool[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                var prefab = prefabs != null && i < prefabs.Length ? prefabs[i] : null;
                if (!prefab || !Slots[i]) continue;
                var spec = WeaponCatalog.Get((WeaponId)i);
                var slot = WeaponSlotNet.From(WeaponState.CreateDefault(ItemId.None, spec));
                var copy = WeaponDisplay.BuildCopy(prefab, optics, slot, Slots[i], keepColliders);
                copy.name = $"Copy {(WeaponId)i}";
                if (copy.GripPoint) copy.transform.position -= copy.GripPoint.position - Slots[i].position;
                foreach (var b in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (b != copy) b.enabled = false;
                _copies[i] = copy;
            }
        }

        /// <summary>Des armes noires à l'ombre d'un auvent ne se distinguent pas : une réglette au-dessus, qui n'éclaire que le râtelier.</summary>
        void AddLamp()
        {
            var lamp = new GameObject("Réglette").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0f, 2.05f, -0.95f);
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.95f, 1.05f));
            lamp.type = LightType.Spot;
            lamp.spotAngle = 100f;
            lamp.innerSpotAngle = 60f;
            lamp.range = 3f;
            lamp.intensity = LampPower;
            lamp.color = new Color(1f, 0.94f, 0.85f);
            lamp.shadows = LightShadows.None;
        }

        const float LampPower = 2.5f;

        static void DestroyCopy(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        void SetGreyed(int i, bool greyed)
        {
            if (_greyed[i] == greyed || !_copies[i]) { _greyed[i] = greyed; return; }
            _greyed[i] = greyed;
            _block ??= new MaterialPropertyBlock();
            foreach (var r in _copies[i].GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (!greyed || !mats[m] || !mats[m].HasProperty("_BaseColor")) { r.SetPropertyBlock(null, m); continue; }
                    _block.Clear();
                    var c = mats[m].GetColor("_BaseColor");
                    _block.SetColor("_BaseColor", new Color(c.r * GreyFactor, c.g * GreyFactor, c.b * GreyFactor, c.a));
                    r.SetPropertyBlock(_block, m);
                }
            }
        }
    }
}
