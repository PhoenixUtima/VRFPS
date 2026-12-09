using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Session;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Menu ≡ du joueur local : ≡ (manette gauche) pose la tablette devant la tête, ≡ la referme ; le bout du doigt
    /// d'une main libre (ni arme ni douille) appuie sur ses boutons, une pression par appui.
    /// </summary>
    public class MenuHands : NetworkBehaviour
    {
        public const float OpenDistance = 0.45f, AutoCloseDistance = 1.5f, PokeDepth = 0.015f, ReleaseDepth = 0.03f;
        /// <summary>Au-delà, derrière l'écran : la main est passée à travers, pas d'appui.</summary>
        public const float BehindLimit = 0.05f;
        /// <summary>Bout de l'index tendu dans le repère de la main (paume + 9 cm vers l'avant) : à régler au casque.</summary>
        public static readonly Vector3 FingerTipOffset = new Vector3(0f, 0f, 0.09f);

        [Tooltip("Matériau des panneaux de la tablette (shader VRFPS/Panel).")]
        public Material PanelMaterial;

        public MenuTablet Tablet { get; private set; }

        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        CasingHands _casings;
        HolsterRig _holsters;
        readonly bool[] _armed = { true, true };

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _casings = GetComponent<CasingHands>();
            _holsters = GetComponent<HolsterRig>();
            Tablet = MenuTablet.Create("MenuTablet", PanelMaterial);
            // Réglage personnel : lu et écrit sur son propre joueur, jamais envoyé à l'hôte comme réglage de partie.
            Tablet.Values = () =>
            {
                var game = SessionSettings.CurrentValues;
                return SessionValues.FromRaw(id => SessionRules.IsPersonal(id) && _holsters ? _holsters.Personal(id) : game.Get(id));
            };
            Tablet.PersonalChanged += OnPersonalChanged;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs) _inputs.MenuPressed += Toggle;
        }

        public override void OnNetworkDespawn()
        {
            if (_inputs) _inputs.MenuPressed -= Toggle;
            if (Tablet) Destroy(Tablet.gameObject);
        }

        void OnPersonalChanged(SettingId id, int value)
        {
            if (_holsters) _holsters.SetPersonal(id, value);
        }

        public Vector3 FingerTip(HandSide side)
        {
            var h = _avatar.Hand(side);
            return h.position + h.rotation * FingerTipOffset;
        }

        /// <summary>≡ : ouvre la tablette devant la tête (cap horizontal, face au joueur) ou la referme.</summary>
        public void Toggle()
        {
            if (!Tablet) return;
            if (Tablet.IsOpen)
            {
                Tablet.Close();
                Sfx.Play2D(SoundId.MenuClose);
                return;
            }
            Open();
        }

        /// <summary>Bouton « Menu » d'un écran : le menu s'y affiche à la place du score, et se vise au canon.</summary>
        public void OpenOn(PointerScreen screen)
        {
            if (!Tablet || !screen || (Tablet.IsOpen && Tablet.DockedOn == screen)) return;
            Tablet.Model.CanEdit = IsServer;
            Tablet.DockOn(screen);
            _armed[0] = _armed[1] = false;
            Sfx.Play2D(SoundId.MenuOpen);
        }

        /// <summary>Ouvre la tablette devant la tête si elle est fermée.</summary>
        public void Open()
        {
            if (!Tablet || Tablet.IsOpen) return;
            var head = _avatar.Head;
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up); // regard à la verticale
            fwd.Normalize();
            Tablet.Model.CanEdit = IsServer;
            Tablet.OpenAt(new Pose(head.position + fwd * OpenDistance, Quaternion.LookRotation(fwd, Vector3.up)));
            _armed[0] = _armed[1] = false; // un doigt déjà dans l'écran à l'ouverture n'appuie pas
            Sfx.Play2D(SoundId.MenuOpen);
        }

        bool Busy(HandSide side) =>
            (_loadout && _loadout.Grip.Value.Holds(side)) || (_casings && _casings.Shown(side));

        void Update()
        {
            if (!IsSpawned || !IsOwner || !Tablet || !Tablet.IsOpen) return;
            Tablet.Model.CanEdit = IsServer;
            // Sur l'écran des scores, on la vise de loin : seule la tablette flottante se ferme quand on s'éloigne.
            bool walkedAway = !Tablet.DockedOn && Vector3.Distance(_avatar.Head.position, Tablet.transform.position) > AutoCloseDistance;
            if (Tablet.Model.CloseRequested || walkedAway)
            {
                Tablet.Close();
                Sfx.Play2D(SoundId.MenuClose);
                return;
            }
            Vector3? tipL = null, tipR = null;
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
            {
                int i = (int)side;
                if (Busy(side))
                {
                    _armed[i] = false;
                    continue;
                }
                var tip = FingerTip(side);
                if (side == HandSide.Left) tipL = tip; else tipR = tip;
                bool over = Tablet.TryHit(tip, out _, out float depth);
                if (!over || depth > ReleaseDepth) _armed[i] = true;
                else if (_armed[i] && depth <= PokeDepth && depth >= -BehindLimit)
                {
                    _armed[i] = false;
                    Tablet.TryPressAt(tip);
                    if (!Tablet.IsOpen) return;
                }
            }
            Tablet.Hover(tipL, tipR);
        }
    }
}
