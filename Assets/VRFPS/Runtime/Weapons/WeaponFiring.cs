using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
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
        public const float ImpactSeconds = 4f;

        PlayerLoadout _loadout;
        PlayerMagazines _mags;
        WeaponRig _rig;
        ActionGrip _action;
        ScreenPointer _pointer;
        PlayerInputs _inputs;
        readonly Dictionary<ItemId, FireControl> _fire = new Dictionary<ItemId, FireControl>();
        readonly Dictionary<ItemId, (float last, float prev)> _serverShots = new Dictionary<ItemId, (float, float)>();
        readonly HashSet<ItemId> _ownerLastHeld = new HashSet<ItemId>();
        readonly bool[] _triggerWasHeld = new bool[2];
        uint _seq;
        readonly System.Random _scatter = new System.Random();

        /// <summary>Chez le propriétaire : un tir de cet exemplaire vient de partir.</summary>
        public event Action<ItemId, WeaponId> LocalShot;

        // ---------- Événements pour les effets (sons, particules), levés sur chaque machine ----------
        /// <summary>Un tir part (chez le tireur immédiatement, chez les autres à réception). Bouche du canon : position, direction.</summary>
        public static event Action<WeaponFiring, WeaponId, Vector3, Vector3> AnyShot;
        /// <summary>Impact d'une balle ou d'un plomb (sur chaque machine).</summary>
        public static event Action<WeaponFiring, ImpactInfo> AnyImpact;
        /// <summary>Rechargement accepté par l'hôte (sur chaque machine).</summary>
        /// <summary>Chez le propriétaire : gâchette pressée chargeur vide (clic à vide).</summary>
        public static event Action<WeaponFiring, WeaponId> AnyDryFire;
        /// <summary>Chez le propriétaire : mode de tir changé (A).</summary>
        public static event Action<WeaponFiring, WeaponId, FireMode> AnyFireModeChanged;

        /// <summary>La seule arme tenue, ou null.</summary>
        public WeaponView View => _rig ? _rig.Current : null;

        /// <summary>
        /// Vue tenue de ce modèle pour placer un effet (éclair, douille, sons de culasse) : la plus proche de
        /// <paramref name="near"/> si deux armes du même modèle sont tenues ; null si aucune.
        /// </summary>
        public WeaponView ViewFor(WeaponId model, Vector3? near = null)
        {
            if (!_rig) return null;
            WeaponView best = null;
            float bestD = float.MaxValue;
            foreach (var v in _rig.Views)
            {
                if (!v || v.Id != model) continue;
                float d = near.HasValue && v.Muzzle ? (v.Muzzle.position - near.Value).sqrMagnitude : 0f;
                if (best && d >= bestD) continue;
                best = v;
                bestD = d;
            }
            return best;
        }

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
            if (_loadout) _loadout.Loadout.OnValueChanged += PurgeGone;
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs) _inputs.FireModePressed += OnFireModePressed;
        }

        public override void OnNetworkDespawn()
        {
            if (_inputs) _inputs.FireModePressed -= OnFireModePressed;
            if (_loadout) _loadout.Loadout.OnValueChanged -= PurgeGone;
        }

        /// <summary>Oublie l'état de tir des armes sorties de l'état partagé (reposées, lâchées, reprises).</summary>
        void PurgeGone(LoadoutNet _, LoadoutNet now)
        {
            foreach (var item in new List<ItemId>(_fire.Keys)) if (now.Location(item) == null) _fire.Remove(item);
            foreach (var item in new List<ItemId>(_serverShots.Keys)) if (now.Location(item) == null) _serverShots.Remove(item);
        }

        /// <summary>Une commande de tir existe pour cet exemplaire.</summary>
        public bool HasFireState(ItemId item) => _fire.ContainsKey(item) || _serverShots.ContainsKey(item);

        // ---------- Propriétaire ----------

        void Update()
        {
            if (!IsSpawned) return;
            if (!IsOwner) return;

            OwnerTick(_trigger ??= TriggerHeld, Time.time);
        }

        bool TriggerHeld(HandSide h) => _inputs && _inputs.TriggerHeld(h);
        Func<HandSide, bool> _trigger; // gardée, comme ce qui suit : relu à chaque image
        readonly HashSet<ItemId> _heldNow = new HashSet<ItemId>();
        readonly bool[] _pressed = new bool[2];

        /// <summary>
        /// Propriétaire : chaque arme tenue par sa poignée suit la gâchette de cette main (contrôle de tir, clic à vide,
        /// demande de tir depuis sa bouche, vibration sur les mains qui la tiennent). Update l'appelle avec les manettes.
        /// </summary>
        public void OwnerTick(Func<HandSide, bool> triggerHeld, float now)
        {
            if (!IsOwner || !IsSpawned || !_loadout) return;
            var held = _loadout.Held;
            _heldNow.Clear();
            foreach (var item in held.Items)
            {
                if (!_loadout.Inventory.Contains(item)) continue; // état partagé pas encore publié
                _heldNow.Add(item);
                if (!_ownerLastHeld.Contains(item)) Control(item).SetMode(_loadout.Inventory.Get(item).Mode);
            }
            _ownerLastHeld.Clear();
            foreach (var item in _heldNow) _ownerLastHeld.Add(item);

            bool sole = held.Items.Count == 1;
            _pressed[0] = _pressed[1] = false;
            foreach (var item in held.Items)
            {
                if (!_heldNow.Contains(item) || !(held.For(item).GripHand is HandSide hand)) continue;
                bool down = triggerHeld(hand);
                if (_action && _action.IsOpen(item)) down = false; // glissière tirée à la main : la gâchette ne fait rien
                if (sole && _pointer && _pointer.ConsumeTrigger(down)) down = false; // écran visé : clic, aucune balle
                _pressed[(int)hand] = down;
                var model = _loadout.Inventory.Get(item).Model;
                var fire = Control(item);
                var chamber = _mags.Mirror.Chamber(item);
                bool chambered = chamber != null && chamber.ReadyToFire; // balle posée, culasse encore bloquée : clic
                if (down && !_triggerWasHeld[(int)hand] && !chambered && fire.Mode != FireMode.Safe)
                    AnyDryFire?.Invoke(this, model);
                int shots = fire.Tick(now, down, chambered);
                var view = _rig ? _rig.ViewOf(item) : null;
                if (shots <= 0 || !view) continue;
                var muzzle = view.Muzzle;
                RequestFire(item, muzzle.position, muzzle.forward);
                _rig.OnShot(item);
                AnyShot?.Invoke(this, model, muzzle.position, muzzle.forward);
                Haptics.Pulse(hand, 0.7f, 0.06f);
                if (held.For(item).SupportHand is HandSide support) Haptics.Pulse(support, 0.35f, 0.05f);
            }
            _triggerWasHeld[0] = _pressed[0];
            _triggerWasHeld[1] = _pressed[1];
        }

        /// <summary>Propriétaire au clavier : demi-angle ajouté au hasard à chaque tir (degrés). Au casque 0 : ce sont les vraies mains qui bougent.</summary>
        public float Scatter { get; set; }

        /// <summary>
        /// Propriétaire : prédit puis demande un tir de cet exemplaire (l'hôte refuse s'il n'est pas en main, et
        /// acquitte chaque numéro de tir, accepté ou refusé).
        /// </summary>
        public void RequestFire(ItemId item, Vector3 origin, Vector3 direction)
        {
            if (!IsOwner) return;
            uint seq = _mags ? _mags.NextSeq() : ++_seq; // même suite que les manœuvres prédites
            if (_mags) _mags.PredictShot(item, seq);
            if (Scatter > 0f) direction = Spread(direction.normalized, Scatter, _scatter);
            FireRpc(item.Value, origin, direction, seq);
            if (TryModelOf(item, out var model)) LocalShot?.Invoke(item, model);
        }

        void OnFireModePressed(HandSide hand) => OwnerCycleMode(hand);

        /// <summary>
        /// Propriétaire : A (main droite) ou X (main gauche) change le mode de l'arme dont cette main tient la poignée ;
        /// null (rien ne change) si elle n'en tient aucune.
        /// </summary>
        public FireMode? OwnerCycleMode(HandSide hand)
        {
            if (!IsOwner || !_loadout) return null;
            if (!(_loadout.Held.GrippedBy(hand) is ItemId item) || !_loadout.Inventory.Contains(item)) return null;
            var mode = Control(item).CycleMode();
            var state = _loadout.Inventory.Get(item);
            state.Mode = mode;
            _loadout.Publish();
            AnyFireModeChanged?.Invoke(this, state.Model, mode);
            return mode;
        }

        // ---------- Hôte ----------

        [Rpc(SendTo.Server)]
        void FireRpc(uint item, Vector3 origin, Vector3 direction, uint seq, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return; // seul le propriétaire tire avec ses armes
            ServerShot(new ItemId(item), origin, direction, seq);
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
            if (Range.Scoreboard.Instance) Range.Scoreboard.Instance.AddShot(OwnerClientId);
            var spec = WeaponCatalog.Get(id);
            var rng = new System.Random(unchecked((int)(seq * 2654435761u ^ (uint)OwnerClientId)));
            var points = new List<Vector3>(spec.Pellets);
            var normals = new List<Vector3>(spec.Pellets);
            var kinds = new List<byte>(spec.Pellets);
            for (int p = 0; p < spec.Pellets; p++)
            {
                var dir = Spread(direction.normalized, spec.SpreadDeg, rng);
                VRFPS.Combat.Ballistics.Pellet(spec, origin, dir, Health, OwnerClientId, points, normals, kinds,
                    _loadout.Loadout.Value.Get(item).Suppressed ? WeaponCatalog.SuppressedHearing : 1f);
            }
            VRFPS.Combat.MatchDirector.ServerShot(Health, kinds);
            ShotFxRpc((byte)id, origin, direction, points.ToArray(), normals.ToArray(), kinds.ToArray());
        }

        /// <summary>Hôte : seulement l'exemplaire en main d'après l'état partagé, hors SÉCU.</summary>
        bool ServerAccept(ItemId item, out WeaponId id)
        {
            var net = _loadout.Loadout.Value;
            id = default;
            if (Health && Health.Out) return false; // hors combat : ses tirs ne partent pas
            if (item.IsNone || !net.IsHeld(item) || !net.TryFind(item, out var entry)) return false;
            id = entry.Model;
            if (entry.Slot.Mode == FireMode.Safe) return false; // SÉCU publiée par le propriétaire
            float now = Time.time;
            (float last, float prev)? history = _serverShots.TryGetValue(item, out var h) ? h : null;
            if (!CadenceOk(now, WeaponCatalog.Get(id).CycleInterval, history)) return false;
            if (!_mags.ServerConsumeShot(item)) return false;
            _serverShots[item] = (now, history?.last ?? float.NegativeInfinity);
            return true;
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
                VRFPS.Combat.NearMiss.Shot(id, origin, direction, points);
            }
            for (int i = 0; i < points.Length; i++)
            {
                SpawnImpact(points[i]);
                AnyImpact?.Invoke(this, new ImpactInfo(id, points[i], normals[i], (ImpactSurface)kinds[i], origin));
            }
        }

        VRFPS.Combat.PlayerHealth _health;
        VRFPS.Combat.PlayerHealth Health => _health ? _health : _health = GetComponent<VRFPS.Combat.PlayerHealth>();

        /// <summary>Impact d'une balle de bot : mêmes effets, mêmes sons, sans arme de joueur.</summary>
        internal static void RaiseImpact(in ImpactInfo info)
        {
            SpawnImpact(info.Point);
            AnyImpact?.Invoke(null, info);
        }

        static void SpawnImpact(Vector3 point)
        {
            // Marque d'impact (objet « Impact »), étincelles, poussière : VRFPS.Fx.FxManager, abonné à AnyImpact
            // (levé juste après). Ici, on s'assure seulement que le gestionnaire existe.
            VRFPS.Fx.FxManager.Ensure();
        }
    }

    public enum ImpactSurface : byte { Ground, Steel, Body, Wood }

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
