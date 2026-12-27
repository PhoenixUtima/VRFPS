using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Joueur local : laser du canon de l'arme tenue, ou de la main forte vide. Quand il vise un écran
    /// (<see cref="PointerScreen"/>, l'écran des scores) ou la tablette ≡ flottante, il montre le point visé ; la
    /// gâchette y clique les boutons au lieu de tirer (aucune balle dépensée).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class ScreenPointer : NetworkBehaviour
    {
        static readonly Color LaserColor = new Color(1f, 0.15f, 0.1f, 0.9f);
        const float DotSize = 0.012f;

        /// <summary>Inclinaison du laser de la main vide par rapport à la manette : à régler au casque.</summary>
        public static readonly Quaternion HandLaserTilt = Quaternion.identity;

        WeaponRig _rig;
        PlayerLoadout _loadout;
        MenuHands _menu;
        PlayerAvatar _avatar;
        CasingHands _casings;
        PlayerMagazines _mags;
        HolsterRig _holsters;
        PlayerInputs _inputs;
        LineRenderer _line;
        Transform _dot;
        Material _laserMaterial;
        bool _triggerWas, _desk;
        ScreenButton _hovered;

        /// <summary>Écran visé, ou null (rien, ou la tablette flottante).</summary>
        public PointerScreen Screen { get; private set; }
        /// <summary>Bouton visé, ou null.</summary>
        public ScreenButton Button { get; private set; }
        /// <summary>Point visé sur l'écran (valable si <see cref="Screen"/>).</summary>
        public Vector3 Point { get; private set; }
        /// <summary>Tablette visée (sur l'écran visé, ou flottante) : ses boutons se cliquent à la gâchette ; ou null.</summary>
        public MenuTablet Menu { get; private set; }
        public bool LaserVisible => _line && _line.enabled;

        public override void OnNetworkSpawn()
        {
            _rig = GetComponent<WeaponRig>();
            _loadout = GetComponent<PlayerLoadout>();
            _menu = GetComponent<MenuHands>();
            _avatar = GetComponent<PlayerAvatar>();
            _casings = GetComponent<CasingHands>();
            _mags = GetComponent<PlayerMagazines>();
            _holsters = GetComponent<HolsterRig>();
            if (IsOwner) _inputs = FindAnyObjectByType<PlayerInputs>();
        }

        bool Armed => _rig && _rig.Current && _rig.Current.Muzzle && _loadout && _loadout.SoleItem.HasValue;

        /// <summary>
        /// Main du laser : la main de tir si une seule arme est tenue ; sinon la main forte, null si elle tient un
        /// objet (douille, cartouche, chargeur). Si la main forte tient une arme, l'autre main la remplace quand elle
        /// est libre ; deux armes en main : pas de laser (les gâchettes tirent).
        /// </summary>
        public HandSide? LaserHand
        {
            get
            {
                if (AtDesk) return DeskHand;
                if (Armed) return _loadout.SoleGrip?.FiringHand;
                var hand = _holsters && _holsters.LeftHanded ? HandSide.Left : HandSide.Right;
                if (!HoldsWeapon(hand)) return HoldsObject(hand) ? (HandSide?)null : hand;
                var other = hand == HandSide.Left ? HandSide.Right : HandSide.Left;
                return HoldsWeapon(other) || HoldsObject(other) ? (HandSide?)null : other;
            }
        }

        /// <summary>Au poste de l'opérateur : la main forte pointe, quoi que tienne son corps resté en ville.</summary>
        bool AtDesk => _menu && _menu.AtDesk;
        HandSide DeskHand => _holsters && _holsters.LeftHanded ? HandSide.Left : HandSide.Right;

        bool HoldsWeapon(HandSide hand) => _loadout && !_loadout.HandFree(hand);

        /// <summary>Cette main tient une douille, une cartouche ou un chargeur.</summary>
        bool HoldsObject(HandSide hand)
        {
            if (_casings && _casings.Shown(hand)) return true;
            var m = _mags ? _mags.Mirror : null;
            return m != null && (m.ShellInHand(hand) || m.RoundInHand(hand).HasValue || m.InHand(hand) != null);
        }

        bool Ray(out Vector3 origin, out Vector3 dir)
        {
            origin = dir = default;
            if (AtDesk && _inputs)
            {
                var pose = _inputs.HandPose(DeskHand);
                (origin, dir) = (pose.position, pose.rotation * HandLaserTilt * Vector3.forward);
                return true;
            }
            if (Armed)
            {
                origin = _rig.Current.Muzzle.position;
                dir = _rig.Current.Muzzle.forward;
                return true;
            }
            if (!_avatar || !(LaserHand is HandSide side)) return false;
            var h = _avatar.Hand(side);
            if (!h) return false;
            origin = h.position;
            // Au clavier, la main vide pointe comme le gant ; au casque, comme la manette.
            dir = HudEye.Centered ? _avatar.GripFrame(side).forward : h.rotation * HandLaserTilt * Vector3.forward;
            return true;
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
            if (!IsSpawned || !IsOwner || !Ray(out var origin, out var dir)) return false;
            float best = float.PositiveInfinity;
            foreach (var s in PointerScreen.All)
            {
                if (AtDesk) break;
                if (!ScreenRay.Hit(origin, dir, s.Pose, s.Size * s.Scale, out var p, out var local)) continue;
                float d = (p - origin).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                Screen = s;
                Point = p;
                Menu = s.Menu && s.Menu.IsOpen ? s.Menu : null;
                Button = Menu ? null : s.ButtonAt(local / s.Scale);
            }
            var t = _menu ? _menu.Tablet : null;
            if (t && t.IsOpen && !t.DockedOn)
            {
                var pose = new Pose(t.transform.position, t.transform.rotation);
                if (ScreenRay.Hit(origin, dir, pose, new Vector2(MenuTablet.Width, MenuTablet.Height) * t.transform.lossyScale.x, out var p, out _)
                    && (p - origin).sqrMagnitude < best)
                {
                    Screen = null;
                    Button = null;
                    Menu = t;
                    Point = p;
                }
            }
            return Screen || Menu;
        }

        /// <summary>
        /// Appelé par le tir à chaque image avec l'état de la gâchette. Vrai si un écran est visé : la gâchette est
        /// alors avalée (pas de tir) et un appui clique le bouton visé.
        /// </summary>
        public bool ConsumeTrigger(bool held)
        {
            if (AtDesk && !_desk) return true; // l'arme se tait ; le menu lit lui-même la gâchette
            bool pointing = Refresh();
            bool press = held && !_triggerWas;
            _triggerWas = held;
            if (!pointing) return false;
            if (FlatMenu.Current) { if (press && Screen) FlatMenu.Current.Use(Screen); return true; } // sa page s'ouvre à plat
            if (press && Menu) Menu.TryPressAt(Point); // clic, refus ou réglage : le son vient de la tablette
            else if (press && Button) Click(Button);
            return true;
        }

        void Click(ScreenButton b)
        {
            Sfx.Play2D(SoundId.MenuSelect);
            var hand = LaserHand;
            if (hand.HasValue) Haptics.Pulse(hand.Value, 0.3f, 0.03f);
            if (b.Pressed != null) { b.Pressed(); return; }
            switch (b.Action)
            {
                case ScreenAction.OpenMenu:
                    if (_menu) _menu.OpenOn(b.GetComponentInParent<PointerScreen>());
                    break;
            }
        }

        void Update()
        {
            // Avec une arme, c'est le tir (WeaponFiring) qui passe la gâchette ; sans arme, on la lit ici.
            if (!IsSpawned || !IsOwner || !_inputs) return;
            if (AtDesk)
            {
                _desk = true;
                ConsumeTrigger(_inputs.RawTrigger(DeskHand));
                _desk = false;
                return;
            }
            if (Armed) return;
            var hand = LaserHand;
            ConsumeTrigger(hand.HasValue && _inputs.TriggerHeld(hand.Value));
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            var lastMenu = Menu;
            bool on = Refresh();
            Hover(on && !FlatMenu.Current ? Button : null);
            if (lastMenu && lastMenu != Menu) lastMenu.LaserPoint = null;
            if (Menu) Menu.LaserPoint = Point;
            if (!on || FlatMenu.Current)
            {
                if (_line) _line.enabled = false;
                if (_dot) _dot.gameObject.SetActive(false);
                return;
            }
            EnsureLaser();
            Ray(out var origin, out _);
            _line.enabled = true;
            _line.gameObject.layer = _dot.gameObject.layer = AtDesk ? OperatorDesk.Layer : 0;
            _dot.localScale = Vector3.one * (DotSize * (AtDesk ? 2.2f : 1f));
            _line.SetPosition(0, origin);
            _line.SetPosition(1, Point);
            var face = Screen ? Screen.transform.rotation : Menu.transform.rotation;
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
