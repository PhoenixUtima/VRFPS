using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Fx;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Douilles attrapées à la main (gâchette latérale, main libre, priorité la plus basse). Le propriétaire tient sa
    /// propre douille et écrit <see cref="Held"/> ; les autres affichent une douille dans sa main tant qu'il la tient,
    /// puis la relancent avec la pose et la vitesse du lâcher. Ensuite, chacun la simule chez soi.
    /// </summary>
    [DefaultExecutionOrder(100)] // après PlayerAvatar : la douille suit la main de l'image en cours
    public class CasingHands : NetworkBehaviour
    {
        public readonly NetworkVariable<HeldCasingNet> Held = new NetworkVariable<HeldCasingNet>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        RailMount _rail;
        readonly Casing[] _shown = new Casing[2];
        // Vitesse lissée de chaque repère de prise (comme WeaponRig.TrackVelocity).
        readonly Vector3[] _lastPos = new Vector3[2], _vel = new Vector3[2], _ang = new Vector3[2];
        readonly Quaternion[] _lastRot = new Quaternion[2];
        readonly bool[] _hasLast = new bool[2];

        /// <summary>Douille actuellement dans cette main (la sienne chez le propriétaire, celle d'affichage ailleurs).</summary>
        public Casing Shown(HandSide side) => _shown[(int)side];

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _rail = GetComponent<RailMount>();
        }

        public override void OnNetworkSpawn()
        {
            Held.OnValueChanged += OnHeldChanged;
            if (!IsOwner) Apply(Held.Value); // arrivée en cours de partie : douilles déjà tenues
        }

        public override void OnNetworkDespawn()
        {
            Held.OnValueChanged -= OnHeldChanged;
            // Joueur parti en tenant une douille : elle tombe au lieu de rester figée en l'air.
            for (int i = 0; i < 2; i++)
            {
                var c = _shown[i];
                _shown[i] = null;
                if (c && FxManager.Instance) FxManager.Instance.DropCasing(c);
            }
        }

        /// <summary>Propriétaire : attrape la douille la plus proche de la paume, si la main est libre.</summary>
        public bool TryGrab(HandSide side, Vector3 palm)
        {
            int i = (int)side;
            if (!IsOwner || _shown[i]) return false;
            if (_loadout && _loadout.Hands.Value.Holds(side)) return false;
            if (_rail && _rail.Busy(side)) return false;
            var fx = FxManager.Instance;
            var c = fx ? fx.GrabCasing(palm, FxRules.CasingGrabReach) : null;
            if (!c) return false;
            _shown[i] = c;
            Place(side, c);
            Held.Value = Held.Value.With(side, CasingHandNet.Holding(c.Weapon));
            Haptics.Pulse(side, 0.2f, 0.03f);
            return true;
        }

        /// <summary>Propriétaire : lâche la douille de cette main avec l'élan de la main.</summary>
        public bool Release(HandSide side)
        {
            int i = (int)side;
            var c = _shown[i];
            if (!IsOwner || !c) return false;
            _shown[i] = null;
            var pose = new Pose(c.transform.position, c.transform.rotation);
            if (FxManager.Instance) FxManager.Instance.ThrowCasing(c, pose, _vel[i], _ang[i], transform);
            Held.Value = Held.Value.With(side, CasingHandNet.Thrown(pose, _vel[i], _ang[i]));
            return true;
        }

        void OnHeldChanged(HeldCasingNet previous, HeldCasingNet current)
        {
            if (!IsOwner) Apply(current);
        }

        /// <summary>Autres joueurs : affiche, remplace ou relance la douille de chaque main selon l'état reçu.</summary>
        void Apply(HeldCasingNet state)
        {
            var fx = FxManager.Ensure();
            if (!fx) return;
            for (int i = 0; i < 2; i++)
            {
                var side = (HandSide)i;
                var hand = state.Hand(side);
                var c = _shown[i];
                if (hand.Held is WeaponId weapon)
                {
                    if (c && c.Weapon == weapon) continue;
                    if (c) fx.DropCasing(c);
                    _shown[i] = c = fx.ShowHeldCasing(weapon);
                    if (c) Place(side, c);
                }
                else if (c)
                {
                    _shown[i] = null;
                    fx.ThrowCasing(c, hand.ThrowPose, hand.Velocity, hand.Angular, transform);
                }
            }
        }

        void LateUpdate()
        {
            if (!_avatar) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < 2; i++)
            {
                var side = (HandSide)i;
                var grip = _avatar.GripFrame(side);
                if (!grip) continue;
                if (IsOwner) TrackVelocity(i, grip.position, grip.rotation, dt);
                var c = _shown[i];
                if (c)
                {
                    if (c.Held && c.gameObject.activeSelf) Place(side, c);
                    else _shown[i] = null; // reprise par le pool (ClearAll) : plus rien en main
                }
            }
        }

        void Place(HandSide side, Casing c)
        {
            var grip = _avatar.GripFrame(side);
            var pose = FxRules.HeldCasingPose;
            c.transform.SetPositionAndRotation(grip.TransformPoint(pose.position), grip.rotation * pose.rotation);
        }

        void TrackVelocity(int i, Vector3 pos, Quaternion rot, float dt)
        {
            if (_hasLast[i] && dt > 1e-5f)
            {
                var v = (pos - _lastPos[i]) / dt;
                (rot * Quaternion.Inverse(_lastRot[i])).ToAngleAxis(out float deg, out var axis);
                if (deg > 180f) deg -= 360f;
                var w = float.IsFinite(axis.x) ? axis * (deg * Mathf.Deg2Rad / dt) : Vector3.zero;
                float k = 1f - Mathf.Exp(-dt / 0.05f);
                _vel[i] = Vector3.Lerp(_vel[i], v, k);
                _ang[i] = Vector3.Lerp(_ang[i], w, k);
            }
            _lastPos[i] = pos;
            _lastRot[i] = rot;
            _hasLast[i] = true;
        }
    }
}
