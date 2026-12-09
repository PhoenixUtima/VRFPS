using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Viseur lâché hors du rail (R3) : objet physique partagé, simulé par l'hôte. Seul son propriétaire le ramasse
    /// (<see cref="OpticDrops"/>). Copie inerte du modèle : jamais reliée à la caméra de lunette ni au HUD.
    /// </summary>
    public class DroppedOptic : NetworkBehaviour
    {
        public const float Mass = 0.3f;
        static readonly Vector3 FallbackSize = new Vector3(0.04f, 0.05f, 0.1f);

        public static readonly List<DroppedOptic> All = new List<DroppedOptic>();
        static long _nextOrder;

        readonly NetworkVariable<byte> _type = new NetworkVariable<byte>();
        readonly NetworkVariable<ulong> _owner = new NetworkVariable<ulong>();

        public Optic Type => (Optic)_type.Value;
        public ulong OwnerPlayer => _owner.Value;
        /// <summary>Hôte : rang de pose (le plus petit = le plus ancien posé).</summary>
        public long DroppedOrder { get; private set; }
        public OpticView View { get; private set; }
        public BoxCollider Body { get; private set; }

        Vector3 _launchVelocity, _launchAngular;
        bool _lost;

        /// <summary>Ajoute les composants nécessaires (prefab généré ou prefab de test).</summary>
        public static DroppedOptic Configure(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (!rb) rb = go.AddComponent<Rigidbody>();
            rb.mass = Mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var box = go.GetComponent<BoxCollider>();
            if (!box) box = go.AddComponent<BoxCollider>();
            box.size = FallbackSize;
            var nt = go.GetComponent<NetworkTransform>();
            if (!nt) nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            if (!go.GetComponent<NetworkRigidbody>()) go.AddComponent<NetworkRigidbody>();
            var d = go.GetComponent<DroppedOptic>();
            return d ? d : go.AddComponent<DroppedOptic>();
        }

        /// <summary>Hôte, avant Spawn.</summary>
        public void Init(Optic type, ulong owner, Vector3 velocity, Vector3 angular)
        {
            _type.Value = (byte)type;
            _owner.Value = owner;
            _launchVelocity = velocity;
            _launchAngular = angular;
            DroppedOrder = ++_nextOrder;
        }

        /// <summary>Viseurs au sol vus par ce réseau (plusieurs réseaux coexistent dans les tests).</summary>
        public static IEnumerable<DroppedOptic> On(NetworkManager network)
        {
            foreach (var o in All) if (o && o.IsSpawned && o.NetworkManager == network) yield return o;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Body = GetComponent<BoxCollider>();
            BuildVisual();
            if (!TryGetComponent<Rigidbody>(out var rb)) return;
            if (IsServer)
            {
                rb.linearVelocity = _launchVelocity;
                rb.angularVelocity = _launchAngular;
            }
            else rb.detectCollisions = false; // copie suiveuse : ne pousse rien (et pas la copie de l'hôte en test)
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        public override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        void BuildVisual()
        {
            name = "Dropped Optic " + Type;
            OpticView prefab = null;
            foreach (var m in FindObjectsByType<OpticMount>(FindObjectsSortMode.None))
                if (m.IsSpawned && m.NetworkManager == NetworkManager && m.OwnerClientId == OwnerPlayer)
                    prefab = (int)Type < m.Prefabs.Length ? m.Prefabs[(int)Type] : null;
            if (!prefab) return;
            View = WeaponDisplay.BuildOpticCopy(prefab, transform);
            if (!Body) return;
            var b = WeaponDisplay.LocalBounds(View.transform, transform);
            if (b.size.sqrMagnitude > 1e-6f)
            {
                Body.center = b.center;
                Body.size = b.size;
            }
        }

        /// <summary>Propriétaire, juste après l'avoir ramassé : cache la copie en attendant sa disparition.</summary>
        public void Hide()
        {
            if (View) View.gameObject.SetActive(false);
            if (Body) Body.enabled = false;
        }

        /// <summary>Prise refusée : la copie réapparaît.</summary>
        public void Show()
        {
            if (View) View.gameObject.SetActive(true);
            if (Body) Body.enabled = true;
        }

        /// <summary>Distance paume → viseur (∞ si caché).</summary>
        public float Distance(Vector3 palm)
        {
            if (!Body || !Body.enabled) return float.PositiveInfinity;
            return Vector3.Distance(Body.ClosestPoint(palm), palm);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || _lost || transform.position.y >= DroppedWeapon.LostBelowY) return;
            _lost = true;
            NetworkObject.Despawn(true);
        }
    }
}
