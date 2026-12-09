using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Arme lâchée hors d'un étui : objet physique partagé (simulé par l'hôte), à ramasser à la main par son
    /// propriétaire (poignée → prise par la poignée ; canon → l'arme pend depuis la main ; ailleurs → tenue là où
    /// elle est attrapée). Une arme tombée
    /// hors du monde revient dans un étui libre.
    /// </summary>
    public class DroppedWeapon : NetworkBehaviour
    {
        public const float LostBelowY = -20f;
        public const float Mass = 3f;

        public static readonly List<DroppedWeapon> All = new List<DroppedWeapon>();

        readonly NetworkVariable<uint> _item = new NetworkVariable<uint>();
        readonly NetworkVariable<byte> _weapon = new NetworkVariable<byte>();
        readonly NetworkVariable<ulong> _owner = new NetworkVariable<ulong>();

        /// <summary>Numéro de cet exemplaire.</summary>
        public ItemId Item => new ItemId(_item.Value);
        /// <summary>Modèle.</summary>
        public WeaponId Id => (WeaponId)_weapon.Value;
        public ulong OwnerPlayer => _owner.Value;
        public WeaponView View { get; private set; }
        public BoxCollider[] Body { get; private set; }

        Vector3 _launchVelocity, _launchAngular;
        bool _recovering;

        /// <summary>Ajoute les composants nécessaires (prefab généré ou prefab de test).</summary>
        public static DroppedWeapon Configure(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (!rb) rb = go.AddComponent<Rigidbody>();
            rb.mass = Mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var nt = go.GetComponent<NetworkTransform>();
            if (!nt) nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            if (!go.GetComponent<NetworkRigidbody>()) go.AddComponent<NetworkRigidbody>();
            var dw = go.GetComponent<DroppedWeapon>();
            return dw ? dw : go.AddComponent<DroppedWeapon>();
        }

        /// <summary>Hôte, avant Spawn.</summary>
        public void Init(ItemId item, WeaponId model, ulong owner, Vector3 velocity, Vector3 angular)
        {
            _item.Value = item.Value;
            _weapon.Value = (byte)model;
            _owner.Value = owner;
            _launchVelocity = velocity;
            _launchAngular = angular;
        }

        /// <summary>Armes au sol vues par ce réseau (plusieurs réseaux coexistent dans les tests).</summary>
        public static IEnumerable<DroppedWeapon> On(NetworkManager network)
        {
            foreach (var w in All) if (w && w.IsSpawned && w.NetworkManager == network) yield return w;
        }

        /// <summary>L'arme au sol de ce numéro, ou null.</summary>
        public static DroppedWeapon Find(ItemId item)
        {
            foreach (var w in All) if (w && w.Item == item) return w;
            return null;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            BuildVisual();
            if (IsServer && TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = _launchVelocity;
                rb.angularVelocity = _launchAngular;
            }
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        PlayerLoadout OwnerLoadout()
        {
            foreach (var l in FindObjectsByType<PlayerLoadout>(FindObjectsSortMode.None))
                if (l.IsSpawned && l.OwnerClientId == OwnerPlayer) return l;
            return null;
        }

        void BuildVisual()
        {
            var loadout = OwnerLoadout();
            var rig = loadout ? loadout.GetComponent<WeaponRig>() : null;
            var prefab = rig && (int)Id < rig.Prefabs.Length ? rig.Prefabs[(int)Id] : null;
            if (!prefab) return;
            var mount = loadout.GetComponent<VRFPS.Sights.OpticMount>();
            View = WeaponDisplay.BuildCopy(prefab, mount ? mount.Prefabs : null, loadout.Loadout.Value.Get(Item), transform, true);
            View.Item = Item;
            Body = WeaponDisplay.EnsureBody(View, false);
            name = "Dropped " + prefab.name;
        }

        PlayerMagazines _mags;

        /// <summary>Chargeur dans le puits seulement s'il y est (miroir de son porteur), comme à l'étui ou en main.</summary>
        void ShowMagazine()
        {
            if (!IsSpawned || !View || !View.Magazine) return;
            if (!_mags) { var l = OwnerLoadout(); _mags = l ? l.GetComponent<PlayerMagazines>() : null; }
            var chamber = _mags ? _mags.Mirror.Chamber(Item) : null;
            bool inserted = chamber == null || !chamber.Inserted.IsNone;
            if (View.Magazine.activeSelf != inserted) View.Magazine.SetActive(inserted);
        }

        /// <summary>Propriétaire, juste après l'avoir ramassée : cache la copie en attendant sa disparition.</summary>
        public void Hide()
        {
            if (View) View.gameObject.SetActive(false);
        }

        /// <summary>Distances paume → poignée, canon et volume de l'arme (∞ si invisible).</summary>
        public void Distances(Vector3 palm, out float grip, out float barrel, out float body)
        {
            bool visible = View && View.gameObject.activeInHierarchy;
            grip = visible ? WeaponView.SurfaceDistance(View.GripZone, palm) : float.PositiveInfinity;
            barrel = visible ? WeaponView.SurfaceDistance(View.BarrelZone, palm) : float.PositiveInfinity;
            body = visible ? WeaponDisplay.SurfaceDistance(Body, palm) : float.PositiveInfinity;
        }

        void Update()
        {
            ShowMagazine();
            if (!IsSpawned || _recovering || transform.position.y > LostBelowY) return;
            if (NetworkManager.LocalClientId != OwnerPlayer) return;
            var l = OwnerLoadout();
            if (l && l.IsOwner) { _recovering = true; l.RecoverDropped(this); }
        }
    }
}
