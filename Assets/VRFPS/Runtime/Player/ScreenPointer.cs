using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Joueur local : quand le canon de l'arme tenue vise un écran (<see cref="PointerScreen"/>, l'écran des scores),
    /// un laser montre le point visé ; la gâchette y clique les boutons au lieu de tirer (aucune balle dépensée).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ScreenPointer : NetworkBehaviour
    {
        static readonly Color LaserColor = new Color(1f, 0.15f, 0.1f, 0.9f);
        const float DotSize = 0.012f;

        WeaponRig _rig;
        PlayerLoadout _loadout;
        MenuHands _menu;
        LineRenderer _line;
        Transform _dot;
        Material _laserMaterial;
        bool _triggerWas;
        ScreenButton _hovered;

        public PointerScreen Screen { get; private set; }
        /// <summary>Bouton visé, ou null.</summary>
        public ScreenButton Button { get; private set; }
        /// <summary>Point visé sur l'écran (valable si <see cref="Screen"/>).</summary>
        public Vector3 Point { get; private set; }
        /// <summary>Menu affiché sur l'écran visé (ses boutons se cliquent au tir), ou null.</summary>
        public MenuTablet Menu { get; private set; }
        public bool LaserVisible => _line && _line.enabled;

        public override void OnNetworkSpawn()
        {
            _rig = GetComponent<WeaponRig>();
            _loadout = GetComponent<PlayerLoadout>();
            _menu = GetComponent<MenuHands>();
        }

        public override void OnNetworkDespawn()
        {
            Hover(null);
            if (_line) Destroy(_line.gameObject);
            if (_dot) Destroy(_dot.gameObject);
            if (_laserMaterial) Destroy(_laserMaterial);
        }

        /// <summary>Recalcule l'écran et le bouton visés par le canon de l'arme tenue. Vrai si un écran est visé.</summary>
        public bool Refresh()
        {
            Screen = null;
            Button = null;
            Menu = null;
            var view = _rig ? _rig.Current : null;
            if (!IsSpawned || !IsOwner || !view || !view.Muzzle || !_loadout || !_loadout.InHandItem.HasValue) return false;
            var origin = view.Muzzle.position;
            var dir = view.Muzzle.forward;
            float best = float.PositiveInfinity;
            foreach (var s in PointerScreen.All)
            {
                if (!ScreenRay.Hit(origin, dir, s.Pose, s.Size, out var p, out var local)) continue;
                float d = (p - origin).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                Screen = s;
                Point = p;
                Menu = s.Menu && s.Menu.IsOpen ? s.Menu : null;
                Button = Menu ? null : s.ButtonAt(local);
            }
            return Screen;
        }

        /// <summary>
        /// Appelé par le tir à chaque image avec l'état de la gâchette. Vrai si un écran est visé : la gâchette est
        /// alors avalée (pas de tir) et un appui clique le bouton visé.
        /// </summary>
        public bool ConsumeTrigger(bool held)
        {
            bool pointing = Refresh();
            bool press = held && !_triggerWas;
            _triggerWas = held;
            if (!pointing) return false;
            if (press && Menu) Menu.TryPressAt(Point); // clic, refus ou réglage : le son vient de la tablette
            else if (press && Button) Click(Button);
            return true;
        }

        void Click(ScreenButton b)
        {
            Sfx.Play2D(SoundId.MenuSelect);
            var hand = _loadout ? _loadout.GripModel.FiringHand : null;
            if (hand.HasValue) Haptics.Pulse(hand.Value, 0.3f, 0.03f);
            switch (b.Action)
            {
                case ScreenAction.OpenMenu:
                    if (_menu) _menu.OpenOn(b.GetComponentInParent<PointerScreen>());
                    break;
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            var lastMenu = Menu;
            bool on = Refresh();
            Hover(on ? Button : null);
            if (lastMenu && lastMenu != Menu) lastMenu.LaserPoint = null;
            if (Menu) Menu.LaserPoint = Point;
            if (!on)
            {
                if (_line) _line.enabled = false;
                if (_dot) _dot.gameObject.SetActive(false);
                return;
            }
            EnsureLaser();
            var muzzle = _rig.Current.Muzzle.position;
            _line.enabled = true;
            _line.SetPosition(0, muzzle);
            _line.SetPosition(1, Point);
            var face = Screen.transform.rotation;
            _dot.gameObject.SetActive(true);
            _dot.SetPositionAndRotation(Point - face * Vector3.forward * 0.004f, face);
        }

        void Hover(ScreenButton b)
        {
            if (_hovered == b) return;
            if (_hovered) _hovered.SetHover(false);
            _hovered = b;
            if (_hovered) _hovered.SetHover(true);
        }

        void EnsureLaser()
        {
            if (_line) return;
            var source = _menu && _menu.PanelMaterial ? _menu.PanelMaterial : null;
            _laserMaterial = source ? new Material(source) : new Material(Shader.Find("VRFPS/Panel"));
            _laserMaterial.SetColor("_Color", LaserColor);
            _laserMaterial.SetFloat("_Edge", 0f);
            _laserMaterial.SetFloat("_EdgeGlow", 0f);
            var go = new GameObject("ScreenLaser");
            _line = go.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.useWorldSpace = true;
            _line.startWidth = 0.0025f;
            _line.endWidth = 0.0015f;
            _line.sharedMaterial = _laserMaterial;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(dot.GetComponent<Collider>());
            dot.name = "ScreenLaserDot";
            dot.transform.localScale = Vector3.one * DotSize;
            var r = dot.GetComponent<Renderer>();
            r.sharedMaterial = _laserMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dot = dot.transform;
        }
    }
}
