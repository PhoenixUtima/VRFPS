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
        PlayerMagazines _mags;
        WeaponRig _rig;
        ActionGrip _action;
        ScreenPointer _pointer;
        PlayerInputs _inputs;
        readonly Dictionary<ItemId, FireControl> _fire = new Dictionary<ItemId, FireControl>();
        readonly Dictionary<ItemId, (float last, float prev)> _serverShots = new Dictionary<ItemId, (float, float)>();
        readonly Dictionary<ItemId, (float end, WeaponId model)> _serverReloadEnd = new Dictionary<ItemId, (float, WeaponId)>();
        readonly List<ItemId> _done = new List<ItemId>();
        ItemId? _ownerLastInHand;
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

        /// <summary>Commande de tir de cet exemplaire (créée à la demande d'après la fiche de son modèle).</summary>
        public FireControl Control(ItemId item)
        {
            if (_fire.TryGetValue(item, out var c)) return c;
            if (!TryModelOf(item, out var model)) throw new KeyNotFoundException(item.ToString());
            return _fire[item] = new FireControl(WeaponCatalog.Get(model));
        }

        /// <summary>Modèle d'un numéro : d'après l'état partagé, sinon l'inventaire du propriétaire.</summary>
        bool TryModelOf(ItemId item, out WeaponId model)
        {
            if (_loadout && _loadout.Loadout.Value.TryFind(item, out var e)) { model = e.Model; return true; }
            if (_loadout && _loadout.Inventory != null && _loadout.Inventory.Contains(item)) { model = _loadout.Inventory.Get(item).Model; return true; }
            model = default;
            return false;
        }

        public override void OnNetworkSpawn()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _mags = GetComponent<PlayerMagazines>();
            _rig = GetComponent<WeaponRig>();
            _action = GetComponent<ActionGrip>();
            _pointer = GetComponent<ScreenPointer>();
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

            var inHand = _loadout.InHandItem;
            if (inHand.HasValue && !_loadout.Inventory.Contains(inHand.Value)) inHand = null; // état partagé pas encore publié
            if (inHand != _ownerLastInHand)
            {
                if (_ownerLastInHand.HasValue && _fire.TryGetValue(_ownerLastInHand.Value, out var prev)) prev.CancelReload();
                if (inHand.HasValue) Control(inHand.Value).SetMode(_loadout.Inventory.Get(inHand.Value).Mode);
                _ownerLastInHand = inHand;
            }
            if (!inHand.HasValue) return;

            var item = inHand.Value;
            var state = _loadout.Inventory.Get(item);
            var id = state.Model;
            var fire = Control(item);
            var hand = _loadout.GripModel.FiringHand;
            bool held = hand.HasValue && _inputs && _inputs.TriggerHeld(hand.Value);
            if (_action && _action.IsOpen(item)) held = false; // glissière tirée à la main : la gâchette ne fait rien
            if (_pointer && _pointer.ConsumeTrigger(held)) held = false; // écran visé : la gâchette clique, aucune balle
            bool chambered = _mags.View(item).Chambered;
            if (held && !_triggerWasHeld && !chambered && !fire.IsReloading && fire.Mode != FireMode.Safe)
                AnyDryFire?.Invoke(this, id);
            _triggerWasHeld = held;
            int shots = fire.Tick(Time.time, held, chambered);

            if (shots > 0 && _rig && _rig.Current)
            {
                var muzzle = _rig.Current.Muzzle;
                RequestFire(item, muzzle.position, muzzle.forward);
                _rig.OnShot();
                AnyShot?.Invoke(this, id, muzzle.position, muzzle.forward);
                Haptics.Pulse(hand!.Value, 0.7f, 0.06f);
                var support = _loadout.GripModel.SupportHand;
                if (support.HasValue) Haptics.Pulse(support.Value, 0.35f, 0.05f);
            }
        }

        /// <summary>
        /// Propriétaire : prédit puis demande un tir de cet exemplaire (l'hôte refuse s'il n'est pas en main, et
        /// acquitte chaque numéro de tir, accepté ou refusé).
        /// </summary>
        public void RequestFire(ItemId item, Vector3 origin, Vector3 direction)
        {
            if (!IsOwner) return;
            uint seq = ++_seq;
            if (_mags) _mags.PredictShot(item, seq);
            FireRpc(item.Value, origin, direction, seq);
            if (TryModelOf(item, out var model)) LocalShot?.Invoke(model);
        }

        public void RequestReload(ItemId item)
        {
            if (IsOwner) ReloadRpc(item.Value);
        }

        /// <summary>Numéro de l'arme en main chez le propriétaire, s'il est déjà dans son inventaire.</summary>
        ItemId? OwnerInHand =>
            _loadout.InHandItem is ItemId i && _loadout.Inventory.Contains(i) ? i : (ItemId?)null;

        void OnReloadPressed()
        {
            if (!(OwnerInHand is ItemId item)) return;
            if (Control(item).BeginReload(Time.time, _mags.Mirror.CanQuickSwap(item))) RequestReload(item);
        }

        void OnFireModePressed()
        {
            if (!(OwnerInHand is ItemId item)) return;
            var mode = Control(item).CycleMode();
            var state = _loadout.Inventory.Get(item);
            state.Mode = mode;
            _loadout.Publish();
            AnyFireModeChanged?.Invoke(this, state.Model, mode);
        }

        // ---------- Hôte ----------

        [Rpc(SendTo.Server)]
        void FireRpc(uint item, Vector3 origin, Vector3 direction, uint seq, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return; // seul le propriétaire tire avec ses armes
            ServerShot(new ItemId(item), origin, direction, seq);
        }

        [Rpc(SendTo.Server)]
        void ReloadRpc(uint item, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerReload(new ItemId(item));
        }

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

        void ServerShot(ItemId item, Vector3 origin, Vector3 direction, uint seq)
        {
            bool accepted = ServerAccept(item, out var id);
            _mags.ServerAckShot(seq); // même image que les listes : le tireur oublie ce tir prédit, accepté ou refusé
            if (!accepted) return;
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

        /// <summary>Hôte : seulement l'exemplaire en main d'après l'état partagé, hors rechargement et SÉCU.</summary>
        bool ServerAccept(ItemId item, out WeaponId id)
        {
            var net = _loadout.Loadout.Value;
            id = default;
            if (item.IsNone || net.InHandItem != item || !net.TryFind(item, out var entry)) return false;
            id = entry.Model;
            if (_serverReloadEnd.ContainsKey(item)) return false;
            if (entry.Slot.Mode == FireMode.Safe) return false; // SÉCU publiée par le propriétaire
            float now = Time.time;
            (float last, float prev)? history = _serverShots.TryGetValue(item, out var h) ? h : null;
            if (!CadenceOk(now, WeaponCatalog.Get(id).ShotInterval, history)) return false;
            if (!_mags.ServerConsumeShot(item)) return false;
            _serverShots[item] = (now, history?.last ?? float.NegativeInfinity);
            return true;
        }

        void ServerReload(ItemId item)
        {
            var net = _loadout.Loadout.Value;
            if (item.IsNone || net.InHandItem != item || !net.TryFind(item, out var entry) || _serverReloadEnd.ContainsKey(item)) return;
            var id = entry.Model;
            var spec = WeaponCatalog.Get(id);
            if (!_mags.ServerCanQuickSwap(item)) return;
            _serverReloadEnd[item] = (Time.time + spec.ReloadSeconds, id);
            ReloadFxRpc((byte)id);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ReloadFxRpc(byte weapon) => AnyReloadStarted?.Invoke(this, (WeaponId)weapon);

        void ServerTickReloads()
        {
            if (_serverReloadEnd.Count == 0) return;
            _done.Clear();
            foreach (var kv in _serverReloadEnd) if (Time.time >= kv.Value.end) _done.Add(kv.Key);
            foreach (var item in _done)
            {
                _serverReloadEnd.Remove(item);
                _mags.ServerQuickSwap(item);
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
