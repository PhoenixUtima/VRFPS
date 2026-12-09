using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Chaleur d'un joueur vue par la lunette thermique, sur chaque machine : corps et mains à HeatModel.Player ; arme en
    /// tenue (une par main) chauffée par ses tirs (WeaponFiring.AnyShot, levé chez tous) puis refroidie. Les armes rangées
    /// (étuis) et leurs viseurs restent à la chaleur ambiante. Chaleur par modèle d'arme.
    /// </summary>
    public class PlayerHeat : MonoBehaviour
    {
        WeaponRig _rig;
        WeaponFiring _firing;
        readonly float[] _heat = new float[System.Enum.GetValues(typeof(WeaponId)).Length];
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
            if (firing && firing == _firing) Shot(id);
        }

        public void Shot(WeaponId id)
        {
            if ((int)id < _heat.Length) _heat[(int)id] = HeatModel.AfterShot(_heat[(int)id]);
        }

        public float HeatOf(WeaponId id) => (int)id < _heat.Length ? _heat[(int)id] : 0f;

        void LateUpdate()
        {
            for (int i = 0; i < _heat.Length; i++) _heat[i] = HeatModel.Cool(_heat[i], Time.deltaTime);

            if (!SameViews() || transform.hierarchyCount != _hierarchyCount) Collect();

            foreach (var kv in _weapons)
            {
                if (!kv.Key) continue;
                float h = HeatOf(kv.Key.Id);
                float applied = _applied.TryGetValue(kv.Key, out var a) ? a : float.NaN;
                if (!(Mathf.Abs(h - applied) > 1e-3f || (h == 0f && applied != 0f))) continue;
                foreach (var r in kv.Value) if (r) HeatSource.Set(r, h);
                _applied[kv.Key] = h;
            }
        }

        bool SameViews()
        {
            var now = _rig ? _rig.Views : null;
            int n = now != null ? now.Count : 0;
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
                else if (!r.GetComponentInParent<OpticView>(true)) HeatSource.Set(r, HeatModel.Player);
            }
        }
    }
}
