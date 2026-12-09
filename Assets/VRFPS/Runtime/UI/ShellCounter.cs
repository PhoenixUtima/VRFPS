using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.UI
{
    /// <summary>
    /// Fusil à pompe rechargé à la main (propriétaire) : compteur des cartouches du tube au-dessus de la fenêtre de
    /// chargement, tant qu'une main tient une cartouche et jusqu'à <see cref="LingerSeconds"/> après la dernière entrée
    /// (choix utilisateur 2026-12-09 ; remplace l'hologramme des munitions à la gâchette de la main du canon).
    /// </summary>
    [DefaultExecutionOrder(320)]
    public class ShellCounter : NetworkBehaviour
    {
        public const float Height = 0.06f;
        public const float LingerSeconds = 1.5f;

        public static bool ShouldShow(bool shotgunHeld, bool shellInHand, float sinceLastInsert) =>
            shotgunHeld && (shellInHand || sinceLastInsert < LingerSeconds);

        public static string Text(int tube, int capacity, bool chambered) =>
            chambered ? $"{tube}+1 / {capacity}" : $"{tube} / {capacity}";

        PlayerMagazines _mags;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        ShellBandolier _shells;
        TextMeshPro _text;
        float _opacity;
        ItemId _item;
        int _lastTube = -1;
        float _lastInsert = float.NegativeInfinity;

        /// <summary>Compteur affiché (tests).</summary>
        public bool Visible => _text && _text.gameObject.activeSelf;
        public string Shown => _text ? _text.text : "";
        public Vector3 Position => _text ? _text.transform.position : Vector3.zero;

        void Awake()
        {
            _mags = GetComponent<PlayerMagazines>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _shells = GetComponent<ShellBandolier>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _text = new GameObject("ShellCounter").AddComponent<TextMeshPro>();
            _text.rectTransform.sizeDelta = new Vector2(0.2f, 0.06f);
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
            var view = _rig ? _rig.Current : null;
            bool shotgun = view && view.gameObject.activeInHierarchy && !view.Item.IsNone && view.LoadingPort
                           && WeaponCatalog.Get(view.Id).Feed == FeedKind.TubeShells;
            var chamber = shotgun ? _mags.Mirror.Chamber(view.Item) : null;
            if (chamber != null)
            {
                if (_item == view.Item && chamber.TubeRounds > _lastTube) _lastInsert = Time.time;
                _item = view.Item;
                _lastTube = chamber.TubeRounds;
            }
            bool shellInHand = _shells && (_shells.Holds(HandSide.Left) || _shells.Holds(HandSide.Right));
            bool want = chamber != null && ShouldShow(true, shellInHand, Time.time - _lastInsert);
            _opacity = HudFade.Step(_opacity, want, Time.deltaTime);
            _text.gameObject.SetActive(_opacity > 0f && chamber != null);
            if (!_text.gameObject.activeSelf) return;

            var text = Text(chamber.TubeRounds, MagazineLedger.TubeCapacity(view.Id), chamber.Chambered);
            if (_text.text != text) _text.text = text;
            var pos = view.LoadingPort.position + view.transform.up * Height;
            var face = pos - _avatar.Head.position;
            _text.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(face.sqrMagnitude > 1e-6f ? face : view.transform.forward, Vector3.up));
            var c = _text.color;
            c.a = _opacity;
            _text.color = c;
        }
    }
}
