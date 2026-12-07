using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>Gâchette de la main du canon pressée → hologramme des balles au-dessus de l'arme (propriétaire).</summary>
    [DefaultExecutionOrder(320)]
    public class AmmoHologram : NetworkBehaviour
    {
        public const float Height = 0.09f;

        public static bool ShouldShow(GripModel grip, Func<HandSide, bool> triggerHeld) =>
            grip.AmmoHoloHand is HandSide h && triggerHeld(h);

        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        PlayerInputs _inputs;
        TextMeshPro _text;
        float _opacity;

        void Awake()
        {
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            _text = new GameObject("AmmoHologram").AddComponent<TextMeshPro>();
            _text.rectTransform.sizeDelta = new Vector2(0.2f, 0.08f);
            _text.fontSize = 0.3f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.color = new Color(0.35f, 0.85f, 1f, 0f);
            _text.gameObject.SetActive(false);
        }

        public override void OnNetworkDespawn()
        {
            if (_text) Destroy(_text.gameObject);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !_text) return;
            var view = _rig.Current;
            bool want = view && _inputs && ShouldShow(_loadout.GripModel, _inputs.TriggerHeld);
            _opacity = HudFade.Step(_opacity, want, Time.deltaTime);
            _text.gameObject.SetActive(_opacity > 0f && view);
            if (!_text.gameObject.activeSelf) return;

            if (!_loadout.Inventory.Contains(view.Item)) return;
            var s = _loadout.Inventory.Get(view.Item);
            _text.text = $"<size=150%>{HudText.Loaded(s.Ammo)}</size> / {s.Ammo.Reserve}\n<size=70%>{HudText.Mode(s.Mode)}</size>";
            var pos = view.BarrelPoint.position + view.transform.up * Height;
            var face = pos - _avatar.Head.position;
            _text.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(face.sqrMagnitude > 1e-6f ? face : view.transform.forward, Vector3.up));
            var c = _text.color;
            c.a = _opacity;
            _text.color = c;
        }
    }
}
