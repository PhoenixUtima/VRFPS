using System;
using System.Collections.Generic;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Une prise de la gâchette latérale (menu, levier, viseur, chargeur, arme, douille…).</summary>
    public interface IHandGrab
    {
        /// <summary>La main presse la gâchette latérale, paume en <paramref name="palm"/> : vrai si cette prise la prend.</summary>
        bool TryGrab(HandSide hand, Vector3 palm);

        /// <summary>La main relâche : vrai seulement si cette prise tenait quelque chose dans cette main.</summary>
        bool Release(HandSide hand, Vector3 velocity);
    }

    /// <summary>
    /// Priorités des prises, en un seul endroit (accord utilisateur-a5, utilisateur-65, « VRFPS prise partout », 2026-12-07).
    /// Petit nombre = essayé en premier. Ajouter sa prise ici, sans réordonner celles des autres.
    /// </summary>
    public static class GrabOrder
    {
        public const int Pin = 90;             // anneau de la grenade que tient l'autre main
        public const int Action = 100;         // levier, culasse, verrou de l'arme de l'autre main (E5, E9)
        public const int Bag = 150;            // sac ouvert : poignée, objets ; lâcher au-dessus = ranger (R4)
        public const int MountedOptic = 200;   // viseur monté sur l'arme en main
        public const int MagWell = 300;        // chargeur engagé dans l'arme de l'autre main (E4)
        public const int Chest = 400;          // poche du plastron (E3)
        public const int Care = 445;           // bandage ou plaque, à la hanche (près de la cartouchière, prise plus courte)
        public const int Boards = 447;         // marteau et planches, à la ceinture
        public const int Shells = 450;         // cartouches de la cartouchière (E8)
        public const int WeaponGrip = 500;     // l'arme en main (poignée, canon, n'importe où)
        public const int Grenade = 540;        // grenade ou fumigène, en haut du plastron
        public const int Rack = 550;           // prendre une arme neuve au râtelier (R2)
        public const int MagRack = 555;        // prendre un chargeur à son râtelier
        public const int Locker = 560;         // prendre un viseur au casier (R3)
        public const int Loot = 570;           // arme ou objet à trouver, sur sa caisse (ville)
        public const int Holster = 600;        // dégainer d'un étui
        public const int DroppedOptic = 700;   // viseur au sol (étape 11)
        public const int DroppedMag = 750;     // chargeur au sol à soi (E3)
        public const int DroppedWeapon = 800;  // arme au sol
        public const int LooseRound = 850;     // cartouche tombée d'un chargeur (E11)
        public const int Casing = 900;         // douille
        public const int Passage = 950;        // battant de porte ou de fenêtre
        public const int Furniture = 960;      // meuble à pousser ou à renverser (en dernier)
    }

    /// <summary>Prise faite de délégués (lâcher absent : ne tient jamais rien).</summary>
    public sealed class HandGrab : IHandGrab
    {
        readonly Func<HandSide, Vector3, bool> _grab;
        readonly Func<HandSide, Vector3, bool> _release;

        HandGrab(Func<HandSide, Vector3, bool> grab, Func<HandSide, Vector3, bool> release)
        {
            _grab = grab;
            _release = release;
        }

        public static HandGrab Of(Func<HandSide, Vector3, bool> grab, Func<HandSide, Vector3, bool> release = null) =>
            new HandGrab(grab, release);

        public bool TryGrab(HandSide hand, Vector3 palm) => _grab != null && _grab(hand, palm);
        public bool Release(HandSide hand, Vector3 velocity) => _release != null && _release(hand, velocity);
    }

    /// <summary>
    /// Liste ordonnée des prises : presser essaie par priorité croissante jusqu'à la première qui prend ; relâcher
    /// interroge dans le même ordre jusqu'à la première qui tenait quelque chose. À priorité égale, ordre d'inscription.
    /// </summary>
    public sealed class GrabChain
    {
        readonly List<(int order, int index, IHandGrab grab)> _grabs = new List<(int, int, IHandGrab)>();
        int _registered;

        public int Count => _grabs.Count;

        /// <summary>Priorité de la prise qui a répondu au dernier appui, ou null (journal des prises).</summary>
        public int? LastTaken { get; private set; }

        public void Register(int order, IHandGrab grab)
        {
            if (grab == null) return;
            _grabs.Add((order, _registered++, grab));
            _grabs.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : a.index.CompareTo(b.index));
        }

        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            LastTaken = null;
            foreach (var g in _grabs)
                if (g.grab.TryGrab(hand, palm))
                {
                    LastTaken = g.order;
                    return true;
                }
            return false;
        }

        public bool Release(HandSide hand, Vector3 velocity)
        {
            foreach (var g in _grabs) if (g.grab.Release(hand, velocity)) return true;
            return false;
        }
    }
}
