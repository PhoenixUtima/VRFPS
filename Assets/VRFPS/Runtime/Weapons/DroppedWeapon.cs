using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Arme lâchée hors d'un étui : objet physique partagé (simulé par l'hôte), sortie de l'inventaire. Elle porte son
    /// état visible (viseur, rail, mode) et son porteur (le dernier joueur qui l'a tenue). Ramassée à la main par la
    /// poignée (prise par la poignée), le canon (l'arme pend depuis la main) ou ailleurs (tenue là où elle est
    /// attrapée). Une arme tombée hors du monde disparaît (l'hôte oublie ses balles) : on en reprend une au râtelier.
    /// </summary>
    public class DroppedWeapon : NetworkBehaviour
    {
        public const float LostBelowY = -20f;
        public const float Mass = 3f;

        public static readonly List<DroppedWeapon> All = new List<DroppedWeapon>();

        readonly NetworkVariable<uint> _item = new NetworkVariable<uint>();
        readonly NetworkVariable<byte> _weapon = new NetworkVariable<byte>();
        readonly NetworkVariable<ulong> _carrier = new NetworkVariable<ulong>();
        readonly NetworkVariable<WeaponSlotNet> _slot = new NetworkVariable<WeaponSlotNet>();

        /// <summary>Numéro de cet exemplaire.</summary>
        public ItemId Item => new ItemId(_item.Value);
        /// <summary>Modèle.</summary>
        public WeaponId Id => (WeaponId)_weapon.Value;
        /// <summary>Dernier joueur qui l'a tenue : ses munitions sont dans son registre.</summary>
        public ulong Carrier => _carrier.Value;
        /// <summary>Viseur monté, position sur le rail et mode de tir.</summary>
        public WeaponSlotNet Slot => _slot.Value;
        public WeaponView View { get; private set; }
        public BoxCollider[] Body { get; private set; }

        Vector3 _launchVelocity, _launchAngular;
        bool _lost;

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
        public void Init(ItemId item, WeaponId model, ulong carrier, WeaponSlotNet slot, Vector3 velocity, Vector3 angular)
        {
            _item.Value = item.Value;
            _weapon.Value = (byte)model;
            _carrier.Value = carrier;
            _slot.Value = slot;
            _launchVelocity = velocity;
            _launchAngular = angular;
        }

        /// <summary>État d'arme reconstruit depuis l'arme au sol (numéro, modèle, viseur, rail, mode) ; munitions : registre.</summary>
        public static WeaponState StateFrom(DroppedWeapon w)
        {
            var spec = WeaponCatalog.Get(w.Id);
            var s = WeaponState.CreateDefault(w.Item, spec);
            s.Optic = w.Slot.Optic;
            s.RailPos = w.Slot.RailPos;
            s.Mode = w.Slot.Mode;
            s.Suppressed = w.Slot.Suppressed;
            s.Side = w.Slot.Side;
            s.Lit = w.Slot.Lit;
            s.PortOpen = w.Slot.PortOpen;
            return s;
        }

        /// <summary>Armes au sol vues par ce réseau (plusieurs réseaux coexistent dans les tests).</summary>
        public static IEnumerable<DroppedWeapon> On(NetworkManager network)
        {
            foreach (var w in All) if (w && w.IsSpawned && w.NetworkManager == network) yield return w;
        }

        /// <summary>Armes au sol de ce modèle dont ce joueur est le porteur.</summary>
        public static int CountOf(NetworkManager network, ulong carrier, WeaponId model)
        {
            int n = 0;
            foreach (var w in All)
                if (w && w.IsSpawned && w.NetworkManager == network && w.Carrier == carrier && w.Id == model) n++;
            return n;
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

        PlayerLoadout CarrierLoadout()
        {
            foreach (var l in FindObjectsByType<PlayerLoadout>(FindObjectsSortMode.None))
                if (l.IsSpawned && l.NetworkManager == NetworkManager && l.OwnerClientId == Carrier) return l;
            return null;
        }

        /// <summary>Un joueur de ce réseau, n'importe lequel : les prefabs d'armes sont les mêmes pour tous.</summary>
        PlayerLoadout AnyLoadout()
        {
            var carrier = CarrierLoadout();
            if (carrier) return carrier;
            foreach (var l in FindObjectsByType<PlayerLoadout>(FindObjectsSortMode.None))
                if (l.IsSpawned && l.NetworkManager == NetworkManager) return l;
            return null;
        }

        void BuildVisual()
        {
            var loadout = AnyLoadout();
            var rig = loadout ? loadout.GetComponent<WeaponRig>() : null;
            var prefab = rig && (int)Id < rig.Prefabs.Length ? rig.Prefabs[(int)Id] : null;
            if (!prefab) return;
            var mount = loadout.GetComponent<VRFPS.Sights.OpticMount>();
            View = WeaponDisplay.BuildCopy(prefab, mount ? mount.Prefabs : null, Slot, transform, true);
            View.Item = Item;
            VRFPS.Sights.SideBeam.Set(View, Slot.Lit, null); // tombée allumée, elle éclaire encore
            VRFPS.Shop.PlayerStyle.Dress(CarrierLoadout(), View);
            Body = WeaponDisplay.EnsureBody(View, false);
            name = "Dropped " + prefab.name;
        }

        PlayerMagazines _mags;

        /// <summary>
        /// Chargeur dans le puits seulement s'il y est (miroir de son porteur), comme à l'étui ou en main ; culasse
        /// bloquée en arrière si elle l'était.
        /// </summary>
        void ShowMagazine()
        {
            if (!IsSpawned || !View) return;
            if (!_mags) { var l = CarrierLoadout(); _mags = l ? l.GetComponent<PlayerMagazines>() : null; }
            var chamber = _mags ? _mags.Mirror.Chamber(Item) : null;
            ActionAnimator.ShowAtRest(View, chamber);
            if (!View.Magazine) return;
            View.ShowMagazine(_mags ? _mags.Mirror.InsertedType(Item, View.Id) : WeaponCatalog.Get(View.Id).Ammo);
            if (_mags) View.ShowRounds(_mags.Mirror.LoadedRounds(Item));
        }

        /// <summary>Preneur, juste après l'avoir ramassée : cache la copie en attendant sa disparition.</summary>
        public void Hide()
        {
            if (View) View.gameObject.SetActive(false);
        }

        /// <summary>Preneur dont la prise est refusée : la copie réapparaît.</summary>
        public void Show()
        {
            if (View) View.gameObject.SetActive(true);
        }

        /// <summary>
        /// Portée de ramassage vérifiée par l'hôte : le contact de la main (<see cref="GripModel.ContactTolerance"/>) plus la
        /// marge de l'hôte (<see cref="RecallRules.ServerSlack"/> : main et arme ne sont pas tout à fait au même endroit
        /// sur chaque machine).
        /// </summary>
        public const float ServerPickUpReach = GripModel.ContactTolerance + RecallRules.ServerSlack;

        /// <summary>Hôte : la paume déclarée est à portée de l'arme (son enveloppe, ou à défaut son origine).</summary>
        public bool ServerInReach(Vector3 palm)
        {
            bool shown = View && View.gameObject.activeInHierarchy; // copie cachée (l'hôte la ramasse) : pas d'enveloppe
            float d = shown ? WeaponDisplay.SurfaceDistance(Body, palm) : float.PositiveInfinity;
            if (float.IsInfinity(d)) d = Vector3.Distance(transform.position, palm);
            return d <= ServerPickUpReach;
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
            if (!IsServer || !IsSpawned || _lost || transform.position.y > LostBelowY) return;
            _lost = true;
            var l = CarrierLoadout();
            var mags = l ? l.GetComponent<PlayerMagazines>() : null;
            if (mags) mags.ServerForget(Item);
            NetworkObject.Despawn(true);
        }
    }
}
