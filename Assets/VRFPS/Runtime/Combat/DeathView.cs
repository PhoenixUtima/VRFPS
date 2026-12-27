using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Player;
using VRFPS.UI;

namespace VRFPS.Combat
{
    /// <summary>
    /// Vue à la troisième personne de celui qui tombe : posée d'un coup, à hauteur fixe, à quelques mètres de son corps, avec le tireur
    /// indiqué. La vue ne tombe jamais elle-même (nausée au casque) ; le joueur garde la tête libre, ses commandes sont suspendues.
    /// </summary>
    public sealed class DeathView : MonoBehaviour
    {
        /// <summary>Hauteur du texte vu par l'œil (degrés).</summary>
        const float LabelDegrees = 2.6f;

        PlayerInputs _inputs;
        CharacterController _walker;
        DesktopPlayer _desktop;
        Quaternion _facing;
        TextMeshPro _label;
        Vector3 _from;

        /// <param name="path">Chemin qu'on va revoir (<see cref="DeathTape"/>) ; null : le corps à terre, tout de suite.</param>
        public static DeathView Begin(Vector3 feet, Vector3 from, Material overlay, List<Vector3> path = null)
        {
            var inputs = FindAnyObjectByType<PlayerInputs>();
            if (!inputs || !inputs.Head) return null;
            var v = new GameObject("DeathView").AddComponent<DeathView>();
            v.Place(inputs, feet, from, overlay, path);
            return v;
        }

        void Place(PlayerInputs inputs, Vector3 feet, Vector3 from, Material overlay, List<Vector3> path)
        {
            _inputs = inputs;
            _from = from;
            _feet = feet;
            _inputs.Suspended = true;
            _walker = inputs.GetComponent<CharacterController>();
            if (_walker) _walker.enabled = false;
            var rig = inputs.transform;
            _facing = rig.rotation;
            _desktop = inputs.GetComponent<DesktopPlayer>();
            if (_desktop) _desktop.Frozen = true;

            Look(feet, path != null ? DeathRules.ReplayPoint(path, from, Room) : DeathRules.ViewPoint(feet, from, Room), path != null && _desktop ? path[0] : feet);
            _replays = path != null;

            _label = new GameObject("Tireur").AddComponent<TextMeshPro>();
            _label.transform.SetParent(transform, false);
            if (overlay) _label.fontSharedMaterial = overlay; // visible à travers les murs
            _label.alignment = TextAlignmentOptions.Bottom;
            _label.rectTransform.sizeDelta = new Vector2(10f, 2f);
            _label.rectTransform.pivot = new Vector2(0.5f, 0f);
            _label.fontSize = 10f; // 1 m de haut, mis à l'échelle ensuite
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.fontStyle = FontStyles.Bold;
            _label.color = new Color(1f, 0.62f, 0.5f);
            bool burnt = Vector3.ProjectOnPlane(feet - from, Vector3.up).sqrMagnitude < 0.25f; // personne n'a tiré
            _label.text = burnt ? Fires.JustBurnt ? "BRÛLÉ" : MatchDirector.Current && MatchDirector.Current.Circle(out var circle, out _, out _) && !circle.Contains(feet) ? "HORS DU CERCLE" : "" : $"TIREUR\n<size=75%>{Mathf.RoundToInt(Vector3.Distance(feet, from))} m</size>";
        }

        /// <summary>Pose la vue d'un coup derrière ces pieds, à l'opposé de <paramref name="from"/>.</summary>
        void Look(Vector3 feet, Vector3 at, Vector3 first)
        {
            var rig = _inputs.transform;
            var ahead = Quaternion.Euler(0f, HolsterLayout.HeadYaw(_inputs.Head.rotation), 0f) * Vector3.forward;
            var wanted = Vector3.ProjectOnPlane(feet - at, Vector3.up);
            if (wanted.sqrMagnitude > 1e-4f) rig.Rotate(0f, Vector3.SignedAngle(ahead, wanted, Vector3.up), 0f, Space.World);
            rig.position += at - _inputs.Head.position;
            if (_desktop) _desktop.LookAt(_aim = first + Vector3.up * (first == feet ? 0.55f : 1f));
        }

        /// <summary>Combattant regardé après la chute, quand le retour est loin.</summary>
        public ICombatant Watched { get; private set; }
        public bool Watching { get; private set; }
        public bool WatchedWithin(float meters) => Watched is Component c && c && Vector3.Distance(_inputs.Head.position, Watched.Eyes.position) < meters;

        public void Watch(ICombatant who)
        {
            Leave();
            Watched = who;
            Watching = true;
            if (_label) _label.gameObject.SetActive(false);
            if (_desktop)
            {
                _head = who is Component c ? c.GetComponentInChildren<Net.PlayerBody>(true) : null;
                Riding = _desktop.Riding = true;
                _ride = who.Eyes;
                Ride();
                return;
            }
            var eyes = who.Eyes;
            var feet = new Vector3(eyes.position.x, who.FeetY, eyes.position.z);
            Look(feet, DeathRules.ViewPoint(feet, feet + Vector3.ProjectOnPlane(eyes.rotation * Vector3.forward, Vector3.up).normalized * 10f, Room), feet);
        }

