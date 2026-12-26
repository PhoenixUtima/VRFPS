using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Monte, chez tous les clients, l'optique de chaque arme tenue à sa position sur le rail (d'après LoadoutNet),
    /// rabat la mire métallique quand une optique est montée et, chez le propriétaire, branche la caméra de lunette
    /// sur la lunette de l'arme épaulée (<see cref="WeaponRig.Aimed"/>) ; personne n'épaule : la dernière reste.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class OpticMount : NetworkBehaviour
    {
        public OpticView[] Prefabs = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];

        WeaponRig _rig;
        PlayerLoadout _loadout;
        VRFPS.Combat.ICombatant _holder;
        readonly Dictionary<WeaponView, (Optic type, OpticView view)> _mounted = new Dictionary<WeaponView, (Optic, OpticView)>();
        readonly List<OpticView> _held = new List<OpticView>();
        readonly List<WeaponView> _gone = new List<WeaponView>();

        /// <summary>Optique de la seule arme tenue (null sans optique ou avec deux armes).</summary>
        public OpticView Current => _rig && _rig.Current ? OpticOf(_rig.Current) : null;

        /// <summary>Optiques montées sur les armes tenues.</summary>
        public ReadList<OpticView> Held => _held;

        /// <summary>Optique montée sur cette arme tenue ; null sans optique ou si elle n'est pas tenue.</summary>
        public OpticView OpticOn(ItemId item) => _rig ? OpticOf(_rig.ViewOf(item)) : null;

        /// <summary>Silencieux de la seule arme tenue, ou null.</summary>
        public OpticView CurrentSuppressor => _rig && _rig.Current ? _rig.Current.Suppressor : null;

        /// <summary>Lampe ou laser de la seule arme tenue, ou null.</summary>
        public OpticView CurrentSide => _rig && _rig.Current ? _rig.Current.Side : null;

        OpticView OpticOf(WeaponView v) => v && _mounted.TryGetValue(v, out var m) ? m.view : null;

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
            var views = _rig.Views;
            _gone.Clear();
            foreach (var v in _mounted.Keys) if (!v || !Contains(views, v)) _gone.Add(v);
            foreach (var v in _gone)
            {
                var o = _mounted[v].view;
                if (o) Destroy(o.gameObject);
                _mounted.Remove(v);
            }

            _held.Clear();
            foreach (var view in views)
            {
                if (!view) continue;
                var slot = _loadout.Loadout.Value.Get(view.Item);
                var optic = slot.Optic;
                _mounted.TryGetValue(view, out var m);
                if (!_mounted.ContainsKey(view) || m.type != optic)
                {
                    Remove(m.view);
                    m = (optic, null);
                    var prefab = optic != Optic.None && (int)optic < Prefabs.Length ? Prefabs[(int)optic] : null;
                    if (prefab)
                    {
                        m.view = Instantiate(prefab, view.transform);
                        m.view.name = prefab.name;
                        m.view.transform.localRotation = Quaternion.identity;
                    }
                    _mounted[view] = m;
                    view.Sight = m.view;
                }
                if (slot.Suppressed != view.Suppressor)
                {
                    var prefab = slot.Suppressed && (int)Optic.Suppressor < Prefabs.Length ? Prefabs[(int)Optic.Suppressor] : null;
                    Remove(view.Suppressor);
                    if (prefab || view.Suppressor) view.Screw(prefab ? Instantiate(prefab) : null);
                }
                if (slot.Side != (view.Side ? view.Side.Type : Optic.None))
                {
                    Remove(view.Side);
                    var prefab = slot.Side != Optic.None && (int)slot.Side < Prefabs.Length ? Prefabs[(int)slot.Side] : null;
                    view.Fix(prefab ? Instantiate(prefab) : null);
                }
                SideBeam.Set(view, slot.Lit, _holder ??= GetComponent<VRFPS.Combat.ICombatant>());
                if (m.view)
                {
                    m.view.transform.localPosition = RailLocalPosition(view, slot.RailPos);
                    _held.Add(m.view);
                }
                if (view.IronSights && view.IronSights.activeSelf != !m.view) view.IronSights.SetActive(!m.view);
            }

            if (!IsOwner) return;
            var scope = ScopeToShow();
            if (scope) ScopeCamera.Local.Bind(scope);
            else if (ScopeCamera.HasLocal) ScopeCamera.Local.Unbind();
        }

        /// <summary>Retiré tout de suite de l'arme : l'enveloppe de celle-ci ne le compte plus.</summary>
        static void Remove(OpticView v)
        {
            if (!v) return;
            v.transform.SetParent(null);
            Destroy(v.gameObject);
        }

        /// <summary>
        /// Lunette à brancher : celle de l'arme épaulée ; sinon la lunette déjà branchée si elle est encore tenue ;
        /// sinon la première lunette tenue (une seule arme : sa lunette, épaulée ou non).
        /// </summary>
        OpticView ScopeToShow()
        {
            var aimed = _rig.Aimed is ItemId a ? OpticOn(a) : null;
            if (aimed && aimed.IsScope) return aimed;
            var bound = ScopeCamera.HasLocal ? ScopeCamera.Local.Bound : null;
            if (bound && _held.Contains(bound)) return bound;
            foreach (var o in _held) if (o && o.IsScope) return o;
            return null;
        }

        static bool Contains(ReadList<WeaponView> views, WeaponView v)
        {
            for (int i = 0; i < views.Count; i++) if (views[i] == v) return true;
            return false;
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && ScopeCamera.HasLocal) ScopeCamera.Local.Unbind();
        }
    }
}
