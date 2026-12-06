using System;
using UnityEngine;

namespace VRFPS.Core
{
    public enum RadialEventKind { None, Hover, Confirm, Denied }

    public readonly struct RadialEvent : IEquatable<RadialEvent>
    {
        public readonly RadialEventKind Kind;
        public readonly int Index;
        public RadialEvent(RadialEventKind kind, int index) { Kind = kind; Index = index; }
        public static RadialEvent None => new RadialEvent(RadialEventKind.None, -1);
        public bool Equals(RadialEvent o) => Kind == o.Kind && Index == o.Index;
        public override bool Equals(object obj) => obj is RadialEvent o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(Kind, Index);
        public override string ToString() => $"{Kind}({Index})";
    }

    /// <summary>
    /// Sélection dans un menu en rond au joystick : pousser vers une case la surligne,
    /// relâcher (retour au centre) la valide. Case 0 en haut, puis dans le sens des aiguilles d'une montre.
    /// </summary>
    public sealed class RadialSelection
    {
        /// <summary>Au-delà, le joystick désigne une case.</summary>
        public const float SelectRadius = 0.55f;
        /// <summary>En deçà, le joystick est revenu au centre : la case surlignée est validée.</summary>
        public const float ReleaseRadius = 0.3f;

        readonly bool[] _enabled;

        public int Count => _enabled.Length;
        public int Highlighted { get; private set; } = -1;

        public RadialSelection(int count)
        {
            _enabled = new bool[count];
            for (int i = 0; i < count; i++) _enabled[i] = true;
        }

        public void SetEnabled(int index, bool enabled) => _enabled[index] = enabled;
        public bool IsEnabled(int index) => _enabled[index];

        public void Reset() => Highlighted = -1;

        /// <summary>Case désignée par le joystick, ou -1 s'il est trop près du centre.</summary>
        public static int SlotAt(Vector2 stick, int count)
        {
            if (count <= 0 || stick.magnitude < SelectRadius) return -1;
            float angle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg; // 0 = haut, sens horaire
            if (angle < 0f) angle += 360f;
            return Mathf.RoundToInt(angle / (360f / count)) % count;
        }

        public RadialEvent Step(Vector2 stick)
        {
            float m = stick.magnitude;
            if (m >= SelectRadius)
            {
                int i = SlotAt(stick, Count);
                if (i == Highlighted) return RadialEvent.None;
                Highlighted = i;
                return new RadialEvent(RadialEventKind.Hover, i);
            }
            if (m < ReleaseRadius && Highlighted >= 0)
            {
                int i = Highlighted;
                Highlighted = -1;
                return new RadialEvent(_enabled[i] ? RadialEventKind.Confirm : RadialEventKind.Denied, i);
            }
            return RadialEvent.None;
        }
    }
}
