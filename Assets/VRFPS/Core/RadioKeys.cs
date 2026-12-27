using System;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>Où en est la radio de la page « Rejoindre ».</summary>
    public enum RadioState : byte { Waiting, Typing, Calling, Linked, Failed }

    /// <summary>
    /// Clavier de la radio : chaque touche à sa place, d'après la maquette validée (docs/preparation/maquettes/rejoindre-radio.html), cotes en pixels de celle-ci.
    /// Les mêmes que tools/blender/poste.py, qui creuse leur logement dans la façade, et tools/menu_radio.py, qui peint leurs lettres.
    /// </summary>
    public static class RadioKeys
    {
        /// <summary>Clavier complet, pour faire vrai. 0, 1, I, L et O ne sont dans aucun code : leur touche s'enfonce sans rien écrire.</summary>
        public const string Signs = "1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        public const int Erase = 36, Back = 37, Paste = 38, Join = 39, Count = 40;

        /// <summary>Un pixel de la maquette, en unités de page ; milieu de la page dans la maquette.</summary>
        public const float Pixel = 0.001582f, MiddleX = 789f, MiddleY = 459f;

        /// <summary>Touche en pixels de la maquette : coin haut gauche, taille.</summary>
        public static Rect Pixels(int key) => key switch
        {
            Erase => new Rect(879.4f, 565f, 351.7f, 65f),
            Back => new Rect(309f, 689f, 254f, 66f),
            Paste => new Rect(598f, 689f, 254f, 66f),
            Join => new Rect(887f, 684f, 340f, 76f),
            _ => new Rect(334f + key % 10 * 90.9f, 325f + key / 10 * 80f, 79f, 65f),
        };

        /// <summary>Point de la maquette, en unités de page (milieu en zéro, y vers le haut).</summary>
        public static Vector2 Point(float x, float y) => new Vector2((x - MiddleX) * Pixel, (MiddleY - y) * Pixel);

        public static Vector2 CenterOf(int key)
        {
            var r = Pixels(key);
            return Point(r.center.x, r.center.y);
        }

        public static Vector2 SizeOf(int key) => Pixels(key).size * Pixel;

        /// <summary>Touche de ce signe tapé au clavier, ou −1.</summary>
        public static int Of(char typed) => Signs.IndexOf(char.ToUpperInvariant(typed));

        /// <summary>Touche où appuie ce bouton de la page, ou −1.</summary>
        public static int Of(StartItem it) => it.Action switch
        {
            StartAction.Key => it.Index,
            StartAction.Erase => Erase,
            StartAction.Back or StartAction.Cancel => Back,
            StartAction.Paste => Paste,
            StartAction.Join => Join,
            _ => -1,
        };
    }
}
