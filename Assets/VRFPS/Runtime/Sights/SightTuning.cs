using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Réglage des viseurs par leur bouton. Chez le propriétaire : une main qui ne tient ni la poignée (elle tire) ni le
    /// canon (sa gâchette montre les munitions) presse la gâchette principale au contact du bouton du viseur monté.
    /// Point rouge / holo : appui court = réticule suivant, appui long = couleur suivante. Vision nocturne / thermique :
    /// appui court = palette (phosphore vert / blanc ; blanc-chaud / noir-chaud). Chez tous les clients : les réglages
    /// reçus sont appliqués à la vitre ou la lentille de l'optique montée (bloc de propriétés : propre à cet exemplaire).
    /// </summary>
    [DefaultExecutionOrder(160)] // après OpticMount (150) : l'optique de cette image est montée
    public class SightTuning : NetworkBehaviour
    {
        /// <summary>Portée paume → bouton (m).</summary>
        public const float ButtonReach = 0.05f;

        public readonly NetworkVariable<SightSettingsNet> Settings = new NetworkVariable<SightSettingsNet>(
            SightSettingsNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Réglages du propriétaire (source de <see cref="Settings"/>).</summary>
        public SightSettingsBook Book { get; } = new SightSettingsBook();

        readonly PressTimer[] _press = { new PressTimer(), new PressTimer() };
        readonly OpticView[] _pressed = new OpticView[2];
        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        OpticMount _mount;
        PlayerInputs _inputs;
        readonly System.Collections.Generic.Dictionary<OpticView, (SightSettings settings, LensPalette palette)> _shown =
            new System.Collections.Generic.Dictionary<OpticView, (SightSettings, LensPalette)>();
        readonly System.Collections.Generic.List<OpticView> _goneOptics = new System.Collections.Generic.List<OpticView>();

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _loadout = GetComponent<PlayerLoadout>();
            _mount = GetComponent<OpticMount>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            _inputs = FindAnyObjectByType<PlayerInputs>();
            if (!_inputs) return;
            _inputs.TriggerPressed += OnTriggerPressed;
            _inputs.TriggerReleased += OnTriggerReleased;
        }

        public override void OnNetworkDespawn()
        {
            if (!_inputs) return;
            _inputs.TriggerPressed -= OnTriggerPressed;
            _inputs.TriggerReleased -= OnTriggerReleased;
        }

        /// <summary>Main libre à moins de tant de la lampe ou du laser : sa gâchette l'allume (m).</summary>
        const float SwitchReach = 0.08f;

        void OnTriggerPressed(HandSide hand) => TriggerPressed(hand);
        void OnTriggerReleased(HandSide hand) => TriggerReleased(hand);

        /// <summary>Propriétaire : gâchette principale pressée ; vrai si l'appui est pris par le bouton d'un viseur.</summary>
        public bool TriggerPressed(HandSide hand)
        {
            if (!IsOwner) return false;
            var touched = _loadout.Held.ItemAt(hand);
            var part = touched.HasValue ? _loadout.Held.For(touched.Value).PartOf(hand) : GripPart.None;
            if (part == GripPart.Barrel && _loadout.SwitchSide(touched.Value)) { Haptics.Pulse(hand, 0.15f, 0.015f); return true; } // main de soutien : interrupteur
            if (part == GripPart.Grip || part == GripPart.Barrel) return false;
            if (_mount.CurrentSide is OpticView side && side && RailMount.Distance(side, _avatar.Hand(hand).position) < SwitchReach
                && _loadout.Inventory.Sole is ItemId gun && _loadout.SwitchSide(gun)) { Haptics.Pulse(hand, 0.15f, 0.015f); return true; }
            // Bouton le plus proche parmi les viseurs des armes tenues.
            OpticView optic = null;
            float best = ButtonReach;
            foreach (var o in _mount.Held)
            {
                if (!o || !o.Button || !SightReticles.IsTunable(o.Type)) continue;
                float d = Vector3.Distance(_avatar.Hand(hand).position, o.Button.position);
                if (d <= best) { best = d; optic = o; }
            }
            if (!optic) return false;
            _press[(int)hand].Down(Time.time);
            _pressed[(int)hand] = optic;
            Haptics.Pulse(hand, 0.1f, 0.015f);
            return true;
        }

        /// <summary>Propriétaire : gâchette principale relâchée.</summary>
        public void TriggerReleased(HandSide hand)
        {
            if (!IsOwner) return;
            int i = (int)hand;
            var kind = _press[i].Up(Time.time);
            if (kind == PressKind.None || !StillMounted(i)) return;
            Change(hand, _pressed[i].Type, kind == PressKind.Long);
        }

        bool StillMounted(int i)
        {
            if (!_pressed[i]) return false;
            foreach (var o in _mount.Held) if (o == _pressed[i]) return true;
            return false;
        }

        void Change(HandSide hand, Optic optic, bool color)
        {
            bool changed = SightReticles.HasPalette(optic)
                ? !color && Book.NextPalette(optic)
                : color ? Book.NextColor(optic) : Book.NextReticle(optic);
            if (!changed) return;
            Settings.Value = SightSettingsNet.From(Book);
            Haptics.Pulse(hand, color ? 0.4f : 0.25f, color ? 0.05f : 0.03f);
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            for (int i = 0; i < 2; i++)
            {
                if (!_press[i].IsDown) continue;
                if (!StillMounted(i)) { _press[i].Cancel(); continue; }
                if (_press[i].Tick(Time.time)) Change((HandSide)i, _pressed[i].Type, true);
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned) return;
            _goneOptics.Clear();
            foreach (var o in _shown.Keys) if (!o) _goneOptics.Add(o);
            foreach (var o in _goneOptics) _shown.Remove(o);
            foreach (var optic in _mount.Held)
            {
                if (!optic || !SightReticles.IsTunable(optic.Type)) continue;
                bool known = _shown.TryGetValue(optic, out var last);
                if (SightReticles.HasPalette(optic.Type))
                {
                    var p = Settings.Value.Palette(optic.Type);
                    if (known && p == last.palette) continue;
                    SightLook.ApplyPalette(optic.Lens, p);
                    _shown[optic] = (last.settings, p);
                    continue;
                }
                var s = Settings.Value.Get(optic.Type);
                if (known && s.Equals(last.settings)) continue;
                SightLook.Apply(optic.Lens, s);
                _shown[optic] = (s, last.palette);
            }
        }
    }
}
