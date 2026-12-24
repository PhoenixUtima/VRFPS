using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Chargeur lâché loin de la plaque : objet physique partagé (simulé par l'hôte), qui garde ses balles. Seul son
    /// propriétaire le ramasse. Il disparaît selon le réglage de l'hôte (plafond par joueur, délai), ou s'il tombe
    /// hors du monde.
    /// </summary>
    public class DroppedMagazine : NetworkBehaviour
    {
        public const float Mass = 0.4f;

        public static readonly List<DroppedMagazine> All = new List<DroppedMagazine>();

        readonly NetworkVariable<uint> _mag = new NetworkVariable<uint>();
        readonly NetworkVariable<byte> _type = new NetworkVariable<byte>();
        readonly NetworkVariable<ulong> _owner = new NetworkVariable<ulong>();

        public ItemId Mag => new ItemId(_mag.Value);
        public AmmoType Type => (AmmoType)_type.Value;
        public ulong OwnerPlayer => _owner.Value;
        public MagazineView View { get; private set; }
        public BoxCollider Body { get; private set; }

        /// <summary>Hôte : heure d'apparition (règle « disparaît après un délai »).</summary>
        public float SpawnedAt { get; private set; }

        Vector3 _launchVelocity, _launchAngular;
        bool _vanishing;

        /// <summary>Boîte d'un chargeur de ce type, dans le repère du modèle (origine au centre du haut).</summary>
        public static Bounds BoxOf(AmmoType type) => type switch
        {
            AmmoType.Pistol9 => new Bounds(new Vector3(0f, -0.06f, 0f), new Vector3(0.036f, 0.12f, 0.027f)),
            AmmoType.Rifle556 => new Bounds(new Vector3(0.02f, -0.095f, 0f), new Vector3(0.08f, 0.19f, 0.027f)),
            AmmoType.Smg9 => new Bounds(new Vector3(0f, -0.1f, 0f), new Vector3(0.036f, 0.2f, 0.027f)),
            AmmoType.RifleDrum => new Bounds(new Vector3(0.002f, -0.094f, 0f), new Vector3(0.074f, 0.188f, 0.104f)),
            _ => new Bounds(new Vector3(0f, -0.045f, 0f), new Vector3(0.074f, 0.09f, 0.025f)),
        };

        /// <summary>Ajoute les composants nécessaires (prefab généré ou prefab de test).</summary>
        public static DroppedMagazine Configure(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (!rb) rb = go.AddComponent<Rigidbody>();
            rb.mass = Mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var box = go.GetComponent<BoxCollider>();
            if (!box) box = go.AddComponent<BoxCollider>();
            var b = BoxOf(AmmoType.Pistol9);
            box.center = b.center;
            box.size = b.size;
            var nt = go.GetComponent<NetworkTransform>();
            if (!nt) nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            if (!go.GetComponent<NetworkRigidbody>()) go.AddComponent<NetworkRigidbody>();
            var dm = go.GetComponent<DroppedMagazine>();
            return dm ? dm : go.AddComponent<DroppedMagazine>();
        }

        /// <summary>Hôte, avant Spawn.</summary>
        public void Init(ItemId mag, AmmoType type, ulong owner, Vector3 velocity, Vector3 angular)
        {
            _mag.Value = mag.Value;
            _type.Value = (byte)type;
            _owner.Value = owner;
            _launchVelocity = velocity;
            _launchAngular = angular;
        }

        /// <summary>Chargeurs au sol vus par ce réseau (plusieurs réseaux coexistent dans les tests).</summary>
        public static IEnumerable<DroppedMagazine> On(NetworkManager network)
        {
            foreach (var m in All) if (m && m.IsSpawned && m.NetworkManager == network) yield return m;
        }

        /// <summary>Le chargeur au sol de ce numéro sur ce réseau, ou null.</summary>
        public static DroppedMagazine Find(NetworkManager network, ItemId mag)
        {
            foreach (var m in On(network)) if (m.Mag == mag) return m;
            return null;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Body = GetComponent<BoxCollider>();
            if (Body)
            {
                var b = BoxOf(Type);
                Body.center = b.center;
                Body.size = b.size;
            }
            BuildVisual();
            if (IsServer)
            {
                SpawnedAt = Time.time;
                if (TryGetComponent<Rigidbody>(out var rb))
                {
                    rb.linearVelocity = _launchVelocity;
                    rb.angularVelocity = _launchAngular;
                }
            }
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        /// <summary>Les munitions du propriétaire, sur ce réseau.</summary>
        public PlayerMagazines OwnerMags()
        {
            foreach (var m in FindObjectsByType<PlayerMagazines>(FindObjectsSortMode.None))
                if (m.IsSpawned && m.NetworkManager == NetworkManager && m.OwnerClientId == OwnerPlayer) return m;
            return null;
        }

        PlayerMagazines _ownerMags;

        void BuildVisual()
        {
            var owner = OwnerMags();
            _ownerMags = owner;
            var chest = owner ? owner.GetComponent<ChestRig>() : null;
            var prefab = chest && (int)Type < chest.MagazinePrefabs.Length ? chest.MagazinePrefabs[(int)Type] : null;
            name = "Dropped Magazine " + Type;
            if (!prefab) return;
            View = Instantiate(prefab, transform);
            View.transform.localPosition = Vector3.zero;
            View.transform.localRotation = Quaternion.identity;
            View.Item = Mag;
            foreach (var c in View.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        /// <summary>Propriétaire, juste après l'avoir ramassé : cache la copie en attendant sa disparition.</summary>
        public void Hide()
        {
            if (View) View.gameObject.SetActive(false);
        }

        /// <summary>Distance paume → chargeur (∞ sans collider ou caché).</summary>
        public float Distance(Vector3 palm)
        {
            if (!Body || (View && !View.gameObject.activeInHierarchy)) return float.PositiveInfinity;
            return Vector3.Distance(Body.ClosestPoint(palm), palm);
        }

        void LateUpdate()
        {
            // Haut du chargeur (E11) d'après le miroir du propriétaire.
            var m = View && _ownerMags ? _ownerMags.Mirror.Magazine(Mag) : null;
            if (m != null) View.ShowRounds(m.Rounds);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || _vanishing) return;
            var owner = OwnerMags();
            if (!owner || owner.Server == null) return;
            var s = owner.Server.Settings;
            bool lost = transform.position.y < DroppedWeapon.LostBelowY;
            bool expired = s.DroppedMags == DroppedMagRule.VanishAfter && Time.time - SpawnedAt >= s.DroppedVanishSeconds;
            if (!lost && !expired) return;
            _vanishing = true;
            owner.ServerVanish(Mag);
        }
    }
}
