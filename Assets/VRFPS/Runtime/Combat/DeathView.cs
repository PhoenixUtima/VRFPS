using TMPro;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Player;
using VRFPS.UI;

namespace VRFPS.Combat
{
    /// <summary>
    /// Vue à la troisième personne de celui qui tombe : posée d'un coup, fixe, à quelques mètres de son corps, avec le tireur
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

        public static DeathView Begin(Vector3 feet, Vector3 from, Material overlay)
        {
            var inputs = FindAnyObjectByType<PlayerInputs>();
            if (!inputs || !inputs.Head) return null;
            var v = new GameObject("DeathView").AddComponent<DeathView>();
            v.Place(inputs, feet, from, overlay);
            return v;
        }

        void Place(PlayerInputs inputs, Vector3 feet, Vector3 from, Material overlay)
        {
            _inputs = inputs;
            _from = from;
            _inputs.Suspended = true;
            _walker = inputs.GetComponent<CharacterController>();
            if (_walker) _walker.enabled = false;
            var rig = inputs.transform;
            _facing = rig.rotation;
            _desktop = inputs.GetComponent<DesktopPlayer>();
            if (_desktop) _desktop.Frozen = true;

            var at = DeathRules.ViewPoint(feet, from, Room);
            var ahead = Quaternion.Euler(0f, HolsterLayout.HeadYaw(inputs.Head.rotation), 0f) * Vector3.forward;
            var wanted = Vector3.ProjectOnPlane(feet - at, Vector3.up);
            if (wanted.sqrMagnitude > 1e-4f) rig.Rotate(0f, Vector3.SignedAngle(ahead, wanted, Vector3.up), 0f, Space.World);
            rig.position += at - inputs.Head.position;
            if (_desktop) _desktop.LookAt(feet + Vector3.up * 0.55f);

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
            _label.text = $"TIREUR\n<size=75%>{Mathf.RoundToInt(Vector3.Distance(feet, from))} m</size>";
        }

        static float Room(Vector3 from, Vector3 way, float length) =>
            Physics.SphereCast(from, 0.25f, way, out var hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : length;

        void LateUpdate()
        {
            if (!_label || !_inputs) return;
            var eye = _inputs.Head.position;
            var to = _from + Vector3.up * 0.4f - eye;
            float far = Mathf.Max(0.5f, to.magnitude);
            _label.transform.SetPositionAndRotation(eye + to, Quaternion.LookRotation(to));
            _label.transform.localScale = Vector3.one * (far * Mathf.Tan(LabelDegrees * Mathf.Deg2Rad));
        }

        /// <summary>Rend la main au joueur, tourné comme avant ; à l'appelant de le reposer à sa place.</summary>
        public void End()
        {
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
