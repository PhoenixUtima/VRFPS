using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.Net;
using VRFPS.Player;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Affiche l'arme en main chez tous les clients et la pose d'après les mains synchronisées.
    /// Chez le propriétaire : prise au contact réel (gâchette latérale) de la poignée, du canon ou de n'importe quel
    /// endroit de l'arme (prise libre, à l'endroit attrapé), passage de relais, perte de suivi.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WeaponRig : NetworkBehaviour
    {
        public WeaponView[] Prefabs = new WeaponView[4];
        public const float FlashSeconds = 0.05f;
        /// <summary>Enfoncement (m) au-delà duquel l'arme est considérée contre un mur.</summary>
        public const float WallContactEpsilon = 0.002f;
        public const int WallIterations = 3;

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        PlayerInputs _inputs;
        HolsterRig _holsters;
        VRFPS.Player.PlayerBag _bag;
        ShellBandolier _shells;
        WeaponView _view;
        BoxCollider[] _body;
        OpticView _bodyOptic;
        readonly Collider[] _overlaps = new Collider[16];
        bool _inWall;
        float _nextWallPulse;
        Vector3 _lastPos, _velocity, _angular;
        Quaternion _lastRot;
        bool _hasLast, _twoHanded;
        ItemId? _viewItem;
        readonly RecoilSway _recoil = new RecoilSway();
        readonly float[] _untrackedSince = { -1f, -1f };

        public WeaponView Current => _view;
        /// <summary>De combien l'arme tenue a été repoussée hors des murs à cette image (m).</summary>
        public float WallPush { get; private set; }
        public bool InWallContact => WallPush > WallContactEpsilon;
        /// <summary>Vitesse de l'arme tenue (pour la lancer en la lâchant).</summary>
        public Vector3 Velocity => _velocity;
        public event Action<WeaponView> ViewChanged;

        public override void OnNetworkSpawn()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _holsters = GetComponent<HolsterRig>();
            _bag = GetComponent<VRFPS.Player.PlayerBag>();
            _shells = GetComponent<ShellBandolier>();
            _loadout.Changed += Refresh;
            Refresh();
            if (IsOwner) _inputs = FindAnyObjectByType<PlayerInputs>();
        }

        public override void OnNetworkDespawn()
        {
            if (_loadout) _loadout.Changed -= Refresh;
            if (_view) Destroy(_view.gameObject);
        }

        void Refresh()
        {
            var net = _loadout.Loadout.Value;
            var item = net.Sole;
            if (item == _viewItem) return;
            if (_view) Destroy(_view.gameObject);
            _view = null;
            var model = item.HasValue ? net.ModelOf(item.Value) : (WeaponId?)null;
            var prefab = model.HasValue ? Prefabs[(int)model.Value] : null;
            if (prefab)
            {
                _view = Instantiate(prefab, transform);
                _view.Item = item.Value;
                _body = WeaponDisplay.EnsureBody(_view, true);
                _bodyOptic = _view.GetComponentInChildren<OpticView>();
            }
            _viewItem = item;
            _hasLast = false;
            ViewChanged?.Invoke(_view);
        }

        Vector3 Palm(HandSide hand) => _avatar.Hand(hand).position;

        Pose FramePose(HandSide hand)
        {
            var f = _avatar.GripFrame(hand);
            return new Pose(f.position, f.rotation);
        }

        Pose ViewPose => new Pose(_view.transform.position, _view.transform.rotation);

        /// <summary>Distance paume → surface de la zone du canon de l'arme en main (∞ sans arme).</summary>
        public float BarrelDistance(HandSide hand) =>
            _view ? WeaponView.SurfaceDistance(_view.BarrelZone, Palm(hand)) : float.PositiveInfinity;

        /// <summary>
        /// Propriétaire : la main presse la gâchette latérale — prise au contact réel de la poignée, du canon, ou
        /// n'importe où sur l'arme (boîte Body) : l'ancre mémorise alors la pose de l'arme dans le repère de prise.
        /// </summary>
        public bool TryGrabWeapon(HandSide hand)
        {
            if (!IsOwner || !_view || !_view.gameObject.activeInHierarchy) return false;
            if (_shells && _shells.Holds(hand)) return false; // cartouche en main (E8)
            Physics.SyncTransforms(); // l'arme a été posée en LateUpdate : les zones doivent être à jour
            var palm = Palm(hand);
            // Pièce mobile (glissière, levier, verrou) : elle se manœuvre, jamais prise à deux mains (choix utilisateur
            // 2026-12-09). La pompe n'a pas de zone d'action : c'est le garde-main.
            if (_view.ActionDistance(palm) <= GripModel.ContactTolerance) return false;
            var r = _loadout.GripModel.TryGrab(hand,
                WeaponView.SurfaceDistance(_view.GripZone, palm),
                WeaponView.SurfaceDistance(_view.BarrelZone, palm),
                WeaponDisplay.SurfaceDistance(_body, palm),
                GripModel.AnchorFrom(FramePose(hand), ViewPose));
            if (r == GrabResult.None) return false;
            _loadout.Publish();
            Haptics.Pulse(hand, 0.2f, 0.03f);
            return true;
        }

        /// <summary>Propriétaire : la main relâche la gâchette latérale. Vrai si cette main tenait l'arme.</summary>
        public bool ReleaseWeapon(HandSide hand)
        {
            if (!IsOwner) return false;
            var r = _loadout.GripModel.Release(hand);
            if (r != ReleaseResult.ReturnedToInventory)
            {
                ReanchorAfter(r);
                if (r != ReleaseResult.None) _loadout.Publish();
                return r != ReleaseResult.None;
            }
            // Dernière main : devant l'emplacement de son modèle au râtelier (la main, ou la poignée de l'arme quand c'est
            // la main du garde-main qui lâche en dernier) → reposée ; dans un étui → rangée ; ailleurs → au sol (lancée
            // avec la vitesse de l'arme).
            var palm = Palm(hand);
            var held = _loadout.Inventory.Sole;
            // Au-dessus du sac ouvert (R4) : rangée en créatif ; en réel, vibration de refus puis lâcher normal.
            if (held.HasValue && _bag && _bag.TryStoreWeapon(hand, palm, _view && _view.GripPoint ? _view.GripPoint.position : (Vector3?)null, held.Value))
                return true;
            if (held.HasValue && NearOwnSlot(palm, _loadout.Inventory.Get(held.Value).Model) && _loadout.ReturnToRack(held.Value))
            {
                Haptics.Pulse(hand, 0.5f, 0.05f);
                return true;
            }
            var holster = _holsters ? _holsters.HolsterAt(palm) : null;
            var pose = _view ? new Pose(_view.transform.position, _view.transform.rotation) : new Pose(palm, Quaternion.identity);
            var outcome = _loadout.ReleaseHeld(holster, pose, _velocity, _angular);
            Haptics.Pulse(hand, outcome == PlayerLoadout.ReleaseOutcome.Holstered ? 0.5f : 0.2f,
                outcome == PlayerLoadout.ReleaseOutcome.Holstered ? 0.05f : 0.03f);
            return true;
        }

        /// <summary>La main ou la poignée de l'arme tenue à portée de l'emplacement de ce modèle, sur un râtelier.</summary>
        bool NearOwnSlot(Vector3 palm, WeaponId model) =>
            VRFPS.Range.WeaponRack.AnyNear(palm, model, RackRules.ReturnReach)
            || (_view && _view.GripPoint && VRFPS.Range.WeaponRack.AnyNear(_view.GripPoint.position, model, RackRules.ReturnReach));

        void Handle(ReleaseResult r)
        {
            // Perte de suivi : l'arme est rangée, jamais lâchée au sol.
            if (r == ReleaseResult.ReturnedToInventory) { _loadout.Stow(); return; }
            ReanchorAfter(r);
            if (r != ReleaseResult.None) _loadout.Publish();
        }

        /// <summary>
        /// Poignée lâchée, ou une des deux mains sans poignée (crosse + canon) : la main qui reste garde l'arme là où
        /// elle est.
        /// </summary>
        void ReanchorAfter(ReleaseResult r)
        {
            if (r == ReleaseResult.ReleasedGrip
                || ((r == ReleaseResult.ReleasedBarrel || r == ReleaseResult.ReleasedFree) && !_loadout.GripModel.GripHand.HasValue))
                Reanchor();
        }

        /// <summary>La poignée vient d'être lâchée : la main de soutien garde l'arme là où elle est (aucun saut).</summary>
        void Reanchor()
        {
            var g = _loadout.GripModel;
            if (!_view || !g.SupportHand.HasValue) return;
            g.SetAnchor(GripModel.AnchorFrom(FramePose(g.SupportHand.Value), ViewPose));
        }

        /// <summary>
        /// Repousse l'arme hors du décor (murs, sol, cibles) : translation minimale calculée sur sa boîte englobante.
        /// Ignore le joueur lui-même, les déclencheurs et les objets physiques libres (douilles, armes au sol).
        /// </summary>
        Vector3 ResolveWalls(Vector3 pos, Quaternion rot)
        {
            WallPush = 0f;
            if (_body == null || _body.Length == 0) return pos;
            // Viseur monté ou retiré depuis : l'enveloppe le suit (E12).
            var optic = _view ? _view.GetComponentInChildren<OpticView>() : null;
            if (optic != _bodyOptic)
            {
                _bodyOptic = optic;
                _body = WeaponDisplay.EnsureBody(_view, true);
            }
            var total = Vector3.zero;
            for (int iter = 0; iter < WallIterations; iter++)
            {
                bool moved = false;
                foreach (var part in _body)
                {
                    if (!part || !part.enabled) continue;
                    var center = pos + rot * part.center;
                    int n = Physics.OverlapBoxNonAlloc(center, part.size * 0.5f, _overlaps, rot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        var c = _overlaps[i];
                        if (!c || c.transform.IsChildOf(transform) || c is CharacterController) continue;
                        var rb = c.attachedRigidbody;
                        if (rb && !rb.isKinematic) continue;
                        if (!Physics.ComputePenetration(part, pos, rot, c, c.transform.position, c.transform.rotation, out var dir, out var dist)) continue;
                        pos += dir * dist;
                        total += dir * dist;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            WallPush = total.magnitude;
            return pos;
        }

        void WallHaptics()
        {
            bool contact = InWallContact;
            if (contact && (!_inWall || Time.time >= _nextWallPulse))
            {
                float amp = !_inWall ? 0.45f : Mathf.Clamp(0.1f + WallPush * 6f, 0.1f, 0.6f);
                var g = _loadout.GripModel;
                if (g.GripHand.HasValue) Haptics.Pulse(g.GripHand.Value, amp, 0.03f);
                if (g.SupportHand.HasValue) Haptics.Pulse(g.SupportHand.Value, amp * 0.8f, 0.03f);
                _nextWallPulse = Time.time + 0.06f;
            }
            _inWall = contact;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            if (!_inputs) return;
            foreach (HandSide hand in new[] { HandSide.Left, HandSide.Right })
            {
                int i = (int)hand;
                if (_loadout.GripModel.PartOf(hand) == GripPart.None || _inputs.IsTracked(hand))
                {
                    _untrackedSince[i] = -1f;
                    continue;
                }
                if (_untrackedSince[i] < 0f) _untrackedSince[i] = Time.time;
                else if (Time.time - _untrackedSince[i] > GripModel.TrackingLossSeconds)
                {
                    _untrackedSince[i] = -1f;
                    Handle(_loadout.GripModel.TrackingLost(hand));
                }
            }
        }

        void LateUpdate()
        {
            if (!_view) return;
            var grip = _loadout.Grip.Value;
            bool held = grip.IsHeld;
            if (_view.gameObject.activeSelf != held) _view.gameObject.SetActive(held);
            if (!held) { WallPush = 0f; _hasLast = false; return; }

            var spec = WeaponCatalog.Get(_view.Id);
            var gripLocal = _view.GripPoint.localPosition;
            var barrelLocal = _view.transform.InverseTransformPoint(_view.BarrelPoint.position); // fusil à pompe : suit la pompe
            bool twoHanded = false;
            Vector3 pos;
            Quaternion rot;

            if (grip.GripHand.HasValue)
            {
                var hand = _avatar.GripFrame(grip.GripHand.Value);
                rot = hand.rotation;
                // Main de soutien : sur le canon (point du garde-main), ou en prise libre (son point d'ancrage).
                bool aim = false;
                Vector3 supportWorld = default, supportLocal = default;
                if (grip.BarrelHand.HasValue)
                {
                    supportWorld = _avatar.Hand(grip.BarrelHand.Value).position;
                    supportLocal = barrelLocal;
                    twoHanded = true;
                    aim = spec.LongGun; // pistolet : la main de soutien est sous la poignée, l'arme suit la main de tir
                }
                else if (grip.FreeHand.HasValue && grip.Anchor is Pose a)
                {
                    supportWorld = _avatar.GripFrame(grip.FreeHand.Value).position;
                    supportLocal = GripModel.HandPointInWeapon(a);
                    twoHanded = TwoHandAim.CanAim(gripLocal, supportLocal);
                    aim = twoHanded && spec.LongGun;
                }
                if (aim && (supportWorld - hand.position).magnitude >= TwoHandAim.MinHandSpacing)
                    rot = TwoHandAim.WeaponRotation(hand.position, rot, supportWorld, gripLocal, supportLocal);
                pos = hand.position - rot * gripLocal;
            }
            else if (grip.FreeHand.HasValue && grip.BarrelHand.HasValue && grip.Anchor is Pose stock)
            {
                // Crosse (prise libre) + canon, personne sur la poignée : la main de la crosse porte, l'arme vise vers
                // la main du canon (arme longue).
                var free = FramePose(grip.FreeHand.Value);
                var carried = GripModel.Carry(free, stock);
                var pivotLocal = GripModel.HandPointInWeapon(stock);
                var barrelWorld = _avatar.Hand(grip.BarrelHand.Value).position;
                rot = carried.rotation;
                if (spec.LongGun && TwoHandAim.CanAim(pivotLocal, barrelLocal))
                    rot = TwoHandAim.WeaponRotation(free.position, rot, barrelWorld, pivotLocal, barrelLocal);
                pos = free.position - rot * pivotLocal;
                twoHanded = true;
            }
            else if (grip.SupportHand.HasValue && grip.Anchor is Pose anchor)
            {
                // Tenue seulement par la main de soutien, là où elle l'a attrapée.
                var carried = GripModel.Carry(FramePose(grip.SupportHand.Value), anchor);
                pos = carried.position;
                rot = carried.rotation;
            }
            else
            {
                // Tenue seulement par le canon (ramassée par là) : l'arme pend depuis cette main.
                var hand = _avatar.GripFrame(grip.SupportHand.Value);
                rot = hand.rotation;
                pos = hand.position - rot * barrelLocal;
            }
            _twoHanded = twoHanded;

            _recoil.Apply(ref pos, ref rot, pos + rot * gripLocal, spec, twoHanded, Time.time, Time.deltaTime);
            pos = ResolveWalls(pos, rot);
            _view.transform.SetPositionAndRotation(pos, rot);
            TrackVelocity(pos, rot);
            if (IsOwner) WallHaptics();

            // L'ancienne sphère de flash reste cachée : l'éclair est fait par les particules (VRFPS.Fx).
            if (_view.MuzzleFlash && _view.MuzzleFlash.activeSelf) _view.MuzzleFlash.SetActive(false);
        }

        void TrackVelocity(Vector3 pos, Quaternion rot)
        {
            float dt = Time.deltaTime;
            if (_hasLast && dt > 1e-5f)
            {
                var v = (pos - _lastPos) / dt;
                (rot * Quaternion.Inverse(_lastRot)).ToAngleAxis(out float deg, out var axis);
                if (deg > 180f) deg -= 360f;
                var w = float.IsFinite(axis.x) ? axis * (deg * Mathf.Deg2Rad / dt) : Vector3.zero;
                float k = 1f - Mathf.Exp(-dt / 0.05f);
                _velocity = Vector3.Lerp(_velocity, v, k);
                _angular = Vector3.Lerp(_angular, w, k);
            }
            else
            {
                _velocity = Vector3.zero;
                _angular = Vector3.zero;
            }
            _lastPos = pos;
            _lastRot = rot;
            _hasLast = true;
        }

        /// <summary>Tir effectué : recul et flash (chez le tireur, immédiatement ; chez les autres, à réception).</summary>
        public void OnShot()
        {
            if (!_view) return;
            _recoil.Kick(WeaponCatalog.Get(_view.Id), _twoHanded);
        }
    }
}
