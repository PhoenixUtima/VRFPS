using System;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Affiche l'arme en main chez tous les clients et la pose d'après les mains synchronisées.
    /// Chez le propriétaire : prise au contact réel (gâchette latérale), passage de relais, perte de suivi.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WeaponRig : NetworkBehaviour
    {
        public WeaponView[] Prefabs = new WeaponView[4];
        /// <summary>Rotation de la pose « grip » de la manette vers la poignée de l'arme (à régler au casque).</summary>
        public Vector3 HandToGripEuler = Vector3.zero;
        public const float FlashSeconds = 0.05f;

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        PlayerInputs _inputs;
        WeaponView _view;
        WeaponId? _viewId;
        readonly RecoilSway _recoil = new RecoilSway();
        readonly float[] _untrackedSince = { -1f, -1f };
        float _flashUntil;

        public WeaponView Current => _view;
        public event Action<WeaponView> ViewChanged;

        public override void OnNetworkSpawn()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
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
            var id = _loadout.InHand;
            if (id == _viewId) return;
            if (_view) Destroy(_view.gameObject);
            _view = null;
            var prefab = id.HasValue ? Prefabs[(int)id.Value] : null;
            if (prefab) _view = Instantiate(prefab, transform);
            _viewId = id;
            ViewChanged?.Invoke(_view);
        }

        Vector3 Palm(HandSide hand) => _avatar.Hand(hand).position;

        /// <summary>Distance paume → surface de la zone du canon de l'arme en main (∞ sans arme).</summary>
        public float BarrelDistance(HandSide hand) =>
            _view ? WeaponView.SurfaceDistance(_view.BarrelZone, Palm(hand)) : float.PositiveInfinity;

        /// <summary>Propriétaire : la main presse la gâchette latérale — prise au contact réel de la poignée ou du canon.</summary>
        public bool TryGrabWeapon(HandSide hand)
        {
            if (!IsOwner || !_view) return false;
            var palm = Palm(hand);
            var r = _loadout.GripModel.TryGrab(hand,
                WeaponView.SurfaceDistance(_view.GripZone, palm),
                WeaponView.SurfaceDistance(_view.BarrelZone, palm));
            if (r == GrabResult.None) return false;
            _loadout.Publish();
            Haptics.Pulse(hand, 0.2f, 0.03f);
            return true;
        }

        /// <summary>Propriétaire : la main relâche la gâchette latérale.</summary>
        public void ReleaseWeapon(HandSide hand)
        {
            if (IsOwner) Handle(_loadout.GripModel.Release(hand));
        }

        void Handle(ReleaseResult r)
        {
            if (r == ReleaseResult.ReturnedToInventory) _loadout.Stow();
            else if (r != ReleaseResult.None) _loadout.Publish();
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
            bool held = grip.GripHand.HasValue || grip.BarrelHand.HasValue;
            if (_view.gameObject.activeSelf != held) _view.gameObject.SetActive(held);
            if (!held) return;

            var spec = WeaponCatalog.Get(_view.Id);
            var gripLocal = _view.GripPoint.localPosition;
            var barrelLocal = _view.BarrelPoint.localPosition;
            bool twoHanded = grip.GripHand.HasValue && grip.BarrelHand.HasValue;
            Vector3 pos;
            Quaternion rot;

            if (grip.GripHand.HasValue)
            {
                var hand = _avatar.Hand(grip.GripHand.Value);
                var handRot = hand.rotation * Quaternion.Euler(HandToGripEuler);
                rot = handRot;
                if (twoHanded)
                {
                    var support = _avatar.Hand(grip.BarrelHand.Value).position;
                    if ((support - hand.position).magnitude >= TwoHandAim.MinHandSpacing)
                    {
                        var aim = TwoHandAim.Compute(hand.position, handRot, support);
                        rot = aim * Quaternion.Inverse(Quaternion.LookRotation(barrelLocal - gripLocal, Vector3.up));
                    }
                }
                pos = hand.position - rot * gripLocal;
            }
            else
            {
                // Tenue seulement par le canon : l'arme pend depuis cette main.
                var hand = _avatar.Hand(grip.BarrelHand.Value);
                rot = hand.rotation * Quaternion.Euler(HandToGripEuler);
                pos = hand.position - rot * barrelLocal;
            }

            _recoil.Apply(ref pos, ref rot, pos + rot * gripLocal, spec, twoHanded, Time.time, Time.deltaTime);
            _view.transform.SetPositionAndRotation(pos, rot);

            if (_view.MuzzleFlash && _view.MuzzleFlash.activeSelf != (Time.time < _flashUntil))
                _view.MuzzleFlash.SetActive(Time.time < _flashUntil);
        }

        /// <summary>Tir effectué : recul et flash (chez le tireur, immédiatement ; chez les autres, à réception).</summary>
        public void OnShot()
        {
            if (!_view) return;
            var grip = _loadout.Grip.Value;
            _recoil.Kick(WeaponCatalog.Get(_view.Id), grip.GripHand.HasValue && grip.BarrelHand.HasValue);
            _flashUntil = Time.time + FlashSeconds;
        }
    }
}
