using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Monte, chez tous les clients, l'optique de l'arme en main à sa position sur le rail (d'après LoadoutNet),
    /// rabat la mire métallique quand une optique est montée et, chez le propriétaire, branche la caméra de lunette.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class OpticMount : NetworkBehaviour
    {
        public OpticView[] Prefabs = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];

        WeaponRig _rig;
        PlayerLoadout _loadout;
        WeaponView _view;
        Optic _optic;
        OpticView _current;

        public OpticView Current => _current;

        void Awake()
        {
            _rig = GetComponent<WeaponRig>();
            _loadout = GetComponent<PlayerLoadout>();
        }

        public static Vector3 RailLocalPosition(WeaponView view, float railPos)
        {
            var a = view.RailStart.localPosition;
            var dir = view.RailEnd.localPosition - a;
            return a + (dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.forward) * railPos;
        }

        void LateUpdate()
        {
            if (!IsSpawned) return;
            var view = _rig.Current;
            var slot = view ? _loadout.Loadout.Value.Get(view.Item) : default;
            var optic = view ? slot.Optic : Optic.None;

            if (view != _view || optic != _optic)
            {
                if (_current) Destroy(_current.gameObject);
                _current = null;
                var prefab = optic != Optic.None && (int)optic < Prefabs.Length ? Prefabs[(int)optic] : null;
                if (view && prefab)
                {
                    _current = Instantiate(prefab, view.transform);
                    _current.name = prefab.name;
                    _current.transform.localRotation = Quaternion.identity;
                }
                _view = view;
                _optic = optic;
            }

            if (_current) _current.transform.localPosition = RailLocalPosition(view, slot.RailPos);
            if (view && view.IronSights && view.IronSights.activeSelf != !_current) view.IronSights.SetActive(!_current);

            if (!IsOwner) return;
            if (_current && _current.IsScope) ScopeCamera.Local.Bind(_current);
            else if (ScopeCamera.HasLocal) ScopeCamera.Local.Unbind();
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && ScopeCamera.HasLocal) ScopeCamera.Local.Unbind();
        }
    }
}
