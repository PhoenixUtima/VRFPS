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
    /// Fusil à pompe rechargé à la main (propriétaire) : petit écran fixé sur le flanc de la boîte de culasse, côté
    /// tête, qui affiche « 5/7 » tant qu'une main tient une cartouche et jusqu'à <see cref="LingerSeconds"/> après la
    /// dernière entrée (choix utilisateur 2026-12-09 ; écran sur l'arme au lieu d'un texte flottant : retour casque
    /// 2026-12-10).
    /// </summary>
    [DefaultExecutionOrder(320)]
    public class ShellCounter : NetworkBehaviour
    {
        public const float LingerSeconds = 1.5f;
        /// <summary>Écart latéral de l'écran : 1 mm hors du flanc de la boîte de culasse (2,9 cm de large).</summary>
        public const float SideOffset = 0.0155f;
        /// <summary>Hauteur et position le long de l'arme (sous la fenêtre d'éjection, au milieu de la boîte).</summary>
        public const float ScreenY = 0.05f, ScreenZ = 0.025f;
        public static readonly Vector2 ScreenSize = new Vector2(0.042f, 0.018f);

        public static bool ShouldShow(bool shotgunHeld, bool shellInHand, float sinceLastInsert) =>
            shotgunHeld && (shellInHand || sinceLastInsert < LingerSeconds);

        public static string Text(int tube, int capacity, bool chambered) =>
            chambered ? $"{tube}/{capacity} +1" : $"{tube}/{capacity}";

        PlayerMagazines _mags;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        ShellBandolier _shells;
        TextMeshPro _text;
        Transform _screen;
        float _opacity;
        ItemId _item;
        int _lastTube = -1;
        float _lastInsert = float.NegativeInfinity;

        /// <summary>Compteur affiché (tests).</summary>
        public bool Visible => _screen && _screen.gameObject.activeSelf;
        public string Shown => _text ? _text.text : "";
        public Vector3 Position => _text ? _text.transform.position : Vector3.zero;
        /// <summary>Écran (fond + texte), enfant du fusil quand il est affiché.</summary>
        public Transform Screen => _screen;

        void Awake()
        {
            _mags = GetComponent<PlayerMagazines>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _shells = GetComponent<ShellBandolier>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) BuildScreen();
        }

        /// <summary>Fond sombre + texte ; refait si l'arme qui le portait a été détruite.</summary>
        void BuildScreen()
        {
            _screen = new GameObject("ShellCounter").transform;
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Back";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(_screen, false);
            back.transform.localScale = new Vector3(ScreenSize.x, ScreenSize.y, 1f);
            var shader = Shader.Find("VRFPS/Panel") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader)
            {
                var m = new Material(shader);
                m.SetColor("_Color", new Color(0.02f, 0.04f, 0.05f, 0.92f));
                m.SetColor("_BaseColor", new Color(0.02f, 0.04f, 0.05f, 1f));
                if (m.HasProperty("_Edge")) m.SetFloat("_Edge", 0f);
                if (m.HasProperty("_EdgeGlow")) m.SetFloat("_EdgeGlow", 0f);
                back.GetComponent<Renderer>().sharedMaterial = m;
            }
            back.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _text = new GameObject("Text").AddComponent<TextMeshPro>();
            _text.transform.SetParent(_screen, false);
            _text.transform.localPosition = new Vector3(0f, 0f, -0.0005f); // juste devant le fond
            _text.rectTransform.sizeDelta = ScreenSize;
            _text.fontSize = 0.12f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.color = new Color(0.94f, 0.60f, 0.22f, 0f);
            _screen.gameObject.SetActive(false);
        }

        public override void OnNetworkDespawn()
        {
            if (_screen) Destroy(_screen.gameObject);
        }

        /// <summary>Fusil à pompe tenu (une ou deux armes en main), sinon null.</summary>
        WeaponView HeldShotgun()
        {
            if (!_rig) return null;
            foreach (var v in _rig.Views)
                if (v && v.gameObject.activeInHierarchy && !v.Item.IsNone && v.LoadingPort
                    && WeaponCatalog.Get(v.Id).Feed == FeedKind.TubeShells) return v;
            return null;
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            if (!_screen) BuildScreen();
            var view = HeldShotgun();
            var chamber = view ? _mags.Mirror.Chamber(view.Item) : null;
            if (chamber != null)
            {
                if (_item == view.Item && chamber.TubeRounds > _lastTube) _lastInsert = Time.time;
                _item = view.Item;
                _lastTube = chamber.TubeRounds;
            }
            bool shellInHand = _shells && (_shells.Holds(HandSide.Left) || _shells.Holds(HandSide.Right));
            bool want = chamber != null && ShouldShow(true, shellInHand, Time.time - _lastInsert);
            _opacity = HudFade.Step(_opacity, want, Time.deltaTime);
            bool show = _opacity > 0f && chamber != null;
            if (!show)
            {
                if (_screen.gameObject.activeSelf) _screen.gameObject.SetActive(false);
                if (_screen.parent) _screen.SetParent(null, false);
                return;
            }
            if (_screen.parent != view.transform) _screen.SetParent(view.transform, false);
            if (!_screen.gameObject.activeSelf) _screen.gameObject.SetActive(true);

            var text = Text(chamber.TubeRounds, MagazineLedger.TubeCapacity(view.Id), chamber.Chambered);
            if (_text.text != text) _text.text = text;
            // Flanc tourné vers la tête ; l'avant du quad (−Z local) regarde vers l'extérieur.
            float side = Vector3.Dot(_avatar.Head.position - view.transform.position, view.transform.right) >= 0f ? 1f : -1f;
            _screen.localPosition = new Vector3(side * SideOffset, ScreenY, ScreenZ);
            _screen.localRotation = Quaternion.LookRotation(new Vector3(-side, 0f, 0f), Vector3.up);
            var c = _text.color;
            c.a = _opacity;
            _text.color = c;
        }
    }
}