        /// <summary>À l'écran, on voit par la caméra du coéquipier ; au casque jamais : une vue qui bouge seule rend malade.</summary>
        public bool Riding { get; private set; }
        /// <summary>Écran : celui qu'on suivait est tombé, ou n'est plus là.</summary>
        public bool Lost => Watching && (!(Watched is Component c) || !c || !Watched.Alive);
        Net.PlayerBody _head;
        Pose _ride;
        /// <summary>Poursuite de sa tête (1/s) : les à-coups du réseau s'effacent ; au-delà (m), il a été déplacé d'un coup.</summary>
        const float RideMove = 14f, RideTurn = 9f, RideJump = 3f;

        void Ride()
        {
            if (!Riding || Lost || !_inputs) return;
            if (_head) _head.Behind(true);
            var eyes = Watched.Eyes;
            bool jump = Vector3.Distance(_ride.position, eyes.position) > RideJump;
            _ride.position = jump ? eyes.position : Vector3.Lerp(_ride.position, eyes.position, 1f - Mathf.Exp(-RideMove * Time.deltaTime));
            _ride.rotation = jump ? eyes.rotation : Quaternion.Slerp(_ride.rotation, eyes.rotation, 1f - Mathf.Exp(-RideTurn * Time.deltaTime));
            _inputs.transform.position += _ride.position - _inputs.Head.position;
            _desktop.LookAt(_ride.position + _ride.rotation * Vector3.forward * 10f);
            _inputs.transform.position += _ride.position - _inputs.Head.position;
        }

        /// <summary>Lui rend sa tête.</summary>
        void Leave()
        {
            if (_head) _head.Behind(false);
            _head = null;
            Riding = false;
            if (_desktop) _desktop.Riding = false;
        }

        /// <summary>Plus personne à suivre : retour à son propre corps.</summary>
        public void Home()
        {
            Leave();
            Watched = null;
            Watching = false;
            Look(_feet, DeathRules.ViewPoint(_feet, _from, Room), _feet);
        }

        void OnDestroy() => Leave();

        static float Room(Vector3 from, Vector3 way, float length) =>
            Physics.SphereCast(from, 0.25f, way, out var hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : length;

        /// <summary>Pendant le passage revu, la caméra le suit de la tête, à l'écran seulement ; au casque elle reste fixe.</summary>
        public Rigidbody Follow { get; set; }
        /// <summary>Le passage tourne : le tireur n'est montré qu'à la chute.</summary>
        public bool Replaying { get; set; }
        Vector3 _aim;
        bool _replays;

        void Pan()
        {
            if (!_desktop || !Follow) return;
            _aim = Vector3.Lerp(_aim, Follow.transform.position + Vector3.down * 0.35f, 1f - Mathf.Exp(-5f * Time.deltaTime));
            _desktop.LookAt(_aim);
        }

        /// <summary>À l'écran, la vue tourne lentement autour du corps ; au casque elle reste fixe (nausée).</summary>
        const float OrbitPerSecond = 5f;
        Vector3 _feet;

        void Orbit()
        {
            if (!_desktop || !_inputs || Watching || _replays) return;
            var rig = _inputs.transform;
            var eye = _inputs.Head.position;
            var to = Quaternion.Euler(0f, OrbitPerSecond * Time.deltaTime, 0f) * (eye - _feet) + _feet - eye;
            if (Room(eye, to.normalized, 0.3f) < 0.3f) return; // un mur
            rig.RotateAround(_feet, Vector3.up, OrbitPerSecond * Time.deltaTime);
        }

        void LateUpdate()
        {
            if (Watching) Follow = null;
            Pan();
            Orbit();
            Ride();
            if (!_label || !_inputs) return;
            _label.enabled = !Replaying;
            var eye = _inputs.Head.position;
            var to = _from + Vector3.up * 0.4f - eye;
            float far = Mathf.Max(0.5f, to.magnitude);
            _label.transform.SetPositionAndRotation(eye + to, Quaternion.LookRotation(to));
            _label.transform.localScale = Vector3.one * (far * Mathf.Tan(LabelDegrees * Mathf.Deg2Rad));
        }

        /// <summary>Rend la main au joueur, tourné comme avant ; à l'appelant de le reposer à sa place.</summary>
        public void End()
        {
            Leave();
            if (_inputs)
            {
                _inputs.transform.rotation = _facing;
                if (_desktop) _desktop.Frozen = false;
                if (_walker) _walker.enabled = true;
                _inputs.Suspended = false;
            }
            Destroy(gameObject);
        }
    }
}
