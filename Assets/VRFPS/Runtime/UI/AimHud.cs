using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// HUD de visée « Tony Stark » (propriétaire) : accroché à la tête, centré sur l'œil directeur, à 0,7 m : la distance
    /// visée, 14° sous le centre, hors de l'image de la lunette. Ni arme, ni balles, ni mode : ils se lisent sur l'arme (sa demande). Apparaît dès qu'on met en joue (<see cref="WeaponRig.Aimed"/>), avec
    /// une optique comme à la mire, et montre l'arme épaulée ; toujours dessiné par-dessus tout (shader Overlay).
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class AimHud : NetworkBehaviour
    {
        public const float Radius = 0.7f;
        public const float Ring = 14f;
        public const float LineHeight = 0.018f;
        public const float MaxAimRange = 300f;
        /// <summary>Hauteur de la ligne de visée de la mire au-dessus du début du rail (m).</summary>
        public const float IronSightHeight = WeaponRig.IronSightHeight;

        /// <summary>Azimut, élévation (degrés).</summary>
        public static readonly IReadOnlyList<(float az, float el)> Layout = new[]
        {
            (0f, -Ring),
        };

        public static Vector3 Direction(float azimuthDeg, float elevationDeg) =>
            Quaternion.Euler(-elevationDeg, azimuthDeg, 0f) * Vector3.forward;

        /// <summary>Matériau de police dessiné par-dessus tout (enregistré par le générateur, pour la build).</summary>
        public Material OverlayMaterial;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        VRFPS.Combat.PlayerHealth _health;
        Transform _root;
        TextMeshPro _dist;

        public float Opacity { get; private set; }
        /// <summary>Racine des textes (tests).</summary>
        public Transform Root => _root;

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _health = GetComponent<VRFPS.Combat.PlayerHealth>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _root = new GameObject("AimHud").transform;
            _dist = Text("Distance", Layout[0], TextAlignmentOptions.Top);
            _root.gameObject.SetActive(false);
        }

        public override void OnNetworkDespawn()
        {
            if (_root) Destroy(_root.gameObject);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !_root) return;
            var head = new Pose(_avatar.Head.position, _avatar.Head.rotation);
            var eye = HudEye.Position(head);
            _root.SetPositionAndRotation(eye, head.rotation);

            var aimed = _rig && !(_health && _health.Out) ? _rig.Aimed : null;
            var v = aimed.HasValue ? _rig.ViewOf(aimed.Value) : null;
            // À l'écran : rien par-dessus le viseur.
            bool aiming = !HudEye.Centered && v && _loadout.Inventory.Contains(v.Item) && _loadout.Inventory.IsHeld(v.Item);
            Opacity = HudFade.Step(Opacity, aiming, Time.deltaTime);
            _root.gameObject.SetActive(Opacity > 0f);
            if (Opacity <= 0f || !aiming) return; // fondu de sortie : les textes restent ceux de la dernière arme

            float? dist = null;
            if (v.Muzzle && Physics.Raycast(v.Muzzle.position, v.Muzzle.forward, out var hit, MaxAimRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dist = hit.distance;
            Set(_dist, HudText.Distance(dist));
        }

        void Set(TextMeshPro t, string text)
        {
            if (t.text != text) t.text = text;
            var c = t.color;
            c.a = Opacity;
            t.color = c;
        }

        TextMeshPro Text(string name, (float az, float el) at, TextAlignmentOptions align)
        {
            var dir = Direction(at.az, at.el);
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(_root, false);
            t.transform.localPosition = dir * Radius;
            t.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            t.rectTransform.pivot = new Vector2(
                align == TextAlignmentOptions.Right ? 1f : align == TextAlignmentOptions.Left ? 0f : 0.5f,
                align == TextAlignmentOptions.Bottom ? 0f : align == TextAlignmentOptions.Top ? 1f : 0.5f);
            t.rectTransform.sizeDelta = new Vector2(0.3f, LineHeight * 3f);
            t.fontSize = LineHeight * 10f;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.45f, 1f, 0.6f, 0f);
            t.fontSharedMaterial = OverlayMaterial ? OverlayMaterial : RuntimeOverlay(t.fontSharedMaterial);
            return t;
        }

        static Material _runtimeOverlay;

        /// <summary>Sans matériau généré (tests) : copie de celui de la police avec le shader Overlay.</summary>
        static Material RuntimeOverlay(Material font)
        {
            if (_runtimeOverlay) return _runtimeOverlay;
            var shader = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
            if (!shader || !font) return font;
            _runtimeOverlay = new Material(font) { shader = shader, name = "AimHudOverlay (runtime)" };
            return _runtimeOverlay;
        }
    }
}
