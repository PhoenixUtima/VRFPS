using System;
using System.Globalization;
using System.Text;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Diagnostic, seulement avec « -journal-prises » : à chaque appui de la gâchette latérale, écrit au journal ce que la main
    /// avait à portée, son état, et la prise qui a répondu ; toutes les 2 s, où sont la tête et les mains.
    /// </summary>
    public class GrabLog : MonoBehaviour
    {
        public const string Arg = "-journal-prises";
        const float StateSeconds = 2f;

        /// <summary>Journal demandé par la ligne de commande, ou par un test.</summary>
        public static bool Wanted = Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        PlayerInputs _inputs;
        PlayerAvatar _avatar;
        PlayerLoadout _loadout;
        HolsterRig _holsters;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        PlayerBag _bag;
        PlayerMagazines _mags;
        float _next;
        string _before;
        readonly bool[] _wasTracked = { true, true };

        /// <summary>Le journal de ce joueur, ou null si on ne l'a pas demandé.</summary>
        public static GrabLog Attach(GameObject player, PlayerInputs inputs)
        {
            if (!Wanted) return null;
            var log = player.AddComponent<GrabLog>();
            log._inputs = inputs;
            log._avatar = player.GetComponent<PlayerAvatar>();
            log._loadout = player.GetComponent<PlayerLoadout>();
            log._holsters = player.GetComponent<HolsterRig>();
            log._chest = player.GetComponent<ChestRig>();
            log._shells = player.GetComponent<ShellBandolier>();
            log._rounds = player.GetComponent<LooseRounds>();
            log._rail = player.GetComponent<RailMount>();
            log._bag = player.GetComponent<PlayerBag>();
            log._mags = player.GetComponent<PlayerMagazines>();
            Write("journal ouvert, version " + Application.buildGUID);
            return log;
        }

        static void Write(string text) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[PRISE] {0:0.00} {1}", Time.time, text);

        static string N(float v) => float.IsInfinity(v) ? "-" : v.ToString("0.000", CultureInfo.InvariantCulture);
        static string P(Vector3 v) => $"({N(v.x)} {N(v.y)} {N(v.z)})";

        /// <summary>Avant la prise : tout ce qui décide de son résultat.</summary>
        public void Before(HandSide hand)
        {
            var palm = _avatar.Hand(hand).position;
            var s = new StringBuilder();
            s.Append($"APPUI {hand} paume {P(palm)} manette {P(_inputs.Hand(hand).position)} tete {P(_avatar.Head.position)}");
            s.Append($" | suivie {_inputs.IsTracked(hand)} libre {_loadout.HandFree(hand)} chargeur {_chest && _chest.Carries(hand)}");
            s.Append($" cartouche {_shells && _shells.Holds(hand)} balle {_rounds && _rounds.Holds(hand)} viseur {_rail && _rail.Busy(hand)} sac {_bag && _bag.IsOpen}");
            s.Append($" mode {(_mags ? ((GameMode)_mags.Mode.Value).ToString() : "?")}");

            foreach (var rack in WeaponRack.All)
                for (int i = 0; rack && i < rack.Slots.Length; i++)
                {
                    var id = (WeaponId)i;
                    s.Append($" | ratelier {id} {N(Vector3.Distance(rack.Slots[i].position, palm))} (max {N(RackRules.GrabReach)})"
                        + $" permis {_loadout.CanTakeFromRack(id)} exemplaires {_loadout.CopiesOf(id)}/{_loadout.CopyLimit}");
                }
            foreach (var w in DroppedWeapon.On(_avatar.NetworkManager))
            {
                w.Distances(palm, out float grip, out float barrel, out float body);
                s.Append($" | sol {w.Id} {P(w.transform.position)} poignee {N(grip)} canon {N(barrel)} corps {N(body)} (max {N(GripModel.ContactTolerance)})"
                    + $" visible {w.View && w.View.gameObject.activeInHierarchy}");
            }
            foreach (var l in new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh })
                s.Append($" | etui {l} {N(Vector3.Distance(_holsters.GrabPoint(l), palm))} contient {_loadout.Inventory.At(l).HasValue}");
            s.Append($" | etui touche {_holsters.HolsterAt(palm)?.ToString() ?? "aucun"}");
            _before = s.ToString();
        }

        /// <param name="order">Prise qui a répondu (<see cref="GrabOrder"/>), ou null.</param>
        public void After(HandSide hand, int? order, string refused = null) =>
            Write($"{_before} => {(refused ?? (order.HasValue ? "PRIS par " + order : "RIEN"))}, arme en main {_loadout.Inventory.InHand(hand)}");

        public void Released(HandSide hand) => Write($"LACHE {hand}, libre {_loadout.HandFree(hand)}");

        void Update()
        {
            if (!_inputs) return;
            foreach (var h in BothHands.Sides)
            {
                bool tracked = _inputs.IsTracked(h);
                if (tracked != _wasTracked[(int)h]) Write($"SUIVI {h} {tracked}");
                _wasTracked[(int)h] = tracked;
            }
            if (Time.time < _next) return;
            _next = Time.time + StateSeconds;
            Write($"etat tete {P(_inputs.Head.position)} gauche {P(_inputs.LeftHand.position)} droite {P(_inputs.RightHand.position)}"
                + $" serrage {N(_inputs.GripValue(HandSide.Left))}/{N(_inputs.GripValue(HandSide.Right))}"
                + $" appui {_inputs.GripHeld(HandSide.Left)}/{_inputs.GripHeld(HandSide.Right)} fenetre {Application.isFocused} clavier {_inputs.Virtual != null}");
        }
    }
}
