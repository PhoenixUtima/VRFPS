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
    /// HUD dans le viseur (propriétaire) : apparaît quand l'œil directeur est bien placé derrière l'optique montée
    /// (EyeBox.Alignment ≥ 0,5 ; rien pour les mires). Dessiné sur la lentille ou la vitre, en périphérie
    /// (au-delà de 60 % du rayon) : munitions, arme, optique, mode de tir, distance visée.
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class ReticleHud : NetworkBehaviour
    {
        public const float RingFraction = 0.78f;
        public const float MaxAimRange = 300f;

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        OpticMount _mount;
        OpticView _boundOptic;
        Transform _root;
        TextMeshPro _ammo, _mode, _optic, _dist;

        public float Opacity { get; private set; }

        public static bool WantsVisible(Optic optic, float alignment) =>
            optic != Optic.None && alignment >= EyeBox.HudThreshold;

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _mount = GetComponent<OpticMount>();
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            var optic = _mount.Current;
            if (optic != _boundOptic) Rebuild(optic);

            float alignment = 0f;
            if (optic && optic.LensCenter && optic.isActiveAndEnabled)
            {
                var head = new Pose(_avatar.Head.position, _avatar.Head.rotation);
                alignment = EyeBox.Alignment(HudEye.Position(head), head.rotation * Vector3.forward,
                    optic.LensCenter.position, optic.LensCenter.forward, EyeBoxParams.For(optic.Type));
            }
            Opacity = HudFade.Step(Opacity, optic && WantsVisible(optic.Type, alignment), Time.deltaTime);
            if (!_root) return;
            _root.gameObject.SetActive(Opacity > 0f);
            if (Opacity <= 0f) return;

            var view = _rig.Current;
            if (!_loadout.Inventory.Contains(view.Item)) return;
            var state = _loadout.Inventory.Get(view.Item);
            var id = state.Model;
            float? dist = null;
            if (view.Muzzle && Physics.Raycast(view.Muzzle.position, view.Muzzle.forward, out var hit, MaxAimRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dist = hit.distance;
            Set(_ammo, $"<size=70%>{WeaponCatalog.Get(id).DisplayName}</size>\n{HudText.Ammo(state.Ammo)}");
            Set(_mode, HudText.Mode(state.Mode));
            Set(_optic, HudText.Optic(state.Optic));
            Set(_dist, HudText.Distance(dist));
        }

        void Set(TextMeshPro t, string text)
        {
            if (t.text != text) t.text = text;
            var c = t.color;
            c.a = Opacity;
            t.color = c;
        }

        void Rebuild(OpticView optic)
        {
            if (_root) Destroy(_root.gameObject);
            _root = null;
            _boundOptic = optic;
            if (!optic || !optic.LensCenter) return;

            // Taille angulaire lisible : lunette vue à ~8 cm, vitre de point rouge vue à ~30 cm.
            float r = optic.LensRadius;
            float h = optic.IsScope ? 0.0022f : 0.0035f;
            float ring = optic.IsScope ? r * RingFraction : Mathf.Max(r * RingFraction, r + 0.004f);
            float towardEye = optic.IsScope ? -0.003f : -0.012f;

            _root = new GameObject("ReticleHud").transform;
            _root.SetParent(optic.LensCenter, false);
            _root.localPosition = new Vector3(0f, 0f, towardEye);
            _ammo = Text("Ammo", new Vector2(0f, ring), h, TextAlignmentOptions.Bottom);
            _dist = Text("Distance", new Vector2(0f, -ring), h, TextAlignmentOptions.Top);
            _mode = Text("Mode", new Vector2(-ring, 0f), h, TextAlignmentOptions.Right);
            _optic = Text("Optic", new Vector2(ring, 0f), h, TextAlignmentOptions.Left);
        }

        TextMeshPro Text(string name, Vector2 pos, float h, TextAlignmentOptions align)
        {
            var t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(_root, false);
            t.transform.localPosition = pos;
            t.rectTransform.pivot = new Vector2(
                align == TextAlignmentOptions.Right ? 1f : align == TextAlignmentOptions.Left ? 0f : 0.5f,
                align == TextAlignmentOptions.Bottom ? 0f : align == TextAlignmentOptions.Top ? 1f : 0.5f);
            t.rectTransform.sizeDelta = new Vector2(h * 14f, h * 3f);
            t.fontSize = h * 10f;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.45f, 1f, 0.6f, 0f);
            return t;
        }

        public override void OnNetworkDespawn()
        {
            if (_root) Destroy(_root.gameObject);
        }
    }
}
