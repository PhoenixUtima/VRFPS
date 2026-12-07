using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Chaleur d'un joueur vue par la lunette thermique, sur chaque machine : corps et mains à HeatModel.Player ; arme en
    /// main chauffée par ses tirs (WeaponFiring.AnyShot, levé chez tous) puis refroidie. Les armes rangées (étuis) et les
    /// viseurs hors de l'arme en main restent à la chaleur ambiante. Chaleur par modèle d'arme (un exemplaire chacun).
    /// </summary>
    public class PlayerHeat : MonoBehaviour
    {
        WeaponRig _rig;
        WeaponFiring _firing;
        readonly float[] _heat = new float[System.Enum.GetValues(typeof(WeaponId)).Length];
        readonly List<Renderer> _weapon = new List<Renderer>();
        WeaponView _view;
        int _hierarchyCount = -1;
        float _appliedWeapon = float.NaN;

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

            var view = _rig ? _rig.Current : null;
            if (view != _view || transform.hierarchyCount != _hierarchyCount) Collect(view);

            float h = view ? HeatOf(view.Id) : 0f;
            if (Mathf.Abs(h - _appliedWeapon) > 1e-3f || (h == 0f && _appliedWeapon != 0f))
            {
                foreach (var r in _weapon) HeatSource.Set(r, h);
                _appliedWeapon = h;
            }
        }

        void Collect(WeaponView view)
        {
            _view = view;
            _hierarchyCount = transform.hierarchyCount;
            _weapon.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var owner = r.GetComponentInParent<WeaponView>(true);
                if (owner)
                {
                    if (owner == view) _weapon.Add(r);
                }
                else if (!r.GetComponentInParent<OpticView>(true)) HeatSource.Set(r, HeatModel.Player);
            }
            _appliedWeapon = float.NaN;
        }
    }
}
