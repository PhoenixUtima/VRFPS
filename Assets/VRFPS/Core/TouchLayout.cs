using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace VRFPS.Core
{
    /// <summary>
    /// Boutons du téléphone déplacés ou agrandis par le joueur : pour chacun, un écart avec sa place d'origine (parts de la hauteur de l'écran) et
    /// une taille. S'écrit en une ligne ; une ligne abîmée ou d'une autre version ne donne que ce qu'elle a de bon.
    /// </summary>
    public sealed class TouchLayout
    {
        public const float MinSize = 0.7f, MaxSize = 1.6f, SizeStep = 0.1f;
        readonly Dictionary<TouchButton, Vector3> _moved = new Dictionary<TouchButton, Vector3>();

        /// <summary>Écart (x, y) et taille (z) de ce bouton.</summary>
        public Vector3 this[TouchButton b] => _moved.TryGetValue(b, out var v) ? v : Vector3.forward;
        public bool Changed => _moved.Count > 0;

        public void Set(TouchButton b, Vector2 shift, float size) => _moved[b] = new Vector3(shift.x, shift.y, Mathf.Clamp(size, MinSize, MaxSize));
        public void Clear() => _moved.Clear();

        public override string ToString()
        {
            var parts = new List<string>();
            foreach (var p in _moved) parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.####}:{2:0.####}:{3:0.##}", (int)p.Key, p.Value.x, p.Value.y, p.Value.z));
            return string.Join(";", parts);
        }

        public static TouchLayout Parse(string text)
        {
            var all = new TouchLayout();
            foreach (var part in (text ?? "").Split(';'))
            {
                var f = part.Split(':');
                if (f.Length != 4 || !int.TryParse(f[0], out int b) || !System.Enum.IsDefined(typeof(TouchButton), (byte)Mathf.Clamp(b, 0, 255))) continue;
                bool Number(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && Mathf.Abs(v) < 5f;
                if (Number(f[1], out float x) && Number(f[2], out float y) && Number(f[3], out float s)) all.Set((TouchButton)b, new Vector2(x, y), s);
            }
            return all;
        }
    }
}
