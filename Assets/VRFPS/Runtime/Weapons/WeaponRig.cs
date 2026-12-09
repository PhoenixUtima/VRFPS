using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.Net;
using VRFPS.Player;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Affiche les armes tenues (une par main au plus) chez tous les clients et les pose d'après les mains
    /// synchronisées. Chez le propriétaire : prise au contact réel (gâchette latérale) de la poignée, du canon ou de
    /// n'importe quel endroit de l'arme (prise libre, à l'endroit attrapé), passage de relais, perte de suivi.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WeaponRig : NetworkBehaviour
    {
        public WeaponView[] Prefabs = new WeaponView[4];
        public const float FlashSeconds = 0.05f;
        /// <summary>Enfoncement (m) au-delà duquel l'arme est considérée contre un mur.</summary>
        public const float WallContactEpsilon = 0.002f;
        public const int WallIterations = 3;

        /// <summary>État d'une arme tenue : sa vue, son enveloppe, son recul, sa vitesse, ses murs.</summary>
        sealed class Held
        {
            public ItemId Item;
            public WeaponView View;
            public BoxCollider[] Body;
            public OpticView BodyOptic;
            public bool InWall, HasLast, TwoHanded;
            public float NextWallPulse, WallPush;
            public Vector3 LastPos, Velocity, Angular;
            public Quaternion LastRot;
            public readonly RecoilSway Recoil = new RecoilSway();
        }

        static readonly HandSide[] BothHands = { HandSide.Left, HandSide.Right };

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        PlayerInputs _inputs;
        HolsterRig _holsters;
        VRFPS.Player.PlayerBag _bag;
        ShellBandolier _shells;
        readonly List<Held> _held = new List<Held>(2);
        readonly List<WeaponView> _views = new List<WeaponView>(2);
        readonly Collider[] _overlaps = new Collider[16];
        readonly float[] _untrackedSince = { -1f, -1f };
        WeaponView _current;

        /// <summary>Armes affichées en main.</summary>
        public IReadOnlyList<WeaponView> Views => _views;
        /// <summary>La seule arme tenue, sinon null (code qui ne connaît qu'une arme en main).</summary>
        public WeaponView Current => _held.Count == 1 ? _held[0].View : null;

        public WeaponView ViewOf(ItemId item) => Find(item)?.View;

        /// <summary>Hauteur de la ligne de visée de la mire au-dessus du début du rail (m).</summary>
        public const float IronSightHeight = 0.01f;

        /// <summary>Ligne de visée d'une arme affichée : centre et axe de l'optique montée, sinon la mire.</summary>
        public bool SightLine(WeaponView v, out Vector3 point, out Vector3 forward)
        {
            point = default;
            forward = Vector3.forward;
            if (!v) return false;
            var mount = GetComponent<OpticMount>();
            var optic = mount ? mount.OpticOn(v.Item) : null;
            if (optic && optic.LensCenter && optic.isActiveAndEnabled)
            {
                point = optic.LensCenter.position;
                forward = optic.LensCenter.forward;
                return true;
            }
            point = (v.RailStart ? v.RailStart.position : v.transform.position) + v.transform.up * IronSightHeight;
            forward = v.transform.forward;
            return true;
        }

        /// <summary>
        /// Arme épaulée : la première arme tenue dont la ligne de visée passe par l'œil directeur
        /// (<see cref="AimDetect.Aiming"/>) ; null si aucune.
        /// </summary>
        public ItemId? Aimed
        {
            get
            {
                if (!_avatar || !_avatar.Head) return null;
                var head = new Pose(_avatar.Head.position, _avatar.Head.rotation);
                var eye = VRFPS.UI.HudEye.Position(head);
                var look = head.rotation * Vector3.forward;
                // Deux armes épaulées : celle de la main forte l'emporte (retour casque 2026-12-10).
                var holsters = GetComponent<HolsterRig>();
                var strong = ViewIn(holsters && holsters.LeftHanded ? HandSide.Left : HandSide.Right);
                if (AimedAt(strong, eye, look)) return strong.Item;
                foreach (var h in _held)
                    if (h.View != strong && AimedAt(h.View, eye, look)) return h.View.Item;
                return null;
            }
        }

        bool AimedAt(WeaponView v, Vector3 eye, Vector3 look) =>
            v && v.gameObject.activeInHierarchy && !v.Item.IsNone
            && SightLine(v, out var p, out var f) && AimDetect.Aiming(eye, look, p, f);

        /// <summary>Vue de l'arme dont cette main est la main principale.</summary>
        public WeaponView ViewIn(HandSide principal) =>
            _loadout && _loadout.Loadout.Value.InHand(principal) is ItemId i ? ViewOf(i) : null;

        /// <summary>Vue de l'arme que cette main touche, et la prise de cette arme (mains gantées).</summary>
        public WeaponView ViewHeldBy(HandSide hand, out GripNet grip)
        {
            grip = GripNet.None;
            if (!_loadout) return null;
            foreach (var p in BothHands)
            {
                var g = _loadout.Hands.Value.For(p);
                if (!g.Holds(hand)) continue;
                grip = g;
                return ViewIn(p);
            }
            return null;
        }

        /// <summary>De combien une arme tenue a été repoussée hors des murs à cette image (m, la plus repoussée).</summary>
        public float WallPush
        {
            get
            {
                float m = 0f;
                foreach (var h in _held) m = Mathf.Max(m, h.WallPush);
                return m;
            }
        }
        public bool InWallContact => WallPush > WallContactEpsilon;
        /// <summary>Vitesse de la seule arme tenue (pour la lancer en la lâchant).</summary>
        public Vector3 Velocity => _held.Count == 1 ? _held[0].Velocity : Vector3.zero;
        /// <summary>La seule arme tenue a changé (<see cref="Current"/>).</summary>
        public event Action<WeaponView> ViewChanged;

        Held Find(ItemId item)
        {
            foreach (var h in _held) if (h.Item == item) return h;
            return null;
        }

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
            foreach (var h in _held) if (h.View) Destroy(h.View.gameObject);
            _held.Clear();
            _views.Clear();
        }

        /// <summary>Une vue par arme tenue d'après l'état partagé ; une arme qui reste tenue garde sa vue (relais).</summary>
        void Refresh()
        {
            var net = _loadout.Loadout.Value;
            var wanted = new List<ItemId>(2);
            foreach (var p in BothHands) if (net.InHand(p) is ItemId i) wanted.Add(i);
            for (int k = _held.Count - 1; k >= 0; k--)
            {
                if (wanted.Contains(_held[k].Item)) continue;
                if (_held[k].View) Destroy(_held[k].View.gameObject);
                _held.RemoveAt(k);
            }
            foreach (var item in wanted)
            {
                if (Find(item) != null) continue;
                var prefab = Prefabs[(int)net.ModelOf(item)];
                if (!prefab) continue;
                var view = Instantiate(prefab, transform);
                view.Item = item;
                _held.Add(new Held
                {
                    Item = item, View = view, Body = WeaponDisplay.EnsureBody(view, true),
                    BodyOptic = view.GetComponentInChildren<OpticView>(),
                });
            }
            _views.Clear();
            foreach (var h in _held) _views.Add(h.View);
            var current = Current;
            if (current == _current) return;
            _current = current;
            ViewChanged?.Invoke(current);
        }

        Vector3 Palm(HandSide hand) => _avatar.Hand(hand).position;

        Pose FramePose(HandSide hand)
        {
            var f = _avatar.GripFrame(hand);
            return new Pose(f.position, f.rotation);
        }

        static Pose PoseOf(WeaponView v) => new Pose(v.transform.position, v.transform.rotation);

        /// <summary>Distance paume → surface de la zone du canon de la seule arme tenue (∞ sinon).</summary>
        public float BarrelDistance(HandSide hand) =>
            Current ? WeaponView.SurfaceDistance(Current.BarrelZone, Palm(hand)) : float.PositiveInfinity;

        /// <summary>
        /// Propriétaire : une main libre presse la gâchette latérale sur la seule arme tenue — prise au contact réel de
        /// la poignée, du canon, ou n'importe où sur l'arme (boîte Body) : l'ancre mémorise alors la pose de l'arme
        /// dans le repère de prise.
        /// </summary>
        public bool TryGrabWeapon(HandSide hand)
        {
            if (!IsOwner || _held.Count != 1 || !_loadout.HandFree(hand)) return false;
            var h = _held[0];
            var view = h.View;
            if (!view || !view.gameObject.activeInHierarchy || !_loadout.Held.Holds(h.Item)) return false;
            if (_shells && _shells.Holds(hand)) return false; // cartouche en main (E8)
            Physics.SyncTransforms(); // l'arme a été posée en LateUpdate : les zones doivent être à jour
            var palm = Palm(hand);
            // Pièce mobile (glissière, levier, verrou) : elle se manœuvre, jamais prise à deux mains (choix utilisateur
            // 2026-12-09). La pompe n'a pas de zone d'action : c'est le garde-main.
            if (view.ActionDistance(palm) <= GripModel.ContactTolerance) return false;
            var r = _loadout.Held.TryGrab(h.Item, hand,
                WeaponView.SurfaceDistance(view.GripZone, palm),
                WeaponView.SurfaceDistance(view.BarrelZone, palm),
                WeaponDisplay.SurfaceDistance(h.Body, palm),
                GripModel.AnchorFrom(FramePose(hand), PoseOf(view)));
            if (r == GrabResult.None) return false;
            _loadout.Publish();
            Haptics.Pulse(hand, 0.2f, 0.03f);
            return true;
        }

        /// <summary>Propriétaire : la main relâche la gâchette latérale. Vrai si cette main tenait une arme.</summary>
        public bool ReleaseWeapon(HandSide hand)
        {
            if (!IsOwner) return false;
            var r = _loadout.Held.Release(hand, out var released);
            if (!released.HasValue) return false;
            var h = Find(released.Value);
            if (r != ReleaseResult.ReturnedToInventory)
            {
                ReanchorAfter(r, released.Value);
                _loadout.Publish();
                return true;
            }
            // Dernière main : devant l'emplacement de son modèle au râtelier (la main, ou la poignée de l'arme quand c'est
            // la main du garde-main qui lâche en dernier) → reposée ; dans un étui → rangée ; ailleurs → au sol (lancée
            // avec la vitesse de l'arme).
            var item = released.Value;
            var view = h?.View;
            var palm = Palm(hand);
            // Au-dessus du sac ouvert (R4) : rangée en créatif ; en réel, vibration de refus puis lâcher normal.
            if (_bag && _bag.TryStoreWeapon(hand, palm, view && view.GripPoint ? view.GripPoint.position : (Vector3?)null, item))
                return true;
            if (NearOwnSlot(palm, view, _loadout.Inventory.Get(item).Model) && _loadout.ReturnToRack(item))
            {
                Haptics.Pulse(hand, 0.5f, 0.05f);
                return true;
            }
            var holster = _holsters ? _holsters.HolsterAt(palm) : null;
            var pose = view ? PoseOf(view) : new Pose(palm, Quaternion.identity);
            var outcome = _loadout.ReleaseHeld(hand, holster, pose, h?.Velocity ?? Vector3.zero, h?.Angular ?? Vector3.zero);
            Haptics.Pulse(hand, outcome == PlayerLoadout.ReleaseOutcome.Holstered ? 0.5f : 0.2f,
                outcome == PlayerLoadout.ReleaseOutcome.Holstered ? 0.05f : 0.03f);
            return true;
        }

        /// <summary>La main ou la poignée de l'arme lâchée à portée de l'emplacement de ce modèle, sur un râtelier.</summary>
        static bool NearOwnSlot(Vector3 palm, WeaponView view, WeaponId model) =>
            VRFPS.Range.WeaponRack.AnyNear(palm, model, RackRules.ReturnReach)
            || (view && view.GripPoint && VRFPS.Range.WeaponRack.AnyNear(view.GripPoint.position, model, RackRules.ReturnReach));

        /// <summary>Propriétaire : la manette de cette main n'est plus suivie — son arme est rangée (jamais au sol).</summary>
        public void OnTrackingLost(HandSide hand)
        {
            if (!IsOwner) return;
            var r = _loadout.Held.Release(hand, out var item);
            if (!item.HasValue) return;
            if (r == ReleaseResult.ReturnedToInventory) { _loadout.Stow(item.Value); return; }
            ReanchorAfter(r, item.Value);
            _loadout.Publish();
        }

        /// <summary>
        /// Poignée lâchée, ou une des deux mains sans poignée (crosse + canon) : la main qui reste garde l'arme là où
        /// elle est.
        /// </summary>
        void ReanchorAfter(ReleaseResult r, ItemId item)
        {
            var g = _loadout.Held.For(item);
            if (r == ReleaseResult.ReleasedGrip
                || ((r == ReleaseResult.ReleasedBarrel || r == ReleaseResult.ReleasedFree) && !g.GripHand.HasValue))
            {
                var view = ViewOf(item);
                // La poignée vient d'être lâchée : la main de soutien garde l'arme là où elle est (aucun saut).
                if (view && g.SupportHand.HasValue) g.SetAnchor(GripModel.AnchorFrom(FramePose(g.SupportHand.Value), PoseOf(view)));
            }
        }

        /// <summary>
        /// Repousse l'arme hors du décor (murs, sol, cibles) : translation minimale calculée sur sa boîte englobante.
        /// Ignore le joueur lui-même, les déclencheurs et les objets physiques libres (douilles, armes au sol).
        /// </summary>
        Vector3 ResolveWalls(Held h, Vector3 pos, Quaternion rot)
        {
            h.WallPush = 0f;
            if (h.Body == null || h.Body.Length == 0) return pos;
            // Viseur monté ou retiré depuis : l'enveloppe le suit (E12).
            var optic = h.View.GetComponentInChildren<OpticView>();
            if (optic != h.BodyOptic)
            {
                h.BodyOptic = optic;
                h.Body = WeaponDisplay.EnsureBody(h.View, true);
            }
            var total = Vector3.zero;
            for (int iter = 0; iter < WallIterations; iter++)
            {
                bool moved = false;
                foreach (var part in h.Body)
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
            h.WallPush = total.magnitude;
            return pos;
        }

        void WallHaptics(Held h, GripNet grip)
        {
            bool contact = h.WallPush > WallContactEpsilon;
            if (contact && (!h.InWall || Time.time >= h.NextWallPulse))
            {
                float amp = !h.InWall ? 0.45f : Mathf.Clamp(0.1f + h.WallPush * 6f, 0.1f, 0.6f);
                if (grip.GripHand.HasValue) Haptics.Pulse(grip.GripHand.Value, amp, 0.03f);
                if (grip.SupportHand.HasValue) Haptics.Pulse(grip.SupportHand.Value, amp * 0.8f, 0.03f);
                h.NextWallPulse = Time.time + 0.06f;
            }
            h.InWall = contact;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            if (!_inputs) return;
            foreach (var hand in BothHands)
            {
                int i = (int)hand;
                if (_loadout.HandFree(hand) || _inputs.IsTracked(hand))
                {
                    _untrackedSince[i] = -1f;
                    continue;
                }
                if (_untrackedSince[i] < 0f) _untrackedSince[i] = Time.time;
                else if (Time.time - _untrackedSince[i] > GripModel.TrackingLossSeconds)
                {
                    _untrackedSince[i] = -1f;
                    OnTrackingLost(hand);
                }
            }
        }

        /// <summary>Prise partagée de cette arme : celle rangée sous sa main principale.</summary>
        GripNet GripOf(ItemId item)
        {
            var net = _loadout.Loadout.Value;
            return net.Location(item) is WeaponLocation l && WeaponInventory.HandOf(l) is HandSide p
                ? _loadout.Hands.Value.For(p) : GripNet.None;
        }

        void LateUpdate()
        {
            foreach (var h in _held) PlaceWeapon(h);
        }

        void PlaceWeapon(Held h)
        {
            var view = h.View;
            if (!view) return;
            var grip = GripOf(h.Item);
            bool held = grip.IsHeld;
            if (view.gameObject.activeSelf != held) view.gameObject.SetActive(held);
            if (!held) { h.WallPush = 0f; h.HasLast = false; return; }

            var spec = WeaponCatalog.Get(view.Id);
            var gripLocal = view.GripPoint.localPosition;
            var barrelLocal = view.transform.InverseTransformPoint(view.BarrelPoint.position); // fusil à pompe : suit la pompe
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
            h.TwoHanded = twoHanded;

            h.Recoil.Apply(ref pos, ref rot, pos + rot * gripLocal, spec, twoHanded, Time.time, Time.deltaTime);
            pos = ResolveWalls(h, pos, rot);
            view.transform.SetPositionAndRotation(pos, rot);
            TrackVelocity(h, pos, rot);
            if (IsOwner) WallHaptics(h, grip);

            // L'ancienne sphère de flash reste cachée : l'éclair est fait par les particules (VRFPS.Fx).
            if (view.MuzzleFlash && view.MuzzleFlash.activeSelf) view.MuzzleFlash.SetActive(false);
        }

        static void TrackVelocity(Held h, Vector3 pos, Quaternion rot)
        {
            float dt = Time.deltaTime;
            if (h.HasLast && dt > 1e-5f)
            {
                var v = (pos - h.LastPos) / dt;
                (rot * Quaternion.Inverse(h.LastRot)).ToAngleAxis(out float deg, out var axis);
                if (deg > 180f) deg -= 360f;
                var w = float.IsFinite(axis.x) ? axis * (deg * Mathf.Deg2Rad / dt) : Vector3.zero;
                float k = 1f - Mathf.Exp(-dt / 0.05f);
                h.Velocity = Vector3.Lerp(h.Velocity, v, k);
                h.Angular = Vector3.Lerp(h.Angular, w, k);
            }
            else
            {
                h.Velocity = Vector3.zero;
                h.Angular = Vector3.zero;
            }
            h.LastPos = pos;
            h.LastRot = rot;
            h.HasLast = true;
        }

        /// <summary>Tir effectué : recul et flash de la seule arme tenue (chez le tireur, immédiatement ; chez les autres, à réception).</summary>
        public void OnShot()
        {
            if (_held.Count == 1) OnShot(_held[0].Item);
        }

        /// <summary>Tir effectué par cette arme : son recul.</summary>
        public void OnShot(ItemId item)
        {
            var h = Find(item);
            if (h != null && h.View) h.Recoil.Kick(WeaponCatalog.Get(h.View.Id), h.TwoHanded);
        }
    }
}
