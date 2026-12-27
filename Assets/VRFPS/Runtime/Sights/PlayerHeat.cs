using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Chaleur d'un joueur vue par la lunette thermique, sur chaque machine : corps et mains à HeatModel.Player ; arme en
    /// tenue (une par main) chauffée par ses tirs (WeaponFiring.AnyShot, levé chez tous) puis refroidie. Les armes rangées
    /// (étuis) et leurs viseurs restent à la chaleur ambiante. Chaleur par exemplaire (deux armes du même modèle chauffent
    /// chacune de leurs tirs).
    /// </summary>
    public class PlayerHeat : MonoBehaviour
    {
        WeaponRig _rig;
        WeaponFiring _firing;
        readonly Dictionary<ItemId, float> _heat = new Dictionary<ItemId, float>();
        readonly List<ItemId> _items = new List<ItemId>();
        readonly Dictionary<WeaponView, List<Renderer>> _weapons = new Dictionary<WeaponView, List<Renderer>>();
        readonly Dictionary<WeaponView, float> _applied = new Dictionary<WeaponView, float>();
        readonly List<WeaponView> _views = new List<WeaponView>();
        int _hierarchyCount = -1;

        void Awake()
        {
            _rig = GetComponent<WeaponRig>();
            _firing = GetComponent<WeaponFiring>();
        }

        void OnEnable() => WeaponFiring.AnyShot += OnAnyShot;
        void OnDisable() => WeaponFiring.AnyShot -= OnAnyShot;

        void OnAnyShot(WeaponFiring firing, WeaponId id, Vector3 origin, Vector3 direction)
        {
            if (!firing || firing != _firing) return;
            var view = firing.ViewFor(id, origin); // deux armes du même modèle : celle dont la bouche a tiré
            if (view && !view.Item.IsNone) Shot(view.Item);
        }

        public void Shot(ItemId item) => _heat[item] = HeatModel.AfterShot(HeatOf(item));

        public float HeatOf(ItemId item) => _heat.TryGetValue(item, out var h) ? h : 0f;

        void LateUpdate()
        {
            _items.Clear();
            _items.AddRange(_heat.Keys);
            foreach (var item in _items)
            {
                float h = HeatModel.Cool(_heat[item], Time.deltaTime);
                if (h < 1e-4f) _heat.Remove(item); // refroidie : retour à 0
                else _heat[item] = h;
            }

            if (!SameViews() || transform.hierarchyCount != _hierarchyCount) Collect();

            foreach (var kv in _weapons)
            {
                if (!kv.Key) continue;
                float h = HeatOf(kv.Key.Item);
                float applied = _applied.TryGetValue(kv.Key, out var a) ? a : float.NaN;
                // NaN : renderers recollectés (une douille ou un viseur a changé la hiérarchie) : à reposer même chaude.
                if (!(float.IsNaN(applied) || Mathf.Abs(h - applied) > 1e-3f || (h == 0f && applied != 0f))) continue;
                foreach (var r in kv.Value) if (r) HeatSource.Set(r, h);
                _applied[kv.Key] = h;
            }
        }

        /// <summary>Chaleur d'une pièce du corps ; les étoffes et le gilet se distinguent dans le shader.</summary>
        public static float Of(Renderer r)
        {
            var body = r.GetComponentInParent<VRFPS.Net.PlayerBody>(true);
            return body && body.IsPack(r) ? HeatModel.Pack : HeatModel.Player;
        }

        bool SameViews()
        {
            var now = _rig ? _rig.Views : default;
            int n = now.Count;
            if (n != _views.Count) return false;
            for (int i = 0; i < n; i++) if (now[i] != _views[i]) return false;
            return true;
        }

        void Collect()
        {
            _views.Clear();
            if (_rig) foreach (var v in _rig.Views) if (v) _views.Add(v);
            _hierarchyCount = transform.hierarchyCount;
            _weapons.Clear();
            _applied.Clear();
            foreach (var v in _views) _weapons[v] = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var owner = r.GetComponentInParent<WeaponView>(true);
                if (owner)
                {
                    if (_weapons.TryGetValue(owner, out var list)) list.Add(r);
                }
                else if (!r.GetComponentInParent<OpticView>(true)) HeatSource.Set(r, Of(r));
            }
        }
    }
}
