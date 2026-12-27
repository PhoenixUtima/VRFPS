using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Session;
using VRFPS.UI;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Menu ≡ du joueur local. Au casque, ≡ (manette gauche) emmène au poste de l'opérateur (<see cref="OperatorDesk"/>), ≡ en ramène. Ses boutons se
    /// visent au laser et se valident à la gâchette (<see cref="ScreenPointer"/>).
    /// </summary>
    public class MenuHands : NetworkBehaviour
    {
        public const float OpenDistance = 0.45f, AutoCloseDistance = 1.5f;
        /// <summary>À l'écran, plus près : la fenêtre occupe une bonne part de l'image.</summary>
        public const float ScreenOpenDistance = 0.30f;

        [Tooltip("Matériau des panneaux de la tablette (shader VRFPS/Panel).")]
        public Material PanelMaterial;

        public MenuTablet Tablet { get; private set; }
        /// <summary>Le poste, au casque ; null tant qu'on n'y est pas allé.</summary>
        public OperatorDesk Desk { get; private set; }
        /// <summary>Au poste : seul le menu se vise.</summary>
        public bool AtDesk => Desk && Desk.Busy;
        ResourceRequest _room;

        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;
        ScreenPointer _pointer;
        /// <summary>Ses armes au sol, dans l'ordre des lignes de la page « Armes » au dernier rafraîchissement.</summary>
        readonly List<DroppedWeapon> _recallable = new List<DroppedWeapon>();

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            Tablet = MenuTablet.Create("MenuTablet", PanelMaterial);
            // Réglage personnel : lu et écrit sur son propre joueur, jamais envoyé à l'hôte comme réglage de partie.
            Tablet.Values = () =>
            {
                var game = SessionSettings.CurrentValues;
                return SessionValues.FromRaw(id => SessionRules.IsPersonal(id) && _holsters ? _holsters.Personal(id) : game.Get(id));
            };
            Tablet.PersonalChanged += OnPersonalChanged;
            _loadout = GetComponent<PlayerLoadout>();
            _mags = GetComponent<PlayerMagazines>();
            _pointer = GetComponent<ScreenPointer>();
            Tablet.Creative = () => _mags && (GameMode)_mags.Mode.Value == GameMode.Creative;
            Tablet.Weapons = RecallRows;
            Tablet.RecallPressed += OnRecall;
            var height = GetComponent<BodyHeight>();
            Tablet.RecalibratePressed = () => height && height.Recalibrate();
            Tablet.Status = () => MatchStatus.Line;
            // Au casque, une case de la liste se sent aussi sous le doigt.
            Tablet.Crackled += () =>
            {
                var hand = _pointer ? _pointer.LaserHand : null;
                if (!HudEye.Centered && hand.HasValue) Haptics.Pulse(hand.Value, 0.15f, 0.03f);
            };
            Tablet.LeavePressed += () => SessionBootstrap.Leave();
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (_inputs) _inputs.MenuPressed += Toggle;
            if (_inputs && !HudEye.Centered) _room = Resources.LoadAsync<GameObject>(OperatorDesk.Path); // prête avant qu'on en ait besoin
        }

        public override void OnNetworkDespawn()
        {
            if (_inputs) _inputs.MenuPressed -= Toggle;
            if (Desk) { Desk.Leave(true); Destroy(Desk.gameObject); }
            if (Tablet) Destroy(Tablet.gameObject);
        }

        /// <summary>Lignes de la page « Armes » : ses armes au sol (la plus proche d'abord), distance à la tête.</summary>
        IReadOnlyList<RecallRow> RecallRows()
        {
            _recallable.Clear();
            if (!_loadout || !_avatar) return new RecallRow[0];
            var head = _avatar.Head.position;
            _recallable.AddRange(DroppedWeapon.On(NetworkManager)
                .Where(w => w.Carrier == OwnerClientId && !w.Item.IsNone && !_loadout.Inventory.Contains(w.Item)) // pas en cours de reprise
                .OrderBy(w => Vector3.Distance(head, w.transform.position)).ThenBy(w => w.Item.Value));
            return _recallable.Select(w => new RecallRow(w.Id, Vector3.Distance(head, w.transform.position),
                _loadout.Inventory.HasFreeHolster(w.Id))).ToArray();
        }

        void OnRecall(int row)
        {
            if (row >= 0 && row < _recallable.Count) _loadout.Recall(_recallable[row]);
        }

        void OnPersonalChanged(SettingId id, int value)
        {
            if (_holsters) _holsters.SetPersonal(id, value);
        }

        /// <summary>≡ : ouvre la tablette devant la tête (cap horizontal, face au joueur) ou la referme.</summary>
        public void Toggle()
        {
            if (!Tablet) return;
            if (FlatMenu.IsOpen && !Tablet.IsOpen) { FlatMenu.Current.Close(); return; } // une autre page est ouverte
            if (AtDesk)
            {
                if (Tablet.IsOpen) { Desk.Leave(); Sfx.Play2D(SoundId.MenuClose); }
                return;
            }
            if (Tablet.IsOpen)
            {
                Tablet.Close();
                Sfx.Play2D(SoundId.MenuClose);
                return;
            }
            Open();
        }

        void SetRights()
        {
            Tablet.Model.CanEdit = IsServer;
            Tablet.Model.CanLeave = SessionBootstrap.CanLeave;
            Tablet.Model.BotsFixed = IsServer && MatchRules.SetsBots(SessionSettings.Match.Opposition);
        }

        /// <summary>Bouton « Menu » d'un écran : le menu s'y affiche à la place du score, et se vise au canon.</summary>
        public void OpenOn(PointerScreen screen)
        {
            if (!Tablet || !screen || (Tablet.IsOpen && Tablet.DockedOn == screen)) return;
            if (FlatMenu.Current) { Open(); return; }
            SetRights();
            Tablet.DockOn(screen);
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
            SetRights();
            if (FlatMenu.Current) // au clavier et au téléphone : à plat, on clique dessus
            {
                FlatMenu.Current.Show(Tablet);
                Sfx.Play2D(SoundId.MenuOpen);
                return;
            }
            if (_inputs && !HudEye.Centered && GoToDesk()) { Sfx.Play2D(SoundId.MenuOpen); return; }
            Tablet.OpenAt(new Pose(head.position + fwd * (HudEye.Centered ? ScreenOpenDistance : OpenDistance), Quaternion.LookRotation(fwd, Vector3.up)));
            Sfx.Play2D(SoundId.MenuOpen);
        }

        bool GoToDesk()
        {
            if (!Desk)
            {
                var model = _room != null ? _room.asset as GameObject : null;
                if (!model) model = Resources.Load<GameObject>(OperatorDesk.Path);
                if (!model || !_inputs.Head || !_inputs.Head.GetComponentInChildren<Camera>()) return false;
                Desk = OperatorDesk.Make(model.GetComponent<OperatorDesk>(), _inputs, Tablet);
            }
            Desk.Go();
            return true;
        }

        void Update()
        {
            // Mort, vue ailleurs, changement de ville : on quitte le poste d'un coup, ce qui suit doit se voir.
            if (AtDesk && (_inputs.Cut || LoadingScreen.Covering)) { Desk.Leave(true); return; }
            if (!IsSpawned || !IsOwner || !Tablet || !Tablet.IsOpen) return;
            SetRights();
            // Sur l'écran des scores, on la vise de loin : seule la tablette flottante se ferme quand on s'éloigne.
            bool walkedAway = !AtDesk && !Tablet.DockedOn && !Tablet.Flat && Vector3.Distance(_avatar.Head.position, Tablet.transform.position) > AutoCloseDistance;
            if (AtDesk && Tablet.Model.CloseRequested)
            {
                Tablet.Model.ResetClose();
                Desk.Leave();
                Sfx.Play2D(SoundId.MenuClose);
                return;
            }
            if (Tablet.Model.CloseRequested || walkedAway)
            {
                Tablet.Close();
                Sfx.Play2D(SoundId.MenuClose);
                return;
            }
            Tablet.Hover(null, null); // survol : le point du laser (LaserPoint)
        }
    }
}
