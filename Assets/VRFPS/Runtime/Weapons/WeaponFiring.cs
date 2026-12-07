using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Tir et rechargement. Le propriétaire décide quand tirer (gâchette de la main sur la poignée)
    /// et envoie la demande ; l'hôte vérifie (arme en main, munitions, cadence), lance les rayons,
    /// applique les touches et diffuse les effets.
    /// </summary>
    public class WeaponFiring : NetworkBehaviour
    {
        /// <summary>Cadence moyenne exigée sur deux intervalles (tolère la gigue réseau, plafonne la triche).</summary>
        public const float CadenceTolerance = 0.8f;
        /// <summary>Écart minimal entre deux tirs reçus, en fraction de l'intervalle (deux tirs collés sont refusés).</summary>
        public const float MinGapFraction = 0.5f;
        public const float MaxRange = 300f;
        public const float ImpactSeconds = 4f;

        PlayerLoadout _loadout;
        WeaponRig _rig;
        PlayerInputs _inputs;
        readonly Dictionary<WeaponId, FireControl> _fire = new Dictionary<WeaponId, FireControl>();
        readonly Dictionary<WeaponId, (float last, float prev)> _serverShots = new Dictionary<WeaponId, (float, float)>();
        readonly Dictionary<WeaponId, float> _serverReloadEnd = new Dictionary<WeaponId, float>();
        readonly List<WeaponId> _done = new List<WeaponId>();
        WeaponId? _ownerLastInHand;
        uint _seq;

        /// <summary>Chez le propriétaire : un tir vient de partir.</summary>
        public event Action<WeaponId> LocalShot;

        // ---------- Événements pour les effets (sons, particules), levés sur chaque machine ----------
        /// <summary>Un tir part (chez le tireur immédiatement, chez les autres à réception). Bouche du canon : position, direction.</summary>
        public static event Action<WeaponFiring, WeaponId, Vector3, Vector3> AnyShot;
        /// <summary>Impact d'une balle ou d'un plomb (sur chaque machine).</summary>
        public static event Action<WeaponFiring, ImpactInfo> AnyImpact;
        /// <summary>Rechargement accepté par l'hôte (sur chaque machine).</summary>
        public static event Action<WeaponFiring, WeaponId> AnyReloadStarted;
        /// <summary>Chez le propriétaire : gâchette pressée chargeur vide (clic à vide).</summary>
        public static event Action<WeaponFiring, WeaponId> AnyDryFire;
        /// <summary>Chez le propriétaire : mode de tir changé (A).</summary>
        public static event Action<WeaponFiring, WeaponId, FireMode> AnyFireModeChanged;

        /// <summary>Arme actuellement affichée (pour placer les effets), ou null.</summary>
        public WeaponView View => _rig ? _rig.Current : null;
        bool _triggerWasHeld;

        public FireControl Control(WeaponId id) => _fire[id];

        void Awake()
        {
            foreach (var spec in WeaponCatalog.All) _fire[spec.Id] = new FireControl(spec);
        }

        public override void OnNetworkSpawn()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _rig = GetComponent<WeaponRig>();
            if (IsServer) _loadout.Loadout.OnValueChanged += ServerOnLoadoutChanged;
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs)
            {
                _inputs.ReloadPressed += OnReloadPressed;
                _inputs.FireModePressed += OnFireModePressed;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) _loadout.Loadout.OnValueChanged -= ServerOnLoadoutChanged;
            if (_inputs)
            {
                _inputs.ReloadPressed -= OnReloadPressed;
                _inputs.FireModePressed -= OnFireModePressed;
            }
        }

        // ---------- Propriétaire ----------

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerTickReloads();
            if (!IsOwner) return;

            var inHand = _loadout.InHand;
            if (inHand != _ownerLastInHand)
            {
                if (_ownerLastInHand.HasValue) _fire[_ownerLastInHand.Value].CancelReload();
                if (inHand.HasValue) _fire[inHand.Value].SetMode(_loadout.Inventory.Get(inHand.Value).Mode);
                _ownerLastInHand = inHand;
            }
            if (!inHand.HasValue) return;

            var id = inHand.Value;
            var state = _loadout.Inventory.Get(id);
            var hand = _loadout.GripModel.FiringHand;
            bool held = hand.HasValue && _inputs && _inputs.TriggerHeld(hand.Value);
            var ammo = state.Ammo;
            if (held && !_triggerWasHeld && ammo.Magazine == 0 && !_fire[id].IsReloading && _fire[id].Mode != FireMode.Safe)
                AnyDryFire?.Invoke(this, id);
            _triggerWasHeld = held;
            int shots = _fire[id].Tick(Time.time, held, ref ammo);
            state.Ammo = ammo;

            if (shots > 0 && _rig && _rig.Current)
            {
                var muzzle = _rig.Current.Muzzle;
                RequestFire(id, muzzle.position, muzzle.forward);
                _rig.OnShot();
                AnyShot?.Invoke(this, id, muzzle.position, muzzle.forward);
                Haptics.Pulse(hand!.Value, 0.7f, 0.06f);
                var support = _loadout.GripModel.SupportHand;
                if (support.HasValue) Haptics.Pulse(support.Value, 0.35f, 0.05f);
            }
        }

        public void RequestFire(WeaponId id, Vector3 origin, Vector3 direction)
        {
            if (!IsOwner) return;
            FireRpc((byte)id, origin, direction, ++_seq);
            LocalShot?.Invoke(id);
        }

        public void RequestReload(WeaponId id)
        {
            if (IsOwner) ReloadRpc((byte)id);
        }

        void OnReloadPressed()
        {
            var id = _loadout.InHand;
            if (!id.HasValue) return;
            var state = _loadout.Inventory.Get(id.Value);
            var ammo = state.Ammo;
            if (_fire[id.Value].BeginReload(Time.time, ref ammo)) RequestReload(id.Value);
        }

        void OnFireModePressed()
        {
            var id = _loadout.InHand;
            if (!id.HasValue) return;
            var mode = _fire[id.Value].CycleMode();
            _loadout.Inventory.Get(id.Value).Mode = mode;
            _loadout.Publish();
            AnyFireModeChanged?.Invoke(this, id.Value, mode);
        }

        // ---------- Hôte ----------

        [Rpc(SendTo.Server)]
        void FireRpc(byte weapon, Vector3 origin, Vector3 direction, uint seq) =>
            ServerShot((WeaponId)weapon, origin, direction, seq);

        [Rpc(SendTo.Server)]
        void ReloadRpc(byte weapon) => ServerReload((WeaponId)weapon);

        void ServerOnLoadoutChanged(Net.LoadoutNet previous, Net.LoadoutNet now)
        {
            // Changer d'arme annule le rechargement en cours, sans perdre de balles.
            if (previous.InHandItem != now.InHandItem) _serverReloadEnd.Clear();
        }

        /// <summary>Dernier tir à moins de MinGapFraction × intervalle, ou deux tirs en moins de 2 × CadenceTolerance × intervalle.</summary>
        public static bool CadenceOk(float now, float interval, (float last, float prev)? history)
        {
            if (!history.HasValue) return true;
            var (last, prev) = history.Value;
            return now - last >= interval * MinGapFraction
                   && (float.IsNegativeInfinity(prev) || now - prev >= 2f * interval * CadenceTolerance);
        }

        void ServerShot(WeaponId id, Vector3 origin, Vector3 direction, uint seq)
        {
            if (!ServerAccept(id))
            {
                ResyncAmmoRpc(); // la prédiction du tireur a décompté une balle que l'hôte n'a pas tirée
                return;
            }
            var spec = WeaponCatalog.Get(id);
            var rng = new System.Random(unchecked((int)(seq * 2654435761u ^ (uint)OwnerClientId)));
            var points = new List<Vector3>(spec.Pellets);
            var normals = new List<Vector3>(spec.Pellets);
            var kinds = new List<byte>(spec.Pellets);
            for (int p = 0; p < spec.Pellets; p++)
            {
                var dir = Spread(direction.normalized, spec.SpreadDeg, rng);
                if (!Physics.Raycast(origin, dir, out var hit, MaxRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var target = hit.collider.GetComponentInParent<IShootable>();
                points.Add(hit.point);
                normals.Add(hit.normal);
                kinds.Add((byte)(target != null ? ImpactSurface.Steel : ImpactSurface.Ground));
                target?.ApplyHit(spec.DamagePerPellet, hit.point, OwnerClientId);
            }
            ShotFxRpc((byte)id, origin, direction, points.ToArray(), normals.ToArray(), kinds.ToArray());
        }

        bool ServerAccept(WeaponId id)
        {
            if (_loadout.InHand != id || _serverReloadEnd.ContainsKey(id)) return false;
            var net = _loadout.Loadout.Value;
            if (net.InHandItem is ItemId held && net.Get(held).Mode == FireMode.Safe) return false; // SÉCU publiée par le propriétaire
            float now = Time.time;
            (float last, float prev)? history = _serverShots.TryGetValue(id, out var h) ? h : null;
            if (!CadenceOk(now, WeaponCatalog.Get(id).ShotInterval, history)) return false;
            var ammo = _loadout.Ammo.Value.Get(id);
            if (!ammo.TryConsume()) return false;
            _serverShots[id] = (now, history?.last ?? float.NegativeInfinity);
            _loadout.Ammo.Value = _loadout.Ammo.Value.With(id, ammo);
            return true;
        }

        [Rpc(SendTo.Owner)]
        void ResyncAmmoRpc() => _loadout.AdoptServerAmmo();

        void ServerReload(WeaponId id)
        {
            if (_loadout.InHand != id || _serverReloadEnd.ContainsKey(id)) return;
            var spec = WeaponCatalog.Get(id);
            if (!_loadout.Ammo.Value.Get(id).CanReload(spec.MagazineSize)) return;
            _serverReloadEnd[id] = Time.time + spec.ReloadSeconds;
            ReloadFxRpc((byte)id);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ReloadFxRpc(byte weapon) => AnyReloadStarted?.Invoke(this, (WeaponId)weapon);

        void ServerTickReloads()
        {
            if (_serverReloadEnd.Count == 0) return;
            _done.Clear();
            foreach (var kv in _serverReloadEnd) if (Time.time >= kv.Value) _done.Add(kv.Key);
            foreach (var id in _done)
            {
                _serverReloadEnd.Remove(id);
                var ammo = _loadout.Ammo.Value.Get(id);
                ammo.Reload(WeaponCatalog.Get(id).MagazineSize);
                _loadout.Ammo.Value = _loadout.Ammo.Value.With(id, ammo);
            }
        }

        static Vector3 Spread(Vector3 dir, float spreadDeg, System.Random rng)
        {
            if (spreadDeg <= 0f) return dir;
            float angle = spreadDeg * Mathf.Sqrt((float)rng.NextDouble());
            float azimuth = (float)rng.NextDouble() * 360f;
            var perp = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
            return Quaternion.AngleAxis(azimuth, dir) * Quaternion.AngleAxis(angle, perp) * dir;
        }

        // ---------- Tous ----------

        [Rpc(SendTo.ClientsAndHost)]
        void ShotFxRpc(byte weapon, Vector3 origin, Vector3 direction, Vector3[] points, Vector3[] normals, byte[] kinds)
        {
            var id = (WeaponId)weapon;
            if (!IsOwner)
            {
                if (_rig) _rig.OnShot();
                var muzzle = View ? View.Muzzle : null;
                AnyShot?.Invoke(this, id, muzzle ? muzzle.position : origin, muzzle ? muzzle.forward : direction);
            }
            for (int i = 0; i < points.Length; i++)
            {
                SpawnImpact(points[i]);
                AnyImpact?.Invoke(this, new ImpactInfo(id, points[i], normals[i], (ImpactSurface)kinds[i], origin));
            }
        }

        static void SpawnImpact(Vector3 point)
        {
            // Marque d'impact (objet « Impact »), étincelles, poussière : VRFPS.Fx.FxManager, abonné à AnyImpact
            // (levé juste après). Ici, on s'assure seulement que le gestionnaire existe.
            VRFPS.Fx.FxManager.Ensure();
        }
    }

    public enum ImpactSurface : byte { Ground, Steel }

    /// <summary>Un impact : arme, point, normale de la surface, type de surface, point de départ du tir.</summary>
    public readonly struct ImpactInfo
    {
        public readonly WeaponId Weapon;
        public readonly Vector3 Point, Normal, Origin;
        public readonly ImpactSurface Surface;

        public ImpactInfo(WeaponId weapon, Vector3 point, Vector3 normal, ImpactSurface surface, Vector3 origin)
        { Weapon = weapon; Point = point; Normal = normal; Surface = surface; Origin = origin; }
    }
}
